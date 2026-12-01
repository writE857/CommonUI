using System;
using System.Collections.Generic;
using System.Globalization;

internal static class ShareRewardRules
{
    internal const int FirstTaskId = 805001;
    internal const int LastTaskId = 805003;
    internal const int FirstInviteTaskId = 807001;
    internal const int LastInviteTaskId = 807003;

    internal static bool IsInviteTask(int taskId)
    {
        return taskId >= FirstInviteTaskId && taskId <= LastInviteTaskId;
    }

    // 共用一个领取按钮：优先普通分享可领档，再显示邀请可领档。
    // 没有可领档时显示下一个普通分享目标，普通分享已领完则显示邀请目标。
    internal static TaskAchievementConfigData FindCurrent(
        IReadOnlyList<TaskAchievementConfigData> events, bool includeInvites,
        Func<TaskAchievementConfigData, int> progress, out bool allReceived)
    {
        TaskAchievementConfigData next = null;
        TaskAchievementConfigData claimable = null;
        bool hasConfiguredTasks = false;
        if (events != null)
        {
            foreach (var item in events)
            {
                if (item == null)
                    continue;
                bool ordinary = item.TaskID >= FirstTaskId && item.TaskID <= LastTaskId;
                if (!ordinary && !(includeInvites && IsInviteTask(item.TaskID)))
                    continue;
                hasConfiguredTasks = true;
                if (item.IsReceived)
                    continue;
                if (next == null || item.TaskID < next.TaskID)
                    next = item;
                if (CanClaim(item, progress(item)) && (claimable == null || item.TaskID < claimable.TaskID))
                    claimable = item;
            }
        }
        // 按实际下发的档位判断，删减档位不会阻止完成，空配置也不会被误判为已领完。
        allReceived = hasConfiguredTasks && next == null;
        return claimable ?? next;
    }

    internal static TaskAchievementConfigData FindCurrent(
        IReadOnlyList<TaskAchievementConfigData> events, out bool allReceived)
    {
        TaskAchievementConfigData current = null;
        bool hasConfiguredTasks = false;
        if (events != null)
        {
            foreach (TaskAchievementConfigData item in events)
            {
                if (item == null || item.TaskID < FirstTaskId || item.TaskID > LastTaskId)
                    continue;

                hasConfiguredTasks = true;
                if (!item.IsReceived && (current == null || item.TaskID < current.TaskID))
                    current = item;
            }
        }

        allReceived = hasConfiguredTasks && current == null;
        return current;
    }

    internal static bool CanClaim(TaskAchievementConfigData item, int progress)
    {
        return item != null && !item.IsReceived && item.TargetValue > 0
            && progress >= item.TargetValue;
    }

    internal static string GetPeriodKey(string taskType, DateTimeOffset time)
    {
        DateTime date = time.ToOffset(TimeSpan.FromHours(8)).Date;
        string type = taskType == null ? string.Empty : taskType.Trim();
        if (string.Equals(type, "Daily", StringComparison.OrdinalIgnoreCase))
            return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (string.Equals(type, "Weekly", StringComparison.OrdinalIgnoreCase))
            return date.AddDays(-(((int)date.DayOfWeek + 6) % 7))
                .ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return "achievement";
    }
}
