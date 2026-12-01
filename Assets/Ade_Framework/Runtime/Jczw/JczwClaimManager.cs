using System;
using System.Collections;
using System.Globalization;

namespace Ade_Framework.Jczw
{
    /// <summary>
    /// JCZW 平台领取流程协调器。
    /// </summary>
    public sealed class JczwClaimManager : SingleMono<JczwClaimManager>
    {
        /// <summary>
        /// 当前客户端配置。
        /// </summary>
        private JczwClientConfig clientConfig;

        /// <summary>
        /// JCZW 后端接口客户端。
        /// </summary>
        private JczwApiClient apiClient;

        /// <summary>
        /// 是否存在进行中的抖音绑定码请求。
        /// </summary>
        private bool isDouyinBindCodeRequestInProgress;

        /// <summary>
        /// 获取抖音绑定码请求是否正在进行。
        /// </summary>
        public bool IsDouyinBindCodeRequestInProgress
        {
            get { return isDouyinBindCodeRequestInProgress; }
        }

        /// <summary>
        /// 初始化默认网络客户端。
        /// </summary>
        private void Awake()
        {
            EnsureDependencies();
        }

        /// <summary>
        /// 注入领取流程依赖。
        /// </summary>
        /// <param name="config">当前构建使用的客户端配置。</param>
        /// <param name="client">可选后端接口客户端。</param>
        /// <exception cref="InvalidOperationException">存在进行中的领取请求时抛出。</exception>
        public void Configure(
            JczwClientConfig config,
            JczwApiClient client = null)
        {
            if (isDouyinBindCodeRequestInProgress)
            {
                throw new InvalidOperationException("Cannot reconfigure JCZW claim flow while a request is in progress.");
            }

            if (config != null)
            {
                clientConfig = config;
            }

            if (client != null)
            {
                apiClient = client;
            }

            EnsureDependencies();
        }

        /// <summary>
        /// 为当前抖音会话获取绑定页或积分商城的跳转链接。
        /// </summary>
        /// <param name="session">当前抖音登录会话。</param>
        /// <param name="onSuccess">链接类型、字段及有效期校验成功后的回调。</param>
        /// <param name="onFailure">请求失败或响应字段无效后的回调。</param>
        public void CreateDouyinBindCode(
            JczwSession session,
            Action<JczwDouyinBindCodeData> onSuccess,
            Action<JczwApiError> onFailure)
        {
            EnsureDependencies();

            if (clientConfig.platform != JczwPlatform.Douyin)
            {
                onFailure?.Invoke(JczwApiError.FromClient(
                    "Douyin bind-code flow is unavailable in a Wechat build.",
                    true));
                return;
            }

            if (session == null || !session.IsUsableFor(clientConfig))
            {
                onFailure?.Invoke(JczwApiError.FromClient("A valid Douyin session is required."));
                return;
            }

            if (isDouyinBindCodeRequestInProgress)
            {
                onFailure?.Invoke(JczwApiError.FromClient("A Douyin bind-code request is already in progress."));
                return;
            }

            isDouyinBindCodeRequestInProgress = true;
            // The session can be updated in place while the coroutine is waiting.
            // Keep both the outgoing request and its result tied to this login.
            JczwSession requestedSession = new JczwSession
            {
                token = session.token,
                token_type = session.token_type,
                user_id = session.user_id,
                project_id = session.project_id,
                platform = session.platform,
                app_type = session.app_type,
                expires_at_unix_seconds = session.expires_at_unix_seconds
            };
            StartCoroutine(CreateDouyinBindCodeCoroutine(requestedSession, onSuccess, onFailure));
        }

        /// <summary>
        /// 获取抖音链接并按 BIND 或 SHOP 规则校验响应。
        /// </summary>
        /// <param name="session">当前抖音登录会话。</param>
        /// <param name="onSuccess">链接校验成功回调。</param>
        /// <param name="onFailure">链接请求或校验失败回调。</param>
        /// <returns>Unity 协程枚举器。</returns>
        private IEnumerator CreateDouyinBindCodeCoroutine(
            JczwSession session,
            Action<JczwDouyinBindCodeData> onSuccess,
            Action<JczwApiError> onFailure)
        {
            JczwDouyinBindCodeData bindCodeData = null;
            JczwApiError requestError = null;

            yield return apiClient.CreateDouyinBindCode(
                clientConfig,
                session,
                data => bindCodeData = data,
                error => requestError = error);

            isDouyinBindCodeRequestInProgress = false;

            // Ignore old-login responses before any auth side effects. In
            // particular, an old 401 must not clear a newly established session.
            if (!MatchesCurrentSession(session))
            {
                onFailure?.Invoke(JczwApiError.FromClient("Douyin jump-link response belongs to a previous session."));
                yield break;
            }

            if (requestError != null)
            {
                HandleProtectedRequestFailure(requestError);
                onFailure?.Invoke(requestError);
                yield break;
            }

            DateTimeOffset utcNow = DateTimeOffset.UtcNow;
            bool isValid = bindCodeData != null && bindCodeData.IsUrlLinkUsable(utcNow);
            string linkType = "INVALID";
            string resolvedLinkType;
            if (bindCodeData != null && bindCodeData.TryGetLinkType(out resolvedLinkType))
            {
                linkType = resolvedLinkType;
            }

            long remainingSeconds = isValid
                ? bindCodeData.GetJumpLinkRemainingSeconds(utcNow)
                : 0L;

            JczwLog.Info("Claim", string.Format(
                CultureInfo.InvariantCulture,
                "LINK_VERIFY linkType={0} remainingSeconds={1} valid={2}",
                linkType,
                remainingSeconds,
                isValid.ToString().ToLowerInvariant()));

            if (!isValid)
            {
                onFailure?.Invoke(JczwApiError.FromClient(
                    "Douyin jump-link response failed type, fields, availability, or expiry validation."));
                yield break;
            }

            onSuccess?.Invoke(bindCodeData);
        }

        private static bool MatchesCurrentSession(JczwSession requestedSession)
        {
            JczwSession currentSession = JczwAuthManager.Instance.CurrentSession;
            return currentSession != null
                && requestedSession.user_id == currentSession.user_id
                && requestedSession.project_id == currentSession.project_id
                && string.Equals(requestedSession.token, currentSession.token, StringComparison.Ordinal)
                && string.Equals(requestedSession.platform, currentSession.platform, StringComparison.Ordinal)
                && string.Equals(requestedSession.app_type, currentSession.app_type, StringComparison.Ordinal);
        }

        /// <summary>
        /// 处理受保护接口返回的会话失效错误。
        /// </summary>
        /// <param name="error">接口错误。</param>
        private static void HandleProtectedRequestFailure(JczwApiError error)
        {
            if (error != null && error.requiresNewPlatformCode)
            {
                JczwAuthManager.Instance.ClearSession();
            }
        }

        /// <summary>
        /// 确保默认领取流程依赖已经创建。
        /// </summary>
        private void EnsureDependencies()
        {
            if (clientConfig == null)
            {
                clientConfig = JczwAuthManager.Instance.ClientConfig;
            }

            if (apiClient == null)
            {
                apiClient = JczwApiClient.Instance;
            }

        }
    }
}
