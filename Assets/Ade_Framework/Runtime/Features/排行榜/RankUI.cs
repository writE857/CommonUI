using Ade_Framework.Integration;
using System;
using System.Collections;
using System.Collections.Generic;
using Ade_Framework;
using Ade_Framework.Jczw;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>抖音每日订单榜界面，使用现有 RankUI / RankItem 预制体。</summary>
public sealed class RankUI : UIBase
{
    [SerializeField] private RankItem rank1;
    [SerializeField] private RankItem rank2;
    [SerializeField] private RankItem rank3;
    [SerializeField] private RankItem self;
    [SerializeField] private RankItem rankItemPrefab;
    [SerializeField] private RectTransform content;
    [SerializeField] private ScrollRect rankScroll;
    [SerializeField] private Button closeBut;
    [SerializeField] private Button previousRankingBut;
    [SerializeField] private Toggle dayRankToggle;
    [SerializeField] private GameObject previousRankingPanel;
    [SerializeField] private Image previousRankingIcon;
    [SerializeField] private TMP_Text previousRankText;
    [SerializeField] private TMP_Text previousRewardText;
    [SerializeField] private Button previousRewardButton;
    [SerializeField, Range(1, 39)] private int pageSize = 20;
    [SerializeField] private UnityEvent previousRankingRequested = new UnityEvent();

    private readonly RankPageState state = new RankPageState();
    private readonly List<RankItem> rows = new List<RankItem>();
    private TMP_Text statusText;
    private Button statusButton;
    private Coroutine requestTimeout;
    private bool initialized;
    private bool isOpen;
    private bool pageFailed;
    private AdeDateConfig achievementConfig;
    private RankAvatarLoader previousAvatarLoader;
    private TaskAchievementConfigData previousRewardTask;
    private int previousRankRequestVersion;
    private int previousRank;
    private bool previousRankLoaded;
    private bool previousRankFailed;
    private bool previousRankPreview;
    private bool previousRewardPreview;
    private bool previousRewardClaiming;

    public override void Init()
    {
        if (initialized)
            return;
        base.Init();
        ResolveReferences();
        foreach (Button button in GetComponentsInChildren<Button>(true))
            UIButtonBounce.Attach(button);
        AddClickEvent(closeBut, Close);
        AddClickEvent(previousRankingBut, OpenPreviousRanking);
        AddClickEvent(previousRewardButton, ClaimPreviousRankingReward);
        AddClickEvent(dayRankToggle, selected => { if (selected && isOpen) RefreshBoard(); });
        rankScroll.onValueChanged.AddListener(OnScroll);
        previousRankingPanel.SetActive(false);
        Image backdrop = previousRankingPanel.GetComponent<Image>();
        if (backdrop != null)
        {
            Button backdropButton = previousRankingPanel.GetComponent<Button>();
            if (backdropButton == null)
                backdropButton = previousRankingPanel.AddComponent<Button>();
            backdropButton.transition = Selectable.Transition.None;
            backdropButton.targetGraphic = backdrop;
            AddClickEvent(backdropButton, ClosePreviousRanking);
        }
        previousAvatarLoader = previousRankingPanel.GetComponent<RankAvatarLoader>();
        if (previousAvatarLoader == null)
            previousAvatarLoader = previousRankingPanel.AddComponent<RankAvatarLoader>();
        PreparePreviousRankingText();
        CreateStatusButton();
        initialized = true;
    }

    public override void Open()
    {
        Init();
        gameObject.SetActive(true);
        base.Open();
        isOpen = true;
        RefreshBoard();
    }

    public override void Open(object[] data1)
    {
        Open();
    }

    public override void Close()
    {
        isOpen = false;
        CancelRequest();
        ClosePreviousRanking();
        // 隐藏交给 UIBase.Close 的收起动画回调，避免打断缩小过程
        base.Close();
    }

    private void OnDisable()
    {
        isOpen = false;
        CancelRequest();
        ClosePreviousRanking();
    }

