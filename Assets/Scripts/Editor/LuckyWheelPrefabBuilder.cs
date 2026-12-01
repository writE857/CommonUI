using System;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>把幸运转盘首页入口与面板保存为可编辑的静态 prefab 资源。</summary>
public static class LuckyWheelPrefabBuilder
{
    private const string MainPagePath = "Assets/Prefabs/UI/Parts/MainPage.prefab";
    private const string ThemePath = "Assets/Settings/UI/UITheme.asset";
    private const string WheelPanelPath = "Assets/Resources/ui/LuckyWheelPanel.prefab";
    private const int PrizeCount = 8;
    private const float SectorAngle = 360f / PrizeCount;

    [MenuItem("Tools/Lucky Wheel/Build Static Prefabs")]
    public static void BuildStaticPrefabs()
    {
        UITheme theme = AssetDatabase.LoadAssetAtPath<UITheme>(ThemePath);
        if (theme == null) throw new InvalidOperationException("UITheme is missing: " + ThemePath);

        EnsureResourcesUiFolder();
        AddStaticHomeEntry();
        BuildWheelPanel(theme);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[LuckyWheelPrefabBuilder] Saved static MainPage entry and LuckyWheelPanel prefab.");
    }

    [MenuItem("Tools/Lucky Wheel/Build Main Page Entry")]
    public static void BuildMainPageEntry()
    {
        AssetDatabase.Refresh();
        AddStaticHomeEntry();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[LuckyWheelPrefabBuilder] Saved the animated MainPage wheel entry.");
    }

