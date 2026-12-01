using System;
using System.Collections.Generic;
using Ade_Framework.Jczw;
using UnityEngine;

namespace Ade_Framework.Integration
{
    public interface IAdeOperationRewardStore
    {
        string Load(string key);
        bool Save(string key, string json);
    }

    /// <summary>
    /// A server-confirmed local reward. Apply every item atomically and durably,
    /// deduplicating by EventId in the game's own wallet/save transaction.
    /// Backend coupons are already handled by AdeSDK and are excluded from RewardIds.
    /// </summary>
    [Serializable]
    public sealed class AdeOperationRewardGrant
    {
        public string EventId;
        public long ProjectId;
        public string Platform;
        public long UserId;
        public int TaskId;
        public string TaskType;
        public int[] RewardIds;
        public int[] RewardCounts;
    }

    /// <summary>
    /// Project integration for the exported operations UI. It contains no game
    /// currency implementation and never substitutes success for a missing reward handler.
    /// </summary>
    public sealed class AdeOperationsServices
    {
        private const string RewardKeyPrefix = "ADE_OPERATIONS_REWARDS_";
        private static AdeOperationsServices instance;
        private readonly Dictionary<string, RewardLedger> ledgers = new Dictionary<string, RewardLedger>();
        private readonly HashSet<string> unreadableLedgers = new HashSet<string>();
        private readonly HashSet<string> applyingEvents = new HashSet<string>();
        private readonly Dictionary<string, string> claimIdentities = new Dictionary<string, string>();
        private IAdeOperationRewardStore rewardStore = new PlayerPrefsRewardStore();
        private AdeSDK subscribedSdk;
        private UIDataInfo defaultRewardSprites;
        private bool sidebarReturned;

        public static AdeOperationsServices Instance => instance ?? (instance = new AdeOperationsServices());

        public static bool TryGetInstance(out AdeOperationsServices value)
        {
            value = instance;
            return value != null;
        }

        public Transform CoinTarget { get; set; }
        public Transform TicketTarget { get; set; }
        public Action<string> HintHandler { get; set; }
        public Func<int, Sprite> RewardSpriteProvider { get; set; }
        /// <summary>Return -1 to use the built-in operations progress for this task.</summary>
        public Func<int, int> AchievementProgressProvider { get; set; }
        public Func<int> LeaderboardScoreProvider { get; set; }
        /// <summary>
        /// Set this to the game's durable, idempotent reward transaction, then call
        /// RetryPendingRewards. Return true only after all local items are saved.
        /// </summary>
        public Func<AdeOperationRewardGrant, bool> LocalRewardHandler { get; set; }
        public string LastRewardError { get; private set; }
        public event Action<string> HintRequested;
        public event Action AchievementProgressChanged;
        public event Action AchievementUnlockChanged;
        public event Action<AdeOperationRewardGrant> LocalRewardPending;

        private AdeOperationsServices() { }

        /// <summary>Configure before SDK initialization. Save must persist before returning true.</summary>
        public void ConfigureRewardStorage(IAdeOperationRewardStore store)
        {
            if (applyingEvents.Count > 0)
                throw new InvalidOperationException("Cannot replace reward storage during a reward transaction.");
            rewardStore = store ?? new PlayerPrefsRewardStore();
            ledgers.Clear();
            unreadableLedgers.Clear();
            claimIdentities.Clear();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            if (instance != null)
                instance.Unsubscribe();
            instance = null;
        }

        /// <summary>Call before and after SDK initialization; repeated calls are safe.</summary>
        public void Initialize()
        {
            AdeOperationsState.EnsureLoaded();
            if (!AdeSDK.TryGetInstance(out AdeSDK sdk) || ReferenceEquals(subscribedSdk, sdk))
                return;
            Unsubscribe();
            subscribedSdk = sdk;
            sdk.JczwLoginSucceeded += HandleLoginSucceeded;
#if Ade_TT
            sdk.SidebarBack += HandleSidebarReturned;
#endif
            if (sdk.IsJczwLoginReady)
                HandleLoginSucceeded(sdk.JczwSession);
        }

        private void Unsubscribe()
        {
            if (subscribedSdk == null)
                return;
            subscribedSdk.JczwLoginSucceeded -= HandleLoginSucceeded;
#if Ade_TT
            subscribedSdk.SidebarBack -= HandleSidebarReturned;
#endif
            subscribedSdk = null;
        }

        private void HandleLoginSucceeded(JczwSession session)
        {
            sidebarReturned = false;
            AdeOperationsState.EnsureLoaded();
            RetryPendingRewards();
            NotifyExternalAchievementProgressChanged();
        }

