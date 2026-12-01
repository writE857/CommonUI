using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CommonUI.Samples
{
    /// <summary>
    /// 排行榜窗（Dialog 层）：标题条 + 列表 + 底部固定的「我的排名」条。
    ///
    /// 排版：板 900×1240，760×860 滚动区，底部分隔线 + 自己那一行常驻，不随列表滚动。
    /// 复用：行是 <see cref="RankRow"/> 预制体，换榜单只改 <see cref="SampleData.FillRanks"/>。
    /// </summary>
    public sealed class RankWindow : UIWindow
    {
        [SerializeField] private UIListView listView;

        [Header("底部「我的排名」")]
        [SerializeField] private GameObject selfBar;
        [SerializeField] private Text selfRankText;
        [SerializeField] private Text selfNameText;
        [SerializeField] private Text selfScoreText;

        private readonly List<RankEntry> _ranks = new List<RankEntry>();
        private readonly List<object> _payload = new List<object>();

        protected override void OnInit()
        {
            SampleData.FillRanks(_ranks);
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
            if (listView != null)
            {
                _payload.Clear();
                for (int i = 0; i < _ranks.Count; i++) _payload.Add(_ranks[i]);
                listView.SetItems(_payload);
            }

            RankEntry self = null;
            for (int i = 0; i < _ranks.Count; i++)
            {
                if (!_ranks[i].isSelf) continue;
                self = _ranks[i];
                break;
            }

            if (selfBar != null) selfBar.SetActive(self != null);
            if (self == null) return;

            if (selfRankText != null) selfRankText.text = self.rank.ToString();
            if (selfNameText != null) selfNameText.text = self.name;
            if (selfScoreText != null) selfScoreText.text = self.score.ToString("N0");
        }

        private void HandleItemClicked(UIListItem item)
        {
            RankRow row = item as RankRow;
            if (row == null || row.Index < 0 || row.Index >= _ranks.Count) return;

            RankEntry entry = _ranks[row.Index];
            ShowToast("第 " + entry.rank + " 名  " + entry.name + "  " + entry.score.ToString("N0") + " 分");
        }

        public void CloseSelf()
        {
            UIManager.Instance.Close(Key);
        }
    }
}
