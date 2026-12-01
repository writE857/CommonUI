using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 把资源弹窗（体力补充 / 兑换票 / 金币）的专属节点与坐标静态写进 Modal0/1/2 prefab。
/// 运行时 ConfigureResourceModal 只负责换图/换色/填字，不再摆放位置。
/// </summary>
public static class ResourceModalPrefabSkin
{
    private static readonly string[] Paths =
    {
        "Assets/Prefabs/UI/Parts/Modal0.prefab",
        "Assets/Prefabs/UI/Parts/Modal1.prefab",
        "Assets/Prefabs/UI/Parts/Modal2.prefab"
    };

    public static void ApplyAll()
    {
        UITheme theme = LoadTheme();
        if (theme == null) Debug.LogWarning("[ResourceModalPrefabSkin] 未找到 UITheme，颜色/精灵用默认值");

        foreach (string path in Paths)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                RectTransform card = root.transform.Find("Card") as RectTransform;
                if (card == null)
                {
                    Debug.LogError("[ResourceModalPrefabSkin] Card missing: " + path);
                    continue;
                }

                TMP_Text template = card.Find("Message")?.GetComponent<TMP_Text>();
                if (template == null)
                {
                    Debug.LogError("[ResourceModalPrefabSkin] Message missing: " + path);
                    continue;
                }

                // 余额条：长条底板 + 图标 + 数字，三者中心对齐，图标右缘与文字左缘留 20px。
                Image pill = EnsureImage(card, "ResourceBalanceBackground",
                    theme != null ? theme.popupRowSprite : null,
                    new Vector2(460f, 112f), new Vector2(0f, 300f));
                Image icon = EnsureImage(card, "ResourceBalanceIcon", null,
                    new Vector2(64f, 64f), new Vector2(-160f, 300f));
                icon.preserveAspect = true;
                TMP_Text balance = EnsureText(card, "ResourceBalance", template, theme,
                    48f, theme != null ? theme.textPrimary : new Color(.29f, .21f, .13f, 1f),
                    TextAlignmentOptions.MidlineLeft, new Vector2(260f, 88f), new Vector2(32f, 300f));
                balance.fontStyle = FontStyles.Bold;
                balance.text = "0";

                TMP_Text gift = EnsureText(card, "ResourceGiftProgress", template, theme,
                    27f, theme != null ? theme.textSecondary : new Color(.54f, .45f, .33f, 1f),
                    TextAlignmentOptions.Center, new Vector2(660f, 56f), new Vector2(0f, -20f));
                gift.text = string.Empty;

                // 渲染顺序：底板 → 图标 → 数字 → 进度，统一排在 Message 之后、Title 之前。
                int index = card.Find("Message").GetSiblingIndex() + 1;
                pill.transform.SetSiblingIndex(index++);
                icon.transform.SetSiblingIndex(index++);
                balance.transform.SetSiblingIndex(index++);
                gift.transform.SetSiblingIndex(index);

                PrefabUtility.SaveAsPrefabAsset(root, path);
                Debug.Log("[ResourceModalPrefabSkin] saved " + path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[ResourceModalPrefabSkin] done");
    }

    private static UITheme LoadTheme()
    {
        string[] guids = AssetDatabase.FindAssets("t:UITheme");
        if (guids == null || guids.Length == 0) return null;
        return AssetDatabase.LoadAssetAtPath<UITheme>(AssetDatabase.GUIDToAssetPath(guids[0]));
    }

    private static Image EnsureImage(RectTransform card, string name, Sprite sprite,
        Vector2 size, Vector2 position)
    {
        Transform existing = card.Find(name);
        Image image = existing != null ? existing.GetComponent<Image>() : null;
        if (image == null)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(card, false);
            image = go.GetComponent<Image>();
        }

        image.sprite = sprite;
        image.color = Color.white;
        image.type = Image.Type.Simple;
        image.preserveAspect = false;
        image.raycastTarget = false;

        RectTransform rect = image.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.pivot = new Vector2(.5f, .5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        return image;
    }

    private static TMP_Text EnsureText(RectTransform card, string name, TMP_Text template,
        UITheme theme, float fontSize, Color color, TextAlignmentOptions alignment,
        Vector2 size, Vector2 position)
    {
        TMP_Text text = card.Find(name)?.GetComponent<TMP_Text>();
        if (text == null)
        {
            GameObject clone = Object.Instantiate(template.gameObject, card, false);
            clone.name = name;
            text = clone.GetComponent<TMP_Text>();
        }

        text.font = template.font;
        text.fontSize = fontSize;
        text.color = color;
        text.alignment = alignment;
        text.enableAutoSizing = false;
        text.enableWordWrapping = false;
        text.overflowMode = TextOverflowModes.Overflow;
        text.raycastTarget = false;

        RectTransform rect = text.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.pivot = new Vector2(.5f, .5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        return text;
    }
}