        private void HandleSidebarReturned()
        {
            sidebarReturned = true;
            NotifyExternalAchievementProgressChanged();
        }

        public void SetHint(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
                return;
            if (HintHandler == null && HintRequested == null)
                Debug.LogWarning("[AdeOperations] " + message);
            InvokeSafely(HintHandler, message);
            InvokeSafely(HintRequested, message);
        }

        public Sprite GetRewardSprite(int rewardId)
        {
            if (RewardSpriteProvider != null)
            {
                try
                {
                    Sprite supplied = RewardSpriteProvider(rewardId);
                    if (supplied != null)
                        return supplied;
                }
                catch (Exception exception) { Debug.LogException(exception); }
            }
            if (defaultRewardSprites == null)
                defaultRewardSprites = Resources.Load<UIDataInfo>("ScriptableObject/UIDataInfo");
            if (defaultRewardSprites == null || defaultRewardSprites.uIRewardDatas == null)
                return null;
            return defaultRewardSprites.GitSprite(rewardId == 900000001 ? 101 : rewardId);
        }

        public bool RecordShareSuccess()
        {
            bool saved = AdeOperationsState.EnsureLoaded().RecordShareSuccess();
            if (saved)
                NotifyExternalAchievementProgressChanged();
            return saved;
        }

        public bool RecordRewardVideoWatched()
        {
            bool saved = AdeOperationsState.EnsureLoaded().RecordRewardVideoWatched();
            if (saved)
                NotifyExternalAchievementProgressChanged();
            return saved;
        }

        public void NotifyExternalAchievementProgressChanged()
        {
            InvokeSafely(AchievementProgressChanged);
        }

        public void NotifyAchievementUnlockChanged()
        {
            InvokeSafely(AchievementUnlockChanged);
        }

        public int GetAchievementProgress(int taskId)
        {
            if (AchievementProgressProvider != null)
            {
                try
                {
                    int supplied = AchievementProgressProvider(taskId);
                    if (supplied >= 0)
                        return supplied;
                }
                catch (Exception exception) { Debug.LogException(exception); }
            }
            if (!AdeSDK.TryGetInstance(out AdeSDK sdk))
                return 0;
            if (taskId == 804001)
                return sdk.IsJczwDouyinUnionBound ? 1 : 0;
            if (ShareRewardRules.IsInviteTask(taskId))
                return sdk.HasJczwInviteStats ? sdk.JczwSuccessfulInviteCount : 0;
            if (taskId == 801001)
                return sidebarReturned ? 1 : 0;
#if Ade_TT
            if (taskId == 802001)
                return sdk.IsFeedSubscribe ? 1 : 0;
#endif
            if (!ConfigManager.TryGetInstance(out ConfigManager manager))
                return 0;
            AdeDateConfig config = manager.GetConfig<AdeDateConfig>(nameof(AdeDateConfig));
            if (config == null || !config.TryGet(taskId, out TaskAchievementConfigData task))
                return 0;
            AdeOperationsState state = AdeOperationsState.EnsureLoaded();
            if (taskId >= ShareRewardRules.FirstTaskId && taskId <= ShareRewardRules.LastTaskId)
                return state.GetShareProgress(task.TaskType);
            int firstDigit = taskId;
            while (firstDigit >= 10)
                firstDigit /= 10;
            return firstDigit == 5 ? state.GetRewardVideoProgress(task.TaskType) : 0;
        }

        /// <summary>The project supplies the score; no order/gameplay implementation is imported.</summary>
        public void SubmitDailyOrderLeaderboardScore()
        {
            if (LeaderboardScoreProvider == null)
            {
                Debug.LogWarning("[AdeOperations] LeaderboardScoreProvider is not configured; no score submitted.");
                return;
            }
#if Ade_TT && !UNITY_EDITOR && !Ade_Debug
            try
            {
                int score = LeaderboardScoreProvider();
                if (score > 0 && AdeSDK.TryGetInstance(out AdeSDK sdk))
                    sdk.SubmitDailyOrderLeaderboardScore(score);
            }
            catch (Exception exception) { Debug.LogException(exception); }
#else
            Debug.Log("[AdeOperations] Leaderboard score submission requires the Douyin player.");
#endif
        }

