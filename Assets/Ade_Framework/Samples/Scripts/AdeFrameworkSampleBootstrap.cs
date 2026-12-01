using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Ade_Framework.Jczw;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Ade_Framework.Integration
{
    /// <summary>
    /// 挂在空场景的 GameObject 上运行。使用原画布和运营资源，不生成模拟账号或领奖结果。
    /// 正式平台下 Init 会按原 SDK 流程登录；本地编辑器未配置平台时只验证入口与资源加载。
    /// </summary>
    public sealed class AdeFrameworkSampleBootstrap : MonoBehaviour
    {
        [SerializeField] private bool initializeOnStart = true;
        [SerializeField] private bool showSampleMenu = true;
        [SerializeField] private bool showOriginalEntryPrefab = false;
        [SerializeField] private AdeFrameworkSampleView sampleView;
        [SerializeField] private Transform coinTarget;
        [SerializeField] private Transform ticketTarget;

        private bool initializing;
        private bool ready;
        private string status = "尚未初始化";
        private GameObject entryInstance;
        private bool backendOperationInProgress;
        private bool lotteryOperationInProgress;
        private bool destroyed;
        private int operationVersion;
        private bool hasObservedAccount;
        private AccountIdentity observedAccount;
        private string couponMessage = "尚未获取票数";
        private string operationMessage = "刷新票数后可查看余额；输入已完成任务的 TaskID 领取服务端奖励。";
        private string cloudDocumentMessage = "尚未获取当前云文档";
        private readonly List<string> cloudPages = new List<string>();
        private string cloudDocumentHeader;
        private int cloudPage;
        private string lotteryConfigMessage = "尚未获取抽奖配置";
        private readonly List<string> lotteryPages = new List<string>();
        private string lotteryConfigHeader;
        private int lotteryPage;
        private AdeDateConfig pendingTaskConfig;
        private Action pendingTasksLoaded;
        private Action<JczwApiError> pendingTasksFailed;

        public bool IsReady => ready;
        public bool IsInitializing => initializing;
        public string StatusMessage => status;
        public string CouponMessage => couponMessage;
        public string OperationMessage => operationMessage;
        public string CloudDocumentMessage => cloudDocumentMessage;
        public string LotteryConfigMessage => lotteryConfigMessage;
        public bool IsBackendOperationInProgress => backendOperationInProgress;
        public bool CanGoToPreviousCloudPage => cloudPage > 0 && cloudPages.Count > 0;
        public bool CanGoToNextCloudPage => cloudPage + 1 < cloudPages.Count;
        public bool CanGoToPreviousLotteryPage => lotteryPage > 0 && lotteryPages.Count > 0;
        public bool CanGoToNextLotteryPage => lotteryPage + 1 < lotteryPages.Count;

        private struct AccountIdentity
        {
            private readonly long userId;
            private readonly long projectId;
            private readonly string platform;
            private readonly string appType;

            public AccountIdentity(JczwSession session)
            {
                userId = session.user_id;
                projectId = session.project_id;
                platform = session.platform;
                appType = session.app_type;
            }

            public bool Matches(JczwSession session)
            {
                return session != null && session.IsUsable && MatchesIdentity(session);
            }

            public bool MatchesIdentity(JczwSession session)
            {
                return session != null && session.user_id == userId && session.project_id == projectId
                    && string.Equals(session.platform, platform, StringComparison.Ordinal)
                    && string.Equals(session.app_type, appType, StringComparison.Ordinal);
            }
        }

        private void Awake()
        {
            EnsureEventSystem();
            EnsureSampleView();
        }

        private void Start()
        {
            EnsureSampleView();
            if (initializeOnStart)
                Initialize();
        }

        private void Update()
        {
            ObserveAccount();
        }

        private void ObserveAccount()
        {
            JczwSession session = AdeSDK.TryGetInstance(out var sdk) ? sdk.JczwSession : null;
            bool usable = session != null && session.IsUsable;
            // 抽奖查询的 401 重试会短暂清空会话；保留请求至最终回调，结果仍须匹配原账号。
            if (lotteryOperationInProgress && backendOperationInProgress && !usable
                && sdk != null && (session == null || observedAccount.MatchesIdentity(session)))
            {
                couponMessage = "登录状态正在恢复，请重新获取票数";
                ClearCloudDocument("登录状态正在恢复，请重新获取当前云文档");
                return;
            }
            if (hasObservedAccount && (!usable || !observedAccount.Matches(session)))
            {
                CancelBackendOperation();
                couponMessage = "账号已变化，请重新获取票数";
                ClearCloudDocument("账号已变化，请重新获取当前云文档");
                ClearLotteryConfig("账号已变化，请重新获取抽奖配置");
                operationMessage = "登录账号或项目已变化，已清除上一账号的查询结果。";
                hasObservedAccount = false;
                RefreshView();
            }
            if (!hasObservedAccount && usable)
            {
                observedAccount = new AccountIdentity(session);
                hasObservedAccount = true;
            }
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current == null && FindObjectOfType<EventSystem>() == null)
                new GameObject("AdeSampleEventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        }

        private void EnsureSampleView()
        {
            if (!showSampleMenu)
            {
                if (sampleView != null) sampleView.gameObject.SetActive(false);
                return;
            }
            if (sampleView == null)
                sampleView = FindObjectOfType<AdeFrameworkSampleView>(true);
            if (sampleView == null)
            {
                AdeFrameworkSampleView prefab = Resources.Load<AdeFrameworkSampleView>("AdeFrameworkSampleUI");
                if (prefab == null)
                {
                    status = "缺少 Resources/AdeFrameworkSampleUI.prefab，请检查导入清单。";
                    Debug.LogWarning(status, this);
                    return;
                }
                sampleView = Instantiate(prefab);
                sampleView.name = prefab.name;
            }
            sampleView.gameObject.SetActive(true);
            sampleView.Bind(this);
        }

        private void RefreshView()
        {
            if (sampleView != null)
                sampleView.Refresh();
        }

        public void SetMenuExpanded(bool expanded)
        {
            if (sampleView != null)
                sampleView.SetExpanded(expanded);
        }

        public void Initialize()
        {
            if (initializing || ready)
                return;
            EnsureEventSystem();
            EnsureSampleView();
            initializing = true;
            status = "正在初始化框架…";
            RefreshView();
            try
            {
                ConfigureServices();
                AdeSDK.Instance.Init(HandleInitialized);
            }
            catch (Exception exception)
            {
                initializing = false;
                status = "初始化失败：" + exception.Message;
                Debug.LogException(exception, this);
                RefreshView();
            }
        }

        private void HandleInitialized()
        {
            try
            {
                ConfigureServices();
                AdeOperationsState.EnsureLoaded();
                initializing = false;
                ready = true;
                status = "框架已就绪，可打开功能面板。";
                RefreshView();
                if (showOriginalEntryPrefab)
                    ShowOriginalEntries();
            }
            catch (Exception exception)
            {
                initializing = false;
                ready = false;
                status = "初始化失败：" + exception.Message;
                Debug.LogException(exception, this);
                RefreshView();
            }
        }

        private void ConfigureServices()
        {
            AdeOperationsServices services = AdeOperationsServices.Instance;
            services.Initialize();
            services.CoinTarget = coinTarget;
            services.TicketTarget = ticketTarget;
            // LocalRewardHandler 留给新项目真实接入；示例不默认接受未发放的游戏内奖励。
        }

        public void ShowOriginalEntries()
        {
            if (!EnsureReady())
                return;
            if (entryInstance != null)
            {
                SetMenuExpanded(false);
                return;
            }
            try
            {
                GameObject prefab = Resources.Load<GameObject>("功能栏");
                if (prefab == null)
                {
                    status = "缺少 Resources/功能栏.prefab，请检查导入清单。";
                    RefreshView();
                    return;
                }
                entryInstance = Instantiate(prefab, GlobalCanvas.Instance.GetUILayer(UILayer.Down), false);
                entryInstance.name = prefab.name;
                SetMenuExpanded(false);
            }
            catch (Exception exception)
            {
                status = "运营入口打开失败：" + exception.Message;
                Debug.LogException(exception, this);
                RefreshView();
            }
        }

        public void OpenPanel(string panelName)
        {
            if (!EnsureReady())
                return;
            try
            {
                GlobalCanvas.Instance.OpenUI(panelName, UILayer.MiddleTop);
                SetMenuExpanded(false);
            }
            catch (Exception exception)
            {
                status = "界面打开失败：" + panelName + "；" + exception.Message;
                Debug.LogException(exception, this);
                RefreshView();
            }
        }

        public void OpenIntegralShop()
        {
            if (!EnsureReady())
                return;
            try
            {
                if (IntegralGuideEntry.TryShow())
                    SetMenuExpanded(false);
                else
                {
                    status = "商城入口尚不可用：需要对应平台、真实登录和后端按钮开关。";
                    RefreshView();
                }
            }
            catch (Exception exception)
            {
                status = "商城入口打开失败：" + exception.Message;
                Debug.LogException(exception, this);
                RefreshView();
            }
        }

        public void RetryBackendTasks()
        {
            if (!EnsureReady())
                return;
            try
            {
                AdeDateConfig config = ConfigManager.Instance.GetConfig<AdeDateConfig>(nameof(AdeDateConfig));
                if (config != null)
                {
                    config.LoadConfig();
                    status = "已请求重新加载后端任务清单。";
                }
                else
                    status = "后端任务配置尚未加载。";
            }
            catch (Exception exception)
            {
                status = "任务清单重试失败：" + exception.Message;
                Debug.LogException(exception, this);
            }
            RefreshView();
        }

        public void RetryPendingRewards()
        {
            if (!EnsureReady())
                return;
            try
            {
                AdeOperationsServices.Instance.RetryPendingRewards();
                string error = AdeOperationsServices.Instance.LastRewardError;
                status = string.IsNullOrEmpty(error) ? "已重试尚未确认发放的奖励。" : error;
            }
            catch (Exception exception)
            {
                status = "奖励重试失败：" + exception.Message;
                Debug.LogException(exception, this);
            }
            RefreshView();
        }

        public void RefreshCoupons()
        {
            if (!TryBeginBackendOperation("正在刷新票数…", out var sdk, out int version, out var account)) return;
            try
            {
                sdk.RefreshJczwCouponBalance(_ =>
                {
                    if (!IsCurrentOperation(sdk, version, account)) return;
                    UpdateCouponMessage(sdk);
                    FinishBackendOperation("票数已从服务端刷新。");
                }, error => FailBackendOperation(sdk, version, account, "刷新票数失败", error));
            }
            catch (Exception exception) { FinishBackendOperation("刷新票数未能启动：" + exception.Message); }
        }

        public void GetCurrentCoupons()
        {
            if (!TryBeginBackendOperation("正在获取当前票数…", out var sdk, out _, out _)) return;
            try
            {
                UpdateCouponMessage(sdk);
                FinishBackendOperation("已读取当前余额；需要最新服务端余额时点击“刷新票”。");
            }
            catch (Exception exception) { FinishBackendOperation("获取当前票数失败：" + exception.Message); }
        }

        public void ClaimCoupons(string taskIdText)
        {
            if (!TryBeginBackendOperation("正在检查任务领取条件…", out var sdk, out int version, out var account)) return;
            if (!int.TryParse(taskIdText == null ? null : taskIdText.Trim(), NumberStyles.None,
                CultureInfo.InvariantCulture, out int taskId) || taskId <= 0)
            {
                FinishBackendOperation("请输入有效的正整数 TaskID。");
                return;
            }
            int leadingDigit = taskId;
            while (leadingDigit >= 10) leadingDigit /= 10;
            if (leadingDigit == 7 || leadingDigit == 9)
            {
                FinishBackendOperation(leadingDigit == 7
                    ? "签到任务请通过“七日签到”面板领取，以校验日期、顺序及补签条件。"
                    : "排行任务请通过“排行榜”面板领取，以校验名次和奖励档位。");
                return;
            }
            if (sdk.IsJczwAchievementClaiming)
            {
                FinishBackendOperation("已有任务奖励正在领取，请稍后重试。");
                return;
            }
            if (!ConfigManager.TryGetInstance(out var manager)
                || !manager.TryGetConfig(nameof(AdeDateConfig), out AdeDateConfig config))
            {
                FinishBackendOperation("后端任务配置尚未加载，请先刷新任务列表。");
                return;
            }
            if (config.IsLoading)
            {
                FinishBackendOperation("任务列表正在刷新，请稍后重试领取。");
                return;
            }
            pendingTaskConfig = config;
            pendingTasksLoaded = () =>
            {
                if (!IsCurrentOperation(sdk, version, account)) return;
                ClearTaskSubscriptions();
                if (!config.TryGet(taskId, out var task))
                {
                    FinishBackendOperation("当前项目任务清单中没有该 TaskID。");
                    return;
                }
                if (task.IsReceived || task.TargetValue <= 0 || task.CreditsUnm <= 0)
                {
                    FinishBackendOperation(task.IsReceived ? "该任务当前周期已经领取。"
                        : "该任务没有有效的领取目标或服务端票奖励。");
                    return;
                }
                string type = (task.TaskType ?? string.Empty).Trim();
                if (!string.Equals(type, "Daily", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(type, "Weekly", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(type, "achievement", StringComparison.OrdinalIgnoreCase))
                {
                    FinishBackendOperation("该任务需通过对应功能面板校验并领取。");
                    return;
                }
                try
                {
                    if (ShareRewardRules.IsInviteTask(taskId))
                        sdk.GetJczwInviteStats(_ => ClaimCompletedTask(sdk, version, account, config, task),
                            error => FailBackendOperation(sdk, version, account, "邀请进度查询失败", error));
                    else
                        ClaimCompletedTask(sdk, version, account, config, task);
                }
                catch (Exception exception) { FinishBackendOperation("领取检查未能启动：" + exception.Message); }
            };
            pendingTasksFailed = error => FailBackendOperation(sdk, version, account, "任务列表刷新失败", error);
            config.Loaded += pendingTasksLoaded;
            config.LoadFailed += pendingTasksFailed;
            try { config.LoadConfig(); }
            catch (Exception exception) { FinishBackendOperation("任务列表请求未能启动：" + exception.Message); }
        }

        private void ClaimCompletedTask(AdeSDK sdk, int version, AccountIdentity account,
            AdeDateConfig config, TaskAchievementConfigData task)
        {
            if (!IsCurrentOperation(sdk, version, account)) return;
            int progress = Mathf.Max(0, AdeOperationsServices.Instance.GetAchievementProgress(task.TaskID));
            if (task.IsReceived || progress < task.TargetValue)
            {
                FinishBackendOperation(task.IsReceived ? "该任务当前周期已经领取。"
                    : "任务尚未完成：" + progress + "/" + task.TargetValue + "。");
                return;
            }
            if (sdk.IsJczwAchievementClaiming)
            {
                FinishBackendOperation("已有任务奖励正在领取，请稍后重试。");
                return;
            }
            operationMessage = "正在领取任务 " + task.TaskID + " 的票奖励…";
            RefreshView();
            try
            {
                sdk.ClaimJczwAchievementTask(task.TaskID, result =>
                {
                    if (!IsCurrentOperation(sdk, version, account)) return;
                    if (result == null || result.Event == null || result.Event.TaskID != task.TaskID)
                    {
                        FinishBackendOperation("领取返回结果与任务不匹配，请刷新任务列表。");
                        return;
                    }
                    task.IsReceived = true;
                    bool localRewardsApplied = AdeOperationsServices.Instance.ApplyClaimedAchievementRewards(result);
                    UpdateCouponMessage(sdk);
                    FinishBackendOperation("领取成功：获得 " + result.credits_awarded
                        + " 票，服务端确认余额 " + result.coupon_balance_after + "。"
                        + (localRewardsApplied ? string.Empty : "附带的游戏内奖励仍待接入发放，可稍后重试。"));
                    config.LoadConfig();
                }, error =>
                {
                    if (!IsCurrentOperation(sdk, version, account)) return;
                    FinishBackendOperation("领取失败：" + (error == null ? "未知错误" : error.message));
                });
            }
            catch (Exception exception) { FinishBackendOperation("领取请求未能启动：" + exception.Message); }
        }

        public void GetLotteryConfig()
        {
            if (!TryBeginBackendOperation("正在获取抽奖配置…", out var sdk, out int version, out var account)) return;
            lotteryOperationInProgress = true;
            ClearLotteryConfig("正在获取抽奖配置…");
            RefreshView();
            try
            {
                sdk.GetJczwLotteryConfig(config =>
                {
                    if (!IsCurrentOperation(sdk, version, account)) return;
                    if (config == null || config.items == null)
                    {
                        ClearLotteryConfig("抽奖配置返回数据无效，请重试。");
                        FinishBackendOperation("获取抽奖配置失败：返回数据无效。");
                        return;
                    }
                    SetLotteryConfig(config);
                    FinishBackendOperation("已获取当前项目的抽奖配置。");
                }, error =>
                {
                    if (!IsCurrentLotteryFailure(sdk, version, account)) return;
                    string message = LotteryConfigErrorMessage(error);
                    ClearLotteryConfig(message);
                    FinishBackendOperation("获取抽奖配置失败：" + message);
                });
            }
            catch (Exception exception)
            {
                ClearLotteryConfig("抽奖配置获取失败，请重试。");
                FinishBackendOperation("抽奖配置请求未能启动：" + exception.Message);
            }
        }

        public void PreviousLotteryPage()
        {
            ObserveAccount();
            if (!CanGoToPreviousLotteryPage) return;
            lotteryPage--;
            RefreshLotteryConfigPage();
            RefreshView();
        }

        public void NextLotteryPage()
        {
            ObserveAccount();
            if (!CanGoToNextLotteryPage) return;
            lotteryPage++;
            RefreshLotteryConfigPage();
            RefreshView();
        }

        private void SetLotteryConfig(JczwLotteryConfigData config)
        {
            lotteryPages.Clear();
            lotteryPage = 0;
            lotteryConfigHeader = "项目：" + config.project_id + "  条目数：" + config.item_count
                + "\n概率合计：" + config.probability_total.ToString(CultureInfo.InvariantCulture);
            var text = new StringBuilder();
            foreach (JczwLotteryConfigItem item in config.items)
            {
                text.Append("ID: ").Append(item.ID)
                    .Append("\nProbability: ").Append(item.Probability.ToString(CultureInfo.InvariantCulture))
                    .Append("\nRewardID: [").Append(string.Join(", ", item.RewardID)).Append(']')
                    .Append("\nRewardCount: [").Append(string.Join(", ", item.RewardCount)).Append(']')
                    .Append("\nCreditsUnm: ").Append(item.CreditsUnm).Append("\n\n");
            }
            // 控制每页文本长度，避免大表或长奖励数组超过 UGUI Text 的网格限制。
            string body = text.Length == 0 ? "当前配置没有条目。" : text.ToString().TrimEnd();
            for (int offset = 0; offset < body.Length;)
            {
                int length = Math.Min(1500, body.Length - offset);
                if (offset + length < body.Length)
                {
                    int lineBreak = body.LastIndexOf('\n', offset + length - 1, length);
                    if (lineBreak >= offset + length / 2) length = lineBreak - offset + 1;
                }
                lotteryPages.Add(body.Substring(offset, length));
                offset += length;
            }
            RefreshLotteryConfigPage();
        }

        private void RefreshLotteryConfigPage()
        {
            lotteryConfigMessage = lotteryConfigHeader + "\n第 " + (lotteryPage + 1)
                + "/" + lotteryPages.Count + " 页\n\n" + lotteryPages[lotteryPage];
        }

        private void ClearLotteryConfig(string message)
        {
            lotteryPages.Clear();
            lotteryPage = 0;
            lotteryConfigHeader = null;
            lotteryConfigMessage = message;
        }

        private static string LotteryConfigErrorMessage(JczwApiError error)
        {
            string errorCode = error == null ? string.Empty : error.businessStatus;
            string message = string.Equals(errorCode, "LOTTERY_CONFIG_NOT_FOUND", StringComparison.Ordinal)
                ? "当前项目暂未配置抽奖。"
                : ErrorMessage(error);
            if (!string.IsNullOrEmpty(errorCode)) message += "\n错误标识：" + errorCode;
            if (error != null && error.httpStatusCode > 0) message += "  HTTP " + error.httpStatusCode;
            return message;
        }

        private bool IsCurrentLotteryFailure(AdeSDK sdk, int version, AccountIdentity account)
        {
            if (destroyed || this == null || version != operationVersion
                || !backendOperationInProgress || !lotteryOperationInProgress || sdk == null) return false;
            JczwSession session = sdk.JczwSession;
            if (session != null && !account.MatchesIdentity(session))
            {
                ObserveAccount();
                return false;
            }
            if (session == null || !session.IsUsable)
            {
                // 重登失败时也结束忙碌状态，并清除之前账号的其他查询结果。
                hasObservedAccount = false;
                couponMessage = "登录状态不可用，请重新获取票数";
                ClearCloudDocument("登录状态不可用，请重新获取当前云文档");
            }
            return true;
        }

        public void GetCloudDocument()
        {
            if (!TryBeginBackendOperation("正在获取当前云文档…", out var sdk, out int version, out var account)) return;
            ClearCloudDocument("正在获取当前云文档…");
            RefreshView();
            try
            {
                sdk.GetJczwUserData(snapshot =>
                {
                    if (!IsCurrentOperation(sdk, version, account)) return;
                    if (snapshot == null || !snapshot.IsValid)
                    {
                        ClearCloudDocument("云文档返回数据无效");
                        FinishBackendOperation("获取当前云文档失败：返回数据无效。");
                        return;
                    }
                    if (!snapshot.exists)
                        ClearCloudDocument("当前账号在此项目中尚无云文档。");
                    else
                        SetCloudDocument(snapshot);
                    FinishBackendOperation(snapshot.exists ? "已获取当前云文档。" : "查询成功，当前尚无云文档。");
                }, error =>
                {
                    if (!IsCurrentOperation(sdk, version, account)) return;
                    ClearCloudDocument("当前云文档获取失败，请重试。");
                    FinishBackendOperation("获取当前云文档失败：" + ErrorMessage(error));
                });
            }
            catch (Exception exception)
            {
                ClearCloudDocument("当前云文档获取失败，请重试。");
                FinishBackendOperation("云文档请求未能启动：" + exception.Message);
            }
        }

        public void PreviousCloudPage()
        {
            ObserveAccount();
            if (!CanGoToPreviousCloudPage) return;
            cloudPage--;
            RefreshCloudDocumentPage();
            RefreshView();
        }

        public void NextCloudPage()
        {
            ObserveAccount();
            if (!CanGoToNextCloudPage) return;
            cloudPage++;
            RefreshCloudDocumentPage();
            RefreshView();
        }

        private void SetCloudDocument(JczwUserDataSnapshot snapshot)
        {
            cloudPages.Clear();
            cloudPage = 0;
            cloudDocumentHeader = "版本：" + snapshot.revision + "  数据结构：" + snapshot.schema_version
                + "\n更新时间：" + snapshot.updated_at;
            string json = snapshot.data_json;
            for (int offset = 0; offset < json.Length;)
            {
                int length = Math.Min(1500, json.Length - offset);
                if (offset + length < json.Length && char.IsHighSurrogate(json[offset + length - 1])
                    && char.IsLowSurrogate(json[offset + length])) length--;
                cloudPages.Add(json.Substring(offset, length));
                offset += length;
            }
            RefreshCloudDocumentPage();
        }

        private void RefreshCloudDocumentPage()
        {
            cloudDocumentMessage = cloudDocumentHeader + "\n第 " + (cloudPage + 1)
                + "/" + cloudPages.Count + " 页\n" + cloudPages[cloudPage];
        }

        private void ClearCloudDocument(string message)
        {
            cloudPages.Clear();
            cloudPage = 0;
            cloudDocumentHeader = null;
            cloudDocumentMessage = message;
        }

        private bool TryBeginBackendOperation(string message, out AdeSDK sdk, out int version, out AccountIdentity account)
        {
            sdk = null;
            version = 0;
            account = default;
            if (!EnsureReady()) return false;
            ObserveAccount();
            if (backendOperationInProgress)
            {
                operationMessage = "已有后端操作进行中，请稍候。";
                RefreshView();
                return false;
            }
            if (!AdeSDK.TryGetInstance(out sdk) || !sdk.IsJczwLoginReady)
            {
                operationMessage = "后端尚未登录；请在对应平台完成真实登录后重试。";
                RefreshView();
                return false;
            }
            account = new AccountIdentity(sdk.JczwSession);
            observedAccount = account;
            hasObservedAccount = true;
            version = ++operationVersion;
            backendOperationInProgress = true;
            operationMessage = message;
            RefreshView();
            return true;
        }

        private bool IsCurrentOperation(AdeSDK sdk, int version, AccountIdentity account)
        {
            if (destroyed || this == null || version != operationVersion) return false;
            if (sdk == null || !account.Matches(sdk.JczwSession))
            {
                ObserveAccount();
                return false;
            }
            return backendOperationInProgress;
        }

        private void UpdateCouponMessage(AdeSDK sdk)
        {
            couponMessage = "服务端票：" + sdk.JczwCouponBalance + "  本地票：" + sdk.JczwFrontendCouponBalance
                + "\n当前显示总票数：" + sdk.JczwDisplayedCouponBalance;
        }

        private void FailBackendOperation(AdeSDK sdk, int version, AccountIdentity account, string message, JczwApiError error)
        {
            if (IsCurrentOperation(sdk, version, account))
                FinishBackendOperation(message + "：" + ErrorMessage(error));
        }

        private static string ErrorMessage(JczwApiError error)
        {
            return error == null || string.IsNullOrEmpty(error.message) ? "未知错误" : error.message;
        }

        private void FinishBackendOperation(string message)
        {
            ClearTaskSubscriptions();
            backendOperationInProgress = false;
            lotteryOperationInProgress = false;
            operationMessage = message;
            RefreshView();
        }

        private void ClearTaskSubscriptions()
        {
            if (pendingTaskConfig != null)
            {
                pendingTaskConfig.Loaded -= pendingTasksLoaded;
                pendingTaskConfig.LoadFailed -= pendingTasksFailed;
            }
            pendingTaskConfig = null;
            pendingTasksLoaded = null;
            pendingTasksFailed = null;
        }

        private void CancelBackendOperation()
        {
            operationVersion++;
            backendOperationInProgress = false;
            lotteryOperationInProgress = false;
            ClearTaskSubscriptions();
        }

        private void OnDestroy()
        {
            destroyed = true;
            CancelBackendOperation();
            cloudPages.Clear();
            lotteryPages.Clear();
        }

        private bool EnsureReady()
        {
            if (ready)
                return true;
            status = initializing ? "框架正在初始化，请稍候。" : "请先初始化框架。";
            RefreshView();
            return false;
        }
    }
}
