using Ade_Framework.Integration;
using System;
using System.Collections;
using System.Collections.Generic;
using Ade_Framework;
using Ade_Framework.Jczw;
using UnityEngine;
using UnityEngine.UI;

public class SigninUI : UIBase
{
    private const int SignInRewardCount = 7;
    private static readonly TimeSpan BeijingOffset = TimeSpan.FromHours(8);

    public Button BackBut;
    public List<SigninUIRewardItem> RewardItems = new List<SigninUIRewardItem>();

    private AdeDateConfig dateConfig;
    private AdeOperationsState gameDateConfig;
    private Coroutine waitForDataCoroutine;
    private SigninUIRewardItem pendingItem;
    private SigninRewardItemState pendingState;
    private DateTimeOffset pendingClaimTime;
    private bool isClaiming;
    private bool itemCountWarningShown;

    public override void Init()
    {
        base.Init();
        ResolveReferences();
        BindBackButton();
        ResolveConfigs();
        EnsureDataReady();
    }

    public override void Open()
    {
        gameObject.SetActive(true);
        base.Open();
        ResolveConfigs();
        EnsureDataReady();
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

    private void EnsureDataReady()
    {
        if (dateConfig != null && !dateConfig.IsLoaded && !dateConfig.IsLoading)
            dateConfig.LoadConfig();
        if (gameDateConfig != null
            && !gameDateConfig.IsLoaded
            && !gameDateConfig.IsLoading)
        {
            gameDateConfig.LoadConfig();
        }

        RefreshItems();

        bool isWaitingForDateConfig = dateConfig == null || dateConfig.IsLoading;
        bool isWaitingForGameData = gameDateConfig == null || gameDateConfig.IsLoading;
        if ((isWaitingForDateConfig || isWaitingForGameData)
            && gameObject.activeInHierarchy
            && waitForDataCoroutine == null)
        {
            waitForDataCoroutine = StartCoroutine(WaitForData());
        }
    }

    private IEnumerator WaitForData()
    {
        while (gameObject.activeInHierarchy)
        {
            ResolveConfigs();
            bool isWaitingForDateConfig = dateConfig == null || dateConfig.IsLoading;
            bool isWaitingForGameData = gameDateConfig == null || gameDateConfig.IsLoading;
            if (!isWaitingForDateConfig && !isWaitingForGameData)
                break;

            yield return null;
        }

        waitForDataCoroutine = null;
        RefreshItems();
    }

    private void ResolveConfigs()
    {
        AdeDateConfig nextDateConfig = ConfigManager.Instance.GetConfig<AdeDateConfig>(
            nameof(AdeDateConfig));
        if (!ReferenceEquals(dateConfig, nextDateConfig))
        {
            UnsubscribeDateConfig();
            dateConfig = nextDateConfig;
            SubscribeDateConfig();
        }

        gameDateConfig = ConfigManager.Instance.GetConfig<AdeOperationsState>(
            nameof(AdeOperationsState));
    }

    private void SubscribeDateConfig()
    {
        if (dateConfig == null)
            return;

        dateConfig.ItemsChanged += RefreshItems;
        dateConfig.LoadFailed += HandleDateConfigLoadFailed;
    }

    private void UnsubscribeDateConfig()
    {
        if (dateConfig == null)
            return;

        dateConfig.ItemsChanged -= RefreshItems;
        dateConfig.LoadFailed -= HandleDateConfigLoadFailed;
    }

    private void HandleDateConfigLoadFailed(JczwApiError error)
    {
        Debug.LogWarning(
            "[SigninUI] Sign-in data load failed: "
            + (error == null ? "unknown error" : error.ToString()),
            this);
        RefreshItems();
    }

    private void RefreshItems()
    {
        IReadOnlyList<TaskAchievementConfigData> signInItems =
            dateConfig == null ? null : dateConfig.SevenDaySignInItems;
        int dataCount = signInItems == null ? 0 : signInItems.Count;

        if (dataCount > RewardItems.Count && !itemCountWarningShown)
        {
            itemCountWarningShown = true;
            Debug.LogWarning(
                "[SigninUI] Sign-in reward views are insufficient. Views="
                + RewardItems.Count
                + ", Data="
                + dataCount,
                this);
        }

        int firstUnreceivedIndex = FindFirstUnreceivedIndex(signInItems);
        bool gameDataReady = dateConfig != null
            && dateConfig.IsLoaded
            && gameDateConfig != null
            && gameDateConfig.IsLoaded;
        DateTimeOffset currentTime = GetCurrentTime();
        bool hasUsedFreeClaim = !gameDataReady
            || gameDateConfig.HasUsedFreeSevenDaySignIn(currentTime);
        int currentSignInDayIndex = GetCurrentSignInDayIndex(currentTime);

        for (int index = 0; index < RewardItems.Count; index++)
        {
            SigninUIRewardItem rewardItem = RewardItems[index];
            if (rewardItem == null)
                continue;

            if (index >= dataCount)
            {
                rewardItem.Hide();
                continue;
            }

            TaskAchievementConfigData itemData = signInItems[index];
            SigninRewardItemState state = GetItemState(
                itemData,
                index,
                firstUnreceivedIndex,
                gameDataReady,
                hasUsedFreeClaim,
                currentSignInDayIndex);
            rewardItem.Init(itemData, state, !isClaiming, HandleRewardItemClicked);
        }
    }

    private static int FindFirstUnreceivedIndex(
        IReadOnlyList<TaskAchievementConfigData> signInItems)
    {
        if (signInItems == null)
            return -1;

        for (int index = 0; index < signInItems.Count; index++)
        {
            TaskAchievementConfigData item = signInItems[index];
            if (item != null && !item.IsReceived)
                return index;
        }

        return -1;
    }

    private static SigninRewardItemState GetItemState(
        TaskAchievementConfigData itemData,
        int itemIndex,
        int firstUnreceivedIndex,
        bool gameDataReady,
        bool hasUsedFreeClaim,
        int currentSignInDayIndex)
    {
        if (itemData == null)
            return SigninRewardItemState.Locked;
        if (itemData.IsReceived)
            return SigninRewardItemState.Received;
        if (!gameDataReady
            || itemIndex != firstUnreceivedIndex
            || itemIndex > currentSignInDayIndex)
            return SigninRewardItemState.Locked;
        if (!hasUsedFreeClaim)
            return SigninRewardItemState.Free;
        return SigninRewardItemState.Makeup;
    }

    private void HandleRewardItemClicked(SigninUIRewardItem rewardItem)
    {
        if (isClaiming || rewardItem == null || rewardItem.ItemData == null)
            return;

        DateTimeOffset currentTime;
        SigninRewardItemState currentState;
        if (!TryGetCurrentItemState(rewardItem, out currentState, out currentTime))
        {
            RefreshItems();
            return;
        }

        if (AdeSDK.Instance.IsJczwAchievementClaiming)
        {
            Debug.LogWarning("[SigninUI] Another reward claim is in progress.", this);
            return;
        }

        pendingItem = rewardItem;
        pendingState = currentState;
        pendingClaimTime = currentTime;
        isClaiming = true;
        RefreshItems();

        if (currentState == SigninRewardItemState.Makeup)
        {
            ADManager.Instance.ShowReward(HandleMakeupAdRewarded, CancelPendingClaim);
            return;
        }

        ClaimPendingReward();
    }

    private bool TryGetCurrentItemState(
        SigninUIRewardItem rewardItem,
        out SigninRewardItemState state,
        out DateTimeOffset currentTime)
    {
        state = SigninRewardItemState.Locked;
        currentTime = GetCurrentTime();
        if (dateConfig == null
            || !dateConfig.IsLoaded
            || gameDateConfig == null
            || !gameDateConfig.IsLoaded)
        {
            return false;
        }

        IReadOnlyList<TaskAchievementConfigData> signInItems = dateConfig.SevenDaySignInItems;
        int itemIndex = IndexOf(signInItems, rewardItem.ItemData);
        if (itemIndex < 0)
            return false;

        bool hasUsedFreeClaim = gameDateConfig.HasUsedFreeSevenDaySignIn(currentTime);
        int currentSignInDayIndex = GetCurrentSignInDayIndex(currentTime);
        state = GetItemState(
            rewardItem.ItemData,
            itemIndex,
            FindFirstUnreceivedIndex(signInItems),
            true,
            hasUsedFreeClaim,
            currentSignInDayIndex);
        return state == SigninRewardItemState.Free
            || state == SigninRewardItemState.Makeup;
    }

    private static int IndexOf(
        IReadOnlyList<TaskAchievementConfigData> items,
        TaskAchievementConfigData target)
    {
        if (items == null || target == null)
            return -1;

        for (int index = 0; index < items.Count; index++)
        {
            if (ReferenceEquals(items[index], target))
                return index;
        }

        return -1;
    }

    private void HandleMakeupAdRewarded()
    {
        if (!isClaiming || pendingItem == null)
            return;

        SigninRewardItemState currentState;
        DateTimeOffset currentTime;
        if (!TryGetCurrentItemState(pendingItem, out currentState, out currentTime))
        {
            CancelPendingClaim();
            return;
        }

        pendingState = currentState;
        pendingClaimTime = currentTime;
        ClaimPendingReward();
    }

    private void ClaimPendingReward()
    {
        if (!isClaiming || pendingItem == null || pendingItem.ItemData == null)
        {
            CancelPendingClaim();
            return;
        }

        AdeSDK.Instance.ClaimJczwAchievementTask(
            pendingItem.ItemData.TaskID,
            HandleClaimSucceeded,
            HandleClaimFailed,
            CoinFlyHelper.GetScreenPosition(pendingItem.transform));
    }

    private void HandleClaimSucceeded(JczwAchievementClaimResult result)
    {
        SigninUIRewardItem claimedItem = pendingItem;
        SigninRewardItemState claimedState = pendingState;
        DateTimeOffset claimTime = pendingClaimTime;

        if (claimedItem != null && claimedItem.ItemData != null)
            claimedItem.ItemData.IsReceived = true;

        if (claimedState == SigninRewardItemState.Free
            && (gameDateConfig == null
                || !gameDateConfig.MarkFreeSevenDaySignInClaimed(claimTime)))
        {
            Debug.LogError("[SigninUI] Free sign-in state could not be saved.", this);
        }

        if (!AdeOperationsServices.Instance.ApplyClaimedAchievementRewards(result))
            Debug.LogError("[SigninUI] Sign-in reward was claimed but not fully applied.", this);

        ClearPendingClaim();
        RefreshItems();
        ReloadSignInConfig();
    }

    private void HandleClaimFailed(JczwAchievementClaimError error)
    {
        int taskId = pendingItem == null || pendingItem.ItemData == null
            ? 0
            : pendingItem.ItemData.TaskID;
        Debug.LogWarning(
            "[SigninUI] Sign-in claim failed. TaskID="
            + taskId
            + ", State="
            + (error == null ? "unknown" : error.state.ToString())
            + ", Reason="
            + (error == null ? "unknown error" : error.message),
            this);

        bool shouldReload = error != null
            && error.state == JczwAchievementClaimState.TaskUnavailable;
        ClearPendingClaim();
        RefreshItems();
        if (shouldReload)
            ReloadSignInConfig();
    }

    private void CancelPendingClaim()
    {
        ClearPendingClaim();
        RefreshItems();
    }

    private void ClearPendingClaim()
    {
        isClaiming = false;
        pendingItem = null;
        pendingState = SigninRewardItemState.Locked;
        pendingClaimTime = default;
    }

    private void ReloadSignInConfig()
    {
        if (dateConfig != null)
            dateConfig.LoadConfig();
    }

    private DateTimeOffset GetCurrentTime()
    {
        DateTimeOffset serverTime;
        if (dateConfig != null && dateConfig.TryGetCurrentServerTime(out serverTime))
            return serverTime.ToOffset(BeijingOffset);

        return DateTimeOffset.UtcNow.ToOffset(BeijingOffset);
    }

    private static int GetCurrentSignInDayIndex(DateTimeOffset currentTime)
    {
        DayOfWeek dayOfWeek = currentTime.ToOffset(BeijingOffset).DayOfWeek;
        return ((int)dayOfWeek + 6) % SignInRewardCount;
    }

    private void ResolveReferences()
    {
        if (BackBut == null)
            BackBut = FindComponent<Button>("BackBut");

        RewardItems.RemoveAll(item => item == null);
        if (RewardItems.Count == 0)
            RewardItems.AddRange(GetComponentsInChildren<SigninUIRewardItem>(true));

        CreateMissingRewardItems();
        RewardItems.Sort(CompareRewardItems);
    }

    private void CreateMissingRewardItems()
    {
        SigninUIRewardItem firstDayItem = FindRewardItemByDay(1);
        if (firstDayItem == null
            || firstDayItem.transform.parent == null)
        {
            return;
        }

        for (int day = 2; day <= SignInRewardCount; day++)
        {
            if (FindRewardItemByDay(day) != null)
                continue;

            SigninUIRewardItem rewardItem = Instantiate(
                firstDayItem,
                firstDayItem.transform.parent);
            rewardItem.name = day.ToString();
            RewardItems.Add(rewardItem);
        }
    }

    private SigninUIRewardItem FindRewardItemByDay(int day)
    {
        string dayName = day.ToString();
        for (int index = 0; index < RewardItems.Count; index++)
        {
            SigninUIRewardItem rewardItem = RewardItems[index];
            if (rewardItem != null && rewardItem.name == dayName)
                return rewardItem;
        }

        return null;
    }

    private static int CompareRewardItems(
        SigninUIRewardItem left,
        SigninUIRewardItem right)
    {
        int leftOrder = 0;
        int rightOrder = 0;
        bool hasLeftOrder = left != null && int.TryParse(left.name, out leftOrder);
        bool hasRightOrder = right != null && int.TryParse(right.name, out rightOrder);
        if (hasLeftOrder && hasRightOrder)
            return leftOrder.CompareTo(rightOrder);
        if (hasLeftOrder)
            return -1;
        if (hasRightOrder)
            return 1;
        return string.CompareOrdinal(
            left == null ? string.Empty : left.name,
            right == null ? string.Empty : right.name);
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

    private void BindBackButton()
    {
        if (BackBut == null)
            return;

        BackBut.onClick.RemoveListener(Close);
        BackBut.onClick.AddListener(Close);
    }

    private void OnDestroy()
    {
        if (BackBut != null)
            BackBut.onClick.RemoveListener(Close);
        UnsubscribeDateConfig();
    }
}