    public void RefreshRank()
    {
        if (isOpen)
            RefreshBoard();
    }

    private void RefreshBoard()
    {
        CancelRequest();
        state.Reset("day");
        pageFailed = false;
        dayRankToggle.SetIsOnWithoutNotify(true);

        EnsureAchievementConfig();
        LoadAchievementConfig();

        foreach (RankItem row in rows)
            row.gameObject.SetActive(false);
        rank1.BindEmpty();
        rank2.BindEmpty();
        rank3.BindEmpty();
        self.BindSelf(null, null, 0, string.Empty, AdeSDK.Instance.LeaderboardSelfNickname);
        rankScroll.StopMovement();
        content.anchoredPosition = Vector2.zero;
        rankScroll.verticalNormalizedPosition = 1f;
#if Ade_TT
        if (AdeOperationsServices.TryGetInstance(out AdeOperationsServices manager))
            manager.SubmitDailyOrderLeaderboardScore();
#endif
        RequestNextPage();
    }

    private void RequestNextPage()
    {
        if (!isOpen)
            return;
        int token = state.BeginRequest();
        if (token == 0)
            return;

        pageFailed = false;
        SetStatus("正在加载…", false);
        requestTimeout = StartCoroutine(WaitForRequest(token));
#if Ade_TT
        try
        {
            AdeSDK.Instance.RequestCustomLeaderboard(state.RankType, state.NextPage,
                Mathf.Clamp(pageSize, 1, 39),
                page => ReceivePage(token, page),
                error => FailPage(token, error));
        }
        catch (Exception exception)
        {
            FailPage(token, exception.Message);
        }
#else
        FailPage(token, "排行榜需在抖音小游戏中运行。");
#endif
    }

    private void ReceivePage(int token, DouyinRankPage page)
    {
#if UNITY_EDITOR
        if (state.Items.Count == 0 && page != null && page.items.Count == 0)
        {
            page = CreateEditorPreviewPage(state.RankType);
            page.pageNum = state.NextPage;
        }
#endif
        if (this == null || !isOpen || !state.TryApply(token, page))
            return;
        StopRequestTimeout();
        BindPodium(rank1, 0);
        BindPodium(rank2, 1);
        BindPodium(rank3, 2);

        for (int i = 0; i < state.Items.Count; i++)
        {
            RankItem row;
            if (i < rows.Count)
                row = rows[i];
            else
            {
                row = Instantiate(rankItemPrefab, content, false);
                row.name = "RankItem_" + i;
                foreach (Button button in row.GetComponentsInChildren<Button>(true))
                    UIButtonBounce.Attach(button);
                rows.Add(row);
            }
            row.gameObject.SetActive(true);
            row.transform.SetSiblingIndex(i);
            row.Bind(state.Items[i], state.Suffix, ReferenceEquals(state.Items[i], state.SelfItem));
            BindRankAward(row, state.Items[i].rank);
        }
        self.BindSelf(state.SelfItem, state.SelfUserInfo, state.SelfRank, state.Suffix,
            AdeSDK.Instance.LeaderboardSelfNickname);
        BindRankAward(self, state.SelfRank > 0 ? state.SelfRank
            : state.SelfItem == null ? 0 : state.SelfItem.rank);
        BindPreviousRankingAvatar();

        SetStatus(state.Items.Count == 0 ? "暂无排名，点击刷新"
            : state.HasMore ? "点击加载更多" : "已显示全部排名",
            state.Items.Count == 0 || state.HasMore);
    }

    private void BindPodium(RankItem view, int index)
    {
        if (index < state.Items.Count)
        {
            view.Bind(state.Items[index], state.Suffix);
            BindRankAward(view, state.Items[index].rank);
        }
        else
            view.BindEmpty();
    }

    private void RefreshRankAwards()
    {
        BindPodium(rank1, 0);
        BindPodium(rank2, 1);
        BindPodium(rank3, 2);

        for (int index = 0; index < state.Items.Count && index < rows.Count; index++)
            BindRankAward(rows[index], state.Items[index].rank);

        int selfRank = state.SelfRank > 0 ? state.SelfRank
            : state.SelfItem == null ? 0 : state.SelfItem.rank;
        BindRankAward(self, selfRank);
    }

