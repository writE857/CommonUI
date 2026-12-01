using Ade_Framework.Integration;
using System;
using System.Collections.Generic;
using System.Globalization;
using Ade_Framework;
using Ade_Framework.Jczw;
using UnityEngine;

public class AdeDateConfig : IConfigProvider
{
    private const string DailyTaskType = "Daily";
    private const string WeeklyTaskType = "Weekly";
    private const string AchievementTaskType = "achievement";
    private const string SignInTaskType = "sign_in";

    public delegate void ItemsChangedHandler();

    private readonly List<TaskAchievementConfigData> items = new List<TaskAchievementConfigData>();
    private readonly Dictionary<int, TaskAchievementConfigData> itemsById =
        new Dictionary<int, TaskAchievementConfigData>();

    /// <summary>
    /// 任务合集
    /// </summary>
    private readonly List<TaskAchievementConfigData> taskItems =
        new List<TaskAchievementConfigData>();

    /// <summary>
    /// 成就合集
    /// </summary>
    private readonly List<TaskAchievementConfigData> achievementItems =
        new List<TaskAchievementConfigData>();

    /// <summary>
    /// Seven-day sign-in collection.
    /// </summary>
    private readonly List<TaskAchievementConfigData> sevenDaySignInItems =
        new List<TaskAchievementConfigData>();

    private DateTimeOffset serverTimeAtLoad;
    private float realtimeAtServerLoad;
    private bool hasServerTime;

    public string ConfigName => nameof(AdeDateConfig);
    public IReadOnlyList<TaskAchievementConfigData> Items => items;
    public IReadOnlyDictionary<int, TaskAchievementConfigData> ItemsById => itemsById;
    public IReadOnlyList<TaskAchievementConfigData> TaskItems => taskItems;
    public IReadOnlyList<TaskAchievementConfigData> AchievementItems => achievementItems;
    public IReadOnlyList<TaskAchievementConfigData> SevenDaySignInItems => sevenDaySignInItems;
    public bool IsLoading { get; private set; }
    public bool IsLoaded { get; private set; }
    /// <summary>领取状态所属的服务器日期，跨日后必须重新加载，不能沿用昨天的 IsReceived。</summary>
    public string ServerDailyPeriodKey => hasServerTime
        ? AdeOperationsState.GetDailyPeriodKey(serverTimeAtLoad) : string.Empty;
    public JczwApiError LastLoadError { get; private set; }

    public event ItemsChangedHandler ItemsChanged;
    public event Action Loaded;
    public event Action<JczwApiError> LoadFailed;

    public void LoadConfig()
    {
        if (IsLoading)
            return;

        IsLoading = true;
        LastLoadError = null;

        try
        {
            AdeSDK.Instance.GetJczwAchievementEvents(
                ApplyAchievementEvents,
                HandleLoadFailed);
        }
        catch (Exception exception)
        {
            // SDK/登录请求同步失败时也必须释放加载标记，否则授时与任务刷新无法再次重试。
            HandleLoadFailed(JczwApiError.FromClient("任务及服务器时间请求未能启动：" + exception.GetType().Name));
        }
    }

    public bool TryGet(int taskId, out TaskAchievementConfigData data)
    {
        return itemsById.TryGetValue(taskId, out data);
    }

    public bool TryGetCurrentServerTime(out DateTimeOffset serverTime)
    {
        if (!hasServerTime)
        {
            serverTime = default;
            return false;
        }

        float elapsedSeconds = Mathf.Max(0f, Time.realtimeSinceStartup - realtimeAtServerLoad);
        serverTime = serverTimeAtLoad.AddSeconds(elapsedSeconds);
        return true;
    }

