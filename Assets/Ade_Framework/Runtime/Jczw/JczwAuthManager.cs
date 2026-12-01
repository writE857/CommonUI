using System;
using System.Collections;

namespace Ade_Framework.Jczw
{
    /// <summary>
    /// JCZW 双平台登录、会话校验和券余额刷新协调器。
    /// </summary>
    public sealed class JczwAuthManager : SingleMono<JczwAuthManager>
    {
        /// <summary>
        /// 当前客户端配置。
        /// </summary>
        private JczwClientConfig clientConfig;

        /// <summary>
        /// 后端接口客户端。
        /// </summary>
        private JczwApiClient apiClient;

        /// <summary>
        /// 当前构建平台 SDK Bridge。
        /// </summary>
        private IPlatformSdkBridge platformSdkBridge;

        /// <summary>
        /// 当前会话存储实现。
        /// </summary>
        private IJczwSessionStore sessionStore;

        /// <summary>
        /// 当前内存中的登录会话。
        /// </summary>
        private JczwSession currentSession;

        /// <summary>
        /// 当前登录状态。
        /// </summary>
        private JczwLoginState loginState = JczwLoginState.Idle;

        /// <summary>
        /// 是否存在进行中的登录或会话请求。
        /// </summary>
        private bool isBusy;

        /// <summary>
        /// 登录状态变化事件。事件参数为变化后的状态。
        /// </summary>
        public event Action<JczwLoginState> LoginStateChanged;

        /// <summary>
        /// 获取当前客户端配置。
        /// </summary>
        public JczwClientConfig ClientConfig
        {
            get { return clientConfig; }
        }

        /// <summary>
        /// 获取当前内存中的登录会话。
        /// </summary>
        public JczwSession CurrentSession
        {
            get { return currentSession; }
        }

        /// <summary>
        /// 获取当前登录状态。
        /// </summary>
        public JczwLoginState LoginState
        {
            get { return loginState; }
        }

        /// <summary>
        /// 获取是否存在进行中的登录或会话请求。
        /// </summary>
        public bool IsBusy
        {
            get { return isBusy; }
        }

        /// <summary>
        /// 初始化默认依赖并尝试恢复当前平台的本地会话。
        /// </summary>
        private void Awake()
        {
            EnsureDependencies();
            TryLoadCachedSession(out currentSession);
        }

        /// <summary>
        /// 注入客户端配置、平台 Bridge、网络客户端和会话存储。
        /// </summary>
        /// <param name="config">当前构建使用的客户端配置。</param>
        /// <param name="bridge">当前构建使用的平台 SDK Bridge。</param>
        /// <param name="client">可选后端接口客户端；为空时使用默认单例。</param>
        /// <param name="store">可选会话存储；为空时使用平台隔离的 PlayerPrefs 实现。</param>
        /// <exception cref="InvalidOperationException">存在进行中的请求时抛出。</exception>
        public void Configure(
            JczwClientConfig config,
            IPlatformSdkBridge bridge,
            JczwApiClient client = null,
            IJczwSessionStore store = null)
        {
            if (isBusy)
            {
                throw new InvalidOperationException("Cannot reconfigure JCZW while a request is in progress.");
            }

            if (config != null)
            {
                clientConfig = config;
            }

            if (bridge != null)
            {
                platformSdkBridge = bridge;
            }

            if (client != null)
            {
                apiClient = client;
            }

            if (store != null)
            {
                sessionStore = store;
            }

            currentSession = null;
            SetState(JczwLoginState.Idle);
            EnsureDependencies();
            TryLoadCachedSession(out currentSession);
        }

