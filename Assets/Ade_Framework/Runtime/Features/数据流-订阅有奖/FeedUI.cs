using Ade_Framework.Integration;
using Ade_Framework;
using Ade_Framework.Jczw;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class FeedUI : MonoBehaviour
{
    private const int FeedTaskId = 802001;
    private const int CreditsRewardId = 999999;

    public Button GoBut;
    public Button LinQuBut;
    public Button ClockBut;
    public Transform G;

    private readonly List<GameObject> spawnedRewards = new List<GameObject>();
    private AdeDateConfig dateConfig;
    private TaskAchievementConfigData eventData;
    private bool initialized;
    private bool isClaiming;
    private bool isSubscribed;

    // Start is called before the first frame update
    void Start()
    {
#if Ade_TT
        initialized = true;
        EnsureDateConfig();
        GoBut.gameObject.SetActive(true);
        LinQuBut.gameObject.SetActive(false);
        ClockBut.onClick.AddListener(HandleCloseClicked);

        GoBut.onClick.AddListener(HandleGoClicked);

        LinQuBut.onClick.AddListener(OnLinQuBut);
        RequestConfigIfNeeded();
        RefreshSubscriptionStatus();
#else
        gameObject.SetActive(false);
#endif
    }

    public void OnLinQuBut() 
    {
#if Ade_TT
        if (isClaiming || !isSubscribed || eventData == null || eventData.IsReceived)
            return;

        if (AdeSDK.Instance.IsJczwAchievementClaiming)
        {
            Debug.LogWarning("[FeedUI] 当前已有任务领取请求正在进行。", this);
            return;
        }

        isClaiming = true;
        RefreshButtons();
        AdeSDK.Instance.ClaimJczwAchievementTask(
            FeedTaskId,
            HandleClaimSucceeded,
            HandleClaimFailed,
            CoinFlyHelper.GetScreenPosition(LinQuBut != null ? LinQuBut.transform : transform));
#endif
    }
    public void Show()
    {
#if Ade_TT
        gameObject.SetActive(true);
        PlayShowAnim();
        EnsureDateConfig();
        RequestConfigIfNeeded();
        RefreshSubscriptionStatus();
#endif
    }

#if Ade_TT
    private void HandleCloseClicked()
    {
        HideWithAnim();
    }

    private void HandleGoClicked()
    {
        if (isClaiming || AdeSDK.Instance.IsJczwAchievementClaiming)
            return;

        GoBut.interactable = false;
        AdeSDK.Instance.RequestFeedSubscribe(
            () =>
            {
                isSubscribed = true;
                AdeSDK.Instance.IsFeedSubscribe = true;
                AdeOperationsServices.Instance.NotifyExternalAchievementProgressChanged();
                RefreshEventData();
                RefreshButtons();
            },
            message =>
            {
                Debug.LogWarning("[FeedUI] 推荐流订阅失败：" + message, this);
                RefreshSubscriptionStatus();
            });
    }

    private void RefreshSubscriptionStatus()
    {
        AdeSDK.Instance.CheckFeedSubscribeStatus(HandleSubscriptionStatus);
        RefreshEventData();
        RefreshButtons();
    }

    private void HandleSubscriptionStatus(bool subscribed)
    {
        isSubscribed = subscribed;
        RefreshEventData();
        RefreshButtons();
        AdeOperationsServices.Instance.NotifyExternalAchievementProgressChanged();
    }

    private void RefreshEventData()
    {
        EnsureDateConfig();
        if (dateConfig == null || !dateConfig.IsLoaded)
        {
            eventData = null;
            ClearRewards();
            return;
        }

        TaskAchievementConfigData nextEvent;
        if (!dateConfig.TryGet(FeedTaskId, out nextEvent) || nextEvent == null)
        {
            eventData = null;
            ClearRewards();
            return;
        }

        if (!ReferenceEquals(eventData, nextEvent))
        {
            eventData = nextEvent;
            BuildRewards(eventData);
        }

        if (eventData.IsReceived)
        {
            HideWithAnim();
            FeedBut.Instance?.Close();
        }
    }

    private void RefreshButtons()
    {
        if (!initialized || GoBut == null || LinQuBut == null)
            return;

        bool canClaim = isSubscribed && eventData != null && !eventData.IsReceived;
        GoBut.gameObject.SetActive(!canClaim);
        LinQuBut.gameObject.SetActive(canClaim);
        GoBut.interactable = !isClaiming && !isSubscribed
            && !AdeSDK.Instance.IsJczwAchievementClaiming;
        LinQuBut.interactable = canClaim && !isClaiming
            && !AdeSDK.Instance.IsJczwAchievementClaiming;
    }

    private void HandleClaimSucceeded(JczwAchievementClaimResult result)
    {
        isClaiming = false;
        if (eventData != null)
            eventData.IsReceived = true;

        if (!AdeOperationsServices.Instance.ApplyClaimedAchievementRewards(result))
        {
            Debug.LogError("[FeedUI] 推荐流奖励已领取，但游戏内奖励发放失败。", this);
        }

        AdeRewardEvents.NotifyFeedRewardClaimed();
        gameObject.SetActive(false);
        FeedBut.Instance?.Close();
        ReloadEventConfig();
    }

    private void HandleClaimFailed(JczwAchievementClaimError error)
    {
        isClaiming = false;
        Debug.LogWarning(
            "[FeedUI] 推荐流奖励领取失败，TaskID=" + FeedTaskId
            + "，状态=" + (error == null ? "未知" : error.state.ToString())
            + "，原因=" + (error == null ? "未知错误" : error.message),
            this);

        RefreshEventData();
        RefreshButtons();
        if (error != null && error.state == JczwAchievementClaimState.TaskUnavailable)
            ReloadEventConfig();
    }

    private void BuildRewards(TaskAchievementConfigData data)
    {
        ClearRewards();
        if (G == null || data == null)
            return;

        HorizontalLayoutGroup layout = G.GetComponent<HorizontalLayoutGroup>();
        if (layout == null)
            layout = G.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        GameObject rewardPrefab = ResourcesManager.Instance.LoadSync<GameObject>(
            PathDataNameClass.ItemReWard);
        if (rewardPrefab == null)
        {
            Debug.LogError("[FeedUI] 找不到奖励预制体 ItemReWard。", this);
            return;
        }

        if (data.RewardID != null)
        {
            for (int index = 0; index < data.RewardID.Length; index++)
            {
                int count = data.RewardCount != null && index < data.RewardCount.Length
                    ? data.RewardCount[index]
                    : 0;
                CreateReward(rewardPrefab, data.RewardID[index], count);
            }
        }

        if (data.CreditsUnm > 0)
            CreateReward(rewardPrefab, CreditsRewardId, data.CreditsUnm);
    }

    private void CreateReward(GameObject rewardPrefab, int rewardId, int count)
    {
        GameObject rewardObject = Instantiate(rewardPrefab, G);
        rewardObject.name = "Reward_" + rewardId;
        ItemReWard rewardView = rewardObject.GetComponent<ItemReWard>();
        if (rewardView == null)
            rewardView = rewardObject.AddComponent<ItemReWard>();
        rewardView.Init(rewardId, count);
        spawnedRewards.Add(rewardObject);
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

    private void EnsureDateConfig()
    {
        if (dateConfig != null)
            return;

        dateConfig = ConfigManager.Instance.GetConfig<AdeDateConfig>(nameof(AdeDateConfig));
        if (dateConfig != null)
        {
            dateConfig.ItemsChanged -= HandleItemsChanged;
            dateConfig.ItemsChanged += HandleItemsChanged;
        }
    }

    private void HandleItemsChanged()
    {
        RefreshEventData();
        RefreshButtons();
    }

    private void RequestConfigIfNeeded()
    {
        EnsureDateConfig();
        if (dateConfig != null && !dateConfig.IsLoaded && !dateConfig.IsLoading)
            dateConfig.LoadConfig();
    }

    private void ReloadEventConfig()
    {
        EnsureDateConfig();
        if (dateConfig != null && !dateConfig.IsLoading)
            dateConfig.LoadConfig();
    }

    private void OnDestroy()
    {
        if (dateConfig != null)
            dateConfig.ItemsChanged -= HandleItemsChanged;
        if (GoBut != null)
            GoBut.onClick.RemoveListener(HandleGoClicked);
        if (LinQuBut != null)
            LinQuBut.onClick.RemoveListener(OnLinQuBut);
        if (ClockBut != null)
            ClockBut.onClick.RemoveListener(HandleCloseClicked);
        ClearRewards();
    }
#endif
        /// <summary>弹窗收起动画，播完再隐藏节点。</summary>
    private void HideWithAnim()
    {
        RectTransform rt = transform as RectTransform;
        if (rt != null && gameObject.activeInHierarchy)
            UIPanelPopAnim.Shrink(rt, 0.86f, 0.12f, () => gameObject.SetActive(false));
        else
            gameObject.SetActive(false);
    }

    /// <summary>弹窗弹出动画。</summary>
    private void PlayShowAnim()
    {
        RectTransform rt = transform as RectTransform;
        if (rt != null && gameObject.activeInHierarchy)
            UIPanelPopAnim.Pop(rt, 0.82f, 0.22f, 2.4f);
    }

}


public class FeedPlane : SingleMono<FeedPlane>
{
    bool IsInit;
    FeedUI feedUI;
    private void Init()
    {
        if (IsInit) return;
        IsInit = true;
        feedUI = GameObject.Instantiate(ResourcesManager.Instance.LoadSync<GameObject>(PathDataNameClass.FeedUI)).GetComponent<FeedUI>();
        DontDestroyOnLoad(feedUI.gameObject);
    }

    public void Show()
    {
        if (!IsInit) Init();
        feedUI.Show();
    }


}