    private void ApplyAchievementEvents(JczwAchievementEventsData response)
    {
        var nextItems = new List<TaskAchievementConfigData>();
        var nextItemsById = new Dictionary<int, TaskAchievementConfigData>();
        var nextTaskItems = new List<TaskAchievementConfigData>();
        var nextAchievementItems = new List<TaskAchievementConfigData>();
        var nextSevenDaySignInItems = new List<TaskAchievementConfigData>();

        JczwAchievementEvent[] eventConfigs = response == null ? null : response.events;
        if (eventConfigs != null)
        {
            foreach (JczwAchievementEvent source in eventConfigs)
            {
                if (source == null || !source.IsValid)
                {
                    Debug.LogWarning("忽略无效的任务或成就事件配置。");
                    continue;
                }

                if (nextItemsById.ContainsKey(source.TaskID))
                {
                    Debug.LogWarning("忽略重复的任务或成就事件 TaskID: " + source.TaskID);
                    continue;
                }

                TaskAchievementConfigData item = TaskAchievementConfigData.From(source);
                nextItems.Add(item);
                nextItemsById.Add(item.TaskID, item);

                int leadingDigit = GetLeadingDigit(item.TaskID);
                if (leadingDigit == 7)
                    nextSevenDaySignInItems.Add(item);
                else
                    ClassifyTaskTypeItem(
                        item,
                        nextTaskItems,
                        nextAchievementItems,
                        nextSevenDaySignInItems);
            }
        }

        ReplaceContents(items, nextItems);
        itemsById.Clear();
        foreach (KeyValuePair<int, TaskAchievementConfigData> pair in nextItemsById)
            itemsById.Add(pair.Key, pair.Value);
        ReplaceContents(taskItems, nextTaskItems);
        ReplaceContents(achievementItems, nextAchievementItems);
        nextSevenDaySignInItems.Sort((left, right) => left.TaskID.CompareTo(right.TaskID));
        ReplaceContents(sevenDaySignInItems, nextSevenDaySignInItems);

        UpdateServerTime(response == null ? null : response.server_time);

        int eventCount = eventConfigs == null ? 0 : eventConfigs.Length;
        if (sevenDaySignInItems.Count == 0)
        {
            Debug.LogWarning(
                "[AdeDateConfig] No seven-day sign-in events found. Total=" + eventCount);
        }
        else
        {
            Debug.Log(
                "[AdeDateConfig] Events applied. Total="
                + eventCount
                + ", SevenDaySignIn="
                + sevenDaySignInItems.Count);
        }

        IsLoading = false;
        IsLoaded = true;
        LastLoadError = null;
        NotifyItemsChanged();
        Loaded?.Invoke();
    }

    private void UpdateServerTime(string serverTime)
    {
        DateTimeOffset parsedServerTime;
        if (!DateTimeOffset.TryParse(
            serverTime,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.AssumeUniversal,
            out parsedServerTime))
        {
            hasServerTime = false;
            return;
        }

        serverTimeAtLoad = parsedServerTime;
        realtimeAtServerLoad = Time.realtimeSinceStartup;
        hasServerTime = true;
    }

    private void HandleLoadFailed(JczwApiError error)
    {
        IsLoading = false;
        LastLoadError = error;

        LogManager.Log("获取任务和成就事件失败: " +
            (error == null ? "未知错误" : error.ToString()));
        LoadFailed?.Invoke(error);
    }

    private static void ReplaceContents(
        List<TaskAchievementConfigData> destination,
        List<TaskAchievementConfigData> source)
    {
        destination.Clear();
        destination.AddRange(source);
    }

    private static void ClassifyTaskTypeItem(
        TaskAchievementConfigData item,
        List<TaskAchievementConfigData> taskDestination,
        List<TaskAchievementConfigData> achievementDestination,
        List<TaskAchievementConfigData> signInDestination)
    {
        string taskType = item.TaskType == null ? string.Empty : item.TaskType.Trim();
        if (string.Equals(taskType, DailyTaskType, StringComparison.OrdinalIgnoreCase)
            || string.Equals(taskType, WeeklyTaskType, StringComparison.OrdinalIgnoreCase))
        {
            taskDestination.Add(item);
            return;
        }

        if (string.Equals(taskType, AchievementTaskType, StringComparison.OrdinalIgnoreCase))
        {
            achievementDestination.Add(item);
            return;
        }

        if (string.Equals(taskType, SignInTaskType, StringComparison.OrdinalIgnoreCase)
            || string.Equals(taskType, "signin", StringComparison.OrdinalIgnoreCase)
            || string.Equals(taskType, "seven_day_sign_in", StringComparison.OrdinalIgnoreCase))
        {
            signInDestination.Add(item);
            return;
        }

        Debug.LogWarning(
            "Unsupported task type. TaskID=" + item.TaskID
            + ", TaskType=" + taskType);
    }

    private static int GetLeadingDigit(int taskId)
    {
        taskId = Mathf.Abs(taskId);
        while (taskId >= 10)
            taskId /= 10;

        return taskId;
    }

    private void NotifyItemsChanged()
    {
        ItemsChanged?.Invoke();
    }
}

[Serializable]
public sealed class TaskAchievementConfigData
{
    public int TaskID;
    public string TaskType;
    public string Name;
    public string Description;
    public int TargetValue;
    public int[] RewardID;
    public int[] RewardCount;

    // 保留服务端字段拼写，与 AdeSDK 返回结构保持一致。
    public int CreditsUnm;
    public bool IsReceived;

    public static TaskAchievementConfigData From(JczwAchievementEvent source)
    {
        return new TaskAchievementConfigData
        {
            TaskID = source.TaskID,
            TaskType = source.TaskType,
            Name = source.Name,
            Description = source.Description,
            TargetValue = source.TargetValue,
            RewardID = (int[])source.RewardID.Clone(),
            RewardCount = (int[])source.RewardCount.Clone(),
            CreditsUnm = source.CreditsUnm,
            IsReceived = source.IsReceived
        };
    }
}
