using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 静态换皮：把 Ade 框架自带 UI 换成项目弹窗样式
/// （拆分标题牌的剪贴板底板、纸片行 WalletPaper、纸片按钮 ButtonPaper 与红叉 Close）。
/// 只改预制体资源、CanvasScaler 与 RectTransform，不改节点层级和脚本引用路径，
/// 所以 RankUI / TaskUI / ShareUI / SidebarUI 的运行时逻辑完全不用动。
/// 用 OneShotRunner 执行 RentPoolAdeUISkin.ApplyAll。
/// </summary>
public static class RentPoolAdeUISkin
{
    private const string Base = "Assets/Ade_Framework/Resources/Prefabs/UI/";
    private const string Style = "Assets/Art/UI/LyricsStyle/";

    private static readonly Color TitleWhite = new Color(1f, 1f, 1f, 1f);
    private static readonly Color Ink = new Color(0.32f, 0.22f, 0.13f, 1f);
    private static readonly Color InkSoft = new Color(0.45f, 0.34f, 0.22f, 1f);
    private static readonly Color MaskColor = new Color(0.12f, 0.08f, 0.03f, 0.28f);
    // 标题文字：参考图深棕 #734536，大字号、宽字距（静态写进 prefab）。
    private static readonly Color TitleInk = new Color(0.451f, 0.271f, 0.212f, 1f);
    private const float TitleFontSize = 72f;
    private const float TitleSpacing = 16f;

    private static Sprite _dialog;
    private static Sprite _popupBoard;
    private static Sprite _popupHeader;
    private static Sprite _paper;
    private static Sprite _header;
    private static Sprite _row;
    private static Sprite _button;
    private static Sprite _secondary;
    private static Sprite _close;
    private static Sprite _avatar;
    private static readonly Dictionary<string, Sprite> Icons = new Dictionary<string, Sprite>();

    public static void ApplyAll()
    {
        _dialog = AssetDatabase.LoadAssetAtPath<Sprite>(Style + "DialogPanel.png");
        _popupBoard = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/Popups/popup_board.png");
        _popupHeader = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/Popups/popup_board_header.png");
        _paper = AssetDatabase.LoadAssetAtPath<Sprite>(Style + "PaperPanel.png");
        _header = AssetDatabase.LoadAssetAtPath<Sprite>(Style + "PaperHeader.png");
        _row = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/Popups/popup_row.png");
        _button = AssetDatabase.LoadAssetAtPath<Sprite>(Style + "ButtonPaper.png");
        _secondary = AssetDatabase.LoadAssetAtPath<Sprite>(Style + "SecondaryButton.png");
        _close = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/Popups/popup_close.png");
        _avatar = AssetDatabase.LoadAssetAtPath<Sprite>(Style + "DefaultAvatar.png");
        if (_dialog == null || _popupBoard == null || _popupHeader == null ||
            _close == null || _row == null || _button == null)
        {
            Debug.LogError("[RentPoolAdeUISkin] LyricsStyle 或弹窗底板资源缺失，换皮中止。");
            return;
        }
        foreach (string key in new[] { "coin", "ticket", "energy", "gift", "share", "shop", "rank", "task" })
            Icons[key] = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/MainMenu/" + key + ".png");

        Apply("StartUIContent/ShareUI.prefab", SkinShare);
        Apply("StartUIContent/TaskUI/TaskUI.prefab", r => SkinTask(r, "每日任务"));
        Apply("StartUIContent/AchievementUI/AchievementUI.prefab", r => SkinTask(r, "成就"));
        Apply("StartUIContent/SigninUI/SigninUI.prefab", SkinSignin);
        Apply("StartUIContent/SidebarUI.prefab", SkinSidebar);
        Apply("StartUIContent/FeedUI.prefab", SkinFeed);
        Apply("StartUIContent/IntegralGuideUI/IntegralGuideUI.prefab", SkinIntegralGuide);
        Apply("RankUI/RankUI.prefab", SkinRank);
        Apply("StartUIContent/TaskUI/TaskUIItem.prefab", SkinTaskItem);
        Apply("RankUI/RankItem.prefab", SkinRankItem);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[RentPoolAdeUISkin] 已应用 Ade UI 弹窗样式。");
    }

