using Ade_Framework.Integration;
using Ade_Framework.Configuration;
using System;
using System.Collections;
using System.Globalization;
using UnityEngine;
using Ade_Framework.Jczw;

#if Ade_TT
using TTSDK;
#endif

namespace Ade_Framework
{
    public partial class AdeSDK
    {
        #region JCZW 后端

        /// <summary>
        /// 当前 JCZW 客户端配置。
        /// </summary>
        private JczwClientConfig jczwClientConfig;

        /// <summary>
        /// 当前内存中的 JCZW 会话；本地持久化由 <see cref="IJczwSessionStore"/> 负责。
        /// </summary>
        private JczwSession jczwSession;

        private int lastPublishedJczwCouponBalance;
        private bool lastPublishedJczwUnionBound;
#if Ade_TT && !UNITY_EDITOR && !Ade_Debug
        private bool isJczwBindingStatusRefreshing;
#endif

        /// <summary>
        /// 当前构建平台的昵称授权和读取器。
        /// </summary>
        private IPlatformNicknameProvider jczwPlatformNicknameProvider;
        private bool hasStartedJczwStartupLogin;
        private bool hasRequestedJczwNickname;
        private bool forceFreshJczwLogin;

        /// <summary>
        /// 等待随本次登录上传的已授权昵称。
        /// </summary>
        private string pendingJczwNickname = string.Empty;

        /// <summary>
        /// 当前启动来源携带的好友邀请 token；只在内存中保存到首次平台登录完成。
        /// </summary>
        private string pendingJczwInviteToken = string.Empty;
        private string submittedJczwInviteToken = string.Empty;
        private string completedJczwInviteToken = string.Empty;

        /// <summary>
        /// 最近一次平台登录实际提交的昵称，用于处理授权回调晚于登录请求的情况。
        /// </summary>
        private string submittedJczwNickname = string.Empty;

        /// <summary>
        /// 当前登录流程序号，防止上一轮延迟回调污染下一轮登录。
        /// </summary>
        private int jczwLoginFlowGeneration;

        /// <summary>
        /// 平台授权状态读取超时；超时后使用空昵称继续登录。
        /// </summary>
        private const float JczwNicknameLookupTimeoutSeconds = 3f;

        /// <summary>
        /// 最近一次 JCZW 登录失败信息。
        /// </summary>
        private JczwApiError lastJczwLoginError;

        /// <summary>
        /// 是否已经初始化 JCZW 各层依赖。
        /// </summary>
        private bool isJczwInitialized;

        /// <summary>
        /// 是否正在恢复或创建 JCZW 会话。
        /// </summary>
        private bool isJczwLoginInProgress;

        /// <summary>
        /// 等待当前 JCZW 登录结束的业务回调集合。
        /// </summary>
        private Action<bool> pendingJczwLoginCallbacks;

        /// <summary>
        /// 原有 GameShow 回调是否已经执行，防止重复进入游戏。
        /// </summary>
        private bool hasCompletedGameShow;

        /// <summary>
        /// 成就任务领取状态变化事件。
        /// </summary>
        public event Action<JczwAchievementClaimState> JczwAchievementClaimStateChanged;

        /// <summary>
        /// Raised when the current platform coupon balance changes.
        /// </summary>
        public event Action<int> JczwCouponBalanceChanged;

        /// <summary>
        /// JCZW 登录成功事件。事件参数为已经校验且保存的会话。
        /// </summary>
        public event Action<JczwSession> JczwLoginSucceeded;

        /// <summary>
        /// JCZW 登录失败事件。事件参数不包含平台 code、token 或完整响应正文。
        /// </summary>
        public event Action<JczwApiError> JczwLoginFailed;

        /// <summary>
        /// JCZW 登录状态变化事件。
        /// </summary>
        public event Action<JczwLoginState> JczwLoginStateChanged;

        /// <summary>
        /// 好友邀请成功数量变化事件。
        /// </summary>
        public event Action<int> JczwInviteStatsChanged;

        /// <summary>
        /// 获取当前 JCZW 客户端配置。
        /// </summary>
        public JczwClientConfig JczwClientConfig
        {
            get { return jczwClientConfig; }
        }

        /// <summary>
        /// 获取当前内存中的 JCZW 会话。
        /// </summary>
        public JczwSession JczwSession
        {
            get { return jczwSession; }
        }

        /// <summary>
        /// 当前玩家成功邀请数量；未刷新时为 0。
        /// </summary>
        public int JczwSuccessfulInviteCount
        {
            get { return jczwSuccessfulInviteCount; }
        }

        /// <summary>
        /// 最近一次平台登录返回的邀请状态。
        /// </summary>
        public string JczwInviteStatus
        {
            get { return jczwSession == null ? string.Empty : jczwSession.invite_status; }
        }

        /// <summary>
        /// 获取最近一次 JCZW 登录错误。
        /// </summary>
        public JczwApiError LastJczwLoginError
        {
            get { return lastJczwLoginError; }
        }

        /// <summary>
        /// 获取 JCZW 会话是否已经通过服务端校验。
        /// </summary>
        public bool IsJczwLoginReady
        {
            get
            {
                return isJczwInitialized
                    && JczwAuthManager.Instance.LoginState == JczwLoginState.Ready
                    && jczwSession != null
                    && jczwSession.IsUsable;
            }
        }

        /// <summary>
        /// 获取 JCZW 登录流程是否正在进行。
        /// </summary>
        public bool IsJczwLoginInProgress
        {
            get { return isJczwLoginInProgress; }
        }

        /// <summary>
        /// 获取当前 JCZW 登录状态；尚未初始化时为 <see cref="JczwLoginState.Idle"/>。
        /// </summary>
        public JczwLoginState CurrentJczwLoginState
        {
            get
            {
                return isJczwInitialized
                    ? JczwAuthManager.Instance.LoginState
                    : JczwLoginState.Idle;
            }
        }

