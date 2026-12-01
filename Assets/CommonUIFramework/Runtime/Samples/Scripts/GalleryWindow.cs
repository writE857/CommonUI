using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CommonUI.Samples
{
    /// <summary>
    /// 图鉴窗（Dialog 层）：一级分类页签 + 解锁进度 + 4 列网格。
    ///
    /// 排版：板 900×1240；标题条 → 5 个分类页签（全部 / 淡水 / 海产 / 稀有 / 传说）→ 进度行 + 进度条
    /// → 760×760 滚动区（格子 172×210、间距 14，4 列共 730，在版心里居中）→ 底部提示。
    /// 复用：页签是静态子节点（<see cref="UITabItem"/>），格子是 <see cref="GalleryCell"/> 预制体；
    /// 换图鉴只改 <see cref="SampleData.FillGallery"/>，图标表挂在窗口的 icons 数组上。
    /// </summary>
    public sealed class GalleryWindow : UIWindow
    {
        [SerializeField] private UIListView listView;
        [SerializeField] private Text summaryText;
        [SerializeField] private Image summaryFill;

        [Header("一级分类（第 0 个是「全部」，和页签顺序一致）")]
        [SerializeField] private UITabItem[] tabs;
        [SerializeField] private string[] categories = { "全部", "淡水", "海产", "稀有", "传说" };

        [Tooltip("图鉴图标表，数据里只带索引即可；换皮只换这个数组")]
        [SerializeField] private Sprite[] icons;

        private readonly List<GalleryEntry> _gallery = new List<GalleryEntry>();
        private readonly List<object> _payload = new List<object>();
        private int _category;

        protected override void OnInit()
        {
            if (listView != null) listView.ItemClicked += HandleItemClicked;
            if (tabs == null) return;
            for (int i = 0; i < tabs.Length; i++)
                if (tabs[i] != null) tabs[i].Clicked += HandleTabClicked;
        }

        protected override void OnOpen(object payload)
        {
            SampleData.FillGallery(_gallery, icons);
            SelectCategory(0);
        }

        protected override void OnRefresh()
        {
            Refresh();
        }

        private void HandleTabClicked(UITabItem tab)
        {
            if (tab == null) return;
            SelectCategory(tab.Index);
        }

        /// <summary>切一级分类：0 = 全部，其余按 <see cref="categories"/> 里的名字过滤。</summary>
        public void SelectCategory(int index)
        {
            int max = categories != null && categories.Length > 0 ? categories.Length - 1 : 0;
            _category = Mathf.Clamp(index, 0, max);

            if (tabs != null)
                for (int i = 0; i < tabs.Length; i++)
                    if (tabs[i] != null) tabs[i].SetSelected(i == _category);

            Refresh();
        }

        private void Refresh()
        {
            _payload.Clear();
            for (int i = 0; i < _gallery.Count; i++)
                if (Match(_gallery[i])) _payload.Add(_gallery[i]);

            if (listView != null) listView.SetItems(_payload);

            int unlocked = 0;
            for (int i = 0; i < _payload.Count; i++)
                if (((GalleryEntry)_payload[i]).unlocked) unlocked++;

            if (summaryText != null) summaryText.text = "已解锁  " + unlocked + "/" + _payload.Count;
            if (summaryFill != null) summaryFill.fillAmount = _payload.Count == 0 ? 0f : unlocked / (float)_payload.Count;
        }

        private bool Match(GalleryEntry entry)
        {
            if (_category <= 0) return true;
            if (categories == null || _category >= categories.Length) return true;
            return entry.category == categories[_category];
        }

        private void HandleItemClicked(UIListItem item)
        {
            GalleryCell cell = item as GalleryCell;
            if (cell == null || cell.Index < 0 || cell.Index >= _payload.Count) return;

            GalleryEntry entry = _payload[cell.Index] as GalleryEntry;
            if (entry == null) return;
            ShowToast(entry.unlocked ? entry.desc : "还没解锁：" + entry.desc);
        }

        public void CloseSelf()
        {
            UIManager.Instance.Close(Key);
        }
    }
}
