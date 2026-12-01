using System;
using System.Collections;
using Ade_Framework.Jczw;
using UnityEngine;

namespace Ade_Framework
{
    public partial class AdeSDK
    {
        private bool isJczwCouponConsumptionInProgress;

        public bool IsJczwCouponConsumptionInProgress => isJczwCouponConsumptionInProgress;

        /// <summary>
        /// 为业务事件扣除一张服务端券。只有成功回调可以继续事件。
        /// eventKey 应标识具体业务入口；失败后再次调用同一入口会复用已保存的事件编号。
        /// </summary>
        public void ConsumeJczwCoupon(
            string eventKey,
            Action<JczwConsumeCouponData> onConsumed,
            Action<JczwApiError> onFailure)
        {
            InitializeJczw();
            if (string.IsNullOrWhiteSpace(eventKey) || eventKey.Length > 128)
            {
                onFailure?.Invoke(JczwApiError.FromClient("Coupon event key is invalid.", true));
                return;
            }
            if (isJczwCouponConsumptionInProgress)
            {
                onFailure?.Invoke(JczwApiError.FromClient("A coupon consumption is already in progress."));
                return;
            }

            isJczwCouponConsumptionInProgress = true;
            JczwPendingCouponConsumption identity = jczwSession == null
                ? null : JczwPendingCouponConsumption.Create(jczwSession, eventKey);
            StartCoroutine(RunJczwCouponConsumption(identity, eventKey, onConsumed, onFailure));
        }

        private IEnumerator RunJczwCouponConsumption(
            JczwPendingCouponConsumption identity,
            string eventKey,
            Action<JczwConsumeCouponData> onConsumed,
            Action<JczwApiError> onFailure)
        {
            JczwConsumeCouponData result = null;
            JczwApiError error = null;
            try
            {
                yield return ConsumeJczwCouponCoroutine(identity, eventKey,
                    value => result = value, value => error = value);
            }
            finally
            {
                isJczwCouponConsumptionInProgress = false;
            }

            if (result != null)
                onConsumed?.Invoke(result);
            else
                onFailure?.Invoke(error ?? JczwApiError.FromClient("Coupon consumption did not complete."));
        }