    private static void Apply(string relative, System.Action<GameObject> skin)
    {
        string path = Base + relative;
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        if (root == null) { Debug.LogError("[RentPoolAdeUISkin] 加载失败：" + path); return; }
        try
        {
            SetScaler(root);
            skin(root);
            ClearOldArt(root.transform, UsesPopupBoard(relative));
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Debug.Log("[RentPoolAdeUISkin] " + relative);
        }
        catch (System.Exception e)
        {
            Debug.LogError("[RentPoolAdeUISkin] " + relative + " 失败：" + e);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void SetScaler(GameObject root)
    {
        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        if (scaler == null) scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0f;
    }

    private static T Find<T>(Transform parent, string name) where T : Component
    {
        if (parent == null) return null;
        Transform child = parent.Find(name);
        return child == null ? null : child.GetComponent<T>();
    }

    private static void Place(RectTransform rt, Vector2 anchor, Vector2 size, Vector2 pos)
    {
        if (rt == null) return;
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = anchor;
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
    }

    private static void Dialog(Image image, Vector2 size, Vector2 pos)
    {
        if (image == null) return;
        image.sprite = _dialog;
        image.type = Image.Type.Simple;
        image.preserveAspect = false;
        image.color = Color.white;
        if (size != Vector2.zero) Place(image.rectTransform, new Vector2(.5f, .5f), size, pos);
    }

    private static Image PopupBoard(Image image, Vector2 size, Vector2 pos)
    {
        if (image == null) return null;

        image.sprite = _popupBoard;
        image.type = Image.Type.Simple;
        image.preserveAspect = false;
        image.color = Color.white;
        Place(image.rectTransform, new Vector2(.5f, .5f), size, pos);

        Transform existing = image.transform.Find("PopupHeader");
        if (existing == null) existing = image.transform.Find("Title");
        Image header = existing != null ? existing.GetComponent<Image>() : null;
        if (header == null)
        {
            GameObject headerObject = new GameObject("PopupHeader",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            headerObject.transform.SetParent(image.transform, false);
            header = headerObject.GetComponent<Image>();
        }
        header.name = "PopupHeader";

        RectTransform rect = header.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, 1f);
        rect.pivot = new Vector2(.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, 24f);
        float width = size.x * 0.43f;
        float height = width * _popupHeader.rect.height / _popupHeader.rect.width;
        rect.sizeDelta = new Vector2(width, height);

        header.sprite = _popupHeader;
        header.type = Image.Type.Simple;
        header.preserveAspect = true;
        header.color = Color.white;
        header.raycastTarget = false;
        header.transform.SetAsFirstSibling();
        return header;
    }

    private static void PopupTitle(Transform title, string value, RectTransform header)
    {
        if (title == null || header == null) return;

        float titleHeight = header.sizeDelta.y * .58f;
        Vector2 size = new Vector2(header.sizeDelta.x * .9f, titleHeight);
        Vector2 position = header.anchoredPosition
            + new Vector2(0f, -(header.sizeDelta.y - titleHeight) * .5f);
        TMP_Text tmp = title.GetComponent<TMP_Text>();
        if (tmp != null)
        {
            if (!string.IsNullOrEmpty(value)) tmp.text = value;
            Text(tmp, TitleFontSize, TitleInk);
            tmp.characterSpacing = TitleSpacing;
            tmp.alignment = TextAlignmentOptions.Center;
            Place(tmp.rectTransform, new Vector2(.5f, 1f), size, position);
            tmp.transform.SetAsLastSibling();
            return;
        }

        UnityEngine.UI.Text legacy = title.GetComponent<UnityEngine.UI.Text>();
        if (legacy == null) return;
        if (!string.IsNullOrEmpty(value)) legacy.text = value;
        legacy.color = TitleInk;
        legacy.fontSize = 44;
        legacy.fontStyle = FontStyle.Bold;
        legacy.alignment = TextAnchor.MiddleCenter;
        legacy.resizeTextForBestFit = true;
        legacy.resizeTextMinSize = 31;
        legacy.resizeTextMaxSize = 44;
        Place(legacy.rectTransform, new Vector2(.5f, 1f), size, position);
        legacy.transform.SetAsLastSibling();
    }

    private static void Paper(Image image)
    {
        if (image == null) return;
        image.sprite = _row;
        image.type = image.sprite.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
        image.preserveAspect = false;
        image.color = Color.white;
    }

    private static void Mask(Image image)
    {
        if (image == null) return;
        image.sprite = null;
        image.color = MaskColor;
        image.type = Image.Type.Simple;
    }

    private static void Clear(Image image)
    {
        if (image == null) return;
        image.sprite = null;
        image.color = new Color(1f, 1f, 1f, 0f);
        image.type = Image.Type.Simple;
    }

    private static void RedClose(Button button)
    {
        if (button == null) return;
        Image image = button.targetGraphic as Image;
        if (image == null) image = button.GetComponent<Image>();
        if (image != null)
        {
            image.sprite = _close;
            image.type = Image.Type.Simple;
            image.preserveAspect = true;
            image.color = Color.white;
            button.targetGraphic = image;
        }
        TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
        if (label != null) label.gameObject.SetActive(false);
        Place(button.transform as RectTransform, Vector2.one, new Vector2(84f, 80f), new Vector2(-28f, -26f));
    }

    private static void PaperButton(Button button, string label, bool secondary = false)
    {
        if (button == null) return;
        Image image = button.targetGraphic as Image;
        if (image == null) image = button.GetComponent<Image>();
        if (image != null)
        {
            image.sprite = secondary ? _secondary : _button;
            image.type = Image.Type.Simple;
            image.preserveAspect = false;
            image.color = Color.white;
            button.targetGraphic = image;
        }
        TMP_Text text = button.GetComponentInChildren<TMP_Text>(true);
        if (text != null)
        {
            if (!string.IsNullOrEmpty(label)) text.text = label;
            Text(text, 27f, Ink);
            text.alignment = TextAlignmentOptions.Center;
            RectTransform rt = text.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return;
        }
        UnityEngine.UI.Text legacy = button.GetComponentInChildren<UnityEngine.UI.Text>(true);
        if (legacy == null) return;
        if (!string.IsNullOrEmpty(label)) legacy.text = label;
        legacy.color = Ink;
        legacy.fontSize = 27;
        legacy.fontStyle = FontStyle.Bold;
        legacy.alignment = TextAnchor.MiddleCenter;
        legacy.supportRichText = false;
        legacy.resizeTextForBestFit = true;
        legacy.resizeTextMinSize = 19;
        legacy.resizeTextMaxSize = 27;
        RectTransform legacyRect = legacy.rectTransform;
        legacyRect.anchorMin = Vector2.zero;
        legacyRect.anchorMax = Vector2.one;
        legacyRect.offsetMin = Vector2.zero;
        legacyRect.offsetMax = Vector2.zero;
    }

    private static void Text(TMP_Text text, float size, Color color)
    {
        if (text == null) return;
        text.color = color;
        text.fontSize = size;
        text.fontStyle = FontStyles.Bold;
        text.enableAutoSizing = true;
        text.fontSizeMin = size * 0.7f;
        text.fontSizeMax = size;
        text.alignment = TextAlignmentOptions.Center;
    }

    private static void Icon(Image image, string key)
    {
        if (image == null) return;
        Sprite sprite;
        if (Icons.TryGetValue(key, out sprite) && sprite != null)
        {
            image.sprite = sprite;
            image.preserveAspect = true;
            image.type = Image.Type.Simple;
            image.color = Color.white;
        }
    }

    /// <summary>兼容 TMP 与旧版 Unity UI.Text。</summary>
    private static Component FindText(Transform parent, string name)
    {
        if (parent == null) return null;
        Transform child = parent.Find(name);
        if (child == null) return null;
        TMP_Text tmp = child.GetComponent<TMP_Text>();
        if (tmp != null) return tmp;
        return child.GetComponent<UnityEngine.UI.Text>();
    }

    private static void TextAny(Transform parent, string name, string value, float size, Color color)
    {
        Component component = FindText(parent, name);
        if (component == null) return;
        TMP_Text tmp = component as TMP_Text;
        if (tmp != null)
        {
            if (!string.IsNullOrEmpty(value)) tmp.text = value;
            tmp.richText = false;
            Text(tmp, size, color);
            return;
        }
        UnityEngine.UI.Text legacy = component as UnityEngine.UI.Text;
        if (legacy == null) return;
        if (!string.IsNullOrEmpty(value)) legacy.text = value;
        legacy.supportRichText = false;
        legacy.color = color;
        legacy.fontSize = Mathf.RoundToInt(size);
        legacy.fontStyle = FontStyle.Bold;
        legacy.alignment = TextAnchor.MiddleCenter;
        legacy.resizeTextForBestFit = true;
        legacy.resizeTextMinSize = Mathf.RoundToInt(size * 0.7f);
        legacy.resizeTextMaxSize = Mathf.RoundToInt(size);
    }

    /// <summary>清掉 Ade / HTML 提取留下的旧图，只保留 LyricsStyle 与项目 MainMenu 资源。</summary>
    private static bool UsesPopupBoard(string relative)
    {
        return relative == "StartUIContent/ShareUI.prefab" ||
            relative == "StartUIContent/TaskUI/TaskUI.prefab" ||
            relative == "StartUIContent/AchievementUI/AchievementUI.prefab" ||
            relative == "StartUIContent/SigninUI/SigninUI.prefab" ||
            relative == "StartUIContent/SidebarUI.prefab" ||
            relative == "StartUIContent/FeedUI.prefab" ||
            relative == "StartUIContent/IntegralGuideUI/IntegralGuideUI.prefab" ||
            relative == "RankUI/RankUI.prefab";
    }

    private static void ClearOldArt(Transform root, bool keepPopupBoard)
    {
        foreach (Image image in root.GetComponentsInChildren<Image>(true))
        {
            string asset = AssetDatabase.GetAssetPath(image.sprite);
            if (string.IsNullOrEmpty(asset) || asset.Contains("/MainMenu/")) continue;
            if (keepPopupBoard && asset.Contains("/Popups/popup_board")) continue;
            if (asset.EndsWith("coin.png")) { Icon(image, "coin"); continue; }
            if (asset.EndsWith("gift.png")) { Icon(image, "gift"); continue; }
            if (asset.Contains("popup_board") || asset.Contains("mode_button") ||
                asset.Contains("子BG") || asset.Contains("兑换") ||
                asset.Contains("UI_shangdian") || asset.Contains("UI_ditu") ||
                asset.Contains("20260910") || asset.Contains("duihuan") ||
                asset.Contains("qiandao") || asset.Contains("paihangbang"))
                Clear(image);
        }
    }

    /// <summary>蓝条上的白色标题。</summary>
    private static void BlueTitle(TMP_Text title, string value)
    {
        if (title == null) return;
        title.text = value;
        Text(title, 52f, TitleWhite);
        Place(title.rectTransform, new Vector2(.5f, 1f), new Vector2(700f, 96f), new Vector2(0f, -8f));
    }

    // ---------------- ShareUI ----------------
    private static void SkinShare(GameObject root)
    {
        Transform t = root.transform;
        Mask(Find<Image>(t, "BG"));
        Image card = Find<Image>(t, "Image");
        Image header = PopupBoard(card, new Vector2(760f, 1258f), Vector2.zero);
        if (card == null) return;

        RedClose(Find<Button>(card.transform, "CloseBut"));
        PopupTitle(card.transform.Find("TitleText"), "分享奖励", header != null ? header.rectTransform : null);

        TMP_Text value = Find<TMP_Text>(card.transform, "ValueText");
        Text(value, 34f, Ink);
        Place(value != null ? value.rectTransform : null, new Vector2(.5f, .5f), new Vector2(660f, 190f), new Vector2(0f, 160f));

        TMP_Text over = Find<TMP_Text>(card.transform, "overText");
        Text(over, 30f, InkSoft);
        Place(over != null ? over.rectTransform : null, new Vector2(.5f, .5f), new Vector2(660f, 110f), new Vector2(0f, 20f));

        TMP_Text invite = Find<TMP_Text>(card.transform, "InviteCountText");
        Text(invite, 26f, InkSoft);
        Place(invite != null ? invite.rectTransform : null, new Vector2(.5f, .5f), new Vector2(660f, 100f), new Vector2(0f, -100f));

        Place(Find<RectTransform>(card.transform, "G"), new Vector2(.5f, .5f), new Vector2(620f, 130f), new Vector2(0f, -240f));

        PaperButton(Find<Button>(card.transform, "GoBut"), "分享好友");
        Place(Find<RectTransform>(card.transform, "GoBut"), new Vector2(.5f, 0f), new Vector2(260f, 96f), new Vector2(0f, 230f));
        PaperButton(Find<Button>(card.transform, "LingQuBut"), "领取奖励");
        Place(Find<RectTransform>(card.transform, "LingQuBut"), new Vector2(.5f, 0f), new Vector2(260f, 96f), new Vector2(0f, 230f));
    }

    // ---------------- TaskUI / AchievementUI ----------------
    private static void SkinTask(GameObject root, string titleText)
    {
        Transform t = root.transform;
        RectTransform main = Find<RectTransform>(t, "main");
        Image header = PopupBoard(main != null ? main.GetComponent<Image>() : null,
            new Vector2(760f, 1258f), Vector2.zero);
        if (main == null) return;

        PopupTitle(main.Find("Label"), titleText, header != null ? header.rectTransform : null);
        RedClose(Find<Button>(main, "ClickBut"));

        Image list = Find<Image>(main, "G");
        if (list != null)
        {
            Clear(list);
            // 底板只有 760 宽，列表不能再按 820 铺开，否则 TaskUIItem 运行时按
            // list.width - 24 算出的行宽会顶穿左右边框。留 30 边距，行宽 676。
            Place(list.rectTransform, new Vector2(.5f, .5f), new Vector2(700f, 800f), new Vector2(0f, -70f));
        }
    }

    // ---------------- SigninUI ----------------
    private static void SkinSignin(GameObject root)
    {
        Transform t = root.transform;
        Mask(root.GetComponent<Image>());
        RectTransform main = Find<RectTransform>(t, "Main");
        Image header = PopupBoard(main != null ? main.GetComponent<Image>() : null,
            new Vector2(760f, 1258f), Vector2.zero);
        if (main == null) return;

        GameObject oldArt = main.Find("Image") != null ? main.Find("Image").gameObject : null;
        if (oldArt != null) oldArt.SetActive(false);

        PopupTitle(main.Find("Text (TMP)"), "每日签到", header != null ? header.rectTransform : null);
        RedClose(Find<Button>(main, "BackBut"));
        Place(Find<RectTransform>(main, "RewardG"), new Vector2(.5f, .5f), new Vector2(720f, 720f), new Vector2(0f, -80f));
        foreach (Image image in main.GetComponentsInChildren<Image>(true))
        {
            string asset = AssetDatabase.GetAssetPath(image.sprite);
            if (!string.IsNullOrEmpty(asset) && (asset.Contains("qiandao") || asset.Contains("UI_")))
                Clear(image);
        }
    }

    // ---------------- SidebarUI ----------------
    private static void SkinSidebar(GameObject root)
    {
        Transform t = root.transform;
        Mask(Find<Image>(t, "BG"));
        Image outer = Find<Image>(t, "Image");
        if (outer == null) return;
        Transform oldHeader = outer.transform.Find("Title");
        if (oldHeader != null && outer.transform.Find("PopupHeader") == null)
            oldHeader.name = "PopupHeader";
        Image header = PopupBoard(outer, new Vector2(760f, 1258f), Vector2.zero);
        Transform inner = outer.transform.Find("Image");
        if (inner != null)
        {
            Clear(inner.GetComponent<Image>());
            Place(inner as RectTransform, new Vector2(.5f, .5f), new Vector2(700f, 900f), new Vector2(0f, -100f));
        }
        Transform card = inner != null ? inner : outer.transform;
        Transform title = header != null ? header.transform.Find("Text (TMP)") : null;
        if (title == null)
        {
            title = card.Find("Text (TMP)");
            if (title != null && header != null) title.SetParent(header.transform, false);
        }
        if (title != null)
        {
            PopupTitle(title, "入口有奖", header != null ? header.rectTransform : null);
        }
        // 旧的步骤说明与嵌套的微信引导截图，统一隐藏，避免蓝顶弹窗里出现杂图。
        foreach (Transform child in card) child.gameObject.SetActive(false);
        Button close = Find<Button>(card, "Click");
        RedClose(close);
        if (close != null)
        {
            close.transform.SetParent(outer.transform, false);
            Place(close.transform as RectTransform, Vector2.one, new Vector2(84f, 80f), new Vector2(-28f, -26f));
        }
        foreach (string node in new[] { "G", "GO", "LinQu" })
        {
            Transform child = card.Find(node);
            if (child != null) child.SetParent(outer.transform, false);
        }
        Place(Find<RectTransform>(outer.transform, "G"), new Vector2(.5f, .5f), new Vector2(620f, 130f), new Vector2(0f, -40f));
        PaperButton(Find<Button>(outer.transform, "GO"), "前往");
        Place(Find<RectTransform>(outer.transform, "GO"), new Vector2(.5f, 0f), new Vector2(300f, 100f), new Vector2(0f, 300f));
        PaperButton(Find<Button>(outer.transform, "LinQu"), "领取奖励", true);
        Place(Find<RectTransform>(outer.transform, "LinQu"), new Vector2(.5f, 0f), new Vector2(300f, 100f), new Vector2(0f, 160f));
    }

    // ---------------- FeedUI ----------------
    private static void SkinFeed(GameObject root)
    {
        Transform t = root.transform;
        Mask(Find<Image>(t, "BG"));
        Transform card = t.Find("BG/Image");
        if (card == null) return;
        Image header = PopupBoard(card.GetComponent<Image>(), new Vector2(760f, 1258f), Vector2.zero);

        PopupTitle(card.Find("Text (Legacy) (2)"), "订阅有礼", header != null ? header.rectTransform : null);
        TextAny(card, "Text (Legacy)", "订阅后每天领取额外奖励", 30f, Ink);
        Place(Find<RectTransform>(card, "Text (Legacy)"), new Vector2(.5f, .5f), new Vector2(680f, 180f), new Vector2(0f, 180f));

        Place(Find<RectTransform>(card, "G"), new Vector2(.5f, .5f), new Vector2(620f, 130f), new Vector2(0f, 0f));
        RedClose(Find<Button>(card, "Click"));
        PaperButton(Find<Button>(card, "LinQu"), "前往订阅");
        Place(Find<RectTransform>(card, "LinQu"), new Vector2(.5f, 0f), new Vector2(300f, 100f), new Vector2(0f, 300f));
        PaperButton(Find<Button>(card, "GO"), "前往订阅", true);
        Place(Find<RectTransform>(card, "GO"), new Vector2(.5f, 0f), new Vector2(300f, 100f), new Vector2(0f, 160f));
    }

    // ---------------- IntegralGuideUI ----------------
    private static void SkinIntegralGuide(GameObject root)
    {
        Transform t = root.transform;
        Transform guide = t.Find("IntegralGuide") != null ? t.Find("IntegralGuide") : t;
        Mask(Find<Image>(guide, "Image"));
        Transform main = guide.Find("Main");
        if (main == null) return;
        Image header = PopupBoard(main.GetComponent<Image>(), new Vector2(760f, 1258f), Vector2.zero);

        RedClose(Find<Button>(main, "CloseBut"));
        PopupTitle(main.Find("Text (TMP)"), "积分商店", header != null ? header.rectTransform : null);

        Transform panel = main.Find("main");
        if (panel != null)
        {
            Paper(panel.GetComponent<Image>());
            Place(panel as RectTransform, new Vector2(.5f, .5f), new Vector2(700f, 520f), new Vector2(0f, 80f));
        }
        Transform binding = main.Find("main/BindingCode");
        if (binding != null)
        {
            Paper(binding.GetComponent<Image>());
            Place(binding as RectTransform, new Vector2(.5f, .5f), new Vector2(620f, 110f), new Vector2(0f, 150f));
        }
        PaperButton(Find<Button>(main, "main/One-click copy"), "复制链接");
        Place(Find<RectTransform>(main, "main/One-click copy"), new Vector2(.5f, .5f), new Vector2(280f, 96f), new Vector2(0f, -30f));
        TextAny(main, "main/Text (TMP) (1)", "复制后粘贴到浏览器即可绑定", 26f, InkSoft);
        Place(Find<RectTransform>(main, "main/Text (TMP) (1)"), new Vector2(.5f, .5f), new Vector2(640f, 80f), new Vector2(0f, -130f));

        Transform linked = main.Find("Alreadylinked");
        if (linked != null)
        {
            Paper(linked.GetComponent<Image>());
            Place(linked as RectTransform, new Vector2(.5f, .5f), new Vector2(700f, 420f), new Vector2(0f, 80f));
        }
        TextAny(main, "Alreadylinked/Image/Text (TMP)", "已绑定", 32f, Ink);
        TextAny(main, "Alreadylinked/Text (TMP)", "已成功兑换", 28f, InkSoft);

        TextAny(main, "IntegralUnm", null, 34f, Ink);
        TextAny(main, "绑定成功可领取_Text (TMP)", null, 30f, Ink);
        TextAny(main, "精美礼品_Text (TMP) ", null, 28f, InkSoft);
        TextAny(main, "精美礼品_Text (TMP) /精美礼品_已可兑换 (TMP)", null, 26f, InkSoft);
        TextAny(main, "Reward", null, 28f, Ink);
    }

    // ---------------- RankUI：改成 Lyrics 的列表式榜单 ----------------
    private static void SkinRank(GameObject root)
    {
        Transform t = root.transform;
        Mask(root.GetComponent<Image>());

        GameObject cardGo = t.Find("RentPoolBoard") != null
            ? t.Find("RentPoolBoard").gameObject
            : new GameObject("RentPoolBoard", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        if (cardGo.transform.parent != t)
        {
            cardGo.transform.SetParent(t, false);
            cardGo.transform.SetAsFirstSibling();
        }
        Image rankHeader = PopupBoard(cardGo.GetComponent<Image>(),
            new Vector2(1000f, 1660f), Vector2.zero);

        // Lyrics 榜单是平铺列表，不需要 Ade 的领奖台，隐藏但保留节点供脚本绑定。
        foreach (string podium in new[] { "Rank1", "Rank2", "Rank3" })
        {
            GameObject go = t.Find(podium) != null ? t.Find(podium).gameObject : null;
            if (go != null) go.SetActive(false);
        }

        TMP_Text boardTitle = Find<TMP_Text>(cardGo.transform, "BoardTitle");
        if (boardTitle == null)
        {
            GameObject titleGo = new GameObject("BoardTitle", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            titleGo.transform.SetParent(cardGo.transform, false);
            boardTitle = titleGo.GetComponent<TMP_Text>();
        }
        PopupTitle(boardTitle.transform, "排行榜",
            rankHeader != null ? rankHeader.rectTransform : null);
        RedClose(Find<Button>(t, "CloseBut"));
        Place(Find<RectTransform>(t, "CloseBut"), new Vector2(.5f, .5f), new Vector2(84f, 80f), new Vector2(440f, 740f));

        // 列头（排名 / 头像 / 昵称 / 闯关次数）。
        Transform columns = t.Find("RentPoolColumns");
        if (columns == null)
        {
            GameObject colGo = new GameObject("RentPoolColumns", typeof(RectTransform));
            colGo.transform.SetParent(t, false);
            columns = colGo.transform;
        }
        Place(columns as RectTransform, new Vector2(.5f, .5f), new Vector2(900f, 52f), new Vector2(0f, 628f));
        string[] colNames = { "排名", "头像", "昵称", "闯关次数" };
        float[] colX = { -360f, -210f, 60f, 330f };
        for (int i = 0; i < colNames.Length; i++)
        {
            TMP_Text col = Find<TMP_Text>(columns, "Col" + i);
            if (col == null)
            {
                GameObject go = new GameObject("Col" + i, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                go.transform.SetParent(columns, false);
                col = go.GetComponent<TMP_Text>();
            }
            col.text = colNames[i];
            Text(col, 26f, Ink);
            Place(col.rectTransform, new Vector2(.5f, .5f), new Vector2(180f, 48f), new Vector2(colX[i], 0f));
        }

        // 主列表：拉高占满面板中段，并清掉原 Ade 的黄色分隔条。
        Place(Find<RectTransform>(t, "RankG"), new Vector2(.5f, .5f), new Vector2(900f, 1000f), new Vector2(0f, 60f));
        Clear(Find<Image>(t, "RankG/Image"));

        // 底栏：上期奖励 / 去兑换 / 自己一行。
        Place(Find<RectTransform>(t, "DownG"), new Vector2(.5f, .5f), new Vector2(900f, 320f), new Vector2(0f, -620f));
        PaperButton(Find<Button>(t, "DownG/PreviousRankingBut"), "历史排名", true);
        Place(Find<RectTransform>(t, "DownG/PreviousRankingBut"), new Vector2(.5f, .5f), new Vector2(220f, 84f), new Vector2(-300f, 108f));
        PaperButton(Find<Button>(t, "DownG/GoStoreBG/GoStoreBut"), "去兑换", true);
        Place(Find<RectTransform>(t, "DownG/GoStoreBG"), new Vector2(.5f, .5f), new Vector2(320f, 84f), new Vector2(230f, 108f));
        Mask(Find<Image>(t, "DownG/GoStoreBG"));
        TMP_Text storeIntro = Find<TMP_Text>(t, "DownG/GoStoreBG/GoStoreBut/StoreIntro");
        if (storeIntro != null) storeIntro.gameObject.SetActive(false);
        TMP_Text gap = Find<TMP_Text>(t, "DownG/GapTip");
        Text(gap, 24f, Ink);
        Place(Find<RectTransform>(t, "DownG/GapTip"), new Vector2(.5f, .5f), new Vector2(820f, 52f), new Vector2(0f, 40f));

        Image selfPanel = Find<Image>(t, "DownG/Self");
        Paper(selfPanel);
        Place(Find<RectTransform>(t, "DownG/Self"), new Vector2(.5f, .5f), new Vector2(880f, 120f), new Vector2(0f, -60f));
        Image selfAvatar = Find<Image>(t, "DownG/Self/Icon");
        if (selfAvatar != null && _avatar != null)
        {
            selfAvatar.sprite = _avatar;
            selfAvatar.preserveAspect = true;
            selfAvatar.type = Image.Type.Simple;
            selfAvatar.color = Color.white;
        }
        Image selfBase = Find<Image>(t, "DownG/Self/IconBase");
        if (selfBase != null) { selfBase.sprite = null; selfBase.color = new Color(1f, 1f, 1f, 0f); }
        Place(Find<RectTransform>(t, "DownG/Self/IconBase"), new Vector2(0f, .5f), new Vector2(90f, 90f), new Vector2(70f, 0f));
        Place(Find<RectTransform>(t, "DownG/Self/Icon"), new Vector2(0f, .5f), new Vector2(72f, 72f), new Vector2(70f, 0f));
        Place(Find<RectTransform>(t, "DownG/Self/RankText"), new Vector2(0f, .5f), new Vector2(110f, 80f), new Vector2(10f, 0f));
        Place(Find<RectTransform>(t, "DownG/Self/NameText"), new Vector2(0f, .5f), new Vector2(340f, 60f), new Vector2(220f, 22f));
        Place(Find<RectTransform>(t, "DownG/Self/ValueText"), new Vector2(0f, .5f), new Vector2(340f, 60f), new Vector2(220f, -24f));
        Place(Find<RectTransform>(t, "DownG/Self/Award"), new Vector2(1f, .5f), new Vector2(80f, 60f), new Vector2(-180f, 0f));
        Place(Find<RectTransform>(t, "DownG/Self/AwardText"), new Vector2(1f, .5f), new Vector2(120f, 56f), new Vector2(-80f, 0f));

        // 日榜/周榜切换 Lyrics 没有，保留节点但隐藏。
        foreach (string toggle in new[] { "DownG/DayRankToggle", "DownG/WeekRankToggle" })
        {
            GameObject go = t.Find(toggle) != null ? t.Find(toggle).gameObject : null;
            if (go != null) go.SetActive(false);
        }

        // 上期排名覆盖面板：同一套蓝顶底板。
        Image previousRoot = Find<Image>(t, "PreviousRanking");
        if (previousRoot != null) Mask(previousRoot);
        Image previousBoard = Find<Image>(t, "PreviousRanking/Image");
        Image previousHeader = PopupBoard(previousBoard, new Vector2(760f, 1258f), Vector2.zero);
        TMP_Text prevTitle = Find<TMP_Text>(t, "PreviousRanking/Image/Text (TMP)");
        if (prevTitle == null)
        {
            foreach (TMP_Text text in t.Find("PreviousRanking/Image").GetComponentsInChildren<TMP_Text>(true))
                if (text.transform.parent == t.Find("PreviousRanking/Image")) { prevTitle = text; break; }
        }
        PopupTitle(prevTitle != null ? prevTitle.transform : null, "上期排名",
            previousHeader != null ? previousHeader.rectTransform : null);
        Image previousRow = Find<Image>(t, "PreviousRanking/Image/PreviousRankingRow");
        if (previousRow == null)
        {
            RectTransform previousCard = Find<RectTransform>(t, "PreviousRanking/Image");
            if (previousCard != null)
            {
                GameObject rowObject = new GameObject("PreviousRankingRow",
                    typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                rowObject.transform.SetParent(previousCard, false);
                previousRow = rowObject.GetComponent<Image>();
            }
        }
        Paper(previousRow);
        Place(previousRow != null ? previousRow.rectTransform : null,
            new Vector2(.5f, .5f), new Vector2(680f, 280f), new Vector2(0f, -85f));
        if (previousRow != null)
        {
            previousRow.raycastTarget = false;
            previousRow.transform.SetSiblingIndex(previousHeader != null ? 1 : 0);
        }
        PaperButton(Find<Button>(t, "PreviousRanking/Image/Button"), "领取", true);
        foreach (Image image in t.Find("PreviousRanking/Image").GetComponentsInChildren<Image>(true))
        {
            string asset = AssetDatabase.GetAssetPath(image.sprite);
            if (!string.IsNullOrEmpty(asset) && (asset.Contains("paihangbang") || asset.Contains("qiandao") || asset.Contains("UI_")))
                Clear(image);
        }

        foreach (TMP_Text text in t.GetComponentsInChildren<TMP_Text>(true))
            if (text.color.r < 0.2f && text.color.g < 0.2f && text.color.b < 0.2f) Text(text, text.fontSize, Ink);
    }

    // ---------------- 动态条目 prefab ----------------
    private static void SkinTaskItem(GameObject root)
    {
        Paper(root.GetComponent<Image>());
        // 静态尺寸与 TaskUIItem.LayoutRow 的运行时结果对齐：行宽 = 列表宽 700 - 24。
        const float rowWidth = 676f;
        const float rowHeight = 184f;
        const float textWidth = rowWidth - 220f;
        Place(root.transform as RectTransform, new Vector2(.5f, .5f),
            new Vector2(rowWidth, rowHeight), new Vector2(360f, -147.5f));

        TMP_Text name = Find<TMP_Text>(root.transform, "NameText");
        Text(name, 28f, Ink);
        name.alignment = TextAlignmentOptions.MidlineLeft;
        Place(name.rectTransform, new Vector2(0f, 1f), new Vector2(textWidth, 30f), new Vector2(24f, -18f));

        TMP_Text progress = Find<TMP_Text>(root.transform, "ProgressText");
        Text(progress, 24f, InkSoft);
        Place(progress.rectTransform, new Vector2(0f, 1f), new Vector2(130f, 30f), new Vector2(24f + textWidth + 8f, -18f));

        TMP_Text desc = Find<TMP_Text>(root.transform, "DescriptionText");
        Text(desc, 22f, InkSoft);
        desc.alignment = TextAlignmentOptions.MidlineLeft;
        Place(desc.rectTransform, new Vector2(0f, 1f), new Vector2(textWidth, 30f), new Vector2(24f, -50f));

        Place(Find<RectTransform>(root.transform, "ReWard"), Vector2.zero,
            new Vector2(textWidth, 74f), new Vector2(24f, 8f));
        Place(Find<RectTransform>(root.transform, "GitBut"), new Vector2(1f, 0f),
            new Vector2(122f, 60f), new Vector2(-24f, 8f));
        PaperButton(Find<Button>(root.transform, "GitBut"), "领取");
    }

    private static void SkinRankItem(GameObject root)
    {
        Image row = root.GetComponent<Image>();
        if (row != null)
        {
            Paper(row);
        }
        Image avatar = Find<Image>(root.transform, "Icon");
        if (avatar != null && _avatar != null)
        {
            avatar.sprite = _avatar;
            avatar.preserveAspect = true;
            avatar.type = Image.Type.Simple;
            avatar.color = Color.white;
        }
        Image baseImg = Find<Image>(root.transform, "IconBase");
        if (baseImg != null) Clear(baseImg);
        foreach (TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true))
            Text(text, text.fontSize, Ink);
    }
}