        /// <summary>
        /// 获取 JCZW 服务端内部用户 ID；未登录时为 0。
        /// </summary>
        public long JczwUserId
        {
            get { return jczwSession == null ? 0L : jczwSession.user_id; }
        }

        /// <summary>
        /// 获取当前 JCZW 券余额；未登录时为 0。
        /// </summary>
        public int JczwCouponBalance
        {
            get { return jczwSession == null ? 0 : jczwSession.coupon_balance; }
        }

        /// <summary>
        /// 获取当前抖音账号的联合绑定状态；会话尚未建立时为 -1。
        /// </summary>
        public int JczwUnionBindStatus
        {
            get { return jczwSession == null ? -1 : jczwSession.union_bind_status; }
        }

        /// <summary>
        /// 获取当前已校验的抖音账号是否完成联合绑定。
        /// </summary>
        public bool IsJczwDouyinUnionBound
        {
            get
            {
                return IsJczwLoginReady
                    && jczwClientConfig != null
                    && jczwClientConfig.platform == JczwPlatform.Douyin
                    && JczwUnionBindStatus == 1;
            }
        }

        /// <summary>
        /// 获取 JCZW 服务端内部用户 ID 字符串；未登录时为空字符串。
        /// </summary>
        public string user_id
        {
            get { return JczwUserId <= 0L ? string.Empty : JczwUserId.ToString(CultureInfo.InvariantCulture); }
        }

        /// <summary>
        /// 获取当前 JCZW 券余额，兼容使用后端字段命名的业务代码。
        /// </summary>
        public int coupon_balance
        {
            get { return JczwCouponBalance; }
        }

        /// <summary>
        /// 获取当前成就任务领取流程状态。
        /// </summary>
        public JczwAchievementClaimState CurrentJczwAchievementClaimState
        {
            get
            {
                return isJczwInitialized
                    ? JczwAchievementManager.Instance.State
                    : JczwAchievementClaimState.Idle;
            }
        }

        /// <summary>
        /// 获取当前是否正在领取成就任务。
        /// </summary>
        public bool IsJczwAchievementClaiming
        {
            get
            {
                return isCheckingJczwInviteClaim || (isJczwInitialized
                    && JczwAchievementManager.Instance.IsClaiming);
            }
        }

        /// <summary>
        /// 初始化 JCZW 网络、平台 Bridge、会话存储和领取流程。
        /// </summary>
        private void InitializeJczw()
        {
            if (isJczwInitialized)
            {
                return;
            }

            jczwClientConfig = JczwClientConfig.CreateForCurrentBuild();
            JczwLog.Info("Auth", string.Format(
                "INITIALIZE platform={0} projectId={1} clientVersionCode={2}",
                jczwClientConfig.PlatformCode,
                jczwClientConfig.projectId,
                jczwClientConfig.clientVersionCode));

            JczwApiClient apiClient = JczwApiClient.Instance;
            apiClient.RequestTimeoutSeconds = AdeGameConfigManager.RequestTimeoutSeconds;

            JczwAuthManager authManager = JczwAuthManager.Instance;
            authManager.Configure(
                jczwClientConfig,
                JczwPlatformSdkBridgeFactory.CreateForCurrentBuild(),
                apiClient,
                new PlayerPrefsJczwSessionStore());
            jczwPlatformNicknameProvider = JczwPlatformNicknameProviderFactory.CreateForCurrentBuild();

            authManager.LoginStateChanged -= HandleJczwLoginStateChanged;
            authManager.LoginStateChanged += HandleJczwLoginStateChanged;

            JczwClaimManager.Instance.Configure(
                jczwClientConfig,
                apiClient);

            JczwAchievementManager achievementManager = JczwAchievementManager.Instance;
            IAchievementTaskReporter defaultAchievementReporter;
#if Ade_TT || Ade_WX
            defaultAchievementReporter = new JczwDirectAchievementTaskReporter(
                jczwClientConfig,
                apiClient,
                () => jczwSession);
#else
            defaultAchievementReporter = new DisabledAchievementTaskReporter();
#endif
            achievementManager.Configure(
                jczwClientConfig,
                defaultAchievementReporter,
                new PlayerPrefsJczwPendingAchievementClaimStore());
            achievementManager.BeforeAcknowledgingReward = (pending, result) =>
                AdeOperationsServices.Instance.StageClaimedAchievementRewards(
                    result, pending.project_id, pending.platform, pending.user_id);
            achievementManager.StateChanged -= HandleJczwAchievementClaimStateChanged;
            achievementManager.StateChanged += HandleJczwAchievementClaimStateChanged;

            JczwSession cachedSession;
            if (authManager.TryLoadCachedSession(out cachedSession))
            {
                SetJczwSession(cachedSession);
                JczwLog.Info("Auth", "CACHE_AVAILABLE userId=" + cachedSession.user_id);
            }

            isJczwInitialized = true;
        }

        /// <summary>
        /// 所有启动来源统一执行；在配置加载可能发起其他请求之前检查昵称并登录。
        /// </summary>
        private void StartJczwStartupLogin()
        {
            InitializeJczw();
            if (hasStartedJczwStartupLogin)
                return;
            hasStartedJczwStartupLogin = true;
            CaptureJczwInviteTokenFromLaunchOptions();
            JczwLog.Info("Auth", "STARTUP_NICKNAME_BEGIN platform=" + jczwClientConfig.PlatformCode);
            StartJczwLoginFlow(null, string.Empty, true);
        }