    private static void AddStaticHomeEntry()
    {
        GameObject page = PrefabUtility.LoadPrefabContents(MainPagePath);
        try
        {
            MainPageView view = page.GetComponent<MainPageView>();
            if (view == null) throw new InvalidOperationException("MainPageView is missing from " + MainPagePath);

            Transform parent = view.transform.Find("Home") ?? view.transform;
            Transform existing = view.wheelButton != null ? view.wheelButton.transform : parent.Find("LuckyWheel");
            if (existing != null)
                UnityEngine.Object.DestroyImmediate(existing.gameObject);
            view.wheelButton = MainMenuLayout.BuildLuckyWheelEntry(parent);

            EditorUtility.SetDirty(view);
            SavePrefab(page, MainPagePath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(page);
        }
    }

    private static void BuildWheelPanel(UITheme theme)
    {
        TMP_FontAsset font = theme.ResolvedFont;
        var secondary = new Color(.41f, .31f, .20f, 1f);
        var statusColor = new Color(.68f, .25f, .19f, 1f);
        var cream = new Color(1f, .95f, .81f, 1f);
        var wheelCenter = new Vector2(0f, -9f);
        const float wheelScale = .87f;
        RectTransform root = UIWidgets.Rect("LuckyWheelPanel", null, Vector2.zero, Vector2.one,
            Vector2.zero, Vector2.zero);
        root.gameObject.layer = 5;

        Button backdrop = UIWidgets.Button("Backdrop", root, null, font, theme.backdrop,
            theme.textPrimary, 30f, null);
        Stretch((RectTransform)backdrop.transform);
        backdrop.transition = Selectable.Transition.None;
        backdrop.image.raycastTarget = true;

        RectTransform card = UIWidgets.Fixed("Card", root, new Vector2(.5f, .5f),
            new Vector2(810f, 1040f), Vector2.zero);
        card.gameObject.layer = 5;
        Image cardImage = card.gameObject.AddComponent<Image>();
        cardImage.sprite = theme.popupBoardSprite != null ? theme.popupBoardSprite : theme.roundedSprite;
        cardImage.type = theme.popupBoardSprite == null && theme.roundedSprite != null ? Image.Type.Sliced : Image.Type.Simple;
        cardImage.color = theme.popupBoardSprite != null ? Color.white : theme.cardBackground;
        cardImage.raycastTarget = true;
        Shadow shadow = card.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, .24f);
        shadow.effectDistance = new Vector2(0f, -12f);
        shadow.useGraphicAlpha = true;

        var captionPosition = new Vector2(0f, 373f);
        Image captionBackground = UIWidgets.Image("CaptionBackground", card,
            theme.popupRowSprite != null ? Color.white : theme.cardBackground, theme.popupRowSprite);
        Place(captionBackground.rectTransform, new Vector2(560f, 56f), captionPosition);
        TMP_Text caption = AddText("Caption", captionBackground.transform, "每次消耗 <sprite name=coin> 100   ·   今日 0/40",
            font, 27f, secondary, new Vector2(520f, 42f), Vector2.zero, FontStyles.Normal);
        caption.fontSizeMin = 22f;
        CurrencyRichText.Bind(caption);
        TMP_Text status = AddText("Status", card, string.Empty, font, 26f, statusColor,
            new Vector2(620f, 42f), new Vector2(0f, -352f), FontStyles.Bold);
        status.fontSizeMin = 20f;
        CurrencyRichText.Bind(status);
        TMP_Text title = AddText("Title", card, "幸运转盘", font, 52f, theme.primary,
            new Vector2(500f, 70f), Vector2.zero, FontStyles.Bold);
        title.fontSizeMin = 38f;
        title.rectTransform.anchorMin = title.rectTransform.anchorMax = new Vector2(.5f, 1f);
        title.rectTransform.anchoredPosition = new Vector2(0f, -67f);

        Sprite spinArt = theme.popupButtonSprite != null ? theme.popupButtonSprite : theme.roundedSprite;
        Button spinButton = UIWidgets.Button("SpinButton", card, "金币抽奖", font,
            theme.popupButtonSprite != null ? Color.white : theme.primary, cream, 32f, spinArt);
        RectTransform spinRect = (RectTransform)spinButton.transform;
        Place(spinRect, new Vector2(350f, 90f), new Vector2(0f, -429f));
        if (theme.popupButtonSprite != null) spinButton.image.type = Image.Type.Simple;
        TMP_Text spinLabel = spinButton.GetComponentInChildren<TMP_Text>(true);
        if (spinLabel != null)
        {
            spinLabel.fontStyle = FontStyles.Bold;
            spinLabel.enableAutoSizing = true;
            spinLabel.fontSizeMin = 24f;
            spinLabel.fontSizeMax = 32f;
        }

        Button closeButton = UIWidgets.Button("CloseButton", card, "×", font, theme.placeholder,
            theme.textPrimary, 40f, theme.circleSprite);
        RentPoolPopupStyle.StyleClose(closeButton, theme);
        RectTransform closeRect = (RectTransform)closeButton.transform;
        closeRect.anchorMin = closeRect.anchorMax = Vector2.one;
        closeRect.sizeDelta = new Vector2(64f, 64f);
        closeRect.anchoredPosition = new Vector2(-62f, -59f);

        Sprite wheelArt = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/LuckyWheel/wheel_disc.png");
        Image rim = UIWidgets.Image("WheelRim", card, Color.white, wheelArt);
        rim.type = Image.Type.Simple;
        rim.preserveAspect = true;
        rim.raycastTarget = false;
        Place(rim.rectTransform, new Vector2(710f, 710f), wheelCenter);
        rim.rectTransform.localScale = new Vector3(wheelScale, wheelScale, 1f);

        RectTransform disc = UIWidgets.Fixed("WheelDisc", card, new Vector2(.5f, .5f),
            new Vector2(500f, 500f), wheelCenter);
        disc.localScale = new Vector3(wheelScale, wheelScale, 1f);
        Sprite faceArt = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/LuckyWheel/wheel_face.png");
        Image face = disc.gameObject.AddComponent<Image>();
        face.sprite = faceArt;
        face.type = Image.Type.Simple;
        face.preserveAspect = true;
        face.color = Color.white;
        face.raycastTarget = false;
        Outline outline = disc.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color32(130, 79, 31, 230);
        outline.effectDistance = new Vector2(4f, -4f);
        outline.useGraphicAlpha = true;

        for (int i = 0; i < PrizeCount; i++)
        {
            Image divider = UIWidgets.Image("DividerLine" + i, disc, new Color32(130, 79, 31, 230), null);
            RectTransform line = divider.rectTransform;
            Place(line, new Vector2(4f, 250f), Vector2.zero);
            line.pivot = new Vector2(.5f, 0f);
            line.localRotation = Quaternion.Euler(0f, 0f, -(i + .5f) * SectorAngle);
        }

        TMP_Text[] amounts = new TMP_Text[PrizeCount];
        TMP_Text[] probabilities = new TMP_Text[PrizeCount];
        for (int i = 0; i < PrizeCount; i++)
        {
            float angle = i * SectorAngle * Mathf.Deg2Rad;
            Vector2 direction = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
            RectTransform prize = UIWidgets.Fixed("Prize" + i, disc, new Vector2(.5f, .5f),
                new Vector2(102f, 76f), direction * 170f);
            prize.gameObject.layer = disc.gameObject.layer;
            amounts[i] = AddText("Amount" + i, prize, string.Empty, font, 30f, theme.textPrimary,
                new Vector2(102f, 42f), new Vector2(0f, 17f), FontStyles.Bold);
            amounts[i].fontSizeMin = 13f;
            probabilities[i] = AddText("Probability" + i, prize, string.Empty, font, 20f,
                secondary, new Vector2(84f, 24f), new Vector2(0f, -21f), FontStyles.Bold);
        }

        Sprite pointerArt = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/LuckyWheel/wheel_pointer.png");
        Image pointer = UIWidgets.Image("WheelPointer", card, Color.white, pointerArt);
        pointer.type = Image.Type.Simple;
        pointer.preserveAspect = true;
        pointer.raycastTarget = false;
        Place(pointer.rectTransform, new Vector2(92f, 176f), wheelCenter + Vector2.up * (312f * wheelScale));
        pointer.rectTransform.localScale = new Vector3(wheelScale, wheelScale, 1f);

        Image hub = UIWidgets.Image("WheelHub", card, theme.buttonBackground, theme.circleSprite);
        hub.type = Image.Type.Simple;
        hub.raycastTarget = false;
        Place(hub.rectTransform, new Vector2(116f, 116f), wheelCenter);
        hub.rectTransform.localScale = new Vector3(wheelScale, wheelScale, 1f);
        AddText("HubLabel", hub.rectTransform, "GO", font, 27f, theme.textPrimary,
            new Vector2(104f, 52f), Vector2.zero, FontStyles.Bold);

        AudioSource audioSource = root.gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.loop = false;
        audioSource.spatialBlend = 0f;
        audioSource.volume = 1f;

        LuckyWheelPanel panel = root.gameObject.AddComponent<LuckyWheelPanel>();
        panel.backdropButton = backdrop;
        panel.card = card;
        panel.disc = disc;
        panel.amounts = amounts;
        panel.probabilities = probabilities;
        panel.caption = caption;
        panel.status = status;
        panel.spinLabel = spinLabel;
        panel.closeButton = closeButton;
        panel.spinButton = spinButton;
        panel.audioSource = audioSource;
        panel.rotationClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Resources/LuckyWheel/WheelSpin.ogg");
        panel.winClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Resources/LuckyWheel/WheelWin.mp3");
        panel.rotationVolume = .65f;
        panel.winVolume = .8f;
        panel.RefreshPrizePreview();

        SavePrefab(root.gameObject, WheelPanelPath);
        UnityEngine.Object.DestroyImmediate(root.gameObject);
    }

