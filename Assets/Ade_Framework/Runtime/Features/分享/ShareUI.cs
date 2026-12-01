using Ade_Framework.Integration;
using System;
using System.Collections;
using System.Collections.Generic;
using Ade_Framework;
using Ade_Framework.Jczw;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ShareUI : UIBase
{
    public Button GoBut;
    public Button LingQuBut;
    public Button CloseBut;
    public Transform G;
    public TMP_Text overText;
    public TMP_Text TitleText;
    public TMP_Text ValueText;
    [Tooltip("可选：单独显示成功邀请人数；未绑定时显示在 ValueText 中。")]
    public TMP_Text InviteCountText;

    private readonly List<GameObject> spawnedRewards = new List<GameObject>();
    private readonly Dictionary<int, string> confirmedClaims = new Dictionary<int, string>();
    private AdeDateConfig dateConfig;
    private AdeOperationsState gameDateConfig;
    private AdeSDK sdk;
    private TaskAchievementConfigData currentEvent;
    private Coroutine refreshRoutine;
    private bool initialized;
    private bool isClaiming;
    private bool reloadAfterCurrentLoad;
    private int claimVersion;
    private string displayedPeriod;
    private string statusMessage;
    private bool awaitingPeriodRefresh;

    public override void Init()
    {
        if (initialized)
            return;

        initialized = true;
        base.Init();
        GoBut.onClick.AddListener(HandleGoClicked);
        LingQuBut.onClick.AddListener(HandleClaimClicked);
        CloseBut.onClick.AddListener(Close);

        sdk = AdeSDK.Instance;
        sdk.ShareCompleted += HandleShareCompleted;
        ResolveConfigs();
        overText.gameObject.SetActive(false);
        LingQuBut.gameObject.SetActive(false);
    }

    public override void Open()
    {
        if (!initialized)
            Init();
        gameObject.SetActive(true);
        base.Open();
        statusMessage = null;
        ResolveConfigs();
        if (sdk != null
            && sdk.JczwClientConfig != null
            && sdk.JczwClientConfig.platform == JczwPlatform.Douyin)
        {
            sdk.GetJczwInviteStats(null, null);
            sdk.GetJczwInviteToken(null, null);
        }
        if (gameDateConfig != null && !gameDateConfig.IsLoaded && !gameDateConfig.IsLoading)
            gameDateConfig.LoadConfig();
        string period = ShareRewardRules.GetPeriodKey("Daily", CurrentTime);
        awaitingPeriodRefresh = displayedPeriod != null && displayedPeriod != period;
        displayedPeriod = period;
        ReloadEvents();
        Refresh();
        if (refreshRoutine == null)
            refreshRoutine = StartCoroutine(WatchState());
    }

    public override void Open(object[] data1)
    {
        Open();
    }

    public override void Close()
    {
        // 隐藏交给 UIBase.Close 的收起动画回调，避免打断缩小过程
        base.Close();
    }

    private void OnDisable()
    {
        if (refreshRoutine != null)
            StopCoroutine(refreshRoutine);
        refreshRoutine = null;
        // SDK 持有分享请求；关闭窗口不会丢失稍后到达的成功回调。
    }

    private DateTimeOffset CurrentTime
    {
        get
        {
            DateTimeOffset now;
            return dateConfig != null && dateConfig.TryGetCurrentServerTime(out now)
                ? now : DateTimeOffset.UtcNow;
        }
    }

    private void ResolveConfigs()
    {
        if (dateConfig == null)
        {
            dateConfig = ConfigManager.Instance.GetConfig<AdeDateConfig>(nameof(AdeDateConfig));
            if (dateConfig != null)
            {
                dateConfig.ItemsChanged += HandleItemsChanged;
                dateConfig.LoadFailed += HandleLoadFailed;
            }
        }
        if (gameDateConfig == null)
            gameDateConfig = ConfigManager.Instance.GetConfig<AdeOperationsState>(nameof(AdeOperationsState));
    }

    private IEnumerator WatchState()
    {
        while (gameObject.activeInHierarchy)
        {
            string period = ShareRewardRules.GetPeriodKey("Daily", CurrentTime);
            if (period != displayedPeriod)
            {
                displayedPeriod = period;
                awaitingPeriodRefresh = true;
                ReloadEvents();
            }
            Refresh();
            yield return new WaitForSecondsRealtime(0.5f);
        }
    }

    private bool HasData => dateConfig != null && dateConfig.IsLoaded
        && gameDateConfig != null && gameDateConfig.IsLoaded && !awaitingPeriodRefresh;

    private bool IsDataReady => HasData && !dateConfig.IsLoading && dateConfig.LastLoadError == null;

    private void Refresh()
    {
        if (!initialized || isClaiming)
            return;

        if (!HasData)
        {
            SetCurrentEvent(null);
            overText.gameObject.SetActive(false);
            GoBut.gameObject.SetActive(true);
            GoBut.interactable = false;
            LingQuBut.gameObject.SetActive(false);
            ValueText.text = dateConfig != null && dateConfig.LastLoadError != null
                ? "奖励加载失败，请关闭后重试" : "奖励加载中…";
            return;
        }

        // 在重新拉取清单期间，以已成功的领取响应为准，防止旧响应恢复已领档位。
        foreach (KeyValuePair<int, string> claim in confirmedClaims)
        {
            TaskAchievementConfigData item;
            if (dateConfig.TryGet(claim.Key, out item)
                && claim.Value == ShareRewardRules.GetPeriodKey(item.TaskType, CurrentTime))
                item.IsReceived = true;
        }

        bool allReceived;
        SetCurrentEvent(ShareRewardRules.FindCurrent(dateConfig.Items, SupportsInvites,
            GetTaskProgress, out allReceived));
        overText.gameObject.SetActive(allReceived);
        int progress = GetTaskProgress(currentEvent);
        bool canClaim = ShareRewardRules.CanClaim(currentEvent, progress);
        GoBut.gameObject.SetActive(!canClaim);
        GoBut.interactable = IsDataReady && !sdk.IsSharing && (currentEvent != null || allReceived);
        LingQuBut.gameObject.SetActive(canClaim);
        LingQuBut.interactable = IsDataReady && !sdk.IsSharing && !sdk.IsJczwAchievementClaiming;

        TitleText.text = currentEvent != null && !string.IsNullOrWhiteSpace(currentEvent.Name)
            ? currentEvent.Name : "分享奖励";
        ValueText.text = sdk.IsSharing ? "分享中，请完成分享…"
            : currentEvent != null ? (string.IsNullOrWhiteSpace(currentEvent.Description)
                ? "分享游戏卡片给好友" : currentEvent.Description)
            : allReceived ? "分享游戏卡片给好友" : "暂无分享奖励配置";
        if (!sdk.IsSharing && !string.IsNullOrWhiteSpace(statusMessage))
            ValueText.text = statusMessage;

        string inviteText = !SupportsInvites ? string.Empty : sdk.HasJczwInviteStats
            ? "已成功邀请 " + sdk.JczwSuccessfulInviteCount + " 位新玩家"
            : sdk.LastJczwInviteStatsError != null ? "邀请人数加载失败，请重新打开刷新" : "邀请人数加载中…";
        if (InviteCountText != null)
            InviteCountText.text = inviteText;
        else if (!string.IsNullOrEmpty(inviteText))
            ValueText.text += "\n" + inviteText;
    }

    private void HandleGoClicked()
    {
        Refresh();
        if (isClaiming || !IsDataReady || !GoBut.interactable)
            return;

        statusMessage = null;
        sdk.OnShare();
        // OnShare 也可能同步返回失败，消息由完成回调负责显示。
        if (sdk.IsSharing)
            Refresh();
    }

    private void HandleShareCompleted(bool success, string message)
    {
        statusMessage = message;
        Refresh();
        if (!string.IsNullOrWhiteSpace(message))
        {
            Debug.LogWarning("[ShareUI] " + message, this);
        }
    }

    private void HandleClaimClicked()
    {
        Refresh();
        if (isClaiming || !IsDataReady || sdk.IsSharing || sdk.IsJczwAchievementClaiming
            || currentEvent == null || !ShareRewardRules.CanClaim(
                currentEvent, GetTaskProgress(currentEvent)))
            return;

        TaskAchievementConfigData claimedEvent = currentEvent;
        statusMessage = null;
        string period = ShareRewardRules.GetPeriodKey(claimedEvent.TaskType, CurrentTime);
        int version = ++claimVersion;
        isClaiming = true;
        LingQuBut.interactable = false;
        GoBut.interactable = false;
        sdk.ClaimJczwAchievementTask(claimedEvent.TaskID,
            result => HandleClaimSucceeded(version, claimedEvent, period, result),
            error => HandleClaimFailed(version, error),
            CoinFlyHelper.GetScreenPosition(LingQuBut.transform));
    }

    private bool SupportsInvites => sdk != null && sdk.JczwClientConfig != null
        && sdk.JczwClientConfig.platform == JczwPlatform.Douyin;

    private int GetTaskProgress(TaskAchievementConfigData item)
    {
        if (item == null)
            return 0;
        if (ShareRewardRules.IsInviteTask(item.TaskID))
            return SupportsInvites && sdk.HasJczwInviteStats ? sdk.JczwSuccessfulInviteCount : -1;
        return gameDateConfig == null ? 0 : gameDateConfig.GetShareProgress(item.TaskType);
    }

    private void HandleClaimSucceeded(int version, TaskAchievementConfigData claimedEvent,
        string period, JczwAchievementClaimResult result)
    {
        if (!isClaiming || version != claimVersion)
            return;

        claimedEvent.IsReceived = true;
        statusMessage = null;
        confirmedClaims[claimedEvent.TaskID] = period;
        if (!AdeOperationsServices.Instance.ApplyClaimedAchievementRewards(result))
            Debug.LogError("[ShareUI] 分享奖励已领取，但游戏内奖励发放失败。", this);

        isClaiming = false;
        Refresh();
        ReloadEvents();
    }

    private void HandleClaimFailed(int version, JczwAchievementClaimError error)
    {
        if (!isClaiming || version != claimVersion)
            return;

        isClaiming = false;
        string message = "领取失败，请重试：" + (error == null ? "未知错误" : error.message);
        statusMessage = message;
        Refresh();
        Debug.LogWarning("[ShareUI] " + message, this);
        if (error != null && error.state == JczwAchievementClaimState.TaskUnavailable)
            ReloadEvents();
    }

    private void ReloadEvents()
    {
        if (dateConfig == null)
            return;
        if (dateConfig.IsLoading)
            reloadAfterCurrentLoad = true;
        else
            dateConfig.LoadConfig();
    }

    private void HandleItemsChanged()
    {
        if (reloadAfterCurrentLoad)
        {
            reloadAfterCurrentLoad = false;
            dateConfig.LoadConfig();
        }
        if (!dateConfig.IsLoading)
            awaitingPeriodRefresh = false;
        Refresh();
    }

    private void HandleLoadFailed(JczwApiError error)
    {
        reloadAfterCurrentLoad = false;
        statusMessage = "奖励加载失败，请关闭后重试";
        Refresh();
    }

    private void SetCurrentEvent(TaskAchievementConfigData value)
    {
        if (ReferenceEquals(currentEvent, value))
            return;

        currentEvent = value;
        ClearRewards();
        if (value == null)
            return;

        GameObject prefab = ResourcesManager.Instance.LoadSync<GameObject>(PathDataNameClass.ItemReWard);
        if (prefab == null)
        {
            Debug.LogError("[ShareUI] 找不到 ItemReWard 奖励预制体。", this);
            return;
        }

        HorizontalLayoutGroup layout = G.GetComponent<HorizontalLayoutGroup>();
        if (layout != null)
        {
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
        }
        if (value.RewardID != null)
        {
            for (int index = 0; index < value.RewardID.Length; index++)
            {
                int count = value.RewardCount != null && index < value.RewardCount.Length
                    ? value.RewardCount[index] : 0;
                CreateReward(prefab, value.RewardID[index], count);
            }
        }
        if (value.CreditsUnm > 0)
            CreateReward(prefab, 999999, value.CreditsUnm);
    }

    private void CreateReward(GameObject prefab, int rewardId, int count)
    {
        GameObject reward = Instantiate(prefab, G);
        reward.name = "Reward_" + rewardId;
        ItemReWard view = reward.GetComponent<ItemReWard>();
        if (view == null)
            view = reward.AddComponent<ItemReWard>();
        view.Init(rewardId, count);
        spawnedRewards.Add(reward);
    }

    private void ClearRewards()
    {
        foreach (GameObject reward in spawnedRewards)
        {
            if (reward == null)
                continue;
            reward.SetActive(false);
            Destroy(reward);
        }
        spawnedRewards.Clear();
    }

    private void OnDestroy()
    {
        if (sdk != null)
            sdk.ShareCompleted -= HandleShareCompleted;
        if (dateConfig != null)
        {
            dateConfig.ItemsChanged -= HandleItemsChanged;
            dateConfig.LoadFailed -= HandleLoadFailed;
        }
        if (GoBut != null) GoBut.onClick.RemoveListener(HandleGoClicked);
        if (LingQuBut != null) LingQuBut.onClick.RemoveListener(HandleClaimClicked);
        if (CloseBut != null) CloseBut.onClick.RemoveListener(Close);
    }
}
