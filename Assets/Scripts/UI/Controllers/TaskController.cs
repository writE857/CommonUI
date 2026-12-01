using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 任务窗口控制器：任务列表弹窗、任务行数据、任务领取。
/// 面板里的「领取」和任务条右边的「领取」共用 ClaimTaskReward。
/// 按钮由预制体 Inspector 绑定，代码里不注册 UnityEvent。
/// </summary>
public sealed class TaskController : UIWindowController
{
    public void OpenTaskModal()
    {
#if Ade_TT || Ade_WX
        if (Ade_Framework.GlobalCanvas.Instance != null)
        {
            Ade_Framework.GlobalCanvas.Instance.OpenUI(nameof(TaskUI));
            return;
        }
#endif
        ListModalView modal = Root.FindListModal(CommonUIRoot.ListModalIndex.Task);
        if (modal == null) return;
        modal.onRowClicked = null;
        // 面板里的「领取」和任务条右边的「领取」走同一个领取逻辑。
        modal.onActionClicked = ClaimTaskAt;
        Root.OpenListModal(modal, "任务", BuildTaskRows());
    }

    /// <summary>任务面板里点了某一行的「领取」。</summary>
    public void ClaimTaskAt(int index, Transform source)
    {
        if (Tasks == null) return;
        Vector2 origin = CoinFlyHelper.GetScreenPosition(source);
        TaskDef def = TaskAt(index);
        if (def == null || !ClaimTaskReward(def, origin)) return;
        Root.Refresh();

        // 领取后重排面板：该行变成灰色「已完成」，下一行的状态也可能变化。
        ListModalView modal = Root.FindListModal(CommonUIRoot.ListModalIndex.Task);
        if (modal != null && modal.gameObject.activeSelf) modal.SetRows(BuildTaskRows());
    }

    /// <summary>
    /// 第 index 行对应的任务。BuildTaskRows 会跳过空配置，所以不能直接用 Tasks.Get(index)，
    /// 这里按同样的「跳过 null」规则数到第 index 个。
    /// </summary>
    public TaskDef TaskAt(int index)
    {
        if (Tasks == null || index < 0) return null;
        int seen = 0;
        for (int i = 0; i < Tasks.Count; i++)
        {
            TaskDef def = Tasks.Get(i);
            if (def == null) continue;
            if (seen == index) return def;
            seen++;
        }
        return null;
    }

    public bool ClaimTaskReward(TaskDef def, Vector2 origin)
    {
        int coinsBefore = State.Coins;
        int ticketsBefore = State.Tickets;
        if (!Tasks.Claim(def)) return false;

        int coins = State.Coins - coinsBefore;
        int tickets = State.Tickets - ticketsBefore;
        Root.PlayRewardFx(RewardKind.Coin, coins, origin);
        Root.PlayRewardFx(RewardKind.Ticket, tickets, origin);
        Root.ShowToast(Root.RewardToast(coins: coins, tickets: tickets));
        return true;
    }

    // @trace UI-005
    public TaskDef CurrentTask(out bool complete)
    {
        complete = false;
        if (Tasks == null) return null;
        for (int i = 0; i < Tasks.Count; i++)
        {
            TaskDef def = Tasks.Get(i);
            if (def == null || Tasks.IsClaimed(def)) continue;
            complete = Tasks.IsComplete(def);
            return def;
        }
        return null;
    }

    public List<ListRowData> BuildTaskRows()
    {
        var rows = new List<ListRowData>();
        if (Tasks == null || State == null) return rows;
        for (int i = 0; i < Tasks.Count; i++)
        {
            TaskDef def = Tasks.Get(i);
            if (def == null) continue;
            int current = Mathf.Min(State.GetTaskProgress(def.id), def.target);
            bool complete = Tasks.IsComplete(def);
            bool claimed = Tasks.IsClaimed(def);
            rows.Add(new ListRowData
            {
                title = def.title,
                progress = def.target > 0 ? current / (float)def.target : 0f,
                progressText = $"（{current}/{def.target}）",
                icon = true,
                reward = TaskRewardAmount(def),
                rewardName = TaskRewardName(def),
                action = true,
                actionLabel = claimed ? "已完成" : (complete ? "领取" : "未完成"),
                actionEnabled = complete && !claimed
            });
        }
        return rows;
    }

    /// <summary>任务奖励数量（模板里一行只展示一种奖励，金币优先）。</summary>
    public static string TaskRewardAmount(TaskDef def)
    {
        int amount = def.rewardCoins > 0 ? def.rewardCoins : def.rewardTickets;
        return "×" + amount;
    }

    /// <summary>任务奖励名称。</summary>
    public static string TaskRewardName(TaskDef def)
    {
        if (def.rewardCoins > 0 && def.rewardTickets > 0) return "金币 + 兑换票";
        if (def.rewardTickets > 0) return "兑换票";
        return "金币";
    }
}