        /// <summary>
        /// 启动当前构建平台的真实登录，并依次校验用户身份和券余额。
        /// </summary>
        /// <param name="onSuccess">登录、身份校验和余额刷新全部成功后的回调。</param>
        /// <param name="onFailure">任一步骤失败后的回调。</param>
        /// <param name="nickname">可选昵称；没有合规来源时保持空字符串。</param>
        public void StartPlatformLogin(
            Action<JczwSession> onSuccess,
            Action<JczwApiError> onFailure,
            string nickname = "",
            string inviteToken = "")
        {
            EnsureDependencies();

            JczwApiError dependencyError;
            if (!TryValidateDependencies(out dependencyError))
            {
                SetState(JczwLoginState.FailedBlocking);
                onFailure?.Invoke(dependencyError);
                return;
            }

            if (!TryBeginOperation(onFailure))
            {
                return;
            }

            SetState(JczwLoginState.RequestingPlatformCode);

            try
            {
                platformSdkBridge.RequestLoginCode(
                    code => OnPlatformCodeReceived(code, nickname, inviteToken, onSuccess, onFailure),
                    message => OnPlatformCodeFailure(message, onFailure));
            }
            catch
            {
                CompleteFailure(
                    JczwApiError.FromClient("Platform SDK login call failed unexpectedly."),
                    onFailure);
            }
        }

        /// <summary>
        /// 兼容旧调用名的抖音登录入口。
        /// </summary>
        /// <param name="onSuccess">登录成功回调。</param>
        /// <param name="onFailure">登录失败回调。</param>
        /// <param name="nickname">可选昵称。</param>
        [Obsolete("Use StartPlatformLogin so the active build macro selects the platform.")]
        public void StartDouyinLogin(
            Action<JczwSession> onSuccess,
            Action<JczwApiError> onFailure,
            string nickname = "",
            string inviteToken = "")
        {
            if (clientConfig == null || clientConfig.platform != JczwPlatform.Douyin)
            {
                onFailure?.Invoke(JczwApiError.FromClient(
                    "StartDouyinLogin cannot be used by a Wechat config.",
                    true));
                return;
            }

            StartPlatformLogin(onSuccess, onFailure, nickname, inviteToken);
        }

        /// <summary>
        /// 尝试读取当前配置平台的本地缓存会话。
        /// </summary>
        /// <param name="session">读取成功时返回未过期且平台匹配的会话。</param>
        /// <returns>读取到可用会话时返回 <see langword="true"/>。</returns>
        public bool TryLoadCachedSession(out JczwSession session)
        {
            EnsureDependencies();

            if (sessionStore.TryLoad(clientConfig.platform, out session)
                && session != null
                && session.IsUsableFor(clientConfig))
            {
                currentSession = session;
                return true;
            }

            sessionStore.Clear(clientConfig.platform);
            currentSession = null;
            session = null;
            return false;
        }

        /// <summary>
        /// 使用用户接口和券余额接口验证本地缓存会话。
        /// </summary>
        /// <param name="onSuccess">会话验证及余额刷新成功后的回调。</param>
        /// <param name="onFailure">缓存不存在、过期或服务端校验失败后的回调。</param>
        public void ValidateCachedSession(
            Action<JczwSession> onSuccess,
            Action<JczwApiError> onFailure)
        {
            JczwSession session;
            if (!TryLoadCachedSession(out session))
            {
                onFailure?.Invoke(JczwApiError.FromClient("JCZW cached session is missing or expired."));
                return;
            }

            if (!TryBeginOperation(onFailure))
            {
                return;
            }

            SetState(JczwLoginState.ValidatingSession);
            StartCoroutine(ValidateSessionAndBalanceCoroutine(session, onSuccess, onFailure));
        }

        /// <summary>
        /// 刷新当前用户身份数据并保存会话。
        /// </summary>
        /// <param name="onSuccess">刷新成功后的会话回调。</param>
        /// <param name="onFailure">刷新失败回调。</param>
        public void RefreshUserMe(Action<JczwSession> onSuccess, Action<JczwApiError> onFailure)
        {
            JczwSession session;
            JczwApiError error;
            if (!TryGetUsableSession(out session, out error))
            {
                onFailure?.Invoke(error);
                return;
            }

            if (!TryBeginOperation(onFailure))
            {
                return;
            }

            SetState(JczwLoginState.ValidatingSession);
            StartCoroutine(RefreshUserMeCoroutine(session, onSuccess, onFailure));
        }

        /// <summary>
        /// 刷新当前用户券余额并保存会话。
        /// </summary>
        /// <param name="onSuccess">刷新成功后的券余额回调。</param>
        /// <param name="onFailure">刷新失败回调。</param>
        public void RefreshCouponBalance(
            Action<JczwCouponBalanceData> onSuccess,
            Action<JczwApiError> onFailure)
        {
            JczwSession session;
            JczwApiError error;
            if (!TryGetUsableSession(out session, out error))
            {
                onFailure?.Invoke(error);
                return;
            }

            if (!TryBeginOperation(onFailure))
            {
                return;
            }

            SetState(JczwLoginState.ValidatingSession);
            StartCoroutine(RefreshCouponBalanceCoroutine(session, onSuccess, onFailure));
        }

