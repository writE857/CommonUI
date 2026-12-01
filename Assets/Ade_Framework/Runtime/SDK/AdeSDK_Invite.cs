using Ade_Framework.Integration;
using System;
using System.Collections;
using Ade_Framework.Jczw;
using UnityEngine;

namespace Ade_Framework
{
    public partial class AdeSDK
    {
        private JczwInviteTokenData cachedJczwInviteToken;
        private float inviteTokenFetchedAt;
        private int inviteCacheGeneration;
        private int jczwSuccessfulInviteCount;
        private bool isJczwInviteStatsRequestInProgress;
        private bool isJczwInviteTokenRequestInProgress;
        private Action<JczwInviteTokenData> inviteTokenCallbacks;
        private Action<JczwApiError> inviteTokenFailures;
        private Action<int> inviteStatsCallbacks;
        private Action<JczwApiError> inviteStatsFailures;
        private JczwSession completedJczwInviteSession;
        private bool isCheckingJczwInviteClaim;

        public bool HasJczwInviteStats { get; private set; }
        public JczwApiError LastJczwInviteStatsError { get; private set; }
        public bool IsJczwInviteRevoked => cachedJczwInviteToken != null && cachedJczwInviteToken.revoked;

        // 一轮归因重试锁定第一个来源；后来的分享不能替换它。
        private void CaptureJczwInviteToken(string inviteToken)
        {
            if (string.IsNullOrWhiteSpace(inviteToken) || inviteToken.Length > 2048
                || !string.IsNullOrEmpty(pendingJczwInviteToken)
                || (HasSameJczwInviteIdentity(completedJczwInviteSession, jczwSession)
                    && string.Equals(inviteToken, completedJczwInviteToken, StringComparison.Ordinal)))
                return;
            pendingJczwInviteToken = inviteToken;
        }

        private bool HasUnsubmittedJczwInviteToken()
        {
            return !string.IsNullOrEmpty(pendingJczwInviteToken)
                && !string.Equals(pendingJczwInviteToken, submittedJczwInviteToken, StringComparison.Ordinal);
        }

#if Ade_TT
        private void HandleJczwInviteOnShow(System.Collections.Generic.Dictionary<string, object> options)
        {
            // 使用本次 OnShow 的 query；GetLaunchOptionsSync 只代表冷启动。
            if (options != null && options.TryGetValue("query", out object queryObject))
            {
                var query = queryObject as IDictionary;
                if (query != null && query.Contains("invite_token"))
                {
                    object token = query["invite_token"];
                    if (token is string text)
                        CaptureJczwInviteToken(text);
                    else if (token is TTSDK.UNBridgeLib.LitJson.JsonData json && json.IsString)
                        CaptureJczwInviteToken((string)json);
                }
            }

            if (!string.IsNullOrEmpty(pendingJczwInviteToken))
                StartJczwLoginFlow(null);
            RefreshJczwInviteStatsIfReady();
        }
#endif

        /// <summary>并发调用共享请求。query 已编码，不得修改、落盘或记录。</summary>
        public void GetJczwInviteToken(Action<JczwInviteTokenData> onSuccess, Action<JczwApiError> onFailure)
        {
            inviteTokenCallbacks += onSuccess;
            inviteTokenFailures += onFailure;
            if (isJczwInviteTokenRequestInProgress)
                return;
            isJczwInviteTokenRequestInProgress = true;
            StartCoroutine(FetchJczwInviteToken());
        }

        private IEnumerator FetchJczwInviteToken()
        {
            JczwInviteTokenData result = null;
            JczwApiError failure = null;
            yield return RunJczwInviteRequest<JczwInviteTokenData>(
                JczwApiClient.Instance.GetInviteToken, value => result = value, error => failure = error);
            if (failure == null && result != null)
            {
                cachedJczwInviteToken = result;
                inviteTokenFetchedAt = Time.realtimeSinceStartup;
            }
            var successCallbacks = inviteTokenCallbacks;
            var failureCallbacks = inviteTokenFailures;
            inviteTokenCallbacks = null;
            inviteTokenFailures = null;
            isJczwInviteTokenRequestInProgress = false;
            if (failure != null)
                InvokeInviteCallbacks(failureCallbacks, failure);
            else
                InvokeInviteCallbacks(successCallbacks, result);
        }