        /// <summary>
        /// Persist the server result before dispatching UI callbacks, even if the
        /// originating panel has closed. The request identity must be captured at send time.
        /// </summary>
        public bool StageClaimedAchievementRewards(JczwAchievementClaimResult result,
            long projectId, string platform, long userId)
        {
            LastRewardError = null;
            if (result == null || result.Event == null
                || string.IsNullOrWhiteSpace(result.client_event_id)
                || !result.IsValid(result.client_event_id, result.Event.TaskID)
                || projectId <= 0 || userId <= 0 || string.IsNullOrWhiteSpace(platform))
                return RewardFailure("Server reward or identity is incomplete; no local reward was applied.");
            AdeOperationRewardGrant grant = CreateGrant(result, projectId, platform, userId);
            if (grant.RewardIds.Length == 0)
                return true;
            string key = BuildKey(projectId, platform, userId);
            if (claimIdentities.TryGetValue(grant.EventId, out string knownKey) && knownKey != key)
                return RewardFailure("Reward identity changed; the original account must receive this reward.");
            claimIdentities[grant.EventId] = key;
            RewardLedger ledger = LoadLedger(key);
            if (ledger == null)
                return false;
            if (ledger.AppliedEventIds.Contains(grant.EventId))
                return true;
            AdeOperationRewardGrant pending = ledger.Pending.Find(item => item.EventId == grant.EventId);
            if (pending != null && JsonUtility.ToJson(pending) != JsonUtility.ToJson(grant))
                return RewardFailure("A different payload already exists for this reward event; original data was retained.");
            if (pending == null)
                ledger.Pending.Add(grant);
            if (!SaveLedger(key, ledger))
                return false;
            if (pending == null)
                InvokeSafely(LocalRewardPending, Clone(grant));
            return true;
        }

        public bool ApplyClaimedAchievementRewards(JczwAchievementClaimResult result)
        {
            if (!TryGetIdentity(out long projectId, out string platform, out long userId))
                return RewardFailure("Log in with the original reward account before applying local rewards.");
            if (!StageClaimedAchievementRewards(result, projectId, platform, userId))
                return false;
            string key = BuildKey(projectId, platform, userId);
            RewardLedger ledger = LoadLedger(key);
            if (ledger == null)
                return false;
            AdeOperationRewardGrant grant = ledger.Pending.Find(item => item.EventId == result.client_event_id);
            if (grant == null)
                return true; // No local items, or this event was already applied.
            return ApplyPending(key, ledger, grant);
        }

        /// <summary>Retry only the current logged-in account's durable pending local rewards.</summary>
        public int RetryPendingRewards()
        {
            if (!TryGetIdentity(out long projectId, out string platform, out long userId))
                return 0;
            string key = BuildKey(projectId, platform, userId);
            RewardLedger ledger = LoadLedger(key);
            if (ledger == null)
                return 0;
            int applied = 0;
            foreach (AdeOperationRewardGrant grant in ledger.Pending.ToArray())
                if (ApplyPending(key, ledger, grant))
                    applied++;
            return applied;
        }

        public IReadOnlyList<AdeOperationRewardGrant> GetPendingRewards()
        {
            var pending = new List<AdeOperationRewardGrant>();
            if (TryGetIdentity(out long projectId, out string platform, out long userId))
            {
                RewardLedger ledger = LoadLedger(BuildKey(projectId, platform, userId));
                if (ledger != null)
                    foreach (AdeOperationRewardGrant grant in ledger.Pending)
                        pending.Add(Clone(grant));
            }
            return pending;
        }

        private bool ApplyPending(string key, RewardLedger ledger, AdeOperationRewardGrant grant)
        {
            if (!TryGetIdentity(out long projectId, out string platform, out long userId)
                || key != BuildKey(projectId, platform, userId))
                return RewardFailure("Local reward account changed; pending reward was retained.");
            if (ledger.AppliedEventIds.Contains(grant.EventId))
                return true;
            if (!ledger.Pending.Contains(grant))
                return false;
            if (!applyingEvents.Add(grant.EventId))
                return false;
            try
            {
                if (LocalRewardHandler == null)
                    return RewardFailure("本地奖励处理尚未接入；服务端已领取的奖励已保留，接入后调用 RetryPendingRewards 补发。");
                if (!LocalRewardHandler(Clone(grant)))
                    return RewardFailure("Local reward handler did not confirm a saved transaction; reward remains pending.");
                ledger.AppliedEventIds.Add(grant.EventId);
                ledger.Pending.Remove(grant);
                if (!SaveLedger(key, ledger))
                {
                    ledger.AppliedEventIds.Remove(grant.EventId);
                    ledger.Pending.Add(grant);
                    return false;
                }
                LastRewardError = null;
                NotifyExternalAchievementProgressChanged();
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                return RewardFailure("Local reward handler failed; reward remains pending for the same EventId.");
            }
            finally { applyingEvents.Remove(grant.EventId); }
        }

