using UnityEngine;
using UnityEngine.UI;

namespace CommonUI.Samples
{
    /// <summary>
    /// 图鉴的一格：解锁显示图标 + 名字，未解锁显示「？」并压暗底板。
    /// </summary>
    public sealed class GalleryCell : UIListItem
    {
        [SerializeField] private Image background;
        [SerializeField] private Image icon;
        [SerializeField] private Text nameText;
        [SerializeField] private Text questionText;

        // 底图是米黄 popup_row：解锁保持原图，未解锁压成灰，配合「？」一眼区分。
        private static readonly Color UnlockedCard = Color.white;
        private static readonly Color LockedCard = new Color(0.70f, 0.69f, 0.67f, 1f);
        private static readonly Color LockedName = new Color(0.55f, 0.51f, 0.46f, 1f);

        protected override void OnBind(object data, int index)
        {
            GalleryEntry entry = data as GalleryEntry;
            if (entry == null) return;

            bool unlocked = entry.unlocked;

            if (background != null) background.color = unlocked ? UnlockedCard : LockedCard;

            if (icon != null)
            {
                icon.gameObject.SetActive(unlocked && entry.icon != null);
                if (unlocked && entry.icon != null) icon.sprite = entry.icon;
            }

            if (questionText != null) questionText.gameObject.SetActive(!unlocked);

            if (nameText != null)
            {
                nameText.text = entry.name;
                nameText.color = unlocked ? new Color(0.24f, 0.16f, 0.11f, 1f) : LockedName;
            }
        }
    }
}