    private void BindRankAward(RankItem view, int rank)
    {
        if (view == null)
            return;

        TaskAchievementConfigData task = FindRankingRewardTask(rank);
        int rewardId;
        int rewardCount;
        GetPrimaryReward(task, out rewardId, out rewardCount);

        Sprite rewardSprite = null;
        AdeOperationsServices manager;
        if (rewardCount > 0 && rewardId > 0 && AdeOperationsServices.TryGetInstance(out manager))
            rewardSprite = manager.GetRewardSprite(rewardId);

        view.SetAward(rewardSprite, rewardCount);
    }

    private void FailPage(int token, string error)
    {
#if UNITY_EDITOR
        if (this == null || !isOpen)
            return;

        if (state.Items.Count == 0)
        {
            DouyinRankPage previewPage = CreateEditorPreviewPage(state.RankType);
            previewPage.pageNum = state.NextPage;
            ReceivePage(token, previewPage);
            if (!state.IsLoading && state.Items.Count > 0)
            {
                pageFailed = true;
                Debug.LogWarning("[Leaderboard][UI] 读取失败，编辑器显示示例数据：" + error);
                SetStatus("加载失败，点击重试", true);
                return;
            }
        }
#endif
        if (this == null || !isOpen || !state.TryFail(token))
            return;
        StopRequestTimeout();
        pageFailed = true;
        Debug.LogWarning("[Leaderboard][UI] 读取失败：" + error);
        SetStatus("加载失败，点击重试", true);
    }

#if UNITY_EDITOR
    private static DouyinRankPage CreateEditorPreviewPage(string rankType)
    {
        var page = new DouyinRankPage
        {
            rankType = rankType,
            pageSize = 20,
            totalNum = 6,
            suffix = "次"
        };

        DouyinRankItem[] previewItems =
        {
            new DouyinRankItem { rank = 1, nickname = "池塘达人", value = "1280", openId = "preview-1" },
            new DouyinRankItem { rank = 2, nickname = "摸鱼高手", value = "1120", openId = "preview-2" },
            new DouyinRankItem { rank = 3, nickname = "小鱼同学", value = "960", openId = "preview-3" },
            new DouyinRankItem { rank = 4, nickname = "荷叶边", value = "820", openId = "preview-4" },
            new DouyinRankItem { rank = 5, nickname = "钓鱼日记", value = "740", openId = "preview-5" },
            new DouyinRankItem { rank = 6, nickname = "本机预览", value = "620", openId = "preview-self" }
        };

        page.items.AddRange(previewItems);
        page.selfItem = previewItems[previewItems.Length - 1];
        page.selfRank = page.selfItem.rank;
        page.hasSelfRank = true;
        page.selfUserInfo = new DouyinRankUser
        {
            nickname = page.selfItem.nickname,
            openId = page.selfItem.openId
        };
        return page;
    }
#endif

    private IEnumerator WaitForRequest(int token)
    {
        yield return new WaitForSecondsRealtime(15f);
        requestTimeout = null;
        FailPage(token, "请求超时");
    }

    private void OnScroll(Vector2 position)
    {
        if (!isOpen || pageFailed || state.IsLoading || !state.HasMore)
            return;
        // 短列表通过底部按钮加载，避免布局刷新被当作用户滚到底部。
        if (position.y <= 0.08f && content.rect.height > rankScroll.viewport.rect.height + 1f)
            RequestNextPage();
    }

    private void OnStatusClicked()
    {
        if (!isOpen || state.IsLoading)
            return;

        if (pageFailed && !state.HasMore)
        {
            RefreshRank();
            return;
        }

        if (!state.HasMore && state.Items.Count == 0)
            RefreshRank();
        else
            RequestNextPage();
    }

