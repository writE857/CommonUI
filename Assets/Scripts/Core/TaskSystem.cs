using UnityEngine;
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
#endif
// @trace UI-005, UI-012
public sealed class TaskSystem
{
    private readonly GameConfig _config;
    private readonly TaskConfig _tasks;
    private readonly PlayerState _state;

    public TaskSystem(GameConfig config, TaskConfig tasks, PlayerState state)
    {
        _config = config;
        _tasks = tasks;
        _state = state;
    }

#if UNITY_EDITOR
    // 「后端配置拉取」面板写入的原始 achievementConfigs 响应；只用于编辑器里预览任务表。
    private const string AchievementConfigSessionKey = "RentPool.BackendConfig.AchievementConfigs";
    private static string backendJsonCache = string.Empty;
    private static List<TaskDef> backendDefsCache;
    private static bool backendDiagnosticLogged;

    /// <summary>面板拉到新任务配置后清缓存，任务面板下次打开即显示新数据。</summary>
    public static void NotifyBackendConfigPreview()
    {
        backendJsonCache = string.Empty;
        backendDefsCache = null;
        backendDiagnosticLogged = false;
        Debug.Log("[TaskSystem] 后端任务配置已更新，缓存已清空。");
    }

    private static List<TaskDef> TryLoadBackendDefs()
    {
        string json = SessionState.GetString(AchievementConfigSessionKey, string.Empty);
        if (string.IsNullOrEmpty(json))
        {
            if (!backendDiagnosticLogged)
            {
                backendDiagnosticLogged = true;
                Debug.LogWarning("[TaskSystem] 编辑器会话里没有后端任务配置：" + AchievementConfigSessionKey
                    + "。请先在「RentPool ▸ 后端配置拉取」面板登录并点「任务配置」，然后重进 Play Mode。");
            }
            return null;
        }
        if (backendDefsCache != null && json == backendJsonCache) return backendDefsCache;

        AchievementConfigResponse response;
        try { response = JsonUtility.FromJson<AchievementConfigResponse>(json); }
        catch { return null; }
        if (response == null || response.data == null || response.data.rows == null) return null;

        var list = new List<TaskDef>();
        var dailyFlag = new Dictionary<string, bool>();
        foreach (var row in response.data.rows)
        {
            if (row == null) continue;
            // 项目 1：210/212/215/219 是常规任务；500=广告、600=VIP、700=周任务、801=入口有奖，不进任务面板。
            if (row.TaskID <= 0 || row.TaskID >= 500000) continue;
            string type = row.TaskType == null ? string.Empty : row.TaskType.Trim();
            bool daily = string.Equals(type, "Daily", StringComparison.OrdinalIgnoreCase);
            if (!daily && !string.Equals(type, "achievement", StringComparison.OrdinalIgnoreCase)) continue;

            int coins = 0, tickets = row.CreditsUnm > 0 ? row.CreditsUnm : 0;
            int[] ids = ParseBackendIntArray(row.RewardID);
            int[] counts = ParseBackendIntArray(row.RewardCount);
            for (int i = 0; i < ids.Length && i < counts.Length; i++)
                if (ids[i] == 101 && counts[i] > 0) coins += counts[i];

            string id = "backend:" + row.TaskID;
            dailyFlag[id] = daily;
            list.Add(new TaskDef
            {
                id = id,
                trigger = string.Empty,   // 本地行为不触发后端任务，进度只作配置预览
                title = row.Name,
                target = Mathf.Max(1, row.TargetValue),
                rewardCoins = coins,
                rewardTickets = tickets
            });
        }
        if (list.Count == 0) return null;

        list.Sort((left, right) =>
        {
            bool leftDaily = dailyFlag.TryGetValue(left.id, out bool ld) && ld;
            bool rightDaily = dailyFlag.TryGetValue(right.id, out bool rd) && rd;
            int period = leftDaily == rightDaily ? 0 : (leftDaily ? -1 : 1);
            if (period != 0) return period;
            return string.CompareOrdinal(left.id, right.id);
        });

        backendJsonCache = json;
        backendDefsCache = list;
        if (!backendDiagnosticLogged)
        {
            backendDiagnosticLogged = true;
            Debug.Log("[TaskSystem] 编辑器任务面板已切换到后端任务表，共 " + list.Count + " 条。");
        }
        return list;
    }

    private static int[] ParseBackendIntArray(string value)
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
    private sealed class AchievementConfigResponse { public AchievementConfigData data; }

    [Serializable]
    private sealed class AchievementConfigData { public List<AchievementConfigRow> rows; }

    [Serializable]
    private sealed class AchievementConfigRow
    {
        public int TaskID;
        public string TaskType;
        public string Name;
        public string Description;
        public int TargetValue;
        public int CreditsUnm;
        public string RewardID;
        public string RewardCount;
    }
#endif

    public int Count
    {
        get
        {
#if UNITY_EDITOR
            List<TaskDef> backend = TryLoadBackendDefs();
            if (backend != null) return backend.Count;
#endif
            return _tasks != null && _tasks.tasks != null ? _tasks.tasks.Length : 0;
        }
    }

    public TaskDef Get(int index)
    {
#if UNITY_EDITOR
        List<TaskDef> backend = TryLoadBackendDefs();
        if (backend != null)
            return index >= 0 && index < backend.Count ? backend[index] : null;
#endif
        return _tasks != null && _tasks.tasks != null && index >= 0 && index < _tasks.tasks.Length
            ? _tasks.tasks[index]
            : null;
    }

    public void Report(string trigger, int amount = 1)
    {
        if (_tasks == null || _tasks.tasks == null || string.IsNullOrEmpty(trigger)) return;
        for (int i = 0; i < _tasks.tasks.Length; i++)
        {
            TaskDef def = _tasks.tasks[i];
            if (def != null && def.trigger == trigger)
                _state.ReportTask(def.id, amount);
        }
    }

    public bool IsComplete(TaskDef def)
    {
        return def != null && _state.GetTaskProgress(def.id) >= def.target;
    }

    public bool IsClaimed(TaskDef def)
    {
        return def != null && _state.IsTaskClaimed(def.id);
    }

    /// <summary>领取任务奖励，返回是否真的发放。</summary>
    public bool Claim(TaskDef def)
    {
        if (def == null || !IsComplete(def) || IsClaimed(def)) return false;
        _state.AddCoins(def.rewardCoins);
        _state.AddTickets(def.rewardTickets);
        _state.MarkTaskClaimed(def.id);
        Debug.Log($"[TaskSystem] claimed {def.id}: coins+{def.rewardCoins}, tickets+{def.rewardTickets}");
        return true;
    }
}