        /// <summary>
        /// 恢复或创建 JCZW 会话。
        /// </summary>
        /// <remarks>
        /// 存在本地会话时先调用服务端校验；没有会话、会话过期或收到 401 时才请求新的平台 code。
        /// </remarks>
        /// <param name="completion">本次登录结束回调，参数表示 JCZW 会话是否可用。</param>
        /// <param name="authorizedNickname">已经由平台授权并清洗后的昵称。</param>
        /// <param name="forceFreshLogin">是否跳过本地会话并申请新的平台 code。</param>
        private void StartJczwLoginFlow(
            Action<bool> completion,
            string authorizedNickname = "",
            bool forceFreshLogin = false)
        {
            InitializeJczw();

            pendingJczwLoginCallbacks += completion;
            forceFreshJczwLogin |= forceFreshLogin;

            string normalizedNickname = JczwNickname.Normalize(authorizedNickname);

            if (isJczwLoginInProgress)
            {
                if (!string.IsNullOrEmpty(normalizedNickname))
                {
                    pendingJczwNickname = normalizedNickname;
                }

                JczwLog.Info("Auth", "FLOW_JOIN existingLogin=true");
                return;
            }

            if (!forceFreshJczwLogin
                && IsJczwLoginReady && string.IsNullOrEmpty(normalizedNickname)
                && string.IsNullOrEmpty(pendingJczwInviteToken) && hasRequestedJczwNickname)
            {
                JczwLog.Info("Auth", "FLOW_REUSE_READY userId=" + jczwSession.user_id);
                FinishJczwLoginFlow(true);
                return;
            }

            isJczwLoginInProgress = true;
            int loginFlowGeneration = ++jczwLoginFlowGeneration;
            lastJczwLoginError = null;
            pendingJczwNickname = normalizedNickname;
            submittedJczwNickname = string.Empty;
            JczwLog.Info("Auth", "FLOW_START platform=" + jczwClientConfig.PlatformCode);

            // 邀请参数要求换取新 code，但不能跳过已授权昵称读取。
            if (!string.IsNullOrEmpty(pendingJczwNickname))
            {
                hasRequestedJczwNickname = true;
                StartFreshJczwLogin(pendingJczwNickname);
                return;
            }

            StartCoroutine(ResolveJczwNicknameAndContinueLogin(loginFlowGeneration));
        }

        /// <summary>
        /// 读取抖音分享启动参数中的邀请 token。token 只保存在内存中，不写日志或本地存储。
        /// </summary>
        private void CaptureJczwInviteTokenFromLaunchOptions()
        {
#if Ade_TT && !UNITY_EDITOR && !Ade_Debug
            if (jczwClientConfig == null || jczwClientConfig.platform != JczwPlatform.Douyin)
            {
                return;
            }

            try
            {
                var launchOptions = TT.GetLaunchOptionsSync();
                if (launchOptions == null
                    || launchOptions.Query == null
                    || !launchOptions.Query.ContainsKey("invite_token"))
                {
                    return;
                }

                string inviteToken = launchOptions.Query["invite_token"] == null
                    ? string.Empty
                    : launchOptions.Query["invite_token"].ToString();
                CaptureJczwInviteToken(inviteToken);
            }
            catch
            {
                // 启动参数读取失败不应阻断普通登录流程。
            }
#endif
        }

        /// <summary>
        /// 读取平台昵称；抖音首次未授权时申请授权，拒绝、读取失败或超时时使用空昵称继续登录。
        /// </summary>
        private IEnumerator ResolveJczwNicknameAndContinueLogin(int loginFlowGeneration)
        {
            hasRequestedJczwNickname = true;
            bool hasCompleted = false;
            bool hasContinuedLogin = false;
            string authorizedNickname = string.Empty;

            try
            {
                jczwPlatformNicknameProvider.RequestAuthorizedNickname(nickname =>
                {
                    if (loginFlowGeneration != jczwLoginFlowGeneration)
                    {
                        return;
                    }

                    authorizedNickname = JczwNickname.Normalize(nickname);
                    hasCompleted = true;

                    if (!hasContinuedLogin || string.IsNullOrEmpty(authorizedNickname))
                    {
                        return;
                    }

                    JczwLog.Info(
                        "Auth",
                        "NICKNAME_LATE_CALLBACK length=" + authorizedNickname.Length);
                    if (isJczwLoginInProgress)
                    {
                        pendingJczwNickname = authorizedNickname;
                    }
                    else
                    {
                        StartJczwLoginFlow(null, authorizedNickname);
                    }
                });
            }
            catch
            {
                JczwLog.Warning("Auth", "NICKNAME_LOOKUP_EXCEPTION");
                hasCompleted = true;
            }

            float startTime = Time.realtimeSinceStartup;
            while (!hasCompleted
                   && Time.realtimeSinceStartup - startTime < JczwNicknameLookupTimeoutSeconds)
            {
                yield return null;
            }

            if (!hasCompleted)
            {
                JczwLog.Warning("Auth", "NICKNAME_LOOKUP_TIMEOUT");
            }

            if (!isJczwLoginInProgress
                || loginFlowGeneration != jczwLoginFlowGeneration)
            {
                yield break;
            }

            if (string.IsNullOrEmpty(pendingJczwNickname))
            {
                pendingJczwNickname = authorizedNickname;
            }

            JczwLog.Info(
                "Auth",
                "NICKNAME_READY present=" + (!string.IsNullOrEmpty(pendingJczwNickname))
                + " length=" + pendingJczwNickname.Length);
            hasContinuedLogin = true;
            ContinueJczwLoginFlow();
        }

