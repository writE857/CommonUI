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

        private readonly List<TaskEntry> _tasks = new List<TaskEntry>();
        private readonly List<object> _payload = new List<object>();

        protected override void OnInit()
        {
            SampleData.FillTasks(_tasks);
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
                ShowToast("还没完成：" + entry.desc);
                return;
            }

            Claim(entry);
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

        /// <summary>发放单个任务奖励：走 DemoState，顶栏会自动飞图标 + 滚数字。</summary>
        private void Claim(TaskEntry entry, bool refresh = true)
        {
            entry.claimed = true;

            if (entry.coinReward > 0) DemoState.AddCoins(entry.coinReward, (RectTransform)transform);
            if (entry.ticketReward > 0) DemoState.AddTickets(entry.ticketReward, (RectTransform)transform);

            if (refresh)
            {
                Refresh();
                ShowToast("领取成功：" + BuildRewardText(entry));
            }
        }

        private static string BuildRewardText(TaskEntry entry)
        {
            if (entry.coinReward > 0 && entry.ticketReward > 0)
                return "金币 +" + entry.coinReward + "  兑换票 +" + entry.ticketReward;
            if (entry.coinReward > 0) return "金币 +" + entry.coinReward;
            if (entry.ticketReward > 0) return "兑换票 +" + entry.ticketReward;
            return "已记录";
        }

        public void CloseSelf()
        {
            UIManager.Instance.Close(Key);
        }
    }
}