        /// <summary>
        /// 清理当前平台的内存会话和本地会话。
        /// </summary>
        public void ClearSession()
        {
            EnsureDependencies();
            ClearCurrentPlatformSession();
            isBusy = false;
            SetState(JczwLoginState.Idle);
        }

        /// <summary>
        /// 处理平台 SDK 返回的一次性登录 code。
        /// </summary>
        /// <param name="platformCode">平台一次性登录 code。</param>
        /// <param name="nickname">可选昵称。</param>
        /// <param name="onSuccess">完整登录成功回调。</param>
        /// <param name="onFailure">完整登录失败回调。</param>
        private void OnPlatformCodeReceived(
            string platformCode,
            string nickname,
            string inviteToken,
            Action<JczwSession> onSuccess,
            Action<JczwApiError> onFailure)
        {
            if (!isBusy || loginState != JczwLoginState.RequestingPlatformCode)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(platformCode))
            {
                CompleteFailure(JczwApiError.FromClient("Platform login code is empty."), onFailure);
                return;
            }

            SetState(JczwLoginState.ExchangingCode);
            StartCoroutine(ExchangeCodeAndVerifyCoroutine(
                platformCode,
                nickname,
                inviteToken,
                onSuccess,
                onFailure));
        }

        /// <summary>
        /// 处理平台 SDK 登录失败回调，并忽略迟到或重复回调。
        /// </summary>
        /// <param name="message">平台 SDK 返回的简短错误消息。</param>
        /// <param name="onFailure">完整登录失败回调。</param>
        private void OnPlatformCodeFailure(string message, Action<JczwApiError> onFailure)
        {
            if (!isBusy || loginState != JczwLoginState.RequestingPlatformCode)
            {
                return;
            }

            CompleteFailure(JczwApiError.FromClient(message), onFailure);
        }

        /// <summary>
        /// 使用平台 code 换取会话，然后校验用户身份和券余额。
        /// </summary>
        /// <param name="platformCode">平台 SDK 返回的一次性 code。</param>
        /// <param name="nickname">可选昵称。</param>
        /// <param name="inviteToken">可选好友邀请 token。</param>
        /// <param name="onSuccess">完整登录成功回调。</param>
        /// <param name="onFailure">完整登录失败回调。</param>
        /// <returns>Unity 协程枚举器。</returns>
        private IEnumerator ExchangeCodeAndVerifyCoroutine(
            string platformCode,
            string nickname,
            string inviteToken,
            Action<JczwSession> onSuccess,
            Action<JczwApiError> onFailure)
        {
            JczwPlatformLoginData loginData = null;
            JczwApiError loginError = null;

            yield return apiClient.PlatformLogin(
                clientConfig,
                platformCode,
                nickname,
                inviteToken,
                data => loginData = data,
                error => loginError = error);

            if (loginError != null)
            {
                CompleteFailure(loginError, onFailure);
                yield break;
            }

            JczwSession session = JczwSession.FromLoginData(loginData, clientConfig);
            if (session == null || !session.IsUsableFor(clientConfig))
            {
                CompleteFailure(
                    JczwApiError.FromClient("Login response identity does not match the client config.", true),
                    onFailure);
                yield break;
            }

            SetState(JczwLoginState.ValidatingSession);
            yield return ValidateSessionAndBalanceCoroutine(session, onSuccess, onFailure);
        }