        /// <summary>
        /// 在平台昵称读取结束后恢复或创建 JCZW 会话。
        /// </summary>
        private void ContinueJczwLoginFlow()
        {
            if (!isJczwLoginInProgress)
            {
                return;
            }

            JczwAuthManager authManager = JczwAuthManager.Instance;
            if (authManager.IsBusy)
            {
                JczwLog.Info("Auth", "FLOW_JOIN_AUTH_OPERATION existingRequest=true");
                StartCoroutine(WaitForJczwAuthOperation(authManager));
                return;
            }

            if (forceFreshJczwLogin
                || !string.IsNullOrEmpty(pendingJczwNickname)
                || !string.IsNullOrEmpty(pendingJczwInviteToken))
            {
                StartFreshJczwLogin(pendingJczwNickname);
                return;
            }

            JczwSession cachedSession;
            if (authManager.TryLoadCachedSession(out cachedSession))
            {
                SetJczwSession(cachedSession);
                JczwLog.Info("Auth", "FLOW_VALIDATE_CACHE userId=" + cachedSession.user_id);
                authManager.ValidateCachedSession(
                    CompleteJczwLoginSuccess,
                    HandleCachedJczwSessionFailure);
                return;
            }

            StartFreshJczwLogin(string.Empty);
        }

        /// <summary>
        /// 等待其他入口正在执行的会话请求，避免重复校验同一份缓存会话。
        /// </summary>
        /// <param name="authManager">当前认证协调器。</param>
        private IEnumerator WaitForJczwAuthOperation(JczwAuthManager authManager)
        {
            while (isJczwLoginInProgress && authManager != null && authManager.IsBusy)
            {
                yield return null;
            }

            if (!isJczwLoginInProgress)
            {
                yield break;
            }

            JczwSession session = authManager == null ? null : authManager.CurrentSession;
            if (authManager != null
                && authManager.LoginState == JczwLoginState.Ready
                && session != null
                && session.IsUsableFor(jczwClientConfig))
            {
                if (HasUnsubmittedJczwInviteToken() || (!string.IsNullOrEmpty(pendingJczwNickname)
                    && !string.Equals(
                        pendingJczwNickname,
                        submittedJczwNickname,
                        StringComparison.Ordinal)))
                {
                    StartFreshJczwLogin(pendingJczwNickname);
                    yield break;
                }

                JczwLog.Info("Auth", "FLOW_JOIN_AUTH_OPERATION_READY userId=" + session.user_id);
                CompleteJczwLoginSuccess(session);
                yield break;
            }

            JczwLog.Warning("Auth", "FLOW_JOIN_AUTH_OPERATION_FAILED");
            CompleteJczwLoginFailure(JczwApiError.FromClient(
                "The active JCZW session request did not produce a usable session."));
        }

        /// <summary>
        /// 向当前平台 SDK 请求新 code 并执行完整 JCZW 登录。
        /// </summary>
        private void StartFreshJczwLogin(string nickname)
        {
            submittedJczwNickname = JczwNickname.Normalize(nickname);
            submittedJczwInviteToken = pendingJczwInviteToken;
            JczwLog.Info("Auth", "FLOW_REQUEST_NEW_PLATFORM_CODE platform=" + jczwClientConfig.PlatformCode);
            JczwAuthManager.Instance.StartPlatformLogin(
                CompleteJczwLoginSuccess,
                CompleteJczwLoginFailure,
                submittedJczwNickname,
                submittedJczwInviteToken);
        }

        /// <summary>
        /// 处理本地会话校验失败；会话已失效时自动申请新平台 code。
        /// </summary>
        /// <param name="error">本地会话校验错误。</param>
        private void HandleCachedJczwSessionFailure(JczwApiError error)
        {
            if (error != null
                && (error.requiresNewPlatformCode || JczwAuthManager.Instance.CurrentSession == null))
            {
                JczwLog.Warning("Auth", string.Format(
                    "CACHE_REJECTED http={0} api={1} requestNewCode=true",
                    error.httpStatusCode,
                    error.apiCode));
                SetJczwSession(null);
                StartFreshJczwLogin(pendingJczwNickname);
                return;
            }

            CompleteJczwLoginFailure(error);
        }

        /// <summary>
        /// 完成 JCZW 登录成功处理，并同步 AdeSDK 内存数据。
        /// </summary>
        /// <param name="session">已经通过用户及余额接口校验的会话。</param>
        private void CompleteJczwLoginSuccess(JczwSession session)
        {
            SetJczwSession(session);
            lastJczwLoginError = null;

            if (HasUnsubmittedJczwInviteToken() || (!string.IsNullOrEmpty(pendingJczwNickname)
                && !string.Equals(
                    pendingJczwNickname,
                    submittedJczwNickname,
                    StringComparison.Ordinal)))
            {
                JczwLog.Info("Auth", "LOGIN_PARAMETERS_ARRIVED retry=true");
                StartFreshJczwLogin(pendingJczwNickname);
                return;
            }

            JczwLog.Info("Auth", string.Format(
                "READY platform={0} userId={1} couponBalance={2} isNewUser={3}",
                session.platform,
                session.user_id,
                session.coupon_balance,
                session.is_new_user));

            try
            {
                JczwLoginSucceeded?.Invoke(session);
            }
            finally
            {
                FinishJczwLoginFlow(true);
            }
            RefreshJczwInviteStatsIfReady();
        }

        /// <summary>
        /// 完成 JCZW 登录失败处理，不记录平台 code、token 或响应正文。
        /// </summary>
        /// <param name="error">安全的登录错误摘要。</param>
        private void CompleteJczwLoginFailure(JczwApiError error)
        {
            lastJczwLoginError = error ?? JczwApiError.FromClient("JCZW login failed.");
            SetJczwSession(JczwAuthManager.Instance.CurrentSession);

            JczwLog.Error("Auth", string.Format(
                "FAILED http={0} api={1} network={2} blocking={3} message={4}",
                lastJczwLoginError.httpStatusCode,
                lastJczwLoginError.apiCode,
                lastJczwLoginError.isNetworkError,
                lastJczwLoginError.isBlocking,
                lastJczwLoginError.message));

            try
            {
                JczwLoginFailed?.Invoke(lastJczwLoginError);
            }
            finally
            {
                FinishJczwLoginFlow(false);
            }
        }

