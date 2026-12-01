using Ade_Framework.Integration;
using System;
using System.Collections.Generic;
using Ade_Framework;
using UnityEngine;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>Which config list this window renders.</summary>
public enum TaskContentSource
{
    /// <summary>Daily/weekly tasks (TaskUI).</summary>
    Daily = 0,

    /// <summary>Cumulative achievements (AchievementUI).</summary>
    Achievement = 1
}

/// <summary>
/// Reconciles task/achievement rows without rebuilding them on each progress tick.
/// The same row logic serves both the task screen and the achievement screen;
/// <see cref="contentSource"/> decides which config list is rendered.
/// </summary>
public class TaskContentUI : MonoBehaviour
{
    public RectTransform TaskContent;

    /// <summary>Data source; the achievement prefab serialises this as Achievement.</summary>
    public TaskContentSource contentSource = TaskContentSource.Daily;

    /// <summary>Name of the window that owns this list, used when a row closes it.</summary>
    public string windowName = PathDataNameClass.TaskUI;

    private readonly Dictionary<int, TaskUIItem> spawnedItems = new Dictionary<int, TaskUIItem>();
    private readonly List<TaskAchievementConfigData> visibleTasks = new List<TaskAchievementConfigData>();
    // 阶梯任务每族只展示一档：nextTier 是最小未领取档，lastTier 用于整族领完后的收尾展示。
    private readonly Dictionary<long, TaskAchievementConfigData> nextTierByFamily =
        new Dictionary<long, TaskAchievementConfigData>();
    private readonly Dictionary<long, TaskAchievementConfigData> lastTierByFamily =
        new Dictionary<long, TaskAchievementConfigData>();
    private readonly List<int> removedIds = new List<int>();
    private readonly HashSet<int> visibleIds = new HashSet<int>();
    private AdeDateConfig dateConfig;
    private GameObject itemPrefab;
    private bool isInitialized;
    private bool progressEventsBound;
#if UNITY_EDITOR
    // 「RentPool ▸ 后端配置拉取」面板写入的原始 achievementConfigs 响应。
    // 仅编辑器预览用：让每日任务列表显示后端任务标题/描述/目标/奖励，进度仍为 0、按钮不可领。
    private const string BackendAchievementSessionKey = "RentPool.BackendConfig.AchievementConfigs";
    private static string backendJsonCache = string.Empty;
    private static List<TaskAchievementConfigData> backendRowsCache;
#endif
#if UNITY_EDITOR
    private static readonly TaskAchievementConfigData[] EditorSampleTasks =
    {
        new TaskAchievementConfigData
        {
            TaskID = 810001,
            TaskType = "Daily",
            Name = "完成一局经典模式",
            Description = "完成任意一局经典模式",
            TargetValue = 1,
            RewardID = new[] { 101 },
            RewardCount = new[] { 1 },
            CreditsUnm = 20
        },
        new TaskAchievementConfigData
        {
            TaskID = 820001,
            TaskType = "Daily",
            Name = "分享给好友",
            Description = "分享游戏 1 次",
            TargetValue = 1,
            CreditsUnm = 1
        },
        new TaskAchievementConfigData
        {
            TaskID = 830001,
            TaskType = "Daily",
            Name = "挑战一次",
            Description = "参与每日挑战 1 次",
            TargetValue = 1,
            CreditsUnm = 10
        }
    };
#endif

    public void Init()
    {
        if (isInitialized)
            return;
        isInitialized = true;
        ResolveReferences();
        ResolveConfig();
        SubscribeToProgressEvents();
        Refresh();
    }

