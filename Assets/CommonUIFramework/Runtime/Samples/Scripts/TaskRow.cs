using UnityEngine;
using UnityEngine.UI;

namespace CommonUI.Samples
{
    /// <summary>
    /// 任务列表的一行（760×220）：
    /// 上排「任务描述 +（进度/目标）」，下排一排奖励格（图标 + 数量），最右边「前往 / 领取」。
    /// 整行和右侧按钮都绑到 <see cref="UIListItem.RaiseClick"/>，由 <see cref="TaskWindow"/> 决定领还是跳转。
    /// </summary>
    public sealed class TaskRow : UIListItem
    {
        [SerializeField] private Image background;
        [SerializeField] private Text titleText;

        [Tooltip("奖励格，按数据个数开关；预制体里摆 4 个，够用了")]
        [SerializeField] private TaskRewardSlot[] rewardSlots;

        [SerializeField] private Button actionButton;
        [SerializeField] private Text actionLabel;

        // 底图是米黄描金边的 popup_row，这里的颜色都是「乘上去」的色调，
        // 所以默认态用纯白（保持原图），可领取态压暖、已领态压灰，一眼能分辨三种状态。
        private static readonly Color RowReady = new Color(1f, 0.94f, 0.78f, 1f);
        private static readonly Color RowNormal = Color.white;
        private static readonly Color RowClaimed = new Color(0.90f, 0.89f, 0.86f, 1f);

        private static readonly Color ActionClaimable = new Color(0.85f, 0.44f, 0.19f, 1f);
        private static readonly Color ActionClaimableHover = new Color(0.94f, 0.55f, 0.27f, 1f);
        private static readonly Color ActionGo = new Color(0.34f, 0.58f, 0.36f, 1f);
        private static readonly Color ActionGoHover = new Color(0.42f, 0.66f, 0.44f, 1f);
        private static readonly Color ActionDone = new Color(0.66f, 0.64f, 0.60f, 1f);

        protected override void OnBind(object data, int index)
        {
            TaskEntry entry = data as TaskEntry;
            if (entry == null) return;

            if (titleText != null)
            {
                titleText.text = entry.title + "（" + entry.progress + "/" + entry.goal + "）";
                titleText.color = entry.CanClaim ? ActionClaimable : new Color(0.22f, 0.15f, 0.10f, 1f);
            }

            BindRewards(entry);

            if (background != null)
                background.color = entry.claimed ? RowClaimed : entry.CanClaim ? RowReady : RowNormal;

            if (actionLabel != null) actionLabel.text = LabelOf(entry);
            ApplyButtonColors(entry);
        }

        private void BindRewards(TaskEntry entry)
        {
            if (rewardSlots == null) return;

            for (int i = 0; i < rewardSlots.Length; i++)
            {
                if (rewardSlots[i] == null) continue;

                if (i < entry.rewards.Count) rewardSlots[i].Bind(entry.rewards[i].icon, entry.rewards[i].amount);
                else rewardSlots[i].Hide();
            }
        }

        private static string LabelOf(TaskEntry entry)
        {
            if (entry.claimed) return "已领取";
            return entry.ReachGoal ? "领 取" : "前 往";
        }

        /// <summary>
        /// 按钮着色走 ColorBlock：底图颜色归按钮的色板管，直接改 Image.color 会被状态刷新覆盖。
        /// 未完成时是「前往」的绿色，可领取时换成橙色，已领取压灰。
        /// </summary>
        private void ApplyButtonColors(TaskEntry entry)
        {
            if (actionButton == null) return;

            Color baseColor = entry.claimed ? ActionDone : entry.CanClaim ? ActionClaimable : ActionGo;
            Color hover = entry.claimed ? ActionDone : entry.CanClaim ? ActionClaimableHover : ActionGoHover;

            ColorBlock colors = actionButton.colors;
            colors.normalColor = baseColor;
            colors.highlightedColor = hover;
            colors.pressedColor = baseColor * 0.9f;
            colors.selectedColor = baseColor;
            colors.disabledColor = baseColor;
            actionButton.colors = colors;
        }
    }
}