    public void OpenPreviousRanking()
    {
        if (previousRankingPanel == null)
            return;

        previousRankingPanel.SetActive(true);
        previousRankingPanel.transform.SetAsLastSibling();
        previousRankRequestVersion++;
        previousRank = 0;
        previousRankLoaded = false;
        previousRankFailed = false;
        previousRankPreview = false;
        previousRewardPreview = false;
        previousRewardTask = null;
        previousRewardClaiming = false;
        previousRankText.text = "排名：加载中";
        previousRewardText.gameObject.SetActive(true);
        previousRewardText.text = "正在加载奖励";
        previousRewardButton.gameObject.SetActive(false);
        BindPreviousRankingAvatar();
        EnsureAchievementConfig();
        LoadAchievementConfig();
        RequestPreviousRankingRank(previousRankRequestVersion);

        if (previousRankingRequested.GetPersistentEventCount() > 0)
            previousRankingRequested.Invoke();
    }

    private void RequestPreviousRankingRank(int requestVersion)
    {
        string boardCode = AdeSDK.Instance.DouyinLeaderboardConfig == null
            ? string.Empty
            : AdeSDK.Instance.DouyinLeaderboardConfig.backendBoardCode;
        if (!string.IsNullOrWhiteSpace(boardCode))
        {
            FetchPreviousRankingRank(boardCode, requestVersion);
            return;
        }

        AdeSDK.Instance.FetchLeaderboardConfigs(
            configs =>
            {
                if (!IsPreviousRankingRequestCurrent(requestVersion))
                    return;

                string dailyBoardCode = FindSingleDailyBoardCode(configs);
                if (string.IsNullOrEmpty(dailyBoardCode))
                {
#if UNITY_EDITOR
                    ApplyEditorPreviousRankingPreview(requestVersion, "未配置唯一的日榜 board_code");
                    return;
#else
                    previousRankFailed = true;
                    previousRankText.text = "排名：未配置";
                    RefreshPreviousRankingReward();
                    Debug.LogWarning("[Leaderboard][UI] 未配置唯一的日榜 board_code。");
#endif
                    return;
                }
                FetchPreviousRankingRank(dailyBoardCode, requestVersion);
            },
            error =>
            {
                if (!IsPreviousRankingRequestCurrent(requestVersion))
                    return;
#if UNITY_EDITOR
                ApplyEditorPreviousRankingPreview(requestVersion,
                    "读取排行榜配置失败：" + (error == null ? "未知错误" : error.ToString()));
#else
                previousRankFailed = true;
                previousRankText.text = "排名：获取失败";
                RefreshPreviousRankingReward();
                Debug.LogWarning("[Leaderboard][UI] 读取排行榜配置失败："
                    + (error == null ? "未知错误" : error.ToString()));
#endif
            });
    }

    private void FetchPreviousRankingRank(string boardCode, int requestVersion)
    {
        AdeSDK.Instance.GetPreviousLeaderboardRank(
            boardCode,
            data =>
            {
                if (!IsPreviousRankingRequestCurrent(requestVersion))
                    return;
#if UNITY_EDITOR
                if (data == null || data.rank <= 0)
                {
                    ApplyEditorPreviousRankingPreview(requestVersion, "没有可用的上期名次");
                    return;
                }
#endif
                previousRank = data == null ? 0 : Mathf.Max(0, data.rank);
                previousRankLoaded = true;
                previousRankFailed = false;
                previousRankPreview = false;
                previousRankText.text = previousRank > 0
                    ? "排名：" + previousRank
                    : "排名：暂无";
                BindPreviousRankingAvatar();
                RefreshPreviousRankingReward();
            },
            error =>
            {
                if (!IsPreviousRankingRequestCurrent(requestVersion))
                    return;
#if UNITY_EDITOR
                ApplyEditorPreviousRankingPreview(requestVersion,
                    "读取上期名次失败：" + (error == null ? "未知错误" : error.ToString()));
#else
                previousRankFailed = true;
                previousRankText.text = "排名：获取失败";
                RefreshPreviousRankingReward();
                Debug.LogWarning("[Leaderboard][UI] 读取上期名次失败："
                    + (error == null ? "未知错误" : error.ToString()));
#endif
            });
    }

#if UNITY_EDITOR
    private void ApplyEditorPreviousRankingPreview(int requestVersion, string reason)
    {
        if (!IsPreviousRankingRequestCurrent(requestVersion))
            return;

        previousRank = 12;
        previousRankLoaded = true;
        previousRankFailed = false;
        previousRankPreview = true;
        previousRewardPreview = true;
        previousRewardTask = null;
        previousRankText.text = "排名：12（示例）";
        BindPreviousRankingAvatar();
        RefreshPreviousRankingReward();
        Debug.LogWarning("[Leaderboard][UI] 编辑器显示上期排行示例数据：" + reason);
    }
#endif