    public void Refresh()
    {
        if (!isInitialized)
        {
            Init();
            return;
        }

        ResolveReferences();
        ResolveConfig();
        SubscribeToProgressEvents();
        if (TaskContent == null)
            return;

        visibleTasks.Clear();
        visibleIds.Clear();
        nextTierByFamily.Clear();
        lastTierByFamily.Clear();
#if UNITY_EDITOR
        bool backendPreview = contentSource == TaskContentSource.Daily && TryCollectBackendRows();
#else
        bool backendPreview = false;
#endif
        if (!backendPreview)
        {
            if (dateConfig != null && contentSource == TaskContentSource.Achievement)
            {
                // 只展示通用运营成就；同族领取后由下一档顶上。
                // 整族全部领完后保留最后一档。
                CollectTiers(dateConfig.AchievementItems, "achievement", true);
            }
            else if (dateConfig != null)
            {
                // 每日/每周任务同样只保留当前档；整族领完即从列表消失，等跨日重置。
                CollectTiers(dateConfig.TaskItems, "Daily", false);
                CollectTiers(dateConfig.TaskItems, "Weekly", false);
            }
        }
#if UNITY_EDITOR
        bool hasConfiguredDailyTasks = dateConfig != null && dateConfig.TaskItems.Count > 0;
        if (!backendPreview && contentSource == TaskContentSource.Daily && visibleTasks.Count == 0
            && !hasConfiguredDailyTasks)
        {
            foreach (TaskAchievementConfigData sample in EditorSampleTasks)
                AddVisible(sample);
        }
#endif
        visibleTasks.Sort(TaskAchievementSortUtility.CompareConsolidated);

        bool layoutChanged = false;
        removedIds.Clear();
        foreach (KeyValuePair<int, TaskUIItem> pair in spawnedItems)
        {
            if (!visibleIds.Contains(pair.Key) || pair.Value == null)
                removedIds.Add(pair.Key);
        }
        foreach (int id in removedIds)
        {
            TaskUIItem view = spawnedItems[id];
            if (view != null)
            {
                view.ClaimSucceeded -= Refresh;
                view.gameObject.SetActive(false);
                Destroy(view.gameObject);
            }
            spawnedItems.Remove(id);
            layoutChanged = true;
        }

        for (int index = 0; index < visibleTasks.Count; index++)
        {
            TaskAchievementConfigData item = visibleTasks[index];
            TaskUIItem view;
            if (!spawnedItems.TryGetValue(item.TaskID, out view))
            {
                if (itemPrefab == null)
                    itemPrefab = ResourcesManager.Instance.LoadSync<GameObject>(PathDataNameClass.TaskUIItem);
                if (itemPrefab == null)
                {
                    Debug.LogError("[TaskContentUI] 找不到任务条目预制体 TaskUIItem。", this);
                    break;
                }
                GameObject instance = Instantiate(itemPrefab, TaskContent);
                instance.name = "TaskUIItem_" + item.TaskID;
                UIButtonBounce.AttachHierarchy(instance.transform);
                view = instance.GetComponent<TaskUIItem>();
                if (view == null)
                    view = instance.AddComponent<TaskUIItem>();
                view.ClaimSucceeded += Refresh;
                spawnedItems.Add(item.TaskID, view);
                layoutChanged = true;
            }
            view.ownerWindowName = windowName;
            view.Init(item);
            if (view.transform.GetSiblingIndex() != index)
            {
                view.transform.SetSiblingIndex(index);
                layoutChanged = true;
            }
        }
        if (layoutChanged)
            LayoutRebuilder.MarkLayoutForRebuild(TaskContent);
    }

    /// <summary>
    /// 阶梯任务只保留一档：同族取 ID 最小的未领取档，领取后由下一档覆盖上来。
    /// 只负责挑出展示行，不修改后端配置里的 IsReceived。
    /// </summary>
    private void CollectTiers(IReadOnlyList<TaskAchievementConfigData> items, string taskType,
        bool keepCompletedFamily)
    {
        if (items == null)
            return;

        foreach (TaskAchievementConfigData item in items)
        {
            if (item == null || !IsOperationsTask(item.TaskID))
                continue;
            if (!string.Equals(item.TaskType?.Trim(), taskType, StringComparison.OrdinalIgnoreCase))
                continue;

            long family = GetTierFamily(item.TaskID, taskType);
            if (!lastTierByFamily.TryGetValue(family, out TaskAchievementConfigData last)
                || item.TaskID > last.TaskID)
                lastTierByFamily[family] = item;

            if (item.IsReceived)
                continue;
            if (!nextTierByFamily.TryGetValue(family, out TaskAchievementConfigData next)
                || item.TaskID < next.TaskID)
                nextTierByFamily[family] = item;
        }

        foreach (TaskAchievementConfigData item in nextTierByFamily.Values)
            AddVisible(item);

        if (!keepCompletedFamily)
            return;
        foreach (KeyValuePair<long, TaskAchievementConfigData> pair in lastTierByFamily)
        {
            if (!nextTierByFamily.ContainsKey(pair.Key))
                AddVisible(pair.Value);
        }
    }

    private void AddVisible(TaskAchievementConfigData item)
    {
        if (item == null || !visibleIds.Add(item.TaskID))
            return;
        visibleTasks.Add(item);
    }

#if UNITY_EDITOR
    /// <summary>
    /// 编辑器下把「后端配置拉取」面板缓存的任务表填入每日任务列表。
    /// 返回 true 表示已接管列表，不再使用本地 AdeDateConfig / 示例任务。
    /// </summary>
    private bool TryCollectBackendRows()
    {
        string json = SessionState.GetString(BackendAchievementSessionKey, string.Empty);
        if (string.IsNullOrEmpty(json)) return false;
        if (backendRowsCache == null || json != backendJsonCache)
        {
            backendJsonCache = json;
            backendRowsCache = ParseBackendRows(json);
        }
        if (backendRowsCache == null || backendRowsCache.Count == 0) return false;
        foreach (TaskAchievementConfigData row in backendRowsCache)
            AddVisible(row);
        return true;
    }

