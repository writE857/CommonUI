using UnityEngine;
using UnityEngine.UI;
using Ade_Framework.Configuration;

namespace Ade_Framework.Integration
{
    /// <summary>UGUI presentation for the sample scene. All graphics and fonts live in the prefab.</summary>
    public sealed class AdeFrameworkSampleView : MonoBehaviour
    {
        [SerializeField] private RectTransform safeArea;
        [SerializeField] private GameObject backdrop;
        [SerializeField] private GameObject expandedRoot;
        [SerializeField] private GameObject collapsedRoot;
        [SerializeField] private Text gameText;
        [SerializeField] private Text statusText;
        [SerializeField] private Text loginText;
        [SerializeField] private Button initializeButton;
        [SerializeField] private Button collapseButton;
        [SerializeField] private Button expandButton;
        [SerializeField] private Button originalEntriesButton;
        [SerializeField] private Button taskButton;
        [SerializeField] private Button achievementButton;
        [SerializeField] private Button signinButton;
        [SerializeField] private Button shareButton;
        [SerializeField] private Button rankButton;
        [SerializeField] private Button shopButton;
        [SerializeField] private Button retryTasksButton;
        [SerializeField] private Button retryRewardsButton;
        [SerializeField] private Text couponText;
        [SerializeField] private Text operationText;
        [SerializeField] private Text cloudDocumentText;
        [SerializeField] private Text lotteryConfigText;
        [SerializeField] private InputField claimTaskIdInput;
        [SerializeField] private Button refreshCouponsButton;
        [SerializeField] private Button currentCouponsButton;
        [SerializeField] private Button claimCouponsButton;
        [SerializeField] private Button cloudDocumentButton;
        [SerializeField] private Button previousCloudPageButton;
        [SerializeField] private Button nextCloudPageButton;
        [SerializeField] private Button lotteryConfigButton;
        [SerializeField] private Button previousLotteryPageButton;
        [SerializeField] private Button nextLotteryPageButton;

        private AdeFrameworkSampleBootstrap owner;
        private bool expanded = true;
        private Rect lastSafeArea;
        private Vector2Int lastScreenSize;
        private float nextRefresh;

        public bool IsExpanded => expanded;

        private void Awake()
        {
            ApplySafeArea();
            SetExpanded(expanded);
        }

        public void Bind(AdeFrameworkSampleBootstrap bootstrap)
        {
            if (owner == bootstrap) { Refresh(); return; }
            UnbindButtons();
            owner = bootstrap;
            if (owner != null) BindButtons();
            Refresh();
        }

        private void Update()
        {
            if (lastScreenSize.x != Screen.width || lastScreenSize.y != Screen.height || lastSafeArea != Screen.safeArea)
                ApplySafeArea();
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + 0.5f;
            Refresh();
        }

        public void SetExpanded(bool value)
        {
            expanded = value;
            if (backdrop != null) backdrop.SetActive(value);
            if (expandedRoot != null) expandedRoot.SetActive(value);
            if (collapsedRoot != null) collapsedRoot.SetActive(!value);
            if (value) Refresh();
        }

