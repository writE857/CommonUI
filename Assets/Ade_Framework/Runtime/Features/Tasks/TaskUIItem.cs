using Ade_Framework.Integration;
using System;
using System.Collections.Generic;
using Ade_Framework;
using Ade_Framework.Jczw;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class TaskUIItem : MonoBehaviour
{
    private const int CreditsRewardId = 999999;

    public Image Icon;

    public TextMeshProUGUI NameText;

    public TextMeshProUGUI DescriptionText;
    public TextMeshProUGUI ProgressText;
    public Image ValueImage;

    public RectTransform ReWard;

    public Button GitBut;

    public TextMeshProUGUI ButText;

    public Sprite OnSprite;

    public Sprite OFFSprite;

    /// <summary>Window this row belongs to; the "go" button closes it before routing.</summary>
    public string ownerWindowName = PathDataNameClass.TaskUI;

    private readonly List<GameObject> spawnedRewards = new List<GameObject>();
    private TaskAchievementConfigData itemData;
    private bool isSubscribed;
    private bool isClaiming;

    public int CurrentProgress { get; private set; }
    public bool CanClaim { get; private set; }
    public event Action ClaimSucceeded;

    public void Init(TaskAchievementConfigData data)
    {
        if (data == null)
            return;
        if (ReferenceEquals(itemData, data))
        {
            RefreshProgress();
            return;
        }

        itemData = data;
        isClaiming = false;
        ResolveReferences();
        BindClaimButton();
        LayoutRow();

        if (NameText != null)
            NameText.text = data.Name ?? string.Empty;
        if (DescriptionText != null)
            DescriptionText.text = data.Description ?? string.Empty;

        ClearRewards();
        CreateRewards(data);
        SubscribeToProgressEvents();
        RefreshProgress();
    }

    private void CreateRewards(TaskAchievementConfigData data)
    {
        if (ReWard == null)
            return;

        GameObject rewardPrefab = ResourcesManager.Instance.LoadSync<GameObject>(
            PathDataNameClass.ItemReWard);
        if (rewardPrefab == null)
        {
            Debug.LogError("[TaskUIItem] 找不到奖励预制体 ItemReWard。", this);
            return;
        }

        if (data.RewardID != null)
        {
            for (int index = 0; index < data.RewardID.Length; index++)
            {
                int rewardCount = data.RewardCount != null
                    && index < data.RewardCount.Length
                        ? data.RewardCount[index]
                        : 0;
                CreateReward(rewardPrefab, data.RewardID[index], rewardCount);
            }
        }

        if (data.CreditsUnm > 0)
            CreateReward(rewardPrefab, CreditsRewardId, data.CreditsUnm);
    }

    private void CreateReward(GameObject rewardPrefab, int rewardId, int rewardCount)
    {
        GameObject rewardObject = Instantiate(rewardPrefab, ReWard);
        rewardObject.name = "Reward_" + rewardId;

        Image rewardBox = rewardObject.GetComponent<Image>();
        if (rewardBox != null)
        {
            rewardBox.color = Color.white;
            rewardBox.raycastTarget = false;
        }

        RectTransform rewardRect = rewardObject.transform as RectTransform;
        if (rewardRect != null)
            rewardRect.sizeDelta = new Vector2(74f, 71f);

        ItemReWard rewardView = rewardObject.GetComponent<ItemReWard>();
        if (rewardView == null)
            rewardView = rewardObject.AddComponent<ItemReWard>();

        rewardView.Init(rewardId, rewardCount);
        spawnedRewards.Add(rewardObject);
    }

    private void LayoutRow()
    {
        RectTransform row = transform as RectTransform;
        if (row == null)
            return;

        RectTransform list = row.parent as RectTransform;
        if (list != null && list.rect.width > 240f)
            row.sizeDelta = new Vector2(list.rect.width - 24f, 184f);
        else
            row.sizeDelta = new Vector2(row.sizeDelta.x, 184f);

        VerticalLayoutGroup listLayout = list != null ? list.GetComponent<VerticalLayoutGroup>() : null;
        if (listLayout != null)
        {
            listLayout.spacing = 16f;
            listLayout.childControlHeight = false;
            listLayout.childForceExpandHeight = false;
        }

        float textWidth = Mathf.Max(140f, row.rect.width - 220f);
        bool achievement = itemData != null
            && string.Equals(itemData.TaskType, "achievement", StringComparison.OrdinalIgnoreCase);
        float nameWidth = achievement && ProgressText != null ? Mathf.Max(120f, textWidth - 150f) : textWidth;
        PlaceTopLeft(NameText, new Vector2(24f, -18f), new Vector2(nameWidth, 30f));
        PlaceTopLeft(DescriptionText, new Vector2(24f, -50f), new Vector2(textWidth, 30f));

        if (NameText != null)
        {
            NameText.alignment = TextAlignmentOptions.MidlineLeft;
            NameText.enableWordWrapping = false;
        }
        if (DescriptionText != null)
        {
            DescriptionText.alignment = TextAlignmentOptions.MidlineLeft;
            DescriptionText.enableWordWrapping = false;
            DescriptionText.overflowMode = TextOverflowModes.Ellipsis;
        }

        if (ProgressText != null)
        {
            ProgressText.alignment = achievement
                ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft;
            if (achievement)
            {
                PlaceTopLeft(ProgressText,
                    new Vector2(24f + nameWidth + 8f, -18f), new Vector2(textWidth - nameWidth - 8f, 30f));
            }
        }

        if (ReWard != null)
        {
            ReWard.anchorMin = ReWard.anchorMax = Vector2.zero;
            ReWard.pivot = Vector2.zero;
            ReWard.sizeDelta = new Vector2(Mathf.Max(80f, row.rect.width - 220f), 74f);
            ReWard.anchoredPosition = new Vector2(24f, 8f);

            HorizontalLayoutGroup layout = ReWard.GetComponent<HorizontalLayoutGroup>();
            if (layout != null)
            {
                layout.childAlignment = TextAnchor.MiddleLeft;
                layout.spacing = 8f;
                layout.childControlWidth = false;
                layout.childControlHeight = false;
                layout.childForceExpandWidth = false;
                layout.childForceExpandHeight = false;
            }
        }

        if (GitBut != null)
        {
            RectTransform button = GitBut.transform as RectTransform;
            if (button != null)
            {
                button.anchorMin = button.anchorMax = new Vector2(1f, 0f);
                button.pivot = new Vector2(1f, 0f);
                button.sizeDelta = new Vector2(122f, 60f);
                button.anchoredPosition = new Vector2(-24f, 8f);
            }
        }
    }

    private static void PlaceTopLeft(TMP_Text text, Vector2 position, Vector2 size)
    {
        if (text == null)
            return;

        RectTransform rect = text.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
    }

    public void RefreshProgress()
    {
        if (itemData == null)
            return;

        CurrentProgress = Mathf.Max(
            0,
            AdeOperationsServices.Instance.GetAchievementProgress(itemData.TaskID));
        int target = Mathf.Max(0, itemData.TargetValue);
        int displayed = itemData.IsReceived ? target : Mathf.Min(CurrentProgress, target);
        string progress = displayed + "/" + target;
        bool showProgress = string.Equals(itemData.TaskType, "achievement", StringComparison.OrdinalIgnoreCase);
        if (ProgressText != null)
        {
            ProgressText.gameObject.SetActive(showProgress);
            if (showProgress)
                ProgressText.text = GetPeriodLabel(itemData.TaskType) + "  " + progress;
        }
        else if (showProgress && DescriptionText != null)
            DescriptionText.text = (itemData.Description ?? string.Empty) + "  (" + progress + ")";
        if (ValueImage != null && showProgress)
            ValueImage.fillAmount = target > 0 ? Mathf.Clamp01(displayed / (float)target) : 0f;
        RefreshClaimState();
    }

    private static string GetPeriodLabel(string taskType)
    {
        string type = taskType == null ? string.Empty : taskType.Trim();
        if (string.Equals(type, "Daily", StringComparison.OrdinalIgnoreCase))
            return "每日";
        if (string.Equals(type, "Weekly", StringComparison.OrdinalIgnoreCase))
            return "每周";
        return "累计";
    }

    private void RefreshClaimState()
    {
        int targetProgress = Mathf.Max(0, itemData == null ? 0 : itemData.TargetValue);
        CanClaim = !itemData.IsReceived
            && targetProgress > 0
            && CurrentProgress >= targetProgress;
        bool canInteract = !itemData.IsReceived
            && !isClaiming
            && (CanClaim || TaskAchievementActionRouter.HasAction(itemData.TaskID));

        if (GitBut != null)
        {
            GitBut.interactable = canInteract;

            Image buttonImage = GitBut.targetGraphic as Image;
            if (buttonImage == null)
                buttonImage = GitBut.GetComponent<Image>();

            Sprite stateSprite = canInteract ? OnSprite : OFFSprite;
            if (buttonImage != null && stateSprite != null)
                buttonImage.sprite = stateSprite;
        }

        if (ButText != null)
        {
            ButText.text = itemData.IsReceived
                ? "已领取"
                : isClaiming ? "领取中" : CanClaim ? "可领取"
                : TaskAchievementActionRouter.HasAction(itemData.TaskID) ? "去完成" : "进行中";
        }
    }

    private void BindClaimButton()
    {
        if (GitBut == null)
        {
            Debug.LogWarning("[TaskUIItem] 找不到领取按钮 GitBut。", this);
            return;
        }

        GitBut.onClick.RemoveListener(OnClaimButtonClicked);
        GitBut.onClick.AddListener(OnClaimButtonClicked);
    }

    private void OnClaimButtonClicked()
    {
        if (itemData == null || itemData.IsReceived || isClaiming)
            return;

        if (!CanClaim)
        {
            if (TaskAchievementActionRouter.HasAction(itemData.TaskID))
            {
                GlobalCanvas.Instance.CloseUI(string.IsNullOrEmpty(ownerWindowName)
                    ? PathDataNameClass.TaskUI
                    : ownerWindowName);
                TaskAchievementActionRouter.TryExecute(itemData.TaskID);
            }
            return;
        }

        if (AdeSDK.Instance.IsJczwAchievementClaiming)
        {
            Debug.LogWarning("[TaskUIItem] 当前已有任务领取请求正在进行。", this);
            return;
        }

        isClaiming = true;
        RefreshClaimState();
        AdeSDK.Instance.ClaimJczwAchievementTask(
            itemData.TaskID,
            HandleClaimSucceeded,
            HandleClaimFailed,
            CoinFlyHelper.GetScreenPosition(GitBut != null ? GitBut.transform : transform));
    }

    private void HandleClaimSucceeded(JczwAchievementClaimResult result)
    {
        isClaiming = false;
        itemData.IsReceived = true;

        if (!AdeOperationsServices.Instance.ApplyClaimedAchievementRewards(result))
            Debug.LogError("[TaskUIItem] 任务已领取，但游戏内奖励发放失败。", this);

        RefreshClaimState();
        ClaimSucceeded?.Invoke();
        ReloadTaskConfig();
    }

    private void HandleClaimFailed(JczwAchievementClaimError error)
    {
        isClaiming = false;
        Debug.LogWarning(
            "[TaskUIItem] 任务领取失败，TaskID=" + itemData.TaskID
            + "，状态=" + (error == null ? "未知" : error.state.ToString())
            + "，原因=" + (error == null ? "未知错误" : error.message),
            this);

        if (error != null && error.state == JczwAchievementClaimState.TaskUnavailable)
        {
            ReloadTaskConfig();
            return;
        }

        RefreshProgress();
    }

    private static void ReloadTaskConfig()
    {
        AdeDateConfig config = ConfigManager.Instance.GetConfig<AdeDateConfig>(
            nameof(AdeDateConfig));
        if (config != null)
            config.LoadConfig();
    }

    private void ResolveReferences()
    {
        if (Icon == null)
            Icon = FindComponent<Image>("Icon");
        if (NameText == null)
            NameText = FindComponent<TextMeshProUGUI>("NameText");
        if (DescriptionText == null)
            DescriptionText = FindComponent<TextMeshProUGUI>("DescriptionText");
        if (ProgressText == null)
            ProgressText = FindComponent<TextMeshProUGUI>("ProgressText");
        if (ValueImage == null)
            ValueImage = FindComponent<Image>("ValueImage");
        if (ReWard == null)
            ReWard = FindComponent<RectTransform>("ReWard");
        if (GitBut == null)
            GitBut = FindComponent<Button>("GitBut");
        if (ButText == null)
            ButText = FindComponent<TextMeshProUGUI>("ButText");
    }

    private T FindComponent<T>(string childName) where T : Component
    {
        Transform[] children = GetComponentsInChildren<Transform>(true);
        for (int index = 0; index < children.Length; index++)
        {
            if (children[index].name == childName)
                return children[index].GetComponent<T>();
        }

        return null;
    }

    private void OnEnable()
    {
        SubscribeToProgressEvents();
        if (itemData != null)
            RefreshProgress();
    }

    private void OnDisable()
    {
        UnsubscribeFromProgressEvents();
    }

    private void SubscribeToProgressEvents()
    {
        if (isSubscribed)
            return;

        AdeOperationsServices.Instance.AchievementProgressChanged += RefreshProgress;
        AdeOperationsServices.Instance.AchievementUnlockChanged += RefreshProgress;
        isSubscribed = true;
    }

    private void UnsubscribeFromProgressEvents()
    {
        if (!isSubscribed)
            return;

        isSubscribed = false;
        if (!AdeOperationsServices.TryGetInstance(out AdeOperationsServices gameManager))
            return;

        gameManager.AchievementProgressChanged -= RefreshProgress;
        gameManager.AchievementUnlockChanged -= RefreshProgress;
    }

    private void ClearRewards()
    {
        for (int index = spawnedRewards.Count - 1; index >= 0; index--)
        {
            if (spawnedRewards[index] != null)
                Destroy(spawnedRewards[index]);
        }

        spawnedRewards.Clear();
    }

    private void OnDestroy()
    {
        if (GitBut != null)
            GitBut.onClick.RemoveListener(OnClaimButtonClicked);

        UnsubscribeFromProgressEvents();
    }
}