        private RewardLedger LoadLedger(string key)
        {
            if (unreadableLedgers.Contains(key))
                return null;
            if (ledgers.TryGetValue(key, out RewardLedger cached))
                return cached;
            try
            {
                string json = rewardStore.Load(key);
                RewardLedger ledger = string.IsNullOrEmpty(json) ? new RewardLedger() : JsonUtility.FromJson<RewardLedger>(json);
                if (ledger == null || ledger.Pending == null || ledger.AppliedEventIds == null
                    || ledger.Pending.Exists(item => !IsValidGrant(item)
                        || BuildKey(item.ProjectId, item.Platform, item.UserId) != key))
                    throw new InvalidOperationException("Invalid reward ledger.");
                ledgers.Add(key, ledger);
                return ledger;
            }
            catch (Exception exception)
            {
                unreadableLedgers.Add(key);
                Debug.LogException(exception);
                RewardFailure("Pending rewards could not be restored; the original stored data was retained.");
                return null;
            }
        }

        private bool SaveLedger(string key, RewardLedger ledger)
        {
            try
            {
                if (!rewardStore.Save(key, JsonUtility.ToJson(ledger)))
                    return RewardFailure("Pending rewards could not be saved; no reward transaction was confirmed.");
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                return RewardFailure("Pending rewards could not be saved; no reward transaction was confirmed.");
            }
        }

        private bool RewardFailure(string message)
        {
            LastRewardError = message;
            SetHint(message);
            return false;
        }

        private static bool TryGetIdentity(out long projectId, out string platform, out long userId)
        {
            projectId = userId = 0;
            platform = string.Empty;
            if (!AdeSDK.TryGetInstance(out AdeSDK sdk) || !sdk.IsJczwLoginReady || sdk.JczwSession == null)
                return false;
            JczwSession session = sdk.JczwSession;
            projectId = session.project_id;
            platform = session.platform;
            userId = session.user_id;
            return projectId > 0 && userId > 0 && !string.IsNullOrWhiteSpace(platform);
        }

        private static AdeOperationRewardGrant CreateGrant(JczwAchievementClaimResult result,
            long projectId, string platform, long userId)
        {
            var ids = new List<int>();
            var counts = new List<int>();
            for (int i = 0; i < result.Event.RewardID.Length; i++)
            {
                if (result.Event.RewardCount[i] <= 0 || result.Event.RewardID[i] == 999999)
                    continue;
                ids.Add(result.Event.RewardID[i]);
                counts.Add(result.Event.RewardCount[i]);
            }
            return new AdeOperationRewardGrant
            {
                EventId = result.client_event_id, ProjectId = projectId, Platform = platform,
                UserId = userId, TaskId = result.Event.TaskID, TaskType = result.Event.TaskType,
                RewardIds = ids.ToArray(), RewardCounts = counts.ToArray()
            };
        }

        private static string BuildKey(long projectId, string platform, long userId)
        {
            return RewardKeyPrefix + projectId + "_" + platform + "_" + userId;
        }

        private static bool IsValidGrant(AdeOperationRewardGrant grant)
        {
            return grant != null && !string.IsNullOrWhiteSpace(grant.EventId)
                && grant.ProjectId > 0 && grant.UserId > 0 && !string.IsNullOrWhiteSpace(grant.Platform)
                && grant.TaskId > 0 && grant.RewardIds != null && grant.RewardCounts != null
                && grant.RewardIds.Length == grant.RewardCounts.Length;
        }

        private static AdeOperationRewardGrant Clone(AdeOperationRewardGrant grant)
        {
            return JsonUtility.FromJson<AdeOperationRewardGrant>(JsonUtility.ToJson(grant));
        }

        private static void InvokeSafely(Action callbacks)
        {
            if (callbacks == null) return;
            foreach (Action callback in callbacks.GetInvocationList())
                try { callback(); } catch (Exception exception) { Debug.LogException(exception); }
        }

        private static void InvokeSafely<T>(Action<T> callbacks, T value)
        {
            if (callbacks == null) return;
            foreach (Action<T> callback in callbacks.GetInvocationList())
                try { callback(value); } catch (Exception exception) { Debug.LogException(exception); }
        }

        [Serializable]
        private sealed class RewardLedger
        {
            public List<AdeOperationRewardGrant> Pending = new List<AdeOperationRewardGrant>();
            public List<string> AppliedEventIds = new List<string>();
        }

        private sealed class PlayerPrefsRewardStore : IAdeOperationRewardStore
        {
            public string Load(string key) => PlayerPrefsManager.GetString(key, string.Empty);
            public bool Save(string key, string json)
            {
                PlayerPrefsManager.SetString(key, json);
                PlayerPrefsManager.Save();
                return true;
            }
        }
    }
}