    private void EnsureAchievementConfig()
    {
        if (achievementConfig != null)
            return;

        achievementConfig = ConfigManager.Instance.GetConfig<AdeDateConfig>(nameof(AdeDateConfig));
        if (achievementConfig == null)
            return;

        achievementConfig.ItemsChanged += OnAchievementItemsChanged;
        achievementConfig.LoadFailed += OnAchievementConfigLoadFailed;
    }

    private void LoadAchievementConfig()
    {
        if (achievementConfig == null)
        {
#if UNITY_EDITOR
            previousRewardPreview = true;
            RefreshPreviousRankingReward();
#else
            previousRewardText.text = "任务配置不可用";
#endif
            return;
        }

        if (achievementConfig.IsLoaded)
        {
#if UNITY_EDITOR
            if (!previousRankPreview)
                previousRewardPreview = false;
#endif
            RefreshPreviousRankingReward();
        }
        if (!achievementConfig.IsLoading)
            achievementConfig.LoadConfig();
    }

    private void OnAchievementItemsChanged()
    {
        if (isOpen)
            RefreshRankAwards();
#if UNITY_EDITOR
        if (!previousRankPreview)
            previousRewardPreview = false;
#endif
        if (previousRankingPanel.activeSelf)
            RefreshPreviousRankingReward();
    }

    private void OnAchievementConfigLoadFailed(JczwApiError error)
    {
        if (!previousRankingPanel.activeSelf || achievementConfig.IsLoaded)
            return;

#if UNITY_EDITOR
        previousRewardPreview = true;
        RefreshPreviousRankingReward();
#else
        previousRewardText.gameObject.SetActive(true);
        previousRewardText.text = "任务奖励获取失败";
        previousRewardButton.gameObject.SetActive(false);
#endif
        RefreshRankAwards();
        Debug.LogWarning("[Leaderboard][UI] 读取任务奖励失败："
            + (error == null ? "未知错误" : error.ToString()));
    }