        /// <summary>
        /// 结束当前登录流程并通知等待中的业务请求；本地场景的启动独立执行。
        /// </summary>
        /// <param name="isSuccess">JCZW 会话是否已经可用。</param>
        private void FinishJczwLoginFlow(bool isSuccess)
        {
            isJczwLoginInProgress = false;
            forceFreshJczwLogin = false;
            pendingJczwNickname = string.Empty;
            submittedJczwNickname = string.Empty;
            if (isSuccess)
            {
                if (!string.IsNullOrEmpty(submittedJczwInviteToken))
                {
                    completedJczwInviteToken = submittedJczwInviteToken;
                    completedJczwInviteSession = jczwSession;
                }
                pendingJczwInviteToken = string.Empty;
            }
            submittedJczwInviteToken = string.Empty;

            Action<bool> callbacks = pendingJczwLoginCallbacks;
            pendingJczwLoginCallbacks = null;

            callbacks?.Invoke(isSuccess);
        }

        /// <summary>
        /// 转发 JCZW 登录状态并输出不含敏感数据的测试日志。
        /// </summary>
        /// <param name="state">新的登录状态。</param>
        private void HandleJczwLoginStateChanged(JczwLoginState state)
        {
            JczwLog.Info("Auth", "STATE " + state);
            JczwLoginStateChanged?.Invoke(state);
            if (state == JczwLoginState.Ready)
            {
                PublishJczwUnionBindStatus();
                RetryPendingLeaderboardReports();
            }
        }

        /// <summary>
        /// 转发成就任务领取状态，供游戏 UI 订阅。
        /// </summary>
        /// <param name="state">新的成就任务领取状态。</param>
        private void HandleJczwAchievementClaimStateChanged(JczwAchievementClaimState state)
        {
            JczwAchievementClaimStateChanged?.Invoke(state);
        }

        /// <summary>
        /// 完成原有 AdeSDK 初始化回调；同一次初始化只执行一次。
        /// </summary>
        private void CompleteGameShow()
        {
            if (hasCompletedGameShow)
            {
                return;
            }

            hasCompletedGameShow = true;
            Action callback = GameShowAction;
            GameShowAction = null;
            callback?.Invoke();
        }

        /// <summary>
        /// 手动恢复或重新登录 JCZW。
        /// </summary>
        /// <param name="action">登录完成回调，参数表示 JCZW 会话是否可用。</param>
        public void OnLogin(Action<bool> action)
        {
#if Ade_TT || Ade_WX
            StartJczwLoginFlow(action);
#else
            action?.Invoke(false);
#endif
        }

        /// <summary>
        /// 使用刚获得授权的真实昵称重新登录并同步到 JCZW 用户表。
        /// </summary>
        /// <param name="action">登录和昵称同步完成回调。</param>
        /// <param name="nickname">平台 SDK 授权后返回的真实昵称。</param>
        public void OnLogin(Action<bool> action, string nickname)
        {
#if Ade_TT || Ade_WX
            string normalizedNickname = JczwNickname.Normalize(nickname);
            if (string.IsNullOrEmpty(normalizedNickname))
            {
                StartJczwLoginFlow(action);
                return;
            }

            StartJczwLoginFlow(action, normalizedNickname);
#else
            action?.Invoke(false);
#endif
        }

        /// <summary>
        /// 刷新当前 JCZW 券余额并同步到本地会话。
        /// </summary>
        /// <param name="onSuccess">刷新成功回调，参数为最新券余额。</param>
        /// <param name="onFailure">刷新失败回调。</param>
        public void RefreshJczwCouponBalance(
            Action<int> onSuccess,
            Action<JczwApiError> onFailure)
        {
            InitializeJczw();
            JczwAuthManager.Instance.RefreshCouponBalance(
                data =>
                {
                    SetJczwSession(JczwAuthManager.Instance.CurrentSession);
                    JczwLog.Info("Auth", string.Format(
                        "BALANCE_UPDATED userId={0} couponBalance={1}",
                        jczwSession == null ? 0L : jczwSession.user_id,
                        data.coupon_balance));
                    onSuccess?.Invoke(data.coupon_balance);
                },
                error =>
                {
                    lastJczwLoginError = error;
                    JczwLog.Warning("Auth", string.Format(
                        "BALANCE_UPDATE_FAILED http={0} api={1}",
                        error == null ? 0L : error.httpStatusCode,
                        error == null ? 0 : error.apiCode));
                    if (error != null && error.requiresNewPlatformCode)
                    {
                        SetJczwSession(null);
                    }

                    onFailure?.Invoke(error);
                });
        }

        /// <summary>
        /// Refreshes the current JCZW user profile, including the Douyin union bind status.
        /// </summary>
        public void RefreshJczwUserMe(
            Action<JczwSession> onSuccess,
            Action<JczwApiError> onFailure)
        {
            InitializeJczw();
            JczwAuthManager.Instance.RefreshUserMe(
                session =>
                {
                    SetJczwSession(session);
                    onSuccess?.Invoke(session);
                },
                error =>
                {
                    lastJczwLoginError = error;
                    if (error != null && error.requiresNewPlatformCode)
                    {
                        SetJczwSession(null);
                    }

                    onFailure?.Invoke(error);
                });
        }

