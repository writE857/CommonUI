using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CommonUI.Samples
{
    /// <summary>
    /// 图鉴窗（Dialog 层）：标题条 + 完成度条 + 4 列网格。
    ///
    /// 排版：板 900×1240，760×880 滚动区，格子 180×210、列距 14，整体居中。
    /// 复用：网格就是 <see cref="UIListView"/> 的 columns &gt; 1 模式，格子是 <see cref="GalleryCell"/> 预制体；
    /// 换图鉴只改 <see cref="SampleData.FillGallery"/>，图标表挂在窗口的 icons 数组上（换皮不用动数据）。
    /// </summary>
    public sealed class GalleryWindow : UIWindow
    {
        [SerializeField] private UIListView listView;
        [SerializeField] private Text summaryText;
        [SerializeField] private Image summaryFill;

        [Tooltip("图鉴图标表，数据里只带索引即可；换皮只换这个数组")]
        [SerializeField] private Sprite[] icons;

        private readonly List<GalleryEntry> _gallery = new List<GalleryEntry>();
        private readonly List<object> _payload = new List<object>();

        protected override void OnInit()
        {
            if (listView != null) listView.ItemClicked += HandleItemClicked;
        }

        protected override void OnOpen(object payload)
        {
            SampleData.FillGallery(_gallery, icons);
            Refresh();
        }

        protected override void OnRefresh()
        {
            Refresh();
        }

        private void Refresh()
        {
            if (listView != null)
            {
                _payload.Clear();
                for (int i = 0; i < _gallery.Count; i++) _payload.Add(_gallery[i]);
                listView.SetItems(_payload);
            }

            int unlocked = 0;
            for (int i = 0; i < _gallery.Count; i++) if (_gallery[i].unlocked) unlocked++;

            if (summaryText != null) summaryText.text = "已解锁  " + unlocked + "/" + _gallery.Count;
            if (summaryFill != null) summaryFill.fillAmount = _gallery.Count == 0 ? 0f : unlocked / (float)_gallery.Count;
        }

        private void HandleItemClicked(UIListItem item)
        {
            GalleryCell cell = item as GalleryCell;
            if (cell == null || cell.Index < 0 || cell.Index >= _gallery.Count) return;

            GalleryEntry entry = _gallery[cell.Index];
            ShowToast(entry.unlocked ? entry.desc : "还没解锁：" + entry.desc);
        }

        public void CloseSelf()
        {
            UIManager.Instance.Close(Key);
        }
    }
}