/// <summary>
/// Provides the display order shared by the task and achievement lists.
/// Claimable entries are shown first and received entries last.
/// </summary>
public static class TaskAchievementSortUtility
{
    public static int CompareConsolidated(TaskAchievementConfigData left, TaskAchievementConfigData right)
    {
        return Compare(left, right);
    }

    public static int GetPriority(TaskAchievementConfigData item)
    {
        if (item == null)
            return int.MaxValue;
        if (item.IsReceived)
            return 2;
        int target = Mathf.Max(0, item.TargetValue);
        if (target > 0
            && AdeOperationsServices.TryGetInstance(out AdeOperationsServices services)
            && services.GetAchievementProgress(item.TaskID) >= target)
            return 0;
        return 1;
    }

    public static int Compare(TaskAchievementConfigData left, TaskAchievementConfigData right)
    {
        int priority = GetPriority(left).CompareTo(GetPriority(right));
        return priority != 0 ? priority
            : (left == null ? int.MaxValue : left.TaskID)
                .CompareTo(right == null ? int.MaxValue : right.TaskID);
    }
}

/// <summary>
/// Routes unfinished task/achievement actions to the existing entry buttons.
/// </summary>
public static class TaskAchievementActionRouter
{
    private enum ActionType
    {
        None,
        Share,
        Sidebar,
        Feed,
        Shortcut,
        IntegralGuide
    }