        /// <summary>仅使用服务端成功邀请数量更新进度；并发调用共享一次查询。</summary>
        public void GetJczwInviteStats(Action<int> onSuccess, Action<JczwApiError> onFailure)
        {
            inviteStatsCallbacks += onSuccess;
            inviteStatsFailures += onFailure;
            if (isJczwInviteStatsRequestInProgress)
                return;
            isJczwInviteStatsRequestInProgress = true;
            StartCoroutine(FetchJczwInviteStats());
        }

        private IEnumerator FetchJczwInviteStats()
        {
            JczwInviteStatsData result = null;
            JczwApiError failure = null;
            yield return RunJczwInviteRequest<JczwInviteStatsData>(
                JczwApiClient.Instance.GetInviteStats, value => result = value, error => failure = error);
            var successCallbacks = inviteStatsCallbacks;
            var failureCallbacks = inviteStatsFailures;
            inviteStatsCallbacks = null;
            inviteStatsFailures = null;
            isJczwInviteStatsRequestInProgress = false;
            LastJczwInviteStatsError = failure;
            if (failure != null)
            {
                InvokeInviteCallbacks(failureCallbacks, failure);
                yield break;
            }
            jczwSuccessfulInviteCount = result.SuccessfulInviteCount;
            HasJczwInviteStats = true;
            PublishJczwInviteStats();
            InvokeInviteCallbacks(successCallbacks, jczwSuccessfulInviteCount);
        }

        // 所有 UI 的邀请奖励领取都经过实时统计校验，目标值以服务端任务配置为准。
        private IEnumerator CheckJczwInviteClaim(int taskId, Action<JczwAchievementClaimResult> onRewarded,
            Action<JczwAchievementClaimError> onFailure)
        {
            isCheckingJczwInviteClaim = true;
            try
            {
                JczwAchievementEventsData events = null;
                JczwApiError failure = null;
                yield return RunJczwInviteRequest<JczwAchievementEventsData>(
                    JczwApiClient.Instance.GetAchievementEvents, data => events = data, error => failure = error);
                JczwAchievementEvent task = events == null || events.events == null ? null
                    : Array.Find(events.events, item => item != null && item.TaskID == taskId);
                if (failure != null || task == null || task.TargetValue <= 0)
                {
                    onFailure?.Invoke(JczwAchievementClaimError.Create(JczwAchievementClaimState.RetryableError,
                        "邀请奖励配置加载失败，请重试。"));
                    yield break;
                }
                JczwSession identity = jczwSession;
                bool finished = false;
                int count = -1;
                GetJczwInviteStats(value => { count = value; finished = true; },
                    error => { failure = error; finished = true; });
                while (!finished)
                    yield return null;
                if (failure != null || count < task.TargetValue || !HasSameJczwInviteIdentity(identity, jczwSession))
                {
                    onFailure?.Invoke(JczwAchievementClaimError.Create(JczwAchievementClaimState.RetryableError,
                        failure != null ? "邀请人数查询失败，请重试。" : "成功邀请人数不足或账号已切换，请刷新后重试。"));
                    yield break;
                }
                isCheckingJczwInviteClaim = false;
                ClaimJczwAchievementTaskInternal(taskId, onRewarded, onFailure, true);
            }
            finally
            {
                isCheckingJczwInviteClaim = false;
            }
        }

        private static void InvokeInviteCallbacks<T>(Action<T> callbacks, T value)
        {
            if (callbacks == null)
                return;
            foreach (Action<T> callback in callbacks.GetInvocationList())
            {
                try { callback(value); }
                catch { Debug.LogWarning("[Invite] A result listener failed."); }
            }
        }

        /// <summary>需要由玩家操作触发；共用分享窗口不自动撤销邀请。</summary>
        public void RevokeJczwInviteToken(Action<JczwInviteTokenRevokeData> onSuccess, Action<JczwApiError> onFailure)
        {
            // 立即停用旧缓存；进行中的 token GET 不能恢复已撤销的 query。
            inviteCacheGeneration++;
            cachedJczwInviteToken = null;
            StartCoroutine(RunJczwInviteRequest<JczwInviteTokenRevokeData>(
                JczwApiClient.Instance.RevokeInviteToken,
                data =>
                {
                    inviteCacheGeneration++;
                    cachedJczwInviteToken = new JczwInviteTokenData { revoked = data.revoked };
                    onSuccess?.Invoke(data);
                }, onFailure));
        }

