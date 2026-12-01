using System;
using System.Collections;
using Ade_Framework.Jczw;
using UnityEngine;

namespace Ade_Framework
{
    public partial class AdeSDK
    {
        /// <summary>
        /// 重新获取当前项目的抽奖配置。未登录时沿用平台登录，401 时重新登录并重试一次。
        /// 概率使用 decimal 保留服务端数值；本方法不执行抽奖、扣券或奖励发放。
        /// </summary>
        public void GetJczwLotteryConfig(
            Action<JczwLotteryConfigData> onSuccess,
            Action<JczwApiError> onFailure)
        {
            InitializeJczw();
            StartCoroutine(FetchJczwLotteryConfig(onSuccess, onFailure));
        }

        private IEnumerator FetchJczwLotteryConfig(
            Action<JczwLotteryConfigData> onSuccess,
            Action<JczwApiError> onFailure)
        {
            string apiBaseUrl = jczwClientConfig.NormalizedApiBaseUrl;
            long projectId = jczwClientConfig.projectId;
            JczwPlatform platform = jczwClientConfig.platform;
            JczwSession identity = SnapshotLotterySession(jczwSession);

            for (int attempt = 0; attempt < 2; attempt++)
            {
                if (!IsLotteryRequestContextCurrent(apiBaseUrl, projectId, platform))
                {
                    onFailure?.Invoke(LotteryContextChangedError());
                    yield break;
                }

                if (!IsJczwLoginReady || isJczwLoginInProgress)
                {
                    bool? loggedIn = null;
                    OnLogin(success => loggedIn = success);
                    float startedAt = Time.realtimeSinceStartup;
                    while (!loggedIn.HasValue && Time.realtimeSinceStartup - startedAt < 60f)
                        yield return null;
                    if (loggedIn != true)
                    {
                        onFailure?.Invoke(lastJczwLoginError
                            ?? JczwApiError.FromClient("登录尚未完成，请稍后重新获取抽奖配置。"));
                        yield break;
                    }
                }

                if (!IsLotteryRequestContextCurrent(apiBaseUrl, projectId, platform)
                    || jczwSession == null || !jczwSession.IsUsableFor(jczwClientConfig)
                    || (identity != null && !HasSameJczwInviteIdentity(identity, jczwSession)))
                {
                    onFailure?.Invoke(LotteryContextChangedError());
                    yield break;
                }

                JczwSession requestSession = SnapshotLotterySession(jczwSession);
                if (identity == null) identity = requestSession;
                JczwLotteryConfigData result = null;
                JczwApiError failure = null;
                yield return JczwApiClient.Instance.GetLotteryConfig(
                    jczwClientConfig, requestSession,
                    data => result = data, error => failure = error);

                if (!IsLotteryRequestContextCurrent(apiBaseUrl, projectId, platform)
                    || !HasSameJczwInviteIdentity(identity, jczwSession))
                {
                    onFailure?.Invoke(LotteryContextChangedError());
                    yield break;
                }

                if (failure != null && failure.httpStatusCode == 401L)
                {
                    // 并发请求可能已取得新 token，不能清除另一个请求刚恢复的会话。
                    if (string.Equals(jczwSession.token, requestSession.token, StringComparison.Ordinal))
                    {
                        ClearJczwLoginData();
                        if (attempt == 0)
                        {
                            bool? loggedIn = null;
                            StartJczwLoginFlow(success => loggedIn = success, string.Empty, true);
                            float startedAt = Time.realtimeSinceStartup;
                            while (!loggedIn.HasValue && Time.realtimeSinceStartup - startedAt < 60f)
                                yield return null;
                            if (loggedIn != true)
                            {
                                onFailure?.Invoke(lastJczwLoginError ?? failure);
                                yield break;
                            }
                        }
                    }
                    if (attempt == 0) continue;
                }

                if (failure != null || result == null)
                    onFailure?.Invoke(failure ?? JczwApiError.FromClient("抽奖配置响应无效，请稍后重试。"));
                else
                    onSuccess?.Invoke(result);
                yield break;
            }
        }

        private bool IsLotteryRequestContextCurrent(string apiBaseUrl, long projectId, JczwPlatform platform)
        {
            return jczwClientConfig != null && jczwClientConfig.projectId == projectId
                && jczwClientConfig.platform == platform
                && string.Equals(jczwClientConfig.NormalizedApiBaseUrl, apiBaseUrl, StringComparison.Ordinal);
        }

        private static JczwSession SnapshotLotterySession(JczwSession session)
        {
            return session == null ? null : new JczwSession
            {
                token = session.token,
                token_type = session.token_type,
                project_id = session.project_id,
                user_id = session.user_id,
                platform = session.platform,
                app_type = session.app_type,
                expires_at_unix_seconds = session.expires_at_unix_seconds
            };
        }

        private static JczwApiError LotteryContextChangedError()
        {
            return JczwApiError.FromClient("登录账号、项目或服务器已变化，请重新获取抽奖配置。");
        }
    }
}