    private void RefreshPreviousRankingReward()
    {
        if (previousRankingPanel == null || !previousRankingPanel.activeSelf)
            return;

#if UNITY_EDITOR
        if (previousRewardPreview)
        {
            previousRewardText.gameObject.SetActive(true);
            previousRewardText.text = "示例奖励：兑换券×1";
            previousRewardButton.gameObject.SetActive(false);
            return;
        }
#endif

        if (!previousRankLoaded || previousRank <= 0)
        {
            previousRewardText.gameObject.SetActive(true);
            previousRewardText.text = previousRankLoaded
                ? "暂无可领奖励"
                : previousRankFailed ? "无法获取上期排名" : "正在加载奖励";
            previousRewardButton.gameObject.SetActive(false);
            return;
        }

        if (achievementConfig == null)
        {
            previousRewardText.gameObject.SetActive(true);
            previousRewardText.text = "任务配置不可用";
            previousRewardButton.gameObject.SetActive(false);
            return;
        }

        if (!achievementConfig.IsLoaded)
        {
            previousRewardText.gameObject.SetActive(true);
            previousRewardText.text = achievementConfig.LastLoadError != null
                ? "任务奖励获取失败"
                : "正在加载奖励";
            previousRewardButton.gameObject.SetActive(false);
            return;
        }

        previousRewardTask = FindRankingRewardTask(previousRank);
        if (previousRewardTask == null)
        {
#if UNITY_EDITOR
            previousRewardPreview = true;
            RefreshPreviousRankingReward();
            return;
#else
            previousRewardText.gameObject.SetActive(false);
            previousRewardButton.gameObject.SetActive(false);
            return;
#endif
        }

        previousRewardText.gameObject.SetActive(true);
        previousRewardText.text = FormatTaskReward(previousRewardTask);
        previousRewardButton.gameObject.SetActive(true);
        bool canClaim = previousRank <= previousRewardTask.TargetValue
            && !previousRewardTask.IsReceived
            && !previousRewardClaiming;
        previousRewardButton.interactable = canClaim;
        TMP_Text buttonText = previousRewardButton.GetComponentInChildren<TMP_Text>(true);
        if (buttonText != null)
            buttonText.text = canClaim
                ? "领取"
                : previousRewardClaiming ? "请稍后"
                : previousRewardTask.IsReceived ? "已领取" : "未达成";
    }

    private TaskAchievementConfigData FindRankingRewardTask(int rank)
    {
        if (rank <= 0 || achievementConfig == null || !achievementConfig.IsLoaded)
            return null;

        TaskAchievementConfigData bestTask = null;
        foreach (TaskAchievementConfigData task in achievementConfig.Items)
        {
            if (!IsPreviousRankingTask(task) || task.TargetValue < rank)
                continue;
            if (bestTask == null || task.TargetValue < bestTask.TargetValue
                || (task.TargetValue == bestTask.TargetValue && task.TaskID < bestTask.TaskID))
                bestTask = task;
        }
        return bestTask;
    }

    private static bool IsPreviousRankingTask(TaskAchievementConfigData task)
    {
        return task != null
            && task.TaskID >= 900001 && task.TaskID <= 900999
            && string.Equals(task.TaskType, "Daily", StringComparison.OrdinalIgnoreCase);
    }

    private static void GetPrimaryReward(
        TaskAchievementConfigData task,
        out int rewardId,
        out int rewardCount)
    {
        rewardId = 0;
        rewardCount = 0;
        if (task == null)
            return;

        // CreditsUnm 是平台兑换券，UIDataInfo 中用 999999 配置对应图标。
        if (task.CreditsUnm > 0)
        {
            rewardId = 999999;
            rewardCount = task.CreditsUnm;
            return;
        }

        if (task.RewardID == null)
            return;

        for (int index = 0; index < task.RewardID.Length; index++)
        {
            int count = task.RewardCount != null && index < task.RewardCount.Length
                ? task.RewardCount[index]
                : 0;
            if (task.RewardID[index] <= 0 || count <= 0)
                continue;

            rewardId = task.RewardID[index];
            rewardCount = count;
            return;
        }
    }

    private static string FormatTaskReward(TaskAchievementConfigData task)
    {
        var rewards = new List<string>();
        if (task.RewardID != null)
        {
            for (int index = 0; index < task.RewardID.Length; index++)
            {
                int count = task.RewardCount != null && index < task.RewardCount.Length
                    ? task.RewardCount[index]
                    : 0;
                if (count > 0)
                    rewards.Add(GetRewardName(task.RewardID[index]) + "×" + count);
            }
        }
        if (task.CreditsUnm > 0)
            rewards.Add("兑换券×" + task.CreditsUnm);
        return rewards.Count == 0 ? "暂无奖励" : string.Join("、", rewards);
    }

    private static string GetRewardName(int rewardId)
    {
        switch (rewardId)
        {
            case 900000001:
            case 101:
                return "金币";
            case 900000002:
                return "奖杯";
            case 999999:
                return "兑换券";
            default:
                return "道具" + rewardId;
        }
    }

