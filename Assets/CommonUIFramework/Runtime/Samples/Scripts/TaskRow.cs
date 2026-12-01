using UnityEngine;
using UnityEngine.UI;

namespace CommonUI.Samples
{
    /// <summary>
    /// 任务列表的一行：左边任务名 + 描述，中间奖励，右边进度条 + 领取按钮。
    /// 整行和「领取」按钮都绑到 <see cref="UIListItem.RaiseClick"/>，由 <see cref="TaskWindow"/> 决定领还是提示。
    /// </summary>
    public sealed class TaskRow : UIListItem
    {
        [SerializeField] private Image background;
        [SerializeField] private Text titleText;
        [SerializeField] private Text descText;
        [SerializeField] private Text coinText;
        [SerializeField] private Text ticketText;
        [SerializeField] private Text progressText;
        [SerializeField] private Image progressFill;
        [SerializeField] private GameObject coinGroup;
        [SerializeField] private GameObject ticketGroup;
        [SerializeField] private Button claimButton;
        [SerializeField] private Text claimLabel;

        // 底图是米黄描金边的 popup_row，这里的颜色都是「乘上去」的色调，
        // 所以默认态用纯白（保持原图），可领取态压暖、已领态压灰，一眼能分辨三种状态。
        private static readonly Color ClaimableColor = new Color(0.85f, 0.44f, 0.19f, 1f);
        private static readonly Color ClaimableHover = new Color(0.94f, 0.55f, 0.27f, 1f);
        private static readonly Color ClaimedColor = new Color(0.68f, 0.66f, 0.62f, 1f);
        private static readonly Color RowReadyColor = new Color(1f, 0.94f, 0.78f, 1f);
        private static readonly Color RowNormalColor = Color.white;
        private static readonly Color TextClaimable = new Color(0.85f, 0.44f, 0.19f, 1f);
        private static readonly Color TextNormal = new Color(0.22f, 0.15f, 0.10f, 1f);
        private static readonly Color TextDone = new Color(0.45f, 0.42f, 0.38f, 1f);

        protected override void OnBind(object data, int index)
        {
            TaskEntry entry = data as TaskEntry;
            if (entry == null) return;

            if (titleText != null) titleText.text = entry.title;
            if (descText != null) descText.text = entry.desc;
            if (progressText != null) progressText.text = entry.progress + "/" + entry.goal;
            if (progressFill != null) progressFill.fillAmount = entry.Ratio;

            if (coinGroup != null) coinGroup.SetActive(entry.coinReward > 0);
            if (ticketGroup != null) ticketGroup.SetActive(entry.ticketReward > 0);
            if (coinText != null) coinText.text = "×" + entry.coinReward;
            if (ticketText != null) ticketText.text = "×" + entry.ticketReward;

            if (background != null) background.color = entry.CanClaim ? RowReadyColor : RowNormalColor;

            if (claimLabel != null)
            {
                claimLabel.text = entry.claimed ? "已领取" : entry.ReachGoal ? "领 取" : "未完成";
                claimLabel.color = entry.CanClaim ? Color.white : TextDone;
            }

            if (claimButton != null)
            {
                // 没达标 / 已领过就只做视觉禁用，点击仍然交给窗口去提示，避免「点了没反应」。
                // 走 ColorBlock 而不是直接改 Image.color：底图颜色归按钮的色板管，手动改会被状态刷新覆盖。
                Color baseColor = entry.CanClaim ? ClaimableColor : ClaimedColor;
                ColorBlock colors = claimButton.colors;
                colors.normalColor = baseColor;
                colors.highlightedColor = entry.CanClaim ? ClaimableHover : ClaimedColor;
                colors.pressedColor = baseColor * 0.9f;
                colors.selectedColor = baseColor;
                colors.disabledColor = baseColor;
                claimButton.colors = colors;
            }

            if (titleText != null)
                titleText.color = entry.CanClaim ? TextClaimable : TextNormal;
        }
    }
}
