using Ade_Framework.Integration;
#if Ade_Bilibili
using WeChatWASM;
#endif
using Ade_Framework;
using Ade_Framework.Jczw;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class SidebarUI : MonoBehaviour
{
    private const int SidebarTaskId = 801001;
    private const int CreditsRewardId = 999999;

    public Button GoBut;
    public Button LinQuBut;
    public Button ClockBut;
    public Transform G;

    private readonly List<GameObject> spawnedRewards = new List<GameObject>();
    private AdeDateConfig dateConfig;
    private TaskAchievementConfigData eventData;
    private bool isClaiming;

    void Start()
    {
#if Ade_TT || Ade_Debug
#if !Ade_Debug
        EnsureDateConfig();
        AdeSDK.Instance.SidebarBack += HandleSidebarBack;
#endif

        GoBut.gameObject.SetActive(true);
        LinQuBut.gameObject.SetActive(false);
        LinQuBut.interactable = true;

        ClockBut.onClick.AddListener(HandleCloseClicked);
        GoBut.onClick.AddListener(HandleGoClicked);
        LinQuBut.onClick.AddListener(OnLinQuBut);
#else
        gameObject.SetActive(false);
#endif

    }

    public void OnLinQuBut()
    {
#if Ade_Debug
        if (!LinQuBut.gameObject.activeSelf) return;
        LinQuBut.gameObject.SetActive(false);
        AdeRewardEvents.NotifySidebarRewardClaimed();
        HideWithAnim();
#elif Ade_TT
        TaskAchievementConfigData currentEvent;
        if (isClaiming
            || !TryGetSidebarEvent(out currentEvent)
            || currentEvent.IsReceived)
        {
            return;
        }

        if (AdeSDK.Instance.IsJczwAchievementClaiming)
        {
            Debug.LogWarning("[SidebarUI] 当前已有任务领取请求正在进行。", this);
            return;
        }

        eventData = currentEvent;
        SetClaiming(true);
        AdeSDK.Instance.ClaimJczwAchievementTask(
            SidebarTaskId,
            HandleClaimSucceeded,
            HandleClaimFailed,
            CoinFlyHelper.GetScreenPosition(LinQuBut != null ? LinQuBut.transform : transform));
#endif
    }

    /// <summary>
    /// 显示侧边栏
    /// </summary>
    public void Show()
    {
#if Ade_TT || Ade_Debug
#if Ade_Debug
        if (spawnedRewards.Count == 0)
            BuildRewards(new TaskAchievementConfigData { CreditsUnm = 1 });
        GoBut.gameObject.SetActive(true);
        LinQuBut.gameObject.SetActive(false);
#else
        TaskAchievementConfigData currentEvent;
        if (!TryGetSidebarEvent(out currentEvent) || currentEvent.IsReceived)
        {
            HideWithAnim();
            SidebarBut.Instance?.Close();
            RequestConfigIfNeeded();
            return;
        }

        eventData = currentEvent;
        BuildRewards(currentEvent);
#endif
        gameObject.SetActive(true);
        PlayShowAnim();
#endif
    }

    private void HandleSidebarBack()
    {
        GoBut.gameObject.SetActive(false);
        LinQuBut.gameObject.SetActive(true);
    }

    private void HandleCloseClicked()
    {
        HideWithAnim();
    }

    private void HandleGoClicked()
    {
#if Ade_Debug
        HandleSidebarBack();
#elif Ade_TT
        AdeSDK.Instance.GetSidebar();
#endif
    }

    private void HandleClaimSucceeded(JczwAchievementClaimResult result)
    {
        SetClaiming(false);

        // The successful server response is authoritative until the event list reload completes.
        if (eventData != null)
            eventData.IsReceived = true;

        if (!AdeOperationsServices.Instance.ApplyClaimedAchievementRewards(result))
        {
            Debug.LogError(
                "[SidebarUI] 侧边栏奖励已领取，但游戏内奖励发放失败。",
                this);
        }

        AdeRewardEvents.NotifySidebarRewardClaimed();
        HideWithAnim();
        SidebarBut.Instance?.Close();
        ReloadEventConfig();
    }

    private void HandleClaimFailed(JczwAchievementClaimError error)
    {
        SetClaiming(false);
        Debug.LogWarning(
            "[SidebarUI] 侧边栏奖励领取失败，TaskID=" + SidebarTaskId
            + "，状态=" + (error == null ? "未知" : error.state.ToString())
            + "，原因=" + (error == null ? "未知错误" : error.message),
            this);

        if (error != null
            && error.state == JczwAchievementClaimState.TaskUnavailable)
        {
            ReloadEventConfig();
        }
    }

    private void BuildRewards(TaskAchievementConfigData data)
    {
        ClearRewards();
        if (G == null || data == null)
        {
            Debug.LogWarning("[SidebarUI] 未设置奖励容器 G。", this);
            return;
        }

        EnsureRewardLayout();
        GameObject rewardPrefab = ResourcesManager.Instance.LoadSync<GameObject>(
            PathDataNameClass.ItemReWard);
        if (rewardPrefab == null)
        {
            Debug.LogError("[SidebarUI] 找不到奖励预制体 ItemReWard。", this);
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
        GameObject rewardObject = Instantiate(rewardPrefab, G);
        rewardObject.name = "Reward_" + rewardId;

        ItemReWard rewardView = rewardObject.GetComponent<ItemReWard>();
        if (rewardView == null)
            rewardView = rewardObject.AddComponent<ItemReWard>();

        rewardView.Init(rewardId, rewardCount);
        spawnedRewards.Add(rewardObject);
    }

    private void EnsureRewardLayout()
    {
        HorizontalLayoutGroup layout = G.GetComponent<HorizontalLayoutGroup>();
        if (layout == null)
            layout = G.gameObject.AddComponent<HorizontalLayoutGroup>();

        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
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

    private bool TryGetSidebarEvent(out TaskAchievementConfigData data)
    {
        EnsureDateConfig();
        data = null;
        return dateConfig != null
            && dateConfig.IsLoaded
            && dateConfig.TryGet(SidebarTaskId, out data);
    }

    private void EnsureDateConfig()
    {
        if (dateConfig == null)
        {
            dateConfig = ConfigManager.Instance.GetConfig<AdeDateConfig>(
                nameof(AdeDateConfig));
            SubscribeToConfig();
        }
    }

    private void SubscribeToConfig()
    {
        if (dateConfig == null)
            return;

        dateConfig.ItemsChanged -= HandleItemsChanged;
        dateConfig.ItemsChanged += HandleItemsChanged;
    }

    private void HandleItemsChanged()
    {
        TaskAchievementConfigData currentEvent;
        if (!TryGetSidebarEvent(out currentEvent) || currentEvent.IsReceived)
        {
            eventData = null;
            gameObject.SetActive(false);
            SidebarBut.Instance?.Close();
            return;
        }

        eventData = currentEvent;
        if (gameObject.activeSelf)
            BuildRewards(currentEvent);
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

    private void SetClaiming(bool value)
    {
        isClaiming = value;
        if (LinQuBut != null)
            LinQuBut.interactable = !value;
    }

    private void OnDestroy()
    {
        if (dateConfig != null)
            dateConfig.ItemsChanged -= HandleItemsChanged;

#if Ade_TT || Ade_Debug
        if (GoBut != null)
            GoBut.onClick.RemoveListener(HandleGoClicked);
        if (LinQuBut != null)
            LinQuBut.onClick.RemoveListener(OnLinQuBut);
        if (ClockBut != null)
            ClockBut.onClick.RemoveListener(HandleCloseClicked);

#if !Ade_Debug
        if (AdeSDK.TryGetInstance(out AdeSDK sdk))
            sdk.SidebarBack -= HandleSidebarBack;
#endif
#endif
    }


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