    private void ClaimPreviousRankingReward()
    {
        TaskAchievementConfigData task = previousRewardTask;
        if (task == null || previousRank <= 0 || previousRank > task.TargetValue
            || task.IsReceived || previousRewardClaiming
            || FindRankingRewardTask(previousRank) == null
            || FindRankingRewardTask(previousRank).TaskID != task.TaskID)
            return;

        if (AdeSDK.Instance.IsJczwAchievementClaiming)
        {
            if (AdeOperationsServices.TryGetInstance(out AdeOperationsServices manager))
                manager.SetHint("当前有奖励正在领取，请稍后再试");
            return;
        }

        previousRewardClaiming = true;
        RefreshPreviousRankingReward();
        AdeSDK.Instance.ClaimJczwAchievementTask(
            task.TaskID,
            result => HandlePreviousRewardClaimSucceeded(task, result),
            HandlePreviousRewardClaimFailed,
            CoinFlyHelper.GetScreenPosition(previousRewardButton.transform));
    }

    private void HandlePreviousRewardClaimSucceeded(
        TaskAchievementConfigData task,
        JczwAchievementClaimResult result)
    {
        previousRewardClaiming = false;
        if (task == null || result == null || result.Event == null || result.Event.TaskID != task.TaskID)
        {
            Debug.LogError("[Leaderboard][UI] 领奖返回结果与任务不匹配。");
            RefreshPreviousRankingReward();
            return;
        }

        task.IsReceived = true;
        TaskAchievementConfigData refreshedTask;
        if (achievementConfig != null && achievementConfig.TryGet(task.TaskID, out refreshedTask))
            refreshedTask.IsReceived = true;
        if (AdeOperationsServices.TryGetInstance(out AdeOperationsServices manager)
            && !manager.ApplyClaimedAchievementRewards(result))
            Debug.LogError("[Leaderboard][UI] 任务已领取，但游戏内奖励发放失败。");

        RefreshPreviousRankingReward();
        if (achievementConfig != null && !achievementConfig.IsLoading)
            achievementConfig.LoadConfig();
    }

    private void HandlePreviousRewardClaimFailed(JczwAchievementClaimError error)
    {
        previousRewardClaiming = false;
        RefreshPreviousRankingReward();
        Debug.LogWarning("[Leaderboard][UI] 领取上期排名奖励失败："
            + (error == null ? "未知错误" : error.message));
        if (error != null && error.state == JczwAchievementClaimState.TaskUnavailable
            && achievementConfig != null && !achievementConfig.IsLoading)
            achievementConfig.LoadConfig();
    }

    private void BindPreviousRankingAvatar()
    {
        if (previousAvatarLoader == null || previousRankingIcon == null)
            return;

        string avatar = state.SelfItem == null ? null : state.SelfItem.userImg;
        if (string.IsNullOrWhiteSpace(avatar) && state.SelfUserInfo != null)
            avatar = state.SelfUserInfo.userImg;
        previousAvatarLoader.SetAvatar(previousRankingIcon, avatar);
    }

    private void PreparePreviousRankingText()
    {
        previousRankText.richText = false;
        previousRankText.parseCtrlCharacters = false;
        previousRankText.enableWordWrapping = false;
        previousRankText.overflowMode = TextOverflowModes.Ellipsis;
        previousRewardText.richText = false;
        previousRewardText.parseCtrlCharacters = false;
        previousRewardText.enableWordWrapping = false;
        previousRewardText.overflowMode = TextOverflowModes.Ellipsis;
    }

    private void ClosePreviousRanking()
    {
        previousRankRequestVersion++;
        previousRankPreview = false;
        previousRewardPreview = false;
        if (previousRankingPanel != null)
            previousRankingPanel.SetActive(false);
    }

    private bool IsPreviousRankingRequestCurrent(int requestVersion)
    {
        return requestVersion == previousRankRequestVersion
            && isOpen
            && previousRankingPanel != null
            && previousRankingPanel.activeSelf;
    }