        private IEnumerator ConsumeJczwCouponCoroutine(
            JczwPendingCouponConsumption identity,
            string eventKey,
            Action<JczwConsumeCouponData> onConsumed,
            Action<JczwApiError> onFailure)
        {
            if (!IsJczwLoginReady || jczwSession == null || !jczwSession.IsUsableFor(jczwClientConfig))
            {
                bool? loggedIn = null;
                OnLogin(success => loggedIn = success);
                while (!loggedIn.HasValue)
                    yield return null;
                if (!loggedIn.Value)
                {
                    onFailure(lastJczwLoginError ?? JczwApiError.FromClient("Please log in before consuming a coupon."));
                    yield break;
                }
            }

            if (jczwSession == null || !jczwSession.IsUsableFor(jczwClientConfig)
                || (identity != null && !identity.BelongsTo(jczwSession)))
            {
                onFailure(CouponIdentityChangedError());
                yield break;
            }

            JczwPendingCouponConsumption pending;
            string storageKey = JczwPendingCouponConsumption.BuildStorageKey(jczwSession, eventKey);
            string saved = PlayerPrefsManager.GetString(storageKey, string.Empty);
            try
            {
                pending = string.IsNullOrEmpty(saved)
                    ? JczwPendingCouponConsumption.Create(jczwSession, eventKey)
                    : JsonUtility.FromJson<JczwPendingCouponConsumption>(saved);
            }
            catch (Exception)
            {
                pending = null;
            }
            if (pending == null || !pending.IsValid || !pending.BelongsTo(jczwSession)
                || !string.Equals(pending.event_key, eventKey, StringComparison.Ordinal))
            {
                // 无法确认旧请求结果时保留原记录，不能换编号再扣一次。
                onFailure(JczwApiError.FromClient("Pending coupon consumption could not be restored.", true));
                yield break;
            }
            if (string.IsNullOrEmpty(saved))
                PlayerPrefsManager.SetString(storageKey, JsonUtility.ToJson(pending));

            bool hasReloggedIn = false;
            int networkRetries = 0;
            while (true)
            {
                if (!pending.BelongsTo(jczwSession) || !jczwSession.IsUsableFor(jczwClientConfig))
                {
                    onFailure(CouponIdentityChangedError());
                    yield break;
                }
                // 会话可能被原地更新；请求和响应始终绑定发送时的身份与 token。
                JczwSession requestedSession = new JczwSession
                {
                    token = jczwSession.token, token_type = jczwSession.token_type,
                    project_id = pending.project_id, user_id = pending.user_id, platform = pending.platform,
                    app_type = jczwSession.app_type, expires_at_unix_seconds = jczwSession.expires_at_unix_seconds
                };
                JczwConsumeCouponData result = null;
                JczwApiError error = null;
                yield return JczwApiClient.Instance.ConsumeCoupon(jczwClientConfig, requestedSession,
                    pending.client_event_id, value => result = value, value => error = value);

                if (!pending.BelongsTo(jczwSession)
                    || !string.Equals(requestedSession.token, jczwSession.token, StringComparison.Ordinal))
                {
                    onFailure(CouponIdentityChangedError());
                    yield break;
                }
                if (result != null && result.IsConsumed)
                {
                    ApplyJczwConsumedCouponBalance(result.coupon_balance_current);
                    PlayerPrefsManager.SetString(storageKey, string.Empty);
                    onConsumed(result);
                    yield break;
                }

                if (error != null && error.httpStatusCode == 409L
                    && string.Equals(error.businessStatus, "INSUFFICIENT_COUPON_BALANCE", StringComparison.Ordinal)
                    && error.couponBalance >= 0)
                {
                    ApplyJczwConsumedCouponBalance(error.couponBalance);
                    PlayerPrefsManager.SetString(storageKey, string.Empty);
                    onFailure(error);
                    yield break;
                }
                if (error != null && error.httpStatusCode == 401L)
                {
                    ClearJczwLoginData();
                    if (hasReloggedIn)
                    {
                        onFailure(error);
                        yield break;
                    }
                    hasReloggedIn = true;
                    bool? loggedIn = null;
                    StartJczwLoginFlow(success => loggedIn = success, string.Empty, true);
                    while (!loggedIn.HasValue)
                        yield return null;
                    if (!loggedIn.Value)
                    {
                        onFailure(lastJczwLoginError ?? error);
                        yield break;
                    }
                    // 重登后只允许原用户继续这一笔请求，编号保持不变。
                    continue;
                }

                bool retryable = error == null || error.isNetworkError
                    || error.httpStatusCode == 0L || error.httpStatusCode >= 500L;
                if (retryable && networkRetries < 2)
                {
                    networkRetries++;
                    yield return new WaitForSecondsRealtime(networkRetries);
                    continue;
                }
                // 包括响应不完整在内，所有结果不确定的错误都保留事件编号供下次重试。
                onFailure(error ?? JczwApiError.FromClient("Coupon consumption response was incomplete."));
                yield break;
            }
        }

        private void ApplyJczwConsumedCouponBalance(int balance)
        {
            jczwSession.UpdateFromCouponBalance(new JczwCouponBalanceData
            {
                platform = jczwSession.platform, user_id = jczwSession.user_id, coupon_balance = balance
            });
            new PlayerPrefsJczwSessionStore().Save(jczwClientConfig.platform, jczwSession);
            PublishJczwCouponBalance();
        }

        private static JczwApiError CouponIdentityChangedError()
        {
            return JczwApiError.FromClient("Coupon consumption session changed. Retry from the original account.");
        }
    }
}
