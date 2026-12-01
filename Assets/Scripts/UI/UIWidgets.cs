using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>纯代码 UI 构件工厂：场景中不手写 YAML，预制体由 Editor 脚本调用这里生成。</summary>
public static class UIWidgets
{
    public static RectTransform Rect(string name, Transform parent,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
    {
        var go = new GameObject(name, typeof(RectTransform));
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;
        return rt;
    }

    public static RectTransform Fixed(string name, Transform parent, Vector2 anchor, Vector2 size, Vector2 position)
    {
        RectTransform rt = Rect(name, parent, anchor, anchor, Vector2.zero, Vector2.zero);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = position;
        return rt;
    }

    public static Image Image(string name, Transform parent, Color color, Sprite sprite, bool raycast = false)
    {
        RectTransform rt = Rect(name, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Image image = rt.gameObject.AddComponent<Image>();
        image.color = color;
        image.sprite = sprite;
        image.raycastTarget = raycast;
        image.type = sprite != null ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
        return image;
    }

    public static TextMeshProUGUI Text(string name, Transform parent, string content, float size,
        Color color, TextAlignmentOptions align, TMP_FontAsset font)
    {
        RectTransform rt = Rect(name, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        TextMeshProUGUI text = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.text = content;
        text.fontSize = size;
        text.color = color;
        text.alignment = align;
        text.raycastTarget = false;
        text.enableWordWrapping = false;
        text.overflowMode = TextOverflowModes.Ellipsis;
        return text;
    }

    /// <summary>
    /// 给文字加一圈描边（TMP 的 OUTLINE 关键字）。参考图里的天数、进度、道具名都是
    /// 「深棕字 + 奶油描边」或「奶白字 + 深棕描边」，靠这层描边把字从底色里托出来。
    /// </summary>
    public static void Outline(TMP_Text text, Color color, float width)
    {
        if (text == null) return;
        // fontMaterial 会实例化一份材质，避免改到共享材质、影响其它文字。
        Material material = text.fontMaterial;
        if (material == null) return;
        material.EnableKeyword("OUTLINE_ON");
        material.SetColor("_OutlineColor", color);
        material.SetFloat("_OutlineWidth", Mathf.Clamp01(width));
        material.SetFloat("_OutlineSoftness", 0.02f);
        text.UpdateMeshPadding();
        text.SetMaterialDirty();
    }

    public static Button Button(string name, Transform parent, string label, TMP_FontAsset font,
        Color background, Color textColor, float fontSize, Sprite sprite)
    {
        RectTransform rt = Fixed(name, parent, new Vector2(0.5f, 0.5f), new Vector2(240f, 72f), Vector2.zero);
        Image image = rt.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.type = sprite != null ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
        image.color = background;
        image.raycastTarget = true;
        Button button = rt.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
        colors.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
        colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.6f);
        button.colors = colors;
        UIButtonBounce.Attach(button);
        if (!string.IsNullOrEmpty(label))
        {
            TextMeshProUGUI text = Text("Label", rt, label, fontSize, textColor, TextAlignmentOptions.Center, font);
            text.name = "Label";
        }
        return button;
    }

    public static Toggle Toggle(string name, Transform parent, string label, TMP_FontAsset font,
        Color labelColor, Color onColor, Sprite boxSprite, Sprite checkSprite)
    {
        // root 是「开关行」：固定 300x56，左边放轨道开关、右边放文字标签。
        // 注意：轨道不能直接 AddComponent 到 root 上——那样 box.rectTransform 就是 root 本身，
        // 会把整行宽度覆写成 44，导致 stretch 填充的 Label 算出负宽度（44-62-8=-26）而完全不渲染。
        RectTransform root = Fixed(name, parent, new Vector2(0.5f, 0.5f), new Vector2(300f, 56f), Vector2.zero);

        // 轨道底板：独立子节点，44x44，贴在行左侧（占 x=8~52）。
        RectTransform trackRt = Fixed("Track", root, new Vector2(0f, 0.5f), new Vector2(44f, 44f), new Vector2(30f, 0f));
        Image box = trackRt.gameObject.AddComponent<Image>();
        box.sprite = boxSprite;
        box.color = new Color(0.85f, 0.85f, 0.85f, 1f);
        box.raycastTarget = true;

        // 开启指示器：圆形滑块，居中叠在轨道上。Toggle.graphic 由 Unity 按 isOn 切换透明度。
        RectTransform markRt = Fixed("Checkmark", root, new Vector2(0f, 0.5f), new Vector2(24f, 24f), new Vector2(30f, 0f));
        Image mark = markRt.gameObject.AddComponent<Image>();
        mark.sprite = checkSprite;
        mark.color = onColor;
        mark.raycastTarget = false;

        // 文字标签：拉伸填充整行，左侧留 62px 给轨道，行宽 300 时实际宽 230px。
        TextMeshProUGUI text = Text("Label", root, label, 26f, labelColor, TextAlignmentOptions.MidlineLeft, font);
        text.rectTransform.anchorMin = new Vector2(0f, 0f);
        text.rectTransform.anchorMax = new Vector2(1f, 1f);
        text.rectTransform.offsetMin = new Vector2(62f, 0f);
        text.rectTransform.offsetMax = new Vector2(-8f, 0f);

        Toggle toggle = root.gameObject.AddComponent<Toggle>();
        toggle.targetGraphic = box;
        toggle.graphic = mark;
        toggle.isOn = true;
        // Selectable 的 ColorTint 会用 ColorBlock 覆盖 targetGraphic 的颜色，
        // 默认白色会把深色轨道冲成纯白，这里把常态色设为轨道色，悬停/按下用深浅变化。
        ColorBlock colors = toggle.colors;
        colors.normalColor = new Color(0.85f, 0.85f, 0.85f, 1f);
        colors.highlightedColor = new Color(0.92f, 0.92f, 0.92f, 1f);
        colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
        colors.selectedColor = colors.normalColor;
        colors.disabledColor = new Color(0.85f, 0.85f, 0.85f, 0.5f);
        toggle.colors = colors;
        return toggle;
    }

    public static CanvasGroup Group(string name, Transform parent)
    {
        RectTransform rt = Rect(name, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        return rt.gameObject.AddComponent<CanvasGroup>();
    }
}