    public static bool HasAction(int taskId)
    {
        ActionType actionType;
        return TryGetActionType(taskId, out actionType)
            && actionType != ActionType.None;
    }

    /// <summary>
    /// Executes the same action as the corresponding entry button.
    /// </summary>
    public static bool TryExecute(int taskId)
    {
        ActionType actionType;
        if (!TryGetActionType(taskId, out actionType))
            return false;

        switch (actionType)
        {
            case ActionType.Share:
                return ExecuteButton<ShareBut>();
            case ActionType.Sidebar:
                return ExecuteButton<SidebarBut>();
            case ActionType.Feed:
                return ExecuteButton<FeedBut>();
            case ActionType.Shortcut:
                return ExecuteButton<ShortcutBut>();
            case ActionType.IntegralGuide:
                return ExecuteButton<IntegralGuideBut>();
            default:
                return false;
        }
    }

    private static bool TryGetActionType(int taskId, out ActionType actionType)
    {
        switch (taskId)
        {
            case 801001:
                actionType = ActionType.Sidebar;
                return true;
            case 802001:
                actionType = ActionType.Feed;
                return true;
            case 803001:
                actionType = ActionType.Shortcut;
                return true;
            case 804001:
                actionType = ActionType.IntegralGuide;
                return true;
            case 805001:
            case 805002:
            case 805003:
            case 807001:
            case 807002:
            case 807003:
                actionType = ActionType.Share;
                return true;
        }

        actionType = ActionType.None;
        return false;
    }

    private static bool ExecuteButton<T>() where T : MonoBehaviour
    {
        T[] components = UnityEngine.Object.FindObjectsOfType<T>(true);
        for (int index = 0; index < components.Length; index++)
        {
            T component = components[index];
            if (component == null)
                continue;

            Button button = component.GetComponent<Button>();
            if (button == null)
                continue;

            // Invoke the existing button event so platform-specific behavior
            // remains owned by ShareBut/SidebarBut/etc.
            button.onClick.Invoke();
            return true;
        }

        Debug.LogWarning(
            "[TaskAchievementActionRouter] Button component not found: "
            + typeof(T).Name);
        return false;
    }

}