    private static string FindSingleDailyBoardCode(JczwLeaderboardConfigData[] configs)
    {
        string boardCode = null;
        if (configs == null)
            return null;
        foreach (JczwLeaderboardConfigData config in configs)
        {
            if (config == null || !string.Equals(config.period_type, "DAY", StringComparison.OrdinalIgnoreCase)
                || string.IsNullOrWhiteSpace(config.board_code))
                continue;
            if (boardCode != null)
                return null;
            boardCode = config.board_code;
        }
        return boardCode;
    }

    private void SetStatus(string message, bool clickable)
    {
        statusText.text = message;
        statusButton.interactable = clickable;
        statusText.transform.SetAsLastSibling();
        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
    }

    private void CreateStatusButton()
    {
        // 复用现有文字的字体和颜色，保留用户搭好的界面样式。
        TMP_Text source = self.transform.Find("ValueText").GetComponent<TMP_Text>();
        statusText = Instantiate(source, content, false);
        statusText.name = "RankStatus";
        RectTransform rect = statusText.rectTransform;
        rect.sizeDelta = new Vector2(rect.sizeDelta.x, 110f);
        statusText.richText = false;
        statusText.enableWordWrapping = false;
        statusText.alignment = TextAlignmentOptions.Center;
        statusText.overflowMode = TextOverflowModes.Ellipsis;
        statusText.raycastTarget = true;
        statusButton = statusText.gameObject.AddComponent<Button>();
        statusButton.targetGraphic = statusText;
        UIButtonBounce.Attach(statusButton);
        AddClickEvent(statusButton, OnStatusClicked);
    }

    private void CancelRequest()
    {
        state.Cancel();
        StopRequestTimeout();
    }

    private void StopRequestTimeout()
    {
        if (requestTimeout == null)
            return;
        StopCoroutine(requestTimeout);
        requestTimeout = null;
    }

    private void ResolveReferences()
    {
        if (rank1 == null) rank1 = GetRankItem("Rank1");
        if (rank2 == null) rank2 = GetRankItem("Rank2");
        if (rank3 == null) rank3 = GetRankItem("Rank3");
        if (self == null) self = GetRankItem("DownG/Self");
        if (content == null) content = (RectTransform)transform.Find("RankG/Viewport/Content");
        if (rankScroll == null) rankScroll = transform.Find("RankG").GetComponent<ScrollRect>();
        if (closeBut == null) closeBut = transform.Find("CloseBut").GetComponent<Button>();
        if (previousRankingBut == null) previousRankingBut = transform.Find("DownG/PreviousRankingBut").GetComponent<Button>();
        if (dayRankToggle == null) dayRankToggle = transform.Find("DownG/DayRankToggle").GetComponent<Toggle>();
        if (previousRankingPanel == null) previousRankingPanel = transform.Find("PreviousRanking").gameObject;
        if (previousRankingIcon == null) previousRankingIcon = transform.Find("PreviousRanking/Image/Icon").GetComponent<Image>();
        if (previousRankText == null) previousRankText = transform.Find("PreviousRanking/Image/RankText").GetComponent<TMP_Text>();
        if (previousRewardText == null) previousRewardText = transform.Find("PreviousRanking/Image/RewardText").GetComponent<TMP_Text>();
        if (previousRewardButton == null) previousRewardButton = transform.Find("PreviousRanking/Image/Button").GetComponent<Button>();
        if (rankItemPrefab == null)
            rankItemPrefab = ResourcesManager.Instance.LoadSync<GameObject>(PathDataNameClass.RankItem).GetComponent<RankItem>();
    }

    private void OnDestroy()
    {
        if (achievementConfig == null)
            return;
        achievementConfig.ItemsChanged -= OnAchievementItemsChanged;
        achievementConfig.LoadFailed -= OnAchievementConfigLoadFailed;
    }

    private RankItem GetRankItem(string path)
    {
        GameObject node = transform.Find(path).gameObject;
        return node.GetComponent<RankItem>() ?? node.AddComponent<RankItem>();
    }
}
