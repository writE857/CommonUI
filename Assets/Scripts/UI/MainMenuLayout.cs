using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public static class MainMenuLayout
{
    private static readonly Color Ink = new Color32(66, 42, 32, 255);
    private static readonly Rect Reference = new Rect(0, 0, 1080, 1920);

    public static void Build(MainPageView view, UITheme theme)
    {
        MainMenuArt art = theme.mainMenu;
        TMP_FontAsset font = theme.ResolvedFont;

        BuildProvincePonds(view, theme, font);
        Transform page = UIWidgets.Rect("Home", view.transform, Vector2.zero, Vector2.one,
            Vector2.zero, Vector2.zero);
        Artwork("Title", page, art.logo, new Rect(283, 183, 505, 331));

        view.shareFriendButton = Entry("ShareFriend", page, art.share, new Rect(35, 524, 66, 86), art.shareLabel, new Rect(3, 613, 161, 49));
        view.shopButton = Entry("Shop", page, art.shop, new Rect(35, 717, 91, 92), art.shopLabel, new Rect(6, 801, 161, 49));
        view.subscribeButton = Entry("Subscribe", page, art.subscribe, new Rect(47, 913, 86, 95), art.subscribeLabel, new Rect(5, 1010, 159, 48));
        view.entryRewardButton = Entry("EntryReward", page, art.gift, new Rect(43, 1139, 90, 97), art.giftLabel, new Rect(4, 1229, 161, 48));
        view.rankButton = Entry("Rank", page, art.rank, new Rect(977, 649, 91, 106), art.rankLabel, new Rect(954, 753, 122, 48));
        view.taskButton = Entry("Tasks", page, art.task, new Rect(980, 859, 88, 105), art.taskLabel, new Rect(978, 969, 84, 48));
        view.galleryButton = Entry("Gallery", page, art.gallery, new Rect(974, 1080, 94, 103), art.galleryLabel, new Rect(981, 1188, 82, 47));

        Rect dailyRect = new Rect(299, 1502, 502, 178);
        view.dailyButton = ModeButton("DailyChallenge", page, art.modeButton, dailyRect);
        view.dailyArtwork = Artwork("DailyTitle", view.dailyButton.transform, art.dailyLabel,
            new Rect(409, 1551, 290, 81), true, dailyRect);
        view.dailyLabel = Label("DailyStatus", view.dailyButton.transform, font, "\u4ECA\u65E5\u5DF2\u5B8C\u6210", 52,
            new Rect(347, 1523, 402, 75), dailyRect);
        view.dailySub = Label("DailyDetail", view.dailyButton.transform, font, "\u660E\u5929\u518D\u6765", 32,
            new Rect(347, 1596, 402, 44), dailyRect);
        view.dailyLabel.enabled = false;
        view.dailySub.enabled = false;

        view.wheelButton = BuildLuckyWheelEntry(page);

        Rect classicRect = new Rect(299, 1698, 502, 178);
        view.startButton = ModeButton("StartButton", page, art.modeButton, classicRect);
        Artwork("ClassicTitle", view.startButton.transform, art.classicLabel, new Rect(411, 1747, 289, 80), true, classicRect);

        view.menuHud = BuildHud(view.transform, art, font);
    }

    private static void BuildProvincePonds(MainPageView view, UITheme theme, TMP_FontAsset font)
    {
        const float pondSize = MainMenuScenery.PondSize;
        const float pondHeight = pondSize * MainMenuScenery.PondScaleY;
        const float pondSpacing = pondHeight + MainMenuScenery.PondGap;
        Vector2 topCenter = new Vector2(.5f, 1f);
        Image hitArea = UIWidgets.Image("Pond", view.transform, Color.clear, null, raycast: true);
        RectTransform area = hitArea.rectTransform;

        RectTransform viewport = UIWidgets.Rect("Viewport", area, Vector2.zero, Vector2.one,
            Vector2.zero, Vector2.zero);
        RectTransform content = UIWidgets.Rect("Content", viewport, new Vector2(0f, 1f), Vector2.one,
            Vector2.zero, Vector2.zero);
        content.pivot = topCenter;
        float contentHeight = Reference.height + (ProvincePondBoard.GroupCount - 1) * pondSpacing;
        content.sizeDelta = new Vector2(0f, contentHeight);
        content.anchoredPosition = Vector2.zero;

        for (int tile = 0; tile < 3; tile++)
        {
            string name = tile == 0 ? "Grass" : $"Grass ({tile})";
            RectTransform strip = UIWidgets.Rect(name, content, new Vector2(0f, 1f), Vector2.one,
                Vector2.zero, Vector2.zero);
            strip.sizeDelta = new Vector2(0f, Reference.height);
            strip.anchoredPosition = new Vector2(0f, -(tile + .5f) * Reference.height);
            AddScenerySprite(strip, theme.mainMenu.grass, 0).flipY = tile % 2 == 1;
        }

        ScrollRect scroll = area.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 55f;

        RectTransform pondGroup = UIWidgets.Rect("PondGroup", content, Vector2.zero, Vector2.one,
            Vector2.zero, Vector2.zero);
        for (int i = 0; i < ProvincePondBoard.GroupCount; i++)
        {
            float top = MainMenuScenery.PondTop + i * pondSpacing;
            RectTransform group = UIWidgets.Fixed("Group_" + (i + 1), pondGroup, topCenter,
                new Vector2(pondSize, pondSize), new Vector2(0f, -top - pondHeight * .5f));
            AddScenerySprite(group, theme.mainMenu.pond, 1);
            BuildProvinceRank(group, theme, font, i);
        }
        area.gameObject.AddComponent<MainMenuScenery>();
        if (view.GetComponent<ProvincePondBoard>() == null)
            view.gameObject.AddComponent<ProvincePondBoard>();
    }

    private static void BuildProvinceRank(RectTransform group, UITheme theme, TMP_FontAsset font, int index)
    {
        const float size = 580f;
        RectTransform panel = UIWidgets.Fixed("ProvinceRank", group, new Vector2(.5f, .5f),
            new Vector2(size, size), Vector2.zero);
        AddPondPlate("HeadingBackground", panel, theme.popupRowSprite, new Color(1f, .98f, .92f),
            new Vector2(388f, 60f), 142f);
        AddPondPlate("NamesBackground", panel, theme.popupRowSprite, new Color(.98f, .98f, .91f, .92f),
            new Vector2(336f, 160f), -25f);
        Rect groupRect = new Rect(0f, 0f, size, size);
        Label("Heading", panel, font, ProvincePondBoard.PreviewProvince(index), 38f,
            new Rect(117f, 123f, 346f, 50f), groupRect);
        Label("Caption", panel, font, "省榜", 27f, new Rect(135f, 183f, 310f, 38f), groupRect);
        TMP_Text names = Label("Names", panel, font, "暂无上榜玩家", 30f,
            new Rect(144f, 246f, 292f, 138f), groupRect);
        names.richText = false;
        names.parseCtrlCharacters = false;
    }

    private static SpriteRenderer AddScenerySprite(RectTransform frame, Sprite sprite, int order)
    {
        var art = new GameObject("Sprite", typeof(SpriteRenderer));
        art.transform.SetParent(frame, false);
        SpriteRenderer renderer = art.GetComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingOrder = order;
        if (sprite != null)
        {
            Vector2 size = sprite.bounds.size;
            if (order == 0)
                art.transform.localScale = new Vector3(Reference.width / size.x, Reference.height / size.y, 1f);
            else
            {
                art.transform.localScale = MainMenuScenery.GetPondSpriteScale(frame.rect.size, size);
            }
        }
        return renderer;
    }

    private static void AddPondPlate(string name, Transform group, Sprite art, Color tint, Vector2 size, float y)
    {
        Image plate = UIWidgets.Image(name, group, tint, art);
        plate.type = Image.Type.Simple;
        RectTransform rect = plate.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = new Vector2(0f, y);
    }

    /// <summary>首页中部入口。此节点写入 MainPage.prefab，运行时只绑定点击事件。</summary>
    public static Button BuildLuckyWheelEntry(Transform parent)
    {
        Rect hitArea = new Rect(390f, 1140f, 300f, 300f);
        Button button = HitArea("LuckyWheel", parent, hitArea);
        Sprite[] frames = Resources.LoadAll<Sprite>("LuckyWheel/WaterWheel");
        Array.Sort(frames, (left, right) => StringComparer.Ordinal.Compare(left.name, right.name));

        Sprite firstFrame = frames.Length > 0 ? frames[0] : Resources.Load<Sprite>("LuckyWheel/wheel_disc");
        Image wheel = Artwork("WaterWheel", button.transform, firstFrame,
            new Rect(420f, 1170f, 240f, 228f), true, hitArea);
        wheel.raycastTarget = false;
        wheel.gameObject.AddComponent<WaterWheelAnimation>();
        return button;
    }

    private static HudView BuildHud(Transform page, MainMenuArt art, TMP_FontAsset font)
    {
        RectTransform header = UIWidgets.Rect("MainMenuHud", page, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        HudView hud = header.gameObject.AddComponent<HudView>();
        Rect settingsHitArea = new Rect(6, 22, 96, 106);
        hud.settingsButton = HitArea("Settings", header, settingsHitArea);
        Artwork("Icon", hud.settingsButton.transform, art.settings, new Rect(23, 44, 63, 62), true, settingsHitArea);

        Vector2 topLeft = new Vector2(0f, 1f);
        Vector2 topCenter = new Vector2(0.5f, 1f);
        hud.staminaBox = Currency("Stamina", header, font, art, art.energy, topLeft, new Rect(118, 29, 240, 105),
            new Rect(143, 41, 207, 74), new Rect(125, 32, 71, 98), "30/30", out hud.staminaText);
        hud.ticketBox = Currency("Tickets", header, font, art, art.ticket, topCenter, new Rect(455, 29, 269, 95),
            new Rect(513, 38, 207, 74), new Rect(463, 29, 120, 86), "0", out hud.ticketText);
        hud.coinBox = Currency("Coins", header, font, art, art.coin, topCenter, new Rect(752, 29, 240, 99),
            new Rect(779, 41, 207, 74), new Rect(759, 32, 87, 92), "0", out hud.coinText);
        hud.ticketAnchor = hud.ticketText.rectTransform;
        hud.coinAnchor = hud.coinText.rectTransform;
        hud.staminaAnchor = hud.staminaText.rectTransform;
        return hud;
    }

    private static Button Currency(string name, Transform parent, TMP_FontAsset font, MainMenuArt art,
        Sprite icon, Vector2 anchor, Rect hitRect, Rect frameRect, Rect iconRect, string value, out TMP_Text label)
    {
        Button button = HitArea(name, parent, hitRect, anchor);
        Artwork("Frame", button.transform, art.currencyFrame, frameRect, false, hitRect);
        Artwork("Icon", button.transform, icon, iconRect, true, hitRect);
        label = Label("Value", button.transform, font, value, 32,
            new Rect(frameRect.x + 57, frameRect.y + 9, frameRect.width - 66, frameRect.height - 20), hitRect);
        return button;
    }

    public static void StyleTaskBanner(TaskFloatView view, MainMenuArt art)
    {
        view.root.sizeDelta = new Vector2(363, 175);
        view.root.anchoredPosition = new Vector2(0, -192);
        view.drawerOpenBackground = art.taskBannerExpanded != null ? art.taskBannerExpanded : art.taskBanner;
        view.drawerClosedBackground = art.taskBanner;
        view.background.sprite = view.drawerOpenBackground;
        view.background.type = Image.Type.Simple;
        view.bodyButton.transition = Selectable.Transition.None;

        Rect banner = new Rect(717, 192, 363, 175);
        Rect reward = new Rect(738, 222, 131, 119);
        Place((RectTransform)view.openButton.transform, reward, banner);

        // 任务图标是静态美术，进度和奖励各自占一列。
        view.title.color = Ink;
        view.title.fontSize = 28;
        view.title.fontSizeMin = 21;
        view.title.fontSizeMax = 28;
        view.title.enableAutoSizing = true;
        view.title.enableWordWrapping = false;
        view.title.alignment = TextAlignmentOptions.Center;
        Place(view.title.rectTransform, new Rect(881, 227, 180, 97), banner);

        view.progressText = StyleTaskDetail(view.progressText, "Progress", view, new Rect(877, 283, 76, 52), banner);
        view.rewardText = StyleTaskDetail(view.rewardText, "Rewards", view, new Rect(956, 277, 108, 64), banner);
        CurrencyRichText.Bind(view.rewardText);

        Button drawer = view.drawerToggle;
        if (drawer == null)
            drawer = UIWidgets.Button("DrawerToggle", view.root, null, null, Color.clear, Ink, 32, null);
        Place(drawer.image.rectTransform, new Rect(18, 65, 48, 52), new Rect(0, 0, 363, 175));
        drawer.transform.SetAsLastSibling();
        view.drawerToggle = drawer;
        drawer.interactable = true;
        view.drawerOpen = true;
        view.openButton.interactable = true;
        view.bodyButton.interactable = true;
    }

    private static TMP_Text StyleTaskDetail(TMP_Text text, string name, TaskFloatView view, Rect rect, Rect banner)
    {
        if (text == null)
            text = UIWidgets.Text(name, view.root, string.Empty, 22f, Ink, TextAlignmentOptions.Center, view.title.font);
        text.fontSize = 22f;
        text.fontSizeMin = 14f;
        text.fontSizeMax = 22f;
        text.enableAutoSizing = true;
        text.fontStyle = FontStyles.Bold;
        text.enableWordWrapping = false;
        text.overflowMode = TextOverflowModes.Overflow;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        Place(text.rectTransform, rect, banner);
        return text;
    }

    private static Button Entry(string name, Transform parent, Sprite icon, Rect iconRect, Sprite caption, Rect captionRect)
    {
        Rect hitRect = Rect.MinMaxRect(Mathf.Max(0, Mathf.Min(iconRect.xMin, captionRect.xMin) - 3),
            iconRect.yMin - 5, Mathf.Min(1080, Mathf.Max(iconRect.xMax, captionRect.xMax) + 3), captionRect.yMax + 5);
        Button button = HitArea(name, parent, hitRect);
        Artwork("Icon", button.transform, icon, iconRect, true, hitRect);
        Artwork("Caption", button.transform, caption, captionRect, true, hitRect);
        return button;
    }

    private static Button ModeButton(string name, Transform parent, Sprite sprite, Rect rect)
    {
        Button button = UIWidgets.Button(name, parent, null, null, Color.white, Ink, 40, sprite);
        button.image.type = Image.Type.Simple;
        Place(button.image.rectTransform, rect, Reference);
        return button;
    }

    private static Button HitArea(string name, Transform parent, Rect rect, Vector2? anchor = null)
    {
        Button button = UIWidgets.Button(name, parent, null, null, Color.clear, Ink, 32, null);
        Place(button.image.rectTransform, rect, Reference, anchor);
        return button;
    }

    private static TMP_Text Label(string name, Transform parent, TMP_FontAsset font, string value, float size, Rect rect, Rect parentRect)
    {
        TMP_Text text = UIWidgets.Text(name, parent, value, size, Ink, TextAlignmentOptions.Center, font);
        text.fontStyle = FontStyles.Bold;
        text.enableAutoSizing = true;
        text.fontSizeMin = size * 0.6f;
        text.fontSizeMax = size;
        Place(text.rectTransform, rect, parentRect);
        return text;
    }

    private static Image Artwork(string name, Transform parent, Sprite sprite, Rect rect,
        bool preserveAspect = true, Rect? parentRect = null)
    {
        Image image = UIWidgets.Image(name, parent, Color.white, sprite);
        image.type = Image.Type.Simple;
        image.preserveAspect = preserveAspect;
        Place(image.rectTransform, rect, parentRect ?? Reference);
        return image;
    }

    private static void Place(RectTransform transform, Rect rect, Rect parent, Vector2? anchor = null)
    {
        Vector2 center = new Vector2(rect.center.x - parent.xMin, parent.yMax - rect.center.y);
        Vector2 preset = anchor ?? new Vector2(
            Mathf.Round(center.x / parent.width * 2f) * 0.5f,
            Mathf.Round(center.y / parent.height * 2f) * 0.5f);
        transform.pivot = new Vector2(0.5f, 0.5f);
        transform.anchorMin = transform.anchorMax = preset;
        transform.sizeDelta = rect.size;
        transform.anchoredPosition = center - Vector2.Scale(parent.size, preset);
    }
}
