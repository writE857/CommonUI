using System;
using System.Globalization;
using Ade_Framework.Jczw;
using UnityEngine;

namespace Ade_Framework.Integration
{
    /// <summary>项目可替换为自己的存档；保存失败应返回 false 或抛出异常。</summary>
    public interface IAdeOperationsStateStore
    {
        string Load(string key);
        bool Save(string key, string json);
    }

    /// <summary>
    /// 运营模板的本地分享、视频次数与签到免费次数状态。
    /// 不替代服务端领取状态，也不保存或修改服务端券余额。
    /// </summary>
    public sealed class AdeOperationsState : IConfigProvider
    {
        private static readonly TimeSpan BeijingOffset = TimeSpan.FromHours(8);
        private static AdeOperationsState instance;
        private static IAdeOperationsStateStore store = new PlayerPrefsStateStore();
        private static ProgressData progress;
        private static string loadedScope;
        private static bool attemptedLoad;
        private static bool isLoaded;
        private static bool isLoading;
        private static string lastStorageError;

        // ConfigManager may create this provider after a service first used Instance.
        // All providers share one snapshot and never resolve themselves through ConfigManager.
        public static AdeOperationsState Instance => EnsureLoaded();
        public string ConfigName => nameof(AdeOperationsState);
        public bool IsLoaded => LoadCurrentScope(false);
        public bool IsLoading => isLoading;
        public string LastStorageError => lastStorageError;
        public string StorageScopeKey => BuildScopeKey();

        /// <summary>可接服务器校准时钟；未提供时使用本地 UTC 时钟。</summary>
        public static Func<DateTimeOffset> TimeProvider { get; set; }

        public static AdeOperationsState EnsureLoaded()
        {
            if (instance == null)
                instance = new AdeOperationsState();
            LoadCurrentScope(false);
            return instance;
        }

        public void LoadConfig()
        {
            if (instance == null)
                instance = this;
            LoadCurrentScope(true);
        }

        /// <summary>替换本地存档接入。切换后下次访问按当前账号重新读取，不迁移访客数据。</summary>
        public static void ConfigureStorage(IAdeOperationsStateStore stateStore)
        {
            store = stateStore ?? new PlayerPrefsStateStore();
            progress = null;
            loadedScope = null;
            attemptedLoad = false;
            isLoaded = false;
            lastStorageError = null;
        }

        public bool RecordShareSuccess()
        {
            return RecordCounter(true);
        }

        public int GetShareProgress(string taskType)
        {
            return GetCounter(taskType, true);
        }

        public bool RecordRewardVideoWatched()
        {
            return RecordCounter(false);
        }

        public int GetRewardVideoProgress(string taskType)
        {
            return GetCounter(taskType, false);
        }

        public bool HasUsedFreeSevenDaySignIn(DateTimeOffset currentTime)
        {
            if (!LoadCurrentScope(false))
                return true;
            return string.Equals(progress.SignInWeekKey, GetWeeklyPeriodKey(currentTime), StringComparison.Ordinal)
                && string.Equals(progress.LastFreeSignInDate, GetDailyPeriodKey(currentTime), StringComparison.Ordinal);
        }

        public bool MarkFreeSevenDaySignInClaimed(DateTimeOffset claimTime)
        {
            if (!LoadCurrentScope(false))
                return false;
            string day = GetDailyPeriodKey(claimTime);
            string week = GetWeeklyPeriodKey(claimTime);
            if (progress.SignInWeekKey == week && progress.LastFreeSignInDate == day)
                return true;
            ProgressData updated = progress.Copy();
            ApplyPeriods(updated, claimTime);
            updated.LastFreeSignInDate = day;
            return SaveProgress(updated);
        }

