using UnityEngine;
using UnityEngine.UI;

namespace CommonUI.Samples
{
    /// <summary>
    /// 通用列表弹窗（Dialog 层）：框架自带的「最简列表」样例 —— 一个预制体 + 一种行，
    /// 按 payload 换标题和数据，适合行内容很简单的场景（规则说明、分类列表等）。
    /// 结构复杂的列表（任务 / 排行 / 图鉴）各自一个窗口，见 TaskWindow / RankWindow / GalleryWindow。
    /// </summary>
    public sealed class ListDialogWindow : UIWindow
    {
        [SerializeField] private UIListView listView;
        [SerializeField] private Text titleText;

        protected override void OnInit()
        {
            if (listView != null) listView.ItemClicked += OnItemClicked;
        }

        protected override void OnOpen(object payload)
        {
            string kind = payload as string;
            if (string.IsNullOrEmpty(kind)) kind = "rank";

            switch (kind)
            {
                case "task":
                    SetTitle("每日任务");
                    SetRows(new object[]
                    {
                        "完成 5 局摸鱼            1/5",
                        "累计捞到 100 条鱼       42/100",
                        "分享给好友               0/1",
                        "收藏图鉴 20 种           8/20",
                        "观看 1 次完整视频        1/1   可领取"
                    });
                    break;

                case "gallery":
                    SetTitle("图鉴");
                    SetRows(new object[]
                    {
                        "海产 · 已收录 12/21",
                        "淡水 · 已收录 6/19",
                        "稀有 · 已收录 2/9",
                        "传说 · 已收录 0/3"
                    });
                    break;

                default:
                    SetTitle("排行榜");
                    SetRows(new object[]
                    {
                        "第 1 名   玩家一    1000",
                        "第 2 名   玩家二     800",
                        "第 3 名   玩家三     600",
                        "第 4 名   玩家四     420",
                        "第 5 名   玩家五     260",
                        "第 6 名   玩家六     180"
                    });
                    break;
            }
        }

        private void SetTitle(string value)
        {
            if (titleText != null) titleText.text = value;
        }

        private void SetRows(object[] rows)
        {
            if (listView != null) listView.SetItems(rows);
        }

        private void OnDestroy()
        {
            if (listView != null) listView.ItemClicked -= OnItemClicked;
        }

        private void OnItemClicked(UIListItem item)
        {
            ShowToast("点击了第 " + (item.Index + 1) + " 行");
        }

        public void CloseSelf()
        {
            UIManager.Instance.Close(Key);
        }
    }
}
