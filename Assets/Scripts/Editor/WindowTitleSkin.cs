using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 静态换皮：把所有窗口的标题文字统一成参考图样式——深棕 #734536、大字号、宽字距。
/// 标题框素材（PopupHeader）走共享 sprite popup_board_header.png，已在资源层统一替换。
/// 只改 prefab 里的文本组件属性，不动节点层级和脚本引用，运行时逻辑无需修改。
/// 用 OneShotRunner 执行 WindowTitleSkin.ApplyAll。
/// </summary>
public static class WindowTitleSkin
{
    private static readonly Color TitleInk = new Color(0.451f, 0.271f, 0.212f, 1f);
    private const float TitleFontSize = 64f;
    private const float TitleSpacing = 12f;

    private static readonly string[] Prefabs =
    {
        "Assets/Prefabs/UI/Parts/Modal0.prefab",
        "Assets/Prefabs/UI/Parts/Modal1.prefab",
        "Assets/Prefabs/UI/Parts/Modal2.prefab",
        "Assets/Prefabs/UI/Parts/ListRankModal.prefab",
        "Assets/Prefabs/UI/Parts/ListTaskModal.prefab",
        "Assets/Prefabs/UI/Parts/ListGalleryModal.prefab",
        "Assets/Prefabs/UI/Parts/GalleryGridModal.prefab",
        "Assets/Prefabs/UI/Parts/ResultPage.prefab",
        "Assets/Prefabs/UI/Parts/ShopPage.prefab",
        "Assets/Prefabs/UI/Parts/RankPage.prefab",
        "Assets/Prefabs/UI/Parts/TaskPage.prefab",
        "Assets/Prefabs/UI/Parts/GalleryPage.prefab",
        "Assets/Prefabs/UI/Parts/TaskFloat.prefab",
    };

    public static void ApplyAll()
    {
        int changed = 0;
        foreach (string path in Prefabs)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            if (root == null) { Debug.LogWarning("[WindowTitleSkin] 加载失败：" + path); continue; }
            try
            {
                bool dirty = false;
                // 只处理直接命名为 Title 的节点，避免误伤列表行里的普通 Label。
                foreach (TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (text.gameObject.name != "Title") continue;
                    text.color = TitleInk;
                    text.fontSize = TitleFontSize;
                    text.fontStyle = FontStyles.Bold;
                    text.characterSpacing = TitleSpacing;
                    text.alignment = TextAlignmentOptions.Center;
                    text.enableAutoSizing = true;
                    text.fontSizeMin = 32f;
                    text.fontSizeMax = TitleFontSize;
                    dirty = true;
                }
                if (dirty)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    changed++;
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[WindowTitleSkin] 标题文字样式已应用，修改 prefab 数：" + changed);
    }
}
