using System;
using System.Collections.Generic;
using UnityEngine;

namespace CommonUI
{
    /// <summary>
    /// 窗口清单：key -> 预制体 的映射，编辑器里可视化维护，运行时只读。
    /// 生成器（Tools/Common UI/Rebuild Framework Assets）会重建示例条目。
    /// </summary>
    [CreateAssetMenu(menuName = "Common UI/Window Catalog", fileName = "UIWindowCatalog")]
    public sealed class UIWindowCatalog : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            public string key;
            public GameObject prefab;
            public UILayer layer = UILayer.Page;
            public bool exclusive;
        }

        public List<Entry> entries = new List<Entry>();

        public Entry Find(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            for (int i = 0; i < entries.Count; i++)
                if (entries[i] != null && entries[i].key == key) return entries[i];
            return null;
        }
    }
}
