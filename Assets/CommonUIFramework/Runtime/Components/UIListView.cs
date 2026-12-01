using System;
using System.Collections.Generic;
using UnityEngine;

namespace CommonUI
{
    /// <summary>
    /// 数据驱动的列表：行预制体由编辑器指定，窗口只负责喂数据。
    /// 点击事件以标准 C# 事件暴露，窗口在自己的脚本里订阅，避免集中式 UI.Action。
    ///
    /// 两种排版模式：
    /// - <c>columns = 1</c>（默认）：竖排列表，行横向撑满 content；
    /// - <c>columns &gt; 1</c>：网格，格子宽度取 <c>itemWidth</c>，整体在 content 里居中。
    /// 任务 / 排行 / 图鉴三个窗口就是同一套组件配不同的行预制体，换数据源即可复用。
    /// </summary>
    public sealed class UIListView : MonoBehaviour
    {
        [SerializeField] private RectTransform content;
        [SerializeField] private UIListItem itemPrefab;

        [Tooltip("每行列数，1 = 竖排列表，>1 = 网格")]
        [SerializeField, Min(1)] private int columns = 1;

        [Tooltip("行（格子）宽度。0 或负数表示横向撑满 content，网格模式下必须填")]
        [SerializeField, Min(0f)] private float itemWidth = 0f;

        [SerializeField, Min(1f)] private float itemHeight = 120f;
        [SerializeField, Min(0f)] private float spacing = 12f;

        private readonly List<UIListItem> _rows = new List<UIListItem>();

        public event Action<UIListItem> ItemClicked;

        public RectTransform Content => content;
        public int Count => _rows.Count;

        public void SetItems(IList<object> data)
        {
            Clear();

            if (data == null || data.Count == 0) return;

            int columnCount = Mathf.Max(1, columns);
            float contentWidth = ContentWidth();
            float cellWidth = itemWidth > 0f ? itemWidth : contentWidth;
            float totalWidth = columnCount * cellWidth + (columnCount - 1) * spacing;
            float left = -(totalWidth * 0.5f) + cellWidth * 0.5f;

            for (int i = 0; i < data.Count; i++)
            {
                UIListItem row = Instantiate(itemPrefab, content, false);
                // 模板在预制体里是隐藏的（避免编辑器里多一行），实例化后必须显式打开。
                row.gameObject.SetActive(true);

                RectTransform rect = row.transform as RectTransform;
                if (rect != null)
                {
                    int column = columnCount > 1 ? i % columnCount : 0;
                    int line = columnCount > 1 ? i / columnCount : i;

                    if (columnCount > 1)
                    {
                        // 网格：顶部对齐 + 居中偏移，格子宽度固定
                        rect.anchorMin = new Vector2(0.5f, 1f);
                        rect.anchorMax = new Vector2(0.5f, 1f);
                        rect.pivot = new Vector2(0.5f, 1f);
                        rect.sizeDelta = new Vector2(cellWidth, itemHeight);
                        rect.anchoredPosition = new Vector2(left + column * (cellWidth + spacing),
                            -line * (itemHeight + spacing));
                    }
                    else
                    {
                        rect.anchorMin = new Vector2(0f, 1f);
                        rect.anchorMax = new Vector2(1f, 1f);
                        rect.pivot = new Vector2(0.5f, 1f);
                        rect.sizeDelta = new Vector2(0f, itemHeight);
                        rect.anchoredPosition = new Vector2(0f, -line * (itemHeight + spacing));
                    }
                }

                row.SetOwner(this);
                row.Bind(data[i], i);
                _rows.Add(row);
            }

            if (content != null)
            {
                // 只改高度。宽度交给设计者在预制体里定的锚点：
                // content 横向拉伸（anchorMin.x != anchorMax.x）时 sizeDelta.x 必须保持 0，
                // 否则真实宽度 = 父宽 + sizeDelta.x，行会被撑成两倍宽、左侧内容被推出可视区。
                int lineCount = Mathf.CeilToInt(data.Count / (float)columnCount);
                Vector2 size = content.sizeDelta;
                size.y = lineCount * (itemHeight + spacing);
                content.sizeDelta = size;
            }
        }

        public void Clear()
        {
            for (int i = _rows.Count - 1; i >= 0; i--)
                if (_rows[i] != null) Destroy(_rows[i].gameObject);
            _rows.Clear();
        }

        public void NotifyItemClicked(UIListItem item)
        {
            if (ItemClicked != null) ItemClicked.Invoke(item);
        }

        /// <summary>content 的可用宽度；布局还没算出来时退回到父节点宽度。</summary>
        private float ContentWidth()
        {
            if (content == null) return 0f;
            float width = content.rect.width;
            if (width > 1f) return width;

            RectTransform parent = content.parent as RectTransform;
            if (parent != null && parent.rect.width > 1f) return parent.rect.width;

            return 0f;
        }
    }
}