        /// <summary>返回小游戏或打开成就时按需查询绑定状态，并发入口共享一次请求。</summary>
        internal void RefreshJczwBindingStatusIfReady()
        {
#if Ade_TT && !UNITY_EDITOR && !Ade_Debug
            if (!isJczwInitialized || isJczwBindingStatusRefreshing
                || jczwClientConfig.platform != JczwPlatform.Douyin
                || jczwSession == null || !jczwSession.IsUsable)
                return;

            StartCoroutine(RefreshJczwBindingStatus());
#endif
        }

#if Ade_TT && !UNITY_EDITOR && !Ade_Debug
        private IEnumerator RefreshJczwBindingStatus()
        {
            isJczwBindingStatusRefreshing = true;
            JczwSession requestedSession = jczwSession;
            float startedAt = Time.realtimeSinceStartup;
            try
            {
                // 用户资料与登录、余额查询共用认证锁，等待已有请求，避免刷新被忙碌状态丢弃。
                while (isJczwLoginInProgress || JczwAuthManager.Instance.IsBusy)
                {
                    if (!HasSameJczwInviteIdentity(requestedSession, jczwSession)
                        || Time.realtimeSinceStartup - startedAt >= 60f)
                        yield break;
                    yield return null;
                }

                if (jczwSession == null || !jczwSession.IsUsable
                    || !HasSameJczwInviteIdentity(requestedSession, jczwSession))
                    yield break;

                bool completed = false;
                RefreshJczwUserMe(_ => completed = true, _ => completed = true);
                while (!completed)
                    yield return null;
            }
            finally
            {
                isJczwBindingStatusRefreshing = false;
            }
        }
#endif

        /// <summary>
        /// 获取当前项目、平台和用户对应的完整云存档。
        /// </summary>
        /// <remarks>
        /// 返回的 data_json 是完整 JSON 对象文本。下一次保存必须原样使用返回的 revision。
        /// </remarks>
        public void GetJczwUserData(
            Action<JczwUserDataSnapshot> onSuccess,
            Action<JczwApiError> onFailure)
        {
            GetJczwUserDataInternal(onSuccess, onFailure, true);
        }

        /// <summary>
        /// 生成一次新的云存档逻辑保存 request_id。
        /// </summary>
        /// <remarks>
        /// 同一次保存发生超时或断网重试时必须复用原 ID，不能再次调用本方法。
        /// </remarks>
        public string CreateJczwUserDataRequestId()
        {
            return Guid.NewGuid().ToString("D");
        }

        /// <summary>
        /// 使用乐观并发版本完整替换当前用户的云存档。
        /// </summary>
        /// <param name="baseRevision">最近一次 GET 或 PUT 成功返回的 revision；首次保存使用 "0"。</param>
        /// <param name="schemaVersion">游戏定义的正整数数据结构版本。</param>
        /// <param name="requestId">本次逻辑保存的幂等 ID；网络重试必须复用。</param>
        /// <param name="dataJson">完整 JSON 对象文本，不是局部更新内容。</param>
        /// <param name="onSuccess">成功回调；必须保存结果中的新 revision。</param>
        /// <param name="onFailure">失败回调；409 时通过 businessStatus 判断冲突类型。</param>
        public void SaveJczwUserData(
            string baseRevision,
            int schemaVersion,
            string requestId,
            string dataJson,
            Action<JczwUserDataSaveResult> onSuccess,
            Action<JczwApiError> onFailure)
        {
            SaveJczwUserDataInternal(
                baseRevision,
                schemaVersion,
                requestId,
                dataJson,
                onSuccess,
                onFailure,
                true);
        }

        private void GetJczwUserDataInternal(
            Action<JczwUserDataSnapshot> onSuccess,
            Action<JczwApiError> onFailure,
            bool allowReloginRetry)
        {
            InitializeJczw();
            JczwLog.Info("UserData", "GET_START loginReady=" + IsJczwLoginReady);
            if (!IsJczwLoginReady)
            {
                OnLogin(success =>
                {
                    if (success)
                    {
                        GetJczwUserDataInternal(onSuccess, onFailure, false);
                    }
                    else
                    {
                        onFailure?.Invoke(
                            lastJczwLoginError ?? JczwApiError.FromClient("JCZW login failed."));
                    }
                });
                return;
            }

            StartCoroutine(JczwApiClient.Instance.GetUserData(
                jczwClientConfig,
                jczwSession,
                data =>
                {
                    JczwLog.Info("UserData", string.Format(
                        "GET_SUCCESS exists={0} schemaVersion={1}",
                        data.exists,
                        data.schema_version));
                    onSuccess?.Invoke(data);
                },
                error =>
                {
                    if (error != null && error.requiresNewPlatformCode && allowReloginRetry)
                    {
                        JczwLog.Warning("UserData", "GET_RELOGIN reason=UNAUTHORIZED");
                        ClearJczwLoginData();
                        GetJczwUserDataInternal(onSuccess, onFailure, false);
                        return;
                    }

                    JczwLog.Warning("UserData", string.Format(
                        "GET_FAILED http={0} api={1} status={2}",
                        error == null ? 0L : error.httpStatusCode,
                        error == null ? 0 : error.apiCode,
                        error == null ? string.Empty : error.businessStatus));
                    onFailure?.Invoke(error);
                }));
        }

        private void SaveJczwUserDataInternal(
            string baseRevision,
            int schemaVersion,
            string requestId,
            string dataJson,
            Action<JczwUserDataSaveResult> onSuccess,
            Action<JczwApiError> onFailure,
            bool allowReloginRetry)
        {
            InitializeJczw();
            JczwLog.Info("UserData", string.Format(
                "PUT_START loginReady={0} schemaVersion={1}",
                IsJczwLoginReady,
                schemaVersion));
            if (!IsJczwLoginReady)
            {
                OnLogin(success =>
                {
                    if (success)
                    {
                        SaveJczwUserDataInternal(
                            baseRevision,
                            schemaVersion,
                            requestId,
                            dataJson,
                            onSuccess,
                            onFailure,
                            false);
                    }
                    else
                    {
                        onFailure?.Invoke(
                            lastJczwLoginError ?? JczwApiError.FromClient("JCZW login failed."));
                    }
                });
                return;
            }

            StartCoroutine(JczwApiClient.Instance.PutUserData(
                jczwClientConfig,
                jczwSession,
                baseRevision,
                schemaVersion,
                requestId,
                dataJson,
                result =>
                {
                    JczwLog.Info("UserData", string.Format(
                        "PUT_SUCCESS schemaVersion={0} dataSize={1}",
                        result.schema_version,
                        result.data_size));
                    onSuccess?.Invoke(result);
                },
                error =>
                {
                    if (error != null && error.requiresNewPlatformCode && allowReloginRetry)
                    {
                        JczwLog.Warning("UserData", "PUT_RELOGIN reason=UNAUTHORIZED");
                        ClearJczwLoginData();
                        SaveJczwUserDataInternal(
                            baseRevision,
                            schemaVersion,
                            requestId,
                            dataJson,
                            onSuccess,
                            onFailure,
                            false);
                        return;
                    }

                    JczwLog.Warning("UserData", string.Format(
                        "PUT_FAILED http={0} api={1} status={2}",
                        error == null ? 0L : error.httpStatusCode,
                        error == null ? 0 : error.apiCode,
                        error == null ? string.Empty : error.businessStatus));
                    onFailure?.Invoke(error);
                }));
        }


