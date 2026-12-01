using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CommonUI.Samples
{
    /// <summary>
    /// 任务窗（Dialog 层）：顶部完成度、中间任务列表、底部一键领取。
    ///
    /// 排版：板 900×1240，标题条 + 完成度行 + 760×860 滚动区 + 底部按钮。
    /// 复用：列表是 <see cref="UIListView"/> + <see cref="TaskRow"/> 行预制体，
    /// 换任务系统只需要改 <see cref="SampleData.FillTasks"/> 的数据来源。
    /// </summary>
    public sealed class TaskWindow : UIWindow
    {
        [SerializeField] private UIListView listView;
        [SerializeField] private Text summaryText;
        [SerializeField] private Image summaryFill;
        [SerializeField] private Button claimAllButton;
        [SerializeField] private Text claimAllLabel;

        [Tooltip("奖励图标表，下标 = TaskRewardKind：0 金币 / 1 兑换票 / 2 体力")]
        [SerializeField] private Sprite[] rewardIcons;

        private readonly List<TaskEntry> _tasks = new List<TaskEntry>();
        private readonly List<object> _payload = new List<object>();

        protected override void OnInit()
        {
            SampleData.FillTasks(_tasks, rewardIcons);
            if (listView != null) listView.ItemClicked += HandleItemClicked;
        }

        protected override void OnOpen(object payload)
        {
            Refresh();
        }

        protected override void OnRefresh()
        {
            Refresh();
        }

        private void Refresh()
        {
            if (listView == null) return;

            _payload.Clear();
            for (int i = 0; i < _tasks.Count; i++) _payload.Add(_tasks[i]);
            listView.SetItems(_payload);

            int done = 0;
            for (int i = 0; i < _tasks.Count; i++) if (_tasks[i].ReachGoal) done++;

            if (summaryText != null) summaryText.text = "今日进度  " + done + "/" + _tasks.Count;
            if (summaryFill != null) summaryFill.fillAmount = _tasks.Count == 0 ? 0f : done / (float)_tasks.Count;

            bool anyClaimable = CountClaimable() > 0;
            if (claimAllButton != null) claimAllButton.interactable = anyClaimable;
            if (claimAllLabel != null)
            {
                int count = CountClaimable();
                claimAllLabel.text = count > 0 ? "一键领取 (" + count + ")" : "暂无可领取";
            }
        }

        private int CountClaimable()
        {
            int count = 0;
            for (int i = 0; i < _tasks.Count; i++) if (_tasks[i].CanClaim) count++;
            return count;
        }

        private void HandleItemClicked(UIListItem item)
        {
            TaskRow row = item as TaskRow;
            if (row == null || row.Index < 0 || row.Index >= _tasks.Count) return;

            TaskEntry entry = _tasks[row.Index];
            if (entry.claimed)
            {
                ShowToast("奖励已经领过了");
                return;
            }

            if (!entry.ReachGoal)
            {
                GoTo(entry);
                return;
            }

            Claim(entry);
        }

        /// <summary>「前往」：配了 goToWindow 就打开对应窗口，否则只提示。</summary>
        private void GoTo(TaskEntry entry)
        {
            if (!string.IsNullOrEmpty(entry.goToWindow))
            {
                UIManager.Instance.Open(entry.goToWindow);
                return;
            }

            ShowToast("去完成：" + entry.desc);
        }

        /// <summary>预制体里「一键领取」按钮的绑定目标。</summary>
        public void ClaimAll()
        {
            int count = 0;
            for (int i = 0; i < _tasks.Count; i++)
            {
                if (!_tasks[i].CanClaim) continue;
                Claim(_tasks[i], false);
                count++;
            }

            if (count == 0)
            {
                ShowToast("没有可领取的任务奖励");
                return;
            }

            Refresh();
            ShowToast("一键领取完成，共 " + count + " 项");
        }

        /// <summary>发放单个任务奖励：按奖励格逐项走 DemoState，顶栏会自动飞图标 + 滚数字。</summary>
        private void Claim(TaskEntry entry, bool refresh = true)
        {
            entry.claimed = true;

            for (int i = 0; i < entry.rewards.Count; i++)
            {
                TaskReward reward = entry.rewards[i];
                switch (reward.kind)
                {
                    case TaskRewardKind.Coin:
                        DemoState.AddCoins(reward.amount, (RectTransform)transform);
                        break;
                    case TaskRewardKind.Ticket:
                        DemoState.AddTickets(reward.amount, (RectTransform)transform);
                        break;
                    case TaskRewardKind.Stamina:
                        DemoState.AddStamina(reward.amount, (RectTransform)transform);
                        break;
                }
            }

            if (refresh)
            {
                Refresh();
                ShowToast("领取成功：" + BuildRewardText(entry));
            }
        }

        private static string BuildRewardText(TaskEntry entry)
        {
            if (entry.rewards.Count == 0) return "已记录";

            System.Text.StringBuilder builder = new System.Text.StringBuilder();
            for (int i = 0; i < entry.rewards.Count; i++)
            {
                if (i > 0) builder.Append("  ");
                builder.Append(NameOf(entry.rewards[i].kind));
                builder.Append(" +");
                builder.Append(entry.rewards[i].amount);
            }
            return builder.ToString();
        }

        private static string NameOf(TaskRewardKind kind)
        {
            switch (kind)
            {
                case TaskRewardKind.Coin: return "金币";
                case TaskRewardKind.Ticket: return "兑换票";
                case TaskRewardKind.Stamina: return "体力";
                default: return "奖励";
            }
        }

        public void CloseSelf()
        {
            UIManager.Instance.Close(Key);
        }
    }
}