        /// <summary>
        /// 校验会话身份并刷新券余额。
        /// </summary>
        /// <param name="session">待校验会话。</param>
        /// <param name="onSuccess">全部校验成功回调。</param>
        /// <param name="onFailure">校验失败回调。</param>
        /// <returns>Unity 协程枚举器。</returns>
        private IEnumerator ValidateSessionAndBalanceCoroutine(
            JczwSession session,
            Action<JczwSession> onSuccess,
            Action<JczwApiError> onFailure)
        {
            JczwUserMeData userMe = null;
            JczwApiError userMeError = null;

            yield return apiClient.GetUserMe(
                clientConfig,
                session,
                data => userMe = data,
                error => userMeError = error);

            if (userMeError != null)
            {
                CompleteFailure(userMeError, onFailure);
                yield break;
            }

            if (!session.MatchesIdentity(userMe))
            {
                ClearCurrentPlatformSession();
                CompleteFailure(
                    JczwApiError.FromClient("User response identity does not match the current session.", true),
                    onFailure);
                yield break;
            }

            session.UpdateFromUserMe(userMe);

            JczwCouponBalanceData balance = null;
            JczwApiError balanceError = null;

            yield return apiClient.GetCouponBalance(
                clientConfig,
                session,
                data => balance = data,
                error => balanceError = error);

            if (balanceError != null)
            {
                CompleteFailure(balanceError, onFailure);
                yield break;
            }

            if (!session.MatchesIdentity(balance))
            {
                ClearCurrentPlatformSession();
                CompleteFailure(
                    JczwApiError.FromClient("Balance response identity does not match the current session.", true),
                    onFailure);
                yield break;
            }

            session.UpdateFromCouponBalance(balance);
            SaveSession(session);
            CompleteSuccess(session, onSuccess);
        }

        /// <summary>
        /// 执行当前用户身份刷新流程。
        /// </summary>
        /// <param name="session">当前登录会话。</param>
        /// <param name="onSuccess">刷新成功后的会话回调。</param>
        /// <param name="onFailure">刷新失败回调。</param>
        /// <returns>Unity 协程枚举器。</returns>
        private IEnumerator RefreshUserMeCoroutine(
            JczwSession session,
            Action<JczwSession> onSuccess,
            Action<JczwApiError> onFailure)
        {
            JczwUserMeData userMe = null;
            JczwApiError userMeError = null;

            yield return apiClient.GetUserMe(
                clientConfig,
                session,
                data => userMe = data,
                error => userMeError = error);

            if (userMeError != null)
            {
                CompleteFailure(userMeError, onFailure);
                yield break;
            }

            if (!session.MatchesIdentity(userMe))
            {
                ClearCurrentPlatformSession();
                CompleteFailure(
                    JczwApiError.FromClient("User response identity does not match the current session.", true),
                    onFailure);
                yield break;
            }

            session.UpdateFromUserMe(userMe);
            SaveSession(session);
            CompleteSuccess(session, onSuccess);
        }

        /// <summary>
        /// 执行当前用户券余额刷新流程。
        /// </summary>
        /// <param name="session">当前登录会话。</param>
        /// <param name="onSuccess">刷新成功后的券余额回调。</param>
        /// <param name="onFailure">刷新失败回调。</param>
        /// <returns>Unity 协程枚举器。</returns>
        private IEnumerator RefreshCouponBalanceCoroutine(
            JczwSession session,
            Action<JczwCouponBalanceData> onSuccess,
            Action<JczwApiError> onFailure)
        {
            JczwCouponBalanceData balance = null;
            JczwApiError balanceError = null;

            yield return apiClient.GetCouponBalance(
                clientConfig,
                session,
                data => balance = data,
                error => balanceError = error);

            if (balanceError != null)
            {
                CompleteFailure(balanceError, onFailure);
                yield break;
            }

            if (!session.MatchesIdentity(balance))
            {
                ClearCurrentPlatformSession();
                CompleteFailure(
                    JczwApiError.FromClient("Balance response identity does not match the current session.", true),
                    onFailure);
                yield break;
            }

            session.UpdateFromCouponBalance(balance);
            SaveSession(session);

            isBusy = false;
            SetState(JczwLoginState.Ready);
            onSuccess?.Invoke(balance);
        }

        /// <summary>
        /// 保存当前会话到内存和当前平台的本地存储。
        /// </summary>
        /// <param name="session">需要保存的会话。</param>
        private void SaveSession(JczwSession session)
        {
            currentSession = session;
            sessionStore.Save(clientConfig.platform, session);
        }

