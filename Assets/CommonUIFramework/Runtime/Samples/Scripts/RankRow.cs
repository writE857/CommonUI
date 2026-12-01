using UnityEngine;
using UnityEngine.UI;

namespace CommonUI.Samples
{
    /// <summary>
    /// 排行榜的一行：名次 / 头像 / 昵称 / 分数。前三名名次用金、银、铜色，自己那行高亮。
    /// </summary>
    public sealed class RankRow : UIListItem
    {
        [SerializeField] private Image background;
        [SerializeField] private Text rankText;
        [SerializeField] private Image avatar;
        [SerializeField] private Text nameText;
        [SerializeField] private Text scoreText;
        [SerializeField] private GameObject selfTag;

        private static readonly Color Gold = new Color(0.95f, 0.72f, 0.18f, 1f);
        private static readonly Color Silver = new Color(0.72f, 0.75f, 0.80f, 1f);
        private static readonly Color Bronze = new Color(0.80f, 0.52f, 0.30f, 1f);
        private static readonly Color Normal = new Color(0.35f, 0.30f, 0.26f, 1f);
        // 底图是米黄 popup_row，这两个色是乘上去的色调：自己那行压暖，其它保持原图。
        private static readonly Color SelfRow = new Color(1f, 0.95f, 0.82f, 1f);
        private static readonly Color PlainRow = Color.white;

        protected override void OnBind(object data, int index)
        {
            RankEntry entry = data as RankEntry;
            if (entry == null) return;

            if (rankText != null)
            {
                rankText.text = entry.rank.ToString();
                rankText.color = entry.rank == 1 ? Gold
                    : entry.rank == 2 ? Silver
                    : entry.rank == 3 ? Bronze
                    : Normal;
            }

            if (nameText != null) nameText.text = entry.name;
            if (scoreText != null) scoreText.text = entry.score.ToString("N0");
            if (selfTag != null) selfTag.SetActive(entry.isSelf);
            if (background != null) background.color = entry.isSelf ? SelfRow : PlainRow;

            if (avatar != null)
            {
                // 头像先用同一张圆角底，靠色调区分；换成真实头像只需在这里塞 Sprite。
                // 色调压在米黄底上，太浅会「看不见」，所以用中灰占位、自己压暖。
                avatar.color = entry.isSelf
                    ? new Color(1f, 0.82f, 0.52f, 1f)
                    : new Color(0.80f, 0.76f, 0.68f, 1f);
            }
        }
    }
}
