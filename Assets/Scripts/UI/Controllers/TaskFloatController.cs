using UnityEngine;

/// <summary>
/// 任务条窗口控制器：刷新任务条、点击任务条信息区、直接领取当前任务。
/// 按钮事件由预制体 Inspector 绑定，代码里不注册 UnityEvent。
/// </summary>
public sealed class TaskFloatController : UIWindowController
{
    public void RefreshTaskFloat()
    {
        if (Root.TaskFloat == null || Tasks == null) return;
        TaskController controller = FindFirstObjectByType<TaskController>(FindObjectsInactive.Include);
        if (controller == null) return;
        bool complete;
        TaskDef def = controller.CurrentTask(out complete);
        if (def == null)
        {
            Root.TaskFloat.title.text = "任务已全部完成";
            Root.TaskFloat.SetTaskDetails(string.Empty, 0, 0);
            if (Root.TaskFloat.dot != null) Root.TaskFloat.dot.SetActive(false);
            return;
        }

        Root.TaskFloat.title.text = def.title;
        int current = Mathf.Min(State.GetTaskProgress(def.id), def.target);
        string accent = Theme != null ? ColorUtility.ToHtmlStringRGB(Theme.textSecondary) : "6B6B6B";
        Root.TaskFloat.SetTaskDetails($"<color=#{accent}>{current}/{def.target}</color>", def.rewardCoins, def.rewardTickets);
        if (Root.TaskFloat.dot != null) Root.TaskFloat.dot.SetActive(complete);
    }

    public void OpenTaskModal()
    {
        TaskController controller = FindFirstObjectByType<TaskController>(FindObjectsInactive.Include);
        if (controller != null) controller.OpenTaskModal();
    }

    /// <summary>任务条右侧信息区的点击：已完成就直接领，未完成就打开面板看全部任务。</summary>
    public void OnTaskBodyClicked()
    {
        TaskController controller = FindFirstObjectByType<TaskController>(FindObjectsInactive.Include);
        if (controller == null) return;
        bool complete;
        TaskDef def = controller.CurrentTask(out complete);
        if (complete && def != null) ClaimCurrentTask();
        else controller.OpenTaskModal();
    }

    /// <summary>直接领当前这条任务（不弹面板），领完任务条会自动切到下一条。</summary>
    public void ClaimCurrentTask()
    {
        TaskController controller = FindFirstObjectByType<TaskController>(FindObjectsInactive.Include);
        if (controller == null) return;
        bool complete;
        TaskDef def = controller.CurrentTask(out complete);
        if (def == null || !complete || Tasks == null) return;
        Vector2 origin = CoinFlyHelper.GetScreenPosition(Root.TaskFloat.bodyButton.transform);
        if (!controller.ClaimTaskReward(def, origin)) return;
        // Claim 内部会 Notify → Refresh → RefreshTaskFloat，任务条会自动切到下一条。
        Debug.Log("[TaskBar] claimed " + def.id);
    }
}
