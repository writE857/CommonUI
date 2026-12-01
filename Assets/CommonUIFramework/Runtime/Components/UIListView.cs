using System;
using System.Collections.Generic;
using UnityEngine;

namespace CommonUI
{
    /// <summary>
    /// 数据驱动的列表：行预制体由编辑器指定，窗口只负责喂数据。
    /// 点击事件以标准 C# 事件暴露，窗口在自己的脚本里订阅，避免集中式 UI.Action。
    /// </summary>
    public sealed class UIListView : MonoBehaviour
    {
        [SerializeField] private RectTransform content;
        [SerializeField] private UIListItem itemPrefab;
        [SerializeField] private float itemHeight = 120f;
        [SerializeField] private float spacing = 12f;

        private readonly List<UIListItem> _rows = new List<UIListItem>();

        public event Action<UIListItem> ItemClicked;

        public void SetItems(IList<object> data)
        {
            for (int i = _rows.Count - 1; i >= 0; i--)
                if (_rows[i] != null) Destroy(_rows[i].gameObject);
            _rows.Clear();

            if (data == null) return;
            for (int i = 0; i < data.Count; i++)
            {
                UIListItem row = Instantiate(itemPrefab, content, false);
                // 模板在预制体里是隐藏的（避免编辑器里多一行），实例化后必须显式打开。
                row.gameObject.SetActive(true);
                RectTransform rowRect = row.transform as RectTransform;
                if (rowRect != null)
                {
                    rowRect.anchorMin = new Vector2(0f, 1f);
                    rowRect.anchorMax = new Vector2(1f, 1f);
                    rowRect.pivot = new Vector2(0.5f, 1f);
                    rowRect.sizeDelta = new Vector2(0f, itemHeight);
                    rowRect.anchoredPosition = new Vector2(0f, -i * (itemHeight + spacing));
                }
                row.SetOwner(this);
                row.Bind(data[i], i);
                _rows.Add(row);
            }

            if (content != null)
            {
                Vector2 size = content.sizeDelta;
                size.y = data.Count * (itemHeight + spacing);
                content.sizeDelta = size;
            }
        }

        public void NotifyItemClicked(UIListItem item)
        {
            if (ItemClicked != null) ItemClicked.Invoke(item);
        }
    }
}
