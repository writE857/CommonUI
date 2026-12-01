using System;
using UnityEngine;

// @trace UI-005, UI-012
[Serializable]
public sealed class TaskDef
{
    public string id;
    public string trigger;
    public string title;
    [Min(1)] public int target = 1;
    [Min(0)] public int rewardCoins;
    [Min(0)] public int rewardTickets;
}

[CreateAssetMenu(fileName = "TaskConfig", menuName = "Common UI/Task Config")]
public sealed class TaskConfig : ScriptableObject
{
    public TaskDef[] tasks = Array.Empty<TaskDef>();

    private void OnValidate()
    {
        if (tasks == null) return;
        for (int i = 0; i < tasks.Length; i++)
        {
            if (tasks[i] == null) continue;
            if (string.IsNullOrWhiteSpace(tasks[i].id)) tasks[i].id = "TASK-" + (i + 1).ToString("000");
            tasks[i].target = Mathf.Max(1, tasks[i].target);
        }
    }
}