        /// <summary>
        /// 获取当前可用会话。
        /// </summary>
        /// <param name="session">可用会话。</param>
        /// <param name="error">会话不可用时返回的错误。</param>
        /// <returns>存在可用会话时返回 <see langword="true"/>。</returns>
        private bool TryGetUsableSession(out JczwSession session, out JczwApiError error)
        {
            EnsureDependencies();

            if (currentSession != null && currentSession.IsUsableFor(clientConfig))
            {
                session = currentSession;
                error = null;
                return true;
            }

            if (TryLoadCachedSession(out session))
            {
                error = null;
                return true;
            }

            error = JczwApiError.FromClient("JCZW session is missing or expired.");
            return false;
        }

        /// <summary>
        /// 尝试开始一个互斥的登录或会话请求。
        /// </summary>
        /// <param name="onFailure">已有请求进行中时调用的失败回调。</param>
        /// <returns>成功占用请求状态时返回 <see langword="true"/>。</returns>
        private bool TryBeginOperation(Action<JczwApiError> onFailure)
        {
            if (isBusy)
            {
                onFailure?.Invoke(JczwApiError.FromClient("A JCZW session request is already in progress."));
                return false;
            }

            isBusy = true;
            return true;
        }

        /// <summary>
        /// 完成一次成功的登录或会话校验。
        /// </summary>
        /// <param name="session">已经验证并保存的会话。</param>
        /// <param name="onSuccess">业务成功回调。</param>
        private void CompleteSuccess(JczwSession session, Action<JczwSession> onSuccess)
        {
            isBusy = false;
            SetState(JczwLoginState.Ready);
            onSuccess?.Invoke(session);
        }

        /// <summary>
        /// 完成一次失败的登录或会话请求。
        /// </summary>
        /// <param name="error">失败信息。</param>
        /// <param name="onFailure">业务失败回调。</param>
        private void CompleteFailure(JczwApiError error, Action<JczwApiError> onFailure)
        {
            JczwApiError normalizedError = error ?? JczwApiError.FromClient("JCZW request failed.");
            if (normalizedError.requiresNewPlatformCode)
            {
                ClearCurrentPlatformSession();
            }

            isBusy = false;
            SetState(normalizedError.isBlocking
                ? JczwLoginState.FailedBlocking
                : JczwLoginState.FailedRetryable);
            onFailure?.Invoke(normalizedError);
        }

        /// <summary>
        /// 清理当前配置平台的会话，不修改请求状态。
        /// </summary>
        private void ClearCurrentPlatformSession()
        {
            currentSession = null;
            sessionStore.Clear(clientConfig.platform);
        }

        /// <summary>
        /// 校验配置与平台 Bridge 是否匹配。
        /// </summary>
        /// <param name="error">校验失败时返回错误。</param>
        /// <returns>依赖可用于当前平台登录时返回 <see langword="true"/>。</returns>
        private bool TryValidateDependencies(out JczwApiError error)
        {
            string configError = string.Empty;
            if (clientConfig == null || !clientConfig.TryValidate(out configError))
            {
                error = JczwApiError.FromClient(
                    clientConfig == null ? "JCZW client config is missing." : configError,
                    true);
                return false;
            }

            if (platformSdkBridge == null)
            {
                error = JczwApiError.FromClient("JCZW platform SDK bridge is missing.", true);
                return false;
            }

            if (platformSdkBridge.Platform != clientConfig.platform)
            {
                error = JczwApiError.FromClient(
                    "JCZW platform bridge does not match the client config.",
                    true);
                return false;
            }

            error = null;
            return true;
        }

        /// <summary>
        /// 更新登录状态并通知订阅者。
        /// </summary>
        /// <param name="state">新的登录状态。</param>
        private void SetState(JczwLoginState state)
        {
            if (loginState == state)
            {
                return;
            }

            loginState = state;
            LoginStateChanged?.Invoke(state);
        }

        /// <summary>
        /// 确保默认依赖已经创建。
        /// </summary>
        private void EnsureDependencies()
        {
            if (clientConfig == null)
            {
                clientConfig = JczwClientConfig.CreateForCurrentBuild();
            }

            if (apiClient == null)
            {
                apiClient = JczwApiClient.Instance;
            }

            if (platformSdkBridge == null)
            {
                platformSdkBridge = JczwPlatformSdkBridgeFactory.CreateForCurrentBuild();
            }

            if (sessionStore == null)
            {
                sessionStore = new PlayerPrefsJczwSessionStore();
            }
        }
    }
}