    private static List<TaskAchievementConfigData> ParseBackendRows(string json)
    {
        BackendResponse response;
        try { response = JsonUtility.FromJson<BackendResponse>(json); }
        catch { return null; }
        if (response == null || response.data == null || response.data.rows == null) return null;

        var list = new List<TaskAchievementConfigData>();
        foreach (BackendRow row in response.data.rows)
        {
            if (row == null || row.TaskID <= 0 || row.TaskID >= 500000) continue;
            string type = row.TaskType == null ? string.Empty : row.TaskType.Trim();
            // 每日任务面板只放 Daily / Weekly；achievement 由成就专页展示。
            bool daily = string.Equals(type, "Daily", StringComparison.OrdinalIgnoreCase);
            bool weekly = string.Equals(type, "Weekly", StringComparison.OrdinalIgnoreCase);
            if (!daily && !weekly) continue;

            list.Add(new TaskAchievementConfigData
            {
                TaskID = row.TaskID,
                TaskType = row.TaskType,
                Name = row.Name,
                Description = row.Description,
                TargetValue = Mathf.Max(1, row.TargetValue),
                RewardID = ParseIntArray(row.RewardID),
                RewardCount = ParseIntArray(row.RewardCount),
                CreditsUnm = Mathf.Max(0, row.CreditsUnm),
                IsReceived = false
            });
        }
        return list;
    }

    private static int[] ParseIntArray(string value)
    {
        if (string.IsNullOrEmpty(value)) return new int[0];
        string inner = value.Trim().Trim('[', ']');
        if (string.IsNullOrWhiteSpace(inner)) return new int[0];
        string[] pieces = inner.Split(',');
        var result = new List<int>(pieces.Length);
        for (int i = 0; i < pieces.Length; i++)
        {
            int parsed;
            if (int.TryParse(pieces[i].Trim(), out parsed)) result.Add(parsed);
        }
        return result.ToArray();
    }

    [Serializable]
    private sealed class BackendResponse { public BackendData data; }

    [Serializable]
    private sealed class BackendData { public List<BackendRow> rows; }

    [Serializable]
    private sealed class BackendRow
    {
        public int TaskID;
        public string TaskType;
        public string Name;
        public string Description;
        public int TargetValue;
        public string RewardID;
        public string RewardCount;
        public int CreditsUnm;
    }
#endif

    /// <summary>
    /// 运营任务按千位前缀与周期分档，避免每日和每周的同类任务相互覆盖。
    /// </summary>
    private static long GetTierFamily(int taskId, string taskType)
    {
        long prefix = taskId / 1000L;
        long period = string.Equals(taskType, "Weekly", StringComparison.OrdinalIgnoreCase) ? 1L
            : string.Equals(taskType, "achievement", StringComparison.OrdinalIgnoreCase) ? 2L : 0L;
        return (prefix << 2) | period;
    }

    private static bool IsOperationsTask(int taskId)
    {
        if (taskId <= 0)
            return false;
        while (taskId >= 10)
            taskId /= 10;

        // 7 开头签到、9 开头榜单奖励由各自专页展示；玩法任务不属于导出模板。
        return taskId == 8;
    }

    private void ResolveConfig()
    {
        if (dateConfig != null)
            return;
        dateConfig = ConfigManager.Instance.GetConfig<AdeDateConfig>(nameof(AdeDateConfig));
        if (dateConfig != null)
            dateConfig.ItemsChanged += Refresh;
    }

    private void ResolveReferences()
    {
        if (TaskContent != null)
            return;
        ScrollRect scroll = GetComponentInChildren<ScrollRect>(true);
        if (scroll != null)
            TaskContent = scroll.content;
    }

    private void OnEnable()
    {
        if (!isInitialized)
            return;
        SubscribeToProgressEvents();
        Refresh();
        RefreshBackendConfig();
    }

    public void RefreshBackendConfig()
    {
        ResolveConfig();
        // The server owns received state, including daily/weekly rollover while this panel was closed.
        if (dateConfig != null)
            dateConfig.LoadConfig();
    }

    private void OnDisable()
    {
        UnsubscribeFromProgressEvents();
    }

    private void SubscribeToProgressEvents()
    {
        if (progressEventsBound || !isInitialized
            || !AdeOperationsServices.TryGetInstance(out AdeOperationsServices manager))
            return;
        manager.AchievementProgressChanged += Refresh;
        manager.AchievementUnlockChanged += Refresh;
        progressEventsBound = true;
    }

    private void UnsubscribeFromProgressEvents()
    {
        if (!progressEventsBound)
            return;
        progressEventsBound = false;
        if (!AdeOperationsServices.TryGetInstance(out AdeOperationsServices manager))
            return;
        manager.AchievementProgressChanged -= Refresh;
        manager.AchievementUnlockChanged -= Refresh;
    }

    private void OnDestroy()
    {
        if (dateConfig != null)
            dateConfig.ItemsChanged -= Refresh;
        UnsubscribeFromProgressEvents();
        foreach (TaskUIItem view in spawnedItems.Values)
        {
            if (view != null)
                view.ClaimSucceeded -= Refresh;
        }
    }
}