    private static TMP_Text AddText(string name, Transform parent, string value, TMP_FontAsset font,
        float size, Color color, Vector2 rectSize, Vector2 position, FontStyles style)
    {
        TMP_Text text = UIWidgets.Text(name, parent, value, size, color, TextAlignmentOptions.Center, font);
        RectTransform rect = text.rectTransform;
        Place(rect, rectSize, position);
        text.fontStyle = style;
        text.enableAutoSizing = true;
        text.fontSizeMin = Mathf.Max(12f, size * .62f);
        text.fontSizeMax = size;
        text.enableWordWrapping = false;
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.raycastTarget = false;
        return text;
    }

    private static void Place(RectTransform rect, Vector2 size, Vector2 position)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.pivot = new Vector2(.5f, .5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.pivot = new Vector2(.5f, .5f);
    }

    private static void EnsureResourcesUiFolder()
    {
        if (AssetDatabase.IsValidFolder("Assets/Resources/ui")) return;
        if (!AssetDatabase.IsValidFolder("Assets/Resources"))
            AssetDatabase.CreateFolder("Assets", "Resources");
        AssetDatabase.CreateFolder("Assets/Resources", "ui");
    }

    private static void SavePrefab(GameObject root, string path)
    {
        PrefabUtility.SaveAsPrefabAsset(root, path, out bool saved);
        if (!saved) throw new InvalidOperationException("Could not save " + path);
    }
}