        /// <summary>
        /// 为当前抖音会话获取绑定页或积分商城的跳转链接。
        /// </summary>
        /// <param name="onSuccess">跳转链接获取成功回调。</param>
        /// <param name="onFailure">跳转链接获取失败回调。</param>
        public void CreateJczwDouyinBindCode(
            Action<JczwDouyinBindCodeData> onSuccess,
            Action<JczwApiError> onFailure)
        {
            InitializeJczw();
            JczwLog.Info("Claim", "JUMP_LINK_START");
            JczwClaimManager.Instance.CreateDouyinBindCode(
                jczwSession,
                data =>
                {
                    string linkType;
                    JczwLog.Info("Claim", "JUMP_LINK_READY linkType="
                        + (data != null && data.TryGetLinkType(out linkType) ? linkType : "INVALID"));
                    onSuccess?.Invoke(data);
                },
                error =>
                {
                    JczwLog.Warning("Claim", string.Format(
                        "JUMP_LINK_FAILED http={0} api={1}",
                        error == null ? 0L : error.httpStatusCode,
                        error == null ? 0 : error.apiCode));
                    onFailure?.Invoke(error);
                });
        }

        /// <summary>
        /// 获取当前用户在当前领取周期的全部成就与任务事件。
        /// </summary>
        public void GetJczwAchievementEvents(
            Action<JczwAchievementEventsData> onSuccess,
            Action<JczwApiError> onFailure)
        {
            GetJczwAchievementEventsInternal(onSuccess, onFailure, true);
        }

        /// <summary>
        /// 领取指定 TaskID。前端应先使用全量事件清单和自己的游戏状态判定目标已完成且尚未领取。
        /// </summary>
        /// <remarks>
        /// 成功回调中的 event 包含 RewardID 和 RewardCount，游戏项目负责按该配置发放非券奖励。
        /// 网络错误重试相同 TaskID 时自动复用 client_event_id。
        /// </remarks>
        public void ClaimJczwAchievementTask(
            int taskId,
            Action<JczwAchievementClaimResult> onRewarded,
            Action<JczwAchievementClaimError> onFailure,
            Vector2? rewardScreenPosition = null)
        {
            if (isCheckingJczwInviteClaim)
            {
                onFailure?.Invoke(JczwAchievementClaimError.Create(JczwAchievementClaimState.RetryableError,
                    "正在校验邀请奖励，请稍后重试。"));
                return;
            }
            // 只在服务端确认本次发票后播放，不把登录、余额刷新或失败重试当作获得奖励。
            Vector2 effectOrigin = rewardScreenPosition ?? CoinFlyHelper.GetScreenPosition(null);
            Action<JczwAchievementClaimResult> complete = result =>
            {
                if (result != null && result.credits_awarded > 0)
                    CoinFlyHelper.PlayTickets(effectOrigin, result.credits_awarded);
                onRewarded?.Invoke(result);
            };
            if (ShareRewardRules.IsInviteTask(taskId))
            {
                StartCoroutine(CheckJczwInviteClaim(taskId, complete, onFailure));
                return;
            }
            ClaimJczwAchievementTaskInternal(taskId, complete, onFailure, true);
        }

        /// <summary>
        /// 尝试读取当前用户可继续重试的成就任务。
        /// </summary>
        public bool TryGetPendingJczwAchievementTask(out int taskId)
        {
            InitializeJczw();
            return JczwAchievementManager.Instance.TryGetPendingTask(jczwSession, out taskId);
        }

        /// <summary>
        /// 明确放弃当前 Pending 成就领取请求。
        /// </summary>
        public void DiscardPendingJczwAchievementTask()
        {
            InitializeJczw();
            JczwAchievementManager.Instance.DiscardPendingTask();
        }

        private void GetJczwAchievementEventsInternal(
            Action<JczwAchievementEventsData> onSuccess,
            Action<JczwApiError> onFailure,
            bool allowReloginRetry)
        {
            InitializeJczw();
            JczwLog.Info("Achievement", "EVENTS_START loginReady=" + IsJczwLoginReady);
            if (!IsJczwLoginReady)
            {
                OnLogin(success =>
                {
                    if (success)
                    {
                        GetJczwAchievementEventsInternal(onSuccess, onFailure, false);
                    }
                    else
                    {
                        onFailure?.Invoke(lastJczwLoginError ?? JczwApiError.FromClient("JCZW login failed."));
                    }
                });
                return;
            }

            StartCoroutine(JczwApiClient.Instance.GetAchievementEvents(
                jczwClientConfig,
                jczwSession,
                data =>
                {
                    JczwLog.Info("Achievement", "EVENTS_SUCCESS taskCount=" + (
                        data == null || data.events == null ? 0 : data.events.Length));
                    onSuccess?.Invoke(data);
                },
                error =>
                {
                    if (error != null && error.requiresNewPlatformCode && allowReloginRetry)
                    {
                        JczwLog.Warning("Achievement", "EVENTS_RELOGIN reason=UNAUTHORIZED");
                        ClearJczwLoginData();
                        GetJczwAchievementEventsInternal(onSuccess, onFailure, false);
                        return;
                    }

                    JczwLog.Warning("Achievement", string.Format(
                        "EVENTS_FAILED http={0} api={1}",
                        error == null ? 0L : error.httpStatusCode,
                        error == null ? 0 : error.apiCode));
                    onFailure?.Invoke(error);
                }));
        }