        private IEnumerator RunJczwInviteRequest<T>(
            Func<JczwClientConfig, JczwSession, Action<T>, Action<JczwApiError>, IEnumerator> send,
            Action<T> onSuccess, Action<JczwApiError> onFailure) where T : class
        {
            InitializeJczw();
            if (jczwClientConfig.platform != JczwPlatform.Douyin)
            {
                onFailure?.Invoke(JczwApiError.FromClient("好友邀请仅支持抖音小游戏。", true));
                yield break;
            }
            JczwSession initialSession = jczwSession;
            for (int attempt = 0; attempt < 2; attempt++)
            {
                if (!IsJczwLoginReady || isJczwLoginInProgress)
                {
                    bool finished = false;
                    bool loggedIn = false;
                    OnLogin(success => { loggedIn = success; finished = true; });
                    float started = Time.realtimeSinceStartup;
                    while (!finished && Time.realtimeSinceStartup - started < 60f)
                        yield return null;
                    if (!finished || !loggedIn)
                    {
                        onFailure?.Invoke(lastJczwLoginError ?? JczwApiError.FromClient("登录尚未完成，请稍后重试。"));
                        yield break;
                    }
                }
                if (initialSession != null && !HasSameJczwInviteIdentity(initialSession, jczwSession))
                {
                    onFailure?.Invoke(JczwApiError.FromClient("账号已切换，请重新操作。"));
                    yield break;
                }
                if (initialSession == null)
                    initialSession = jczwSession;
                var requestSession = jczwSession;
                int generation = inviteCacheGeneration;
                T result = null;
                JczwApiError failure = null;
                yield return send(jczwClientConfig, requestSession, data => result = data, error => failure = error);
                if (generation != inviteCacheGeneration || !HasSameJczwInviteIdentity(requestSession, jczwSession))
                {
                    onFailure?.Invoke(JczwApiError.FromClient("邀请会话已更新，请重新操作。"));
                    yield break;
                }
                if (failure != null && failure.requiresNewPlatformCode && attempt == 0)
                {
                    // 另一请求可能已经换取新会话，不能清除它。
                    if (jczwSession.token == requestSession.token)
                        ClearJczwLoginData();
                    continue;
                }
                if (failure != null || result == null)
                    onFailure?.Invoke(failure ?? JczwApiError.FromClient("邀请接口返回数据无效。"));
                else
                    onSuccess?.Invoke(result);
                yield break;
            }
        }

        internal bool TryGetCachedJczwInviteQuery(out string query)
        {
            query = IsJczwLoginReady && cachedJczwInviteToken != null && !cachedJczwInviteToken.revoked
                && Time.realtimeSinceStartup - inviteTokenFetchedAt < 60f
                ? cachedJczwInviteToken.query : string.Empty;
            return !string.IsNullOrEmpty(query);
        }

        internal void RefreshJczwInviteStatsIfReady()
        {
#if Ade_TT && !UNITY_EDITOR && !Ade_Debug
            if (IsJczwLoginReady && !isJczwLoginInProgress)
                GetJczwInviteStats(null, null);
#endif
        }

        private static bool HasSameJczwInviteIdentity(JczwSession left, JczwSession right)
        {
            if (left == null || right == null)
                return left == right;
            return left.user_id == right.user_id && left.project_id == right.project_id
                && left.platform == right.platform && left.app_type == right.app_type;
        }

        private void ResetJczwInviteCache()
        {
            inviteCacheGeneration++;
            cachedJczwInviteToken = null;
            jczwSuccessfulInviteCount = 0;
            HasJczwInviteStats = false;
            LastJczwInviteStatsError = null;
            PublishJczwInviteStats();
        }

        private void PublishJczwInviteStats()
        {
            InvokeInviteCallbacks(JczwInviteStatsChanged, jczwSuccessfulInviteCount);
            if (AdeOperationsServices.TryGetInstance(out AdeOperationsServices manager))
                manager.NotifyExternalAchievementProgressChanged();
        }
    }
}