        public static string GetDailyPeriodKey(DateTimeOffset time)
        {
            return time.ToOffset(BeijingOffset).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        public static string GetWeeklyPeriodKey(DateTimeOffset time)
        {
            DateTime date = time.ToOffset(BeijingOffset).Date;
            int daysSinceMonday = ((int)date.DayOfWeek + 6) % 7;
            return date.AddDays(-daysSinceMonday).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        private static DateTimeOffset CurrentTime
        {
            get
            {
                if (TimeProvider != null)
                    return TimeProvider();
                if (ConfigManager.TryGetInstance(out ConfigManager manager)
                    && manager.TryGetConfig(nameof(AdeDateConfig), out AdeDateConfig config)
                    && config.TryGetCurrentServerTime(out DateTimeOffset serverTime))
                    return serverTime;
                return DateTimeOffset.UtcNow;
            }
        }

        private static bool RecordCounter(bool share)
        {
            if (!LoadCurrentScope(false))
                return false;
            ProgressData updated = progress.Copy();
            ApplyPeriods(updated, CurrentTime);
            if (share)
            {
                updated.DailyShares = Increment(updated.DailyShares);
                updated.WeeklyShares = Increment(updated.WeeklyShares);
                updated.LifetimeShares = Increment(updated.LifetimeShares);
            }
            else
            {
                updated.DailyVideos = Increment(updated.DailyVideos);
                updated.WeeklyVideos = Increment(updated.WeeklyVideos);
                updated.LifetimeVideos = Increment(updated.LifetimeVideos);
            }
            return SaveProgress(updated);
        }

        private static int GetCounter(string taskType, bool share)
        {
            if (!LoadCurrentScope(false))
                return 0;
            string type = taskType == null ? string.Empty : taskType.Trim();
            DateTimeOffset now = CurrentTime;
            if (string.Equals(type, "Daily", StringComparison.OrdinalIgnoreCase))
                return progress.DailyPeriodKey == GetDailyPeriodKey(now)
                    ? (share ? progress.DailyShares : progress.DailyVideos) : 0;
            if (string.Equals(type, "Weekly", StringComparison.OrdinalIgnoreCase))
                return progress.WeeklyPeriodKey == GetWeeklyPeriodKey(now)
                    ? (share ? progress.WeeklyShares : progress.WeeklyVideos) : 0;
            if (string.Equals(type, "achievement", StringComparison.OrdinalIgnoreCase))
                return share ? progress.LifetimeShares : progress.LifetimeVideos;
            return 0;
        }

        private static void ApplyPeriods(ProgressData data, DateTimeOffset time)
        {
            string day = GetDailyPeriodKey(time);
            string week = GetWeeklyPeriodKey(time);
            if (data.DailyPeriodKey != day)
            {
                data.DailyPeriodKey = day;
                data.DailyShares = 0;
                data.DailyVideos = 0;
            }
            if (data.WeeklyPeriodKey != week)
            {
                data.WeeklyPeriodKey = week;
                data.WeeklyShares = 0;
                data.WeeklyVideos = 0;
            }
            if (data.SignInWeekKey != week)
            {
                data.SignInWeekKey = week;
                data.LastFreeSignInDate = string.Empty;
            }
        }

        private static bool LoadCurrentScope(bool retry)
        {
            string scope = BuildScopeKey();
            if (string.Equals(scope, loadedScope, StringComparison.Ordinal) && attemptedLoad
                && (isLoaded || !retry))
                return isLoaded;
            if (isLoading)
                return false;
            isLoading = true;
            loadedScope = scope;
            attemptedLoad = true;
            isLoaded = false;
            progress = null;
            try
            {
                string json = store.Load(scope);
                ProgressData loaded = string.IsNullOrEmpty(json) ? new ProgressData()
                    : JsonUtility.FromJson<ProgressData>(json);
                if (loaded == null)
                    throw new InvalidOperationException("运营状态数据为空。");
                loaded.Normalize();
                progress = loaded;
                lastStorageError = null;
                isLoaded = true;
            }
            catch (Exception exception)
            {
                lastStorageError = "运营进度读取失败：" + exception.GetType().Name;
                Debug.LogError("[AdeOperationsState] " + lastStorageError + "；保留原记录，可调用 LoadConfig 重试。");
            }
            finally
            {
                isLoading = false;
            }
            return isLoaded;
        }

        private static bool SaveProgress(ProgressData updated)
        {
            string scope = loadedScope;
            try
            {
                if (!store.Save(scope, JsonUtility.ToJson(updated)))
                    throw new InvalidOperationException("存档接入返回保存失败。");
                if (string.Equals(scope, loadedScope, StringComparison.Ordinal))
                    progress = updated;
                lastStorageError = null;
                return true;
            }
            catch (Exception exception)
            {
                lastStorageError = "运营进度保存失败：" + exception.GetType().Name;
                Debug.LogError("[AdeOperationsState] " + lastStorageError);
                return false;
            }
        }

        private static string BuildScopeKey()
        {
            // Plain SDK getters do not initialize login or resolve ConfigManager.
            AdeSDK.TryGetInstance(out AdeSDK sdk);
            JczwClientConfig config = sdk == null ? null : sdk.JczwClientConfig;
            config = config ?? JczwClientConfig.CreateForCurrentBuild();
            JczwSession session = sdk == null ? null : sdk.JczwSession;
            long userId = session != null && session.project_id == config.projectId
                && string.Equals(session.platform, config.PlatformCode, StringComparison.OrdinalIgnoreCase)
                ? Math.Max(0L, session.user_id) : 0L;
            return "ADE_OPERATIONS_V1_" + config.projectId.ToString(CultureInfo.InvariantCulture)
                + "_" + config.PlatformCode + "_" + userId.ToString(CultureInfo.InvariantCulture);
        }

        private static int Increment(int value) => value < int.MaxValue ? value + 1 : int.MaxValue;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            instance = null;
            TimeProvider = null;
            ConfigureStorage(null);
        }

        [Serializable]
        private sealed class ProgressData
        {
            public string DailyPeriodKey = string.Empty;
            public string WeeklyPeriodKey = string.Empty;
            public int DailyShares;
            public int WeeklyShares;
            public int LifetimeShares;
            public int DailyVideos;
            public int WeeklyVideos;
            public int LifetimeVideos;
            public string SignInWeekKey = string.Empty;
            public string LastFreeSignInDate = string.Empty;

            public ProgressData Copy() => (ProgressData)MemberwiseClone();

            public void Normalize()
            {
                DailyPeriodKey = DailyPeriodKey ?? string.Empty;
                WeeklyPeriodKey = WeeklyPeriodKey ?? string.Empty;
                SignInWeekKey = SignInWeekKey ?? string.Empty;
                LastFreeSignInDate = LastFreeSignInDate ?? string.Empty;
                DailyShares = Math.Max(0, DailyShares);
                WeeklyShares = Math.Max(0, WeeklyShares);
                LifetimeShares = Math.Max(0, LifetimeShares);
                DailyVideos = Math.Max(0, DailyVideos);
                WeeklyVideos = Math.Max(0, WeeklyVideos);
                LifetimeVideos = Math.Max(0, LifetimeVideos);
            }
        }

        private sealed class PlayerPrefsStateStore : IAdeOperationsStateStore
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