        private void ClaimJczwAchievementTaskInternal(
            int taskId,
            Action<JczwAchievementClaimResult> onRewarded,
            Action<JczwAchievementClaimError> onFailure,
            bool allowReloginRetry)
        {
            InitializeJczw();
            JczwLog.Info("Achievement", "CLAIM_REQUEST taskId=" + taskId + " loginReady=" + IsJczwLoginReady);
            if (!IsJczwLoginReady)
            {
                OnLogin(success =>
                {
                    if (success)
                    {
                        ClaimJczwAchievementTaskInternal(taskId, onRewarded, onFailure, false);
                    }
                    else
                    {
                        onFailure?.Invoke(JczwAchievementClaimError.Create(
                            JczwAchievementClaimState.RetryableError,
                            "JCZW login failed before claiming the achievement task.",
                            true));
                    }
                });
                return;
            }

            long claimProjectId = jczwSession.project_id;
            long claimUserId = jczwSession.user_id;
            string claimPlatform = jczwSession.platform;
            JczwAchievementManager.Instance.ClaimTask(
                taskId,
                jczwSession,
                result =>
                {
                    if (jczwSession == null || jczwSession.project_id != claimProjectId
                        || jczwSession.user_id != claimUserId
                        || !string.Equals(jczwSession.platform, claimPlatform, StringComparison.Ordinal))
                    {
                        onFailure?.Invoke(JczwAchievementClaimError.Create(
                            JczwAchievementClaimState.RetryableError,
                            "Reward was claimed for the previous account; its local items were retained for that account."));
                        return;
                    }
                    if (jczwSession != null)
                    {
                        jczwSession.UpdateCouponBalanceAfterAchievementTask(result.coupon_balance_after);
                        PublishJczwCouponBalance();
                        JczwLog.Info("Achievement", "BALANCE_APPLIED value=" + result.coupon_balance_after);
                    }

                    RefreshJczwCouponBalance(
                        balance =>
                        {
                            if (balance != result.coupon_balance_after)
                            {
                                JczwLog.Warning("Achievement", string.Format(
                                    "BALANCE_MISMATCH expected={0} actual={1}",
                                    result.coupon_balance_after,
                                    balance));
                            }
                            else
                            {
                                JczwLog.Info("Achievement", "BALANCE_VERIFIED value=" + balance);
                            }
                        },
                        error => JczwLog.Warning("Achievement", string.Format(
                            "BALANCE_REFRESH_FAILED http={0} api={1}",
                            error == null ? 0L : error.httpStatusCode,
                            error == null ? 0 : error.apiCode)));
                    onRewarded?.Invoke(result);
                },
                error =>
                {
                    if (jczwSession == null || jczwSession.project_id != claimProjectId
                        || jczwSession.user_id != claimUserId
                        || !string.Equals(jczwSession.platform, claimPlatform, StringComparison.Ordinal))
                    {
                        onFailure?.Invoke(error ?? JczwAchievementClaimError.Create(
                            JczwAchievementClaimState.RetryableError,
                            "Reward request account changed; the current account was left signed in."));
                        return;
                    }
                    if (error != null && error.requires_relogin && allowReloginRetry)
                    {
                        JczwLog.Warning("Achievement", "CLAIM_RELOGIN taskId=" + taskId);
                        ClearJczwLoginData();
                        ClaimJczwAchievementTaskInternal(taskId, onRewarded, onFailure, false);
                        return;
                    }

                    JczwLog.Warning("Achievement", string.Format(
                        "CLAIM_CALLBACK_FAILED taskId={0} state={1} retryable={2}",
                        taskId,
                        error == null ? JczwAchievementClaimState.RetryableError : error.state,
                        error != null && error.is_retryable));
                    onFailure?.Invoke(error);
                });
        }

        /// <summary>
        /// 清理当前平台 JCZW token 和本地用户缓存。
        /// </summary>
        public void ClearJczwLoginData()
        {
            InitializeJczw();
            JczwAuthManager.Instance.ClearSession();
            SetJczwSession(null);
            lastJczwLoginError = null;
        }

        private void SetJczwSession(JczwSession session)
        {
            bool identityChanged = !HasSameJczwInviteIdentity(jczwSession, session);
            jczwSession = session;
            if (identityChanged)
                ResetJczwInviteCache();
            PublishJczwCouponBalance();
            PublishJczwUnionBindStatus();
        }

        private void PublishJczwUnionBindStatus()
        {
            // 用户资料会原地更新同一份会话，不能比较新旧 session 引用中的状态。
            bool bound = IsJczwDouyinUnionBound;
            if (bound == lastPublishedJczwUnionBound)
                return;

            lastPublishedJczwUnionBound = bound;
            if (AdeOperationsServices.TryGetInstance(out AdeOperationsServices manager))
                manager.NotifyExternalAchievementProgressChanged();
        }

        private void PublishJczwCouponBalance()
        {
            int balance = JczwCouponBalance;
            if (balance != lastPublishedJczwCouponBalance)
            {
                lastPublishedJczwCouponBalance = balance;
                JczwCouponBalanceChanged?.Invoke(balance);
            }
            PublishDisplayedCouponBalance();
        }

        #endregion
    }
}