        public void Refresh()
        {
            bool ready = owner != null && owner.IsReady;
            AdeGameConfig config;
            SetText(gameText, AdeGameConfigManager.TryGetCurrent(out config)
                ? config.gameName + (config.backend == null ? string.Empty : "  ·  " + config.backend.environmentName)
                : "尚未选择游戏配置");
            SetText(statusText, owner == null ? "正在准备测试界面…" : owner.StatusMessage);
            string login = "后端登录：等待初始化";
            if (ready && AdeSDK.TryGetInstance(out var sdk))
                login = sdk.IsJczwLoginReady ? "后端登录：已就绪" : "后端登录：" + sdk.CurrentJczwLoginState;
            SetText(loginText, login);
            if (initializeButton != null)
            {
                initializeButton.gameObject.SetActive(!ready);
                initializeButton.interactable = owner != null && !owner.IsInitializing;
            }
            SetInteractable(originalEntriesButton, ready);
            SetInteractable(taskButton, ready);
            SetInteractable(achievementButton, ready);
            SetInteractable(signinButton, ready);
            SetInteractable(shareButton, ready);
            SetInteractable(rankButton, ready);
            SetInteractable(shopButton, ready);
            SetInteractable(retryTasksButton, ready);
            SetInteractable(retryRewardsButton, ready);
            bool canRequest = ready && !owner.IsBackendOperationInProgress;
            SetInteractable(refreshCouponsButton, canRequest);
            SetInteractable(currentCouponsButton, canRequest);
            SetInteractable(claimCouponsButton, canRequest);
            SetInteractable(cloudDocumentButton, canRequest);
            SetInteractable(lotteryConfigButton, canRequest);
            if (claimTaskIdInput != null) claimTaskIdInput.interactable = canRequest;
            SetInteractable(previousCloudPageButton, owner != null && owner.CanGoToPreviousCloudPage);
            SetInteractable(nextCloudPageButton, owner != null && owner.CanGoToNextCloudPage);
            SetInteractable(previousLotteryPageButton, owner != null && owner.CanGoToPreviousLotteryPage);
            SetInteractable(nextLotteryPageButton, owner != null && owner.CanGoToNextLotteryPage);
            SetResultText(couponText, owner == null ? "尚未获取票数" : owner.CouponMessage, 100f);
            SetResultText(operationText, owner == null ? "等待初始化" : owner.OperationMessage, 100f);
            SetResultText(cloudDocumentText, owner == null ? "尚未获取云文档" : owner.CloudDocumentMessage, 140f);
            SetResultText(lotteryConfigText, owner == null ? "尚未获取抽奖配置" : owner.LotteryConfigMessage, 140f);
        }

        private void ApplySafeArea()
        {
            lastSafeArea = Screen.safeArea;
            lastScreenSize = new Vector2Int(Screen.width, Screen.height);
            if (safeArea == null || Screen.width <= 0 || Screen.height <= 0) return;
            var area = lastSafeArea;
            if (area.width <= 0 || area.height <= 0) area = new Rect(0, 0, Screen.width, Screen.height);
            safeArea.anchorMin = new Vector2(Mathf.Clamp01(area.xMin / Screen.width), Mathf.Clamp01(area.yMin / Screen.height));
            safeArea.anchorMax = new Vector2(Mathf.Clamp01(area.xMax / Screen.width), Mathf.Clamp01(area.yMax / Screen.height));
            safeArea.offsetMin = safeArea.offsetMax = Vector2.zero;
        }

        private static void SetText(Text target, string value)
        {
            if (target != null && target.text != value) target.text = value;
        }

        private static void SetInteractable(Button target, bool value)
        {
            if (target != null) target.interactable = value;
        }

        private static void SetResultText(Text target, string value, float minimumHeight)
        {
            if (target == null) return;
            SetText(target, value);
            var layout = target.GetComponent<LayoutElement>();
            if (layout == null) return;
            float width = target.rectTransform.rect.width;
            if (width <= 0f) width = 900f;
            Vector2 extents = new Vector2(width, 0f);
            float height = target.cachedTextGeneratorForLayout.GetPreferredHeight(
                target.text, target.GetGenerationSettings(extents)) / target.pixelsPerUnit + 20f;
            float desired = Mathf.Max(minimumHeight, height);
            if (!Mathf.Approximately(layout.preferredHeight, desired))
            {
                layout.minHeight = minimumHeight;
                layout.preferredHeight = desired;
            }
        }

        private void BindButtons()
        {
            Listen(initializeButton, Initialize);
            Listen(collapseButton, Collapse);
            Listen(expandButton, Expand);
            Listen(originalEntriesButton, ShowEntries);
            Listen(taskButton, OpenTasks);
            Listen(achievementButton, OpenAchievements);
            Listen(signinButton, OpenSignin);
            Listen(shareButton, OpenShare);
            Listen(rankButton, OpenRank);
            Listen(shopButton, OpenShop);
            Listen(retryTasksButton, RetryTasks);
            Listen(retryRewardsButton, RetryRewards);
            Listen(refreshCouponsButton, RefreshCoupons);
            Listen(currentCouponsButton, GetCurrentCoupons);
            Listen(claimCouponsButton, ClaimCoupons);
            Listen(cloudDocumentButton, GetCloudDocument);
            Listen(previousCloudPageButton, PreviousCloudPage);
            Listen(nextCloudPageButton, NextCloudPage);
            Listen(lotteryConfigButton, GetLotteryConfig);
            Listen(previousLotteryPageButton, PreviousLotteryPage);
            Listen(nextLotteryPageButton, NextLotteryPage);
        }

        private void UnbindButtons()
        {
            Remove(initializeButton, Initialize);
            Remove(collapseButton, Collapse);
            Remove(expandButton, Expand);
            Remove(originalEntriesButton, ShowEntries);
            Remove(taskButton, OpenTasks);
            Remove(achievementButton, OpenAchievements);
            Remove(signinButton, OpenSignin);
            Remove(shareButton, OpenShare);
            Remove(rankButton, OpenRank);
            Remove(shopButton, OpenShop);
            Remove(retryTasksButton, RetryTasks);
            Remove(retryRewardsButton, RetryRewards);
            Remove(refreshCouponsButton, RefreshCoupons);
            Remove(currentCouponsButton, GetCurrentCoupons);
            Remove(claimCouponsButton, ClaimCoupons);
            Remove(cloudDocumentButton, GetCloudDocument);
            Remove(previousCloudPageButton, PreviousCloudPage);
            Remove(nextCloudPageButton, NextCloudPage);
            Remove(lotteryConfigButton, GetLotteryConfig);
            Remove(previousLotteryPageButton, PreviousLotteryPage);
            Remove(nextLotteryPageButton, NextLotteryPage);
        }

        private static void Listen(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button != null) button.onClick.AddListener(action);
        }

        private static void Remove(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button != null) button.onClick.RemoveListener(action);
        }

        private void Initialize() { if (owner != null) owner.Initialize(); }
        private void Collapse() => SetExpanded(false);
        private void Expand() => SetExpanded(true);
        private void ShowEntries() { if (owner != null) owner.ShowOriginalEntries(); }
        private void OpenTasks() { if (owner != null) owner.OpenPanel(PathDataNameClass.TaskUI); }
        private void OpenAchievements() { if (owner != null) owner.OpenPanel(PathDataNameClass.AchievementUI); }
        private void OpenSignin() { if (owner != null) owner.OpenPanel(PathDataNameClass.SigninUI); }
        private void OpenShare() { if (owner != null) owner.OpenPanel(PathDataNameClass.ShareUI); }
        private void OpenRank() { if (owner != null) owner.OpenPanel(PathDataNameClass.RankUI); }
        private void OpenShop() { if (owner != null) owner.OpenIntegralShop(); }
        private void RetryTasks() { if (owner != null) owner.RetryBackendTasks(); }
        private void RetryRewards() { if (owner != null) owner.RetryPendingRewards(); }
        private void RefreshCoupons() { if (owner != null) owner.RefreshCoupons(); }
        private void GetCurrentCoupons() { if (owner != null) owner.GetCurrentCoupons(); }
        private void ClaimCoupons() { if (owner != null) owner.ClaimCoupons(claimTaskIdInput == null ? string.Empty : claimTaskIdInput.text); }
        private void GetCloudDocument() { if (owner != null) owner.GetCloudDocument(); }
        private void PreviousCloudPage() { if (owner != null) owner.PreviousCloudPage(); }
        private void NextCloudPage() { if (owner != null) owner.NextCloudPage(); }
        private void GetLotteryConfig() { if (owner != null) owner.GetLotteryConfig(); }
        private void PreviousLotteryPage() { if (owner != null) owner.PreviousLotteryPage(); }
        private void NextLotteryPage() { if (owner != null) owner.NextLotteryPage(); }

        private void OnDestroy() => UnbindButtons();
    }
}
