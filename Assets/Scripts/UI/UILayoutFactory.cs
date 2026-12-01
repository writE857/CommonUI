using TMPro;
using UnityEngine;
using UnityEngine.UI;
/// <summary>唯一负责搭界面的工厂；Editor 脚本在编辑期调用它生成预制体，运行时也可兜底。</summary>
public static class UILayoutFactory
{
    private static readonly Vector2 StretchMin = Vector2.zero;
    private static readonly Vector2 StretchMax = Vector2.one;

    /// <summary>顶栏高度（页面层整体下移同样的距离）。</summary>
    public const float HudHeight = 150f;

    /// <summary>设计稿宽度：所有像素常量都按这个宽度换算，画布按宽度匹配后 1 设计像素 = 1 画布单位。</summary>
    public const float RefWidth = 1080f;

    /// <summary>物件层 SpriteRenderer 的像素密度：1 世界单位 = 100 像素。</summary>
    public const float SpritePixelsPerUnit = 100f;

    /// <summary>图鉴二级网格的列数（3 列）。</summary>
    public const int GalleryGridColumns = 3;

    /// <summary>图鉴二级网格的格子数量（40 种海产，按分类筛选显示）。</summary>
    public const int GalleryGridCellCount = GalleryCatalog.SpeciesCount;

    private const float GalleryGridCellWidth = 208f;
    private const float GalleryGridCellHeight = 202f;
    private const float GalleryGridSpacingX = 18f;
    private const float GalleryGridSpacingY = 16f;
    private const float GalleryGridContentWidth = 708f;

    public static void Build(CommonUIRoot root, UITheme theme, GameConfig config)
    {
        RectTransform canvasRt = root.GetComponent<RectTransform>();
        Canvas canvas = root.GetComponent<Canvas>() ?? root.gameObject.AddComponent<Canvas>();
        // 物件层（鱼塘的鱼、暂存格的鱼）改用 SpriteRenderer 后，Canvas 必须进 Screen Space - Camera，
        // 两者才会进入同一套 sortingLayer / sortingOrder 排序；Overlay 模式会把 Sprite 全部盖住。
        CanvasScreenCameraBinder binder = root.GetComponent<CanvasScreenCameraBinder>()
            ?? root.gameObject.AddComponent<CanvasScreenCameraBinder>();
        binder.Apply();
        CanvasScaler scaler = root.GetComponent<CanvasScaler>() ?? root.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = config.referenceResolution;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        // 按宽度匹配：竖屏游戏宽度定死 1080 设计像素，高度随屏幕比例伸缩。
        // 0.5 的折中会让 19.5:9 手机上画布只有 978 宽，1040 宽的天数条和 1056 宽的订单排会被裁掉两边。
        scaler.matchWidthOrHeight = 0f;
        if (root.GetComponent<GraphicRaycaster>() == null) root.gameObject.AddComponent<GraphicRaycaster>();

        Sprite rounded = theme.roundedSprite;
        Sprite circle = theme.circleSprite;
        TMP_FontAsset font = theme.ResolvedFont;

        RectTransform safe = UIWidgets.Rect("SafeArea", canvasRt, StretchMin, StretchMax, Vector2.zero, Vector2.zero);
        safe.gameObject.AddComponent<SafeAreaFitter>();
        // 背景：卡通池塘原画铺满整屏；没有配图时退回纯色底。
        Image background = UIWidgets.Image("Background", safe,
            theme.mainBackground != null ? Color.white : theme.pageBackground, theme.mainBackground);
        background.type = Image.Type.Simple;
        background.preserveAspect = false;
        background.raycastTarget = false;

        HudView hud = BuildHud(safe, theme, font, rounded);
        RectTransform pageLayer = UIWidgets.Rect("Pages", safe, StretchMin, StretchMax,
            new Vector2(0f, 0f), new Vector2(0f, -HudHeight));

        UIView[] pages = new UIView[7];
        MainPageView main = BuildMainPage(theme.mainMenu?.grass != null ? safe : pageLayer, theme, font, rounded, pages);
        GameplayPageView gameplay = BuildGameplayPage(pageLayer, theme, font, rounded, pages);
        ResultPageView result = BuildResultPage(safe, theme, font, rounded, pages);
        BuildGenericPages(pageLayer, theme, font, rounded, pages);

        TaskFloatView taskFloat = BuildTaskFloat(safe, theme, font, rounded);
        ModalView[] modals = BuildModals(safe, theme, font, rounded, config);
        ListModalView[] listModals = BuildListModals(safe, theme, font, rounded, circle);
        // 图鉴二级网格页：实例化在列表弹窗之后，保证层级压在一级目录列表之上。
        ModalView galleryGrid = BuildGalleryGridModal(safe, theme, font, rounded, circle);
        TicketDropView ticketDrop = BuildLayer<TicketDropView>("TicketDropLayer", safe);
        RewardFxView rewardFx = BuildLayer<RewardFxView>("RewardFxLayer", safe);
        ToastView toast = BuildToast(safe, theme, font, rounded);

        root.Bind(hud, pages, modals, listModals, galleryGrid, main, gameplay, result, taskFloat, ticketDrop, toast, rewardFx);
    }

    public static HudView BuildHud(RectTransform parent, UITheme theme, TMP_FontAsset font, Sprite sprite)
    {
        // 参考图顶栏没有独立底板，元素直接浮在美术背景上；节点仍保留，作为页面层偏移的基准。
        RectTransform bar = UIWidgets.Rect("HudBar", parent, new Vector2(0f, 1f), Vector2.one, Vector2.zero, Vector2.zero);
        bar.pivot = new Vector2(0.5f, 1f);
        bar.sizeDelta = new Vector2(0f, HudHeight);
        bar.anchoredPosition = Vector2.zero;
        HudView hud = bar.gameObject.AddComponent<HudView>();

        // 缺少场景原画时使用顶栏底色。
        Image backdrop = UIWidgets.Image("Backdrop", bar, new Color32(0xFA, 0xED, 0xC7, 0xFF), null);
        backdrop.type = Image.Type.Simple;
        backdrop.raycastTarget = false;
        backdrop.gameObject.SetActive(false);
        hud.backdrop = backdrop;

        Vector2 leftAnchor = new Vector2(0f, 0.5f);

        // 设置：齿轮圆牌，无底板。局内用参考图齿轮。
        Sprite gear = theme.sceneIconGear != null ? theme.sceneIconGear : theme.gearSprite;
        if (gear == null) gear = sprite;
        hud.settingsButton = PlaceButton(UIWidgets.Button("SettingsButton", bar, null, font,
            Color.white, theme.primary, 24f, gear), bar, leftAnchor, new Vector2(62f, 62f), new Vector2(54f, 0f));
        hud.backButton = PlaceButton(UIWidgets.Button("BackButton", bar, null, font,
            Color.white, theme.primary, 24f, theme.iconBack != null ? theme.iconBack : sprite), bar, leftAnchor,
            new Vector2(78f, 78f), new Vector2(62f, 0f));
        hud.backButton.gameObject.SetActive(false);
        hud.settingsButton.image.type = Image.Type.Simple;
        hud.backButton.image.type = Image.Type.Simple;

        // 局内资源框从左到右排列体力、票和金币。
        bool scene = theme.sceneStatFrame != null;
        Sprite energy = scene && theme.sceneIconStamina != null ? theme.sceneIconStamina : theme.iconEnergy;
        Sprite ticket = scene && theme.sceneIconTicket != null ? theme.sceneIconTicket : theme.iconTicket;
        Sprite coin = scene && theme.sceneIconCoin != null ? theme.sceneIconCoin : theme.iconCoin;
        hud.staminaBox = StatPill("StaminaBox", bar, theme, font, energy, scene ? 277f : 236f,
            new Vector2(74f, 96f), "30/30", out hud.staminaText, scene);
        hud.staminaAnchor = hud.staminaBox.GetComponent<RectTransform>();

        hud.ticketBox = StatPill("TicketBox", bar, theme, font, ticket, scene ? 582f : 478f,
            new Vector2(120f, 86f), "0", out hud.ticketText, scene);
        hud.ticketAnchor = hud.ticketBox.GetComponent<RectTransform>();

        hud.coinBox = StatPill("CoinBox", bar, theme, font, coin, scene ? 878f : 720f,
            new Vector2(87f, 92f), "0", out hud.coinText, scene);
        hud.coinAnchor = hud.coinBox.GetComponent<RectTransform>();
        return hud;
    }

    /// <summary>顶栏资源框，图标压在左边缘。</summary>
    private static Button StatPill(string name, Transform parent, UITheme theme, TMP_FontAsset font,
        Sprite icon, float centerX, Vector2 sceneIconSize, string value, out TMP_Text label, bool scene)
    {
        Sprite pill = scene && theme.sceneStatFrame != null ? theme.sceneStatFrame
            : theme.pillSprite != null ? theme.pillSprite : theme.roundedSprite;
        Button button = UIWidgets.Button(name, parent, null, font, Color.white, theme.captionText, 32f, pill);
        button.image.color = Color.white;
        button.image.type = scene ? Image.Type.Simple : Image.Type.Sliced;
        PlaceButton(button, parent, new Vector2(0f, 0.5f), new Vector2(210f, scene ? 74f : 68f), new Vector2(centerX, 0f));
        RectTransform rt = button.GetComponent<RectTransform>();

        if (icon != null)
        {
            RectTransform iconRt = UIWidgets.Fixed("Icon", rt, new Vector2(0f, 0.5f),
                scene ? sceneIconSize : new Vector2(92f, 92f), scene ? new Vector2(25f, 0f) : new Vector2(22f, 2f));
            Image image = iconRt.gameObject.AddComponent<Image>();
            image.sprite = icon;
            image.preserveAspect = true;
            image.raycastTarget = false;
        }

        label = UIWidgets.Text("Value", rt, value, scene ? 33f : 30f,
            scene ? theme.textPrimary : theme.captionText, TextAlignmentOptions.Center, font);
        label.fontStyle = FontStyles.Bold;
        RectTransform lr = label.rectTransform;
        lr.anchorMin = Vector2.zero;
        lr.anchorMax = Vector2.one;
        lr.offsetMin = new Vector2(scene ? 74f : 72f, 0f);
        lr.offsetMax = scene ? new Vector2(-16f, 0f) : new Vector2(-46f, 2f);

        if (!scene)
        {
            TMP_Text plus = UIWidgets.Text("Plus", rt, "+", 36f, theme.captionText, TextAlignmentOptions.Center, font);
            plus.fontStyle = FontStyles.Bold;
            Place(plus.rectTransform, new Vector2(1f, 0.5f), new Vector2(44f, 44f), new Vector2(-26f, 2f));
        }
        return button;
    }

    private static Button PlaceButton(Button button, Transform parent, Vector2 anchor, Vector2 size, Vector2 position)
    {
        RectTransform rt = button.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = position;
        return button;
    }

    private static RectTransform NewPage(string name, PageId id, Transform parent)
    {
        RectTransform rt = UIWidgets.Rect(name, parent, StretchMin, StretchMax, Vector2.zero, Vector2.zero);
        UIView view = rt.gameObject.AddComponent<UIView>();
        view.pageId = id;
        return rt;
    }

    private static TMP_Text PageTitle(Transform parent, string text, UITheme theme)
    {
        TMP_Text label = UIWidgets.Text("Title", parent, text, theme.titleFontSize,
            theme.textPrimary, TextAlignmentOptions.Center, theme.ResolvedFont);
        RectTransform rt = label.rectTransform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.sizeDelta = new Vector2(0f, 110f);
        // HUD 栏高 120，标题下移到栏下方 20px，避免与体力/兑换票/金币框重叠（参考图：标题在顶栏下方居中）。
        rt.anchoredPosition = new Vector2(0f, -140f);
        return label;
    }

    /// <summary>参考图主页面的竖排入口：原画图标浮在草地上 + 下方一行棕色文字，无底板。</summary>
    private static Button MakeIconButton(string name, string label, Transform parent, UITheme theme,
        TMP_FontAsset font, Sprite icon, Vector2 size)
    {
        Button button = UIWidgets.Button(name, parent, null, font, theme.buttonBackground, theme.textPrimary, 28f, theme.roundedSprite);
        // 透明热区：参考图里图标直接贴在草地上，没有方形底板。
        button.image.sprite = null;
        button.image.color = new Color(1f, 1f, 1f, 0f);
        RectTransform rt = button.GetComponent<RectTransform>();
        rt.sizeDelta = size;

        float iconSize = size.x - 24f;
        RectTransform iconRt = UIWidgets.Fixed("Icon", rt, new Vector2(0.5f, 1f), new Vector2(iconSize, iconSize),
            new Vector2(0f, -iconSize * 0.5f - 2f));
        Image glyph = iconRt.gameObject.AddComponent<Image>();
        glyph.sprite = icon;
        glyph.preserveAspect = true;
        glyph.raycastTarget = false;

        TMP_Text caption = UIWidgets.Text("Caption", rt, label, 26f, theme.textPrimary, TextAlignmentOptions.Center, font);
        caption.fontStyle = FontStyles.Bold;
        caption.overflowMode = TextOverflowModes.Overflow;
        Place(caption.rectTransform, new Vector2(0.5f, 0f), new Vector2(size.x + 70f, 46f), new Vector2(0f, 10f));
        return button;
    }

    public static MainPageView BuildMainPage(Transform parent, UITheme theme, TMP_FontAsset font, Sprite sprite, UIView[] pages)
    {
        RectTransform page = NewPage("MainPage", PageId.Main, parent);
        MainPageView view = page.gameObject.AddComponent<MainPageView>();
        pages[(int)PageId.Main] = page.GetComponent<UIView>();
        if (theme.mainMenu?.grass != null)
        {
            MainMenuLayout.Build(view, theme);
            return view;
        }

        // 标题：参考图的大号棕色标题，压在天空区（不占顶栏位置）。
        TMP_Text title = UIWidgets.Text("Title", page, "这塘我包了", 96f, theme.primary, TextAlignmentOptions.Center, font);
        title.fontStyle = FontStyles.Bold;
        RectTransform tr = title.rectTransform;
        tr.anchorMin = new Vector2(0f, 1f);
        tr.anchorMax = new Vector2(1f, 1f);
        tr.pivot = new Vector2(0.5f, 1f);
        tr.sizeDelta = new Vector2(0f, 132f);
        tr.anchoredPosition = new Vector2(0f, -58f);

        // 左侧竖排：分享好友 / 积分商城 / 订阅通知 / 入口有奖。
        string[] leftLabels = { "分享好友", "积分商城", "订阅通知", "入口有奖" };
        Sprite[] leftIcons = { theme.iconShare, theme.iconShop, theme.iconBell, theme.iconGift };
        Button[] left = new Button[leftLabels.Length];
        for (int i = 0; i < leftLabels.Length; i++)
        {
            string key = leftLabels[i];
            Button button = MakeIconButton("Left" + i, key, page, theme, font, leftIcons[i], new Vector2(136f, 164f));
            left[i] = button;
            PlaceButton(button, page, new Vector2(0f, 1f), new Vector2(136f, 164f), new Vector2(86f, -(440f + i * 178f)));
        }
        view.shareFriendButton = left[0];
        view.shopButton = left[1];
        view.subscribeButton = left[2];
        view.entryRewardButton = left[3];

        // 右侧竖排：排行 / 任务 / 图鉴（参考图右侧三个入口）。
        string[] rightLabels = { "排行", "任务", "图鉴" };
        Sprite[] rightIcons = { theme.iconRank, theme.iconTask, theme.iconGallery };
        Button[] right = new Button[rightLabels.Length];
        for (int i = 0; i < rightLabels.Length; i++)
        {
            Button button = MakeIconButton("Right" + i, rightLabels[i], page, theme, font, rightIcons[i], new Vector2(136f, 164f));
            right[i] = button;
            PlaceButton(button, page, new Vector2(1f, 1f), new Vector2(136f, 164f), new Vector2(-86f, -(484f + i * 172f)));
        }
        view.rankButton = right[0];
        view.taskButton = right[1];
        view.galleryButton = right[2];

        // 底部：每日挑战（绿）+ 经典模式（黄），经典模式右上角挂体力消耗角标。
        view.dailyButton = CartoonButton("DailyChallenge", page, theme, font, theme.greenButtonSprite, null, 44f);
        PlaceButton(view.dailyButton, page, new Vector2(0.5f, 0f), new Vector2(520f, 156f), new Vector2(0f, 404f));
        RectTransform dailyRt = view.dailyButton.GetComponent<RectTransform>();
        TMP_Text dailyTitle = UIWidgets.Text("Label", dailyRt, "每日挑战", 44f, theme.primary, TextAlignmentOptions.Center, font);
        dailyTitle.fontStyle = FontStyles.Bold;
        Place(dailyTitle.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(460f, 64f), new Vector2(0f, 26f));
        TMP_Text dailySub = UIWidgets.Text("Progress", dailyRt, "每天一次", 30f, theme.primary, TextAlignmentOptions.Center, font);
        dailySub.fontStyle = FontStyles.Bold;
        Place(dailySub.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(460f, 44f), new Vector2(0f, -38f));
        view.dailyLabel = dailyTitle;
        view.dailySub = dailySub;

        view.startButton = CartoonButton("StartButton", page, theme, font, theme.yellowButtonSprite, "经典模式", 52f);
        PlaceButton(view.startButton, page, new Vector2(0.5f, 0f), new Vector2(520f, 156f), new Vector2(0f, 222f));
        view.startLabel = view.startButton.GetComponentInChildren<TextMeshProUGUI>();

        // 体力消耗角标：绿色圆牌 + 闪电 + 「-5」。
        RectTransform costRt = UIWidgets.Fixed("StartCost", page, new Vector2(0.5f, 0f), new Vector2(220f, 66f), new Vector2(322f, 292f));
        Image plate = UIWidgets.Fixed("Plate", costRt, new Vector2(0f, 0.5f), new Vector2(62f, 62f), new Vector2(31f, 0f)).gameObject.AddComponent<Image>();
        plate.sprite = theme.circleSprite;
        plate.color = new Color32(0x9E, 0xD8, 0x63, 0xFF);
        plate.raycastTarget = false;
        RectTransform boltRt = UIWidgets.Fixed("Bolt", costRt, new Vector2(0f, 0.5f), new Vector2(44f, 44f), new Vector2(31f, 0f));
        Image bolt = boltRt.gameObject.AddComponent<Image>();
        bolt.sprite = theme.iconEnergy;
        bolt.preserveAspect = true;
        bolt.raycastTarget = false;
        TMP_Text cost = UIWidgets.Text("Cost", costRt, "-5", 34f, theme.primary, TextAlignmentOptions.MidlineLeft, font);
        cost.fontStyle = FontStyles.Bold;
        Place(cost.rectTransform, new Vector2(0f, 0.5f), new Vector2(120f, 46f), new Vector2(140f, 0f));

        return view;
    }

    /// <summary>卡通主按钮：九宫格果冻底 + 棕色粗体字。</summary>
    private static Button CartoonButton(string name, Transform parent, UITheme theme, TMP_FontAsset font,
        Sprite sprite, string label, float fontSize)
    {
        Button button = UIWidgets.Button(name, parent, label, font, Color.white, theme.primary, fontSize,
            sprite != null ? sprite : theme.roundedSprite);
        button.image.color = Color.white;
        if (!string.IsNullOrEmpty(label))
        {
            TMP_Text text = button.GetComponentInChildren<TextMeshProUGUI>();
            if (text != null)
            {
                text.fontStyle = FontStyles.Bold;
                text.overflowMode = TextOverflowModes.Overflow;
            }
        }
        return button;
    }

    // ---------------- 玩法页（按参考图逐块还原） ----------------

    /// <summary>
    /// 玩法页：天数条、订单位、鱼篓、鱼塘和道具栏。
    /// 尺寸按参考图（375 宽）等比换算到 1080 参考分辨率，纵向从页面顶算起。
    /// </summary>
    public static GameplayPageView BuildGameplayPage(Transform parent, UITheme theme, TMP_FontAsset font, Sprite sprite, UIView[] pages)
    {
        RectTransform page = NewPage("GameplayPage", PageId.Gameplay, parent);
        GameplayPageView view = page.gameObject.AddComponent<GameplayPageView>();
        Vector2 top = new Vector2(0.5f, 1f);

        // 0) 页底、奶油板、鱼塘、鱼、暂存格全部由 PondSpriteLayer 用 SpriteRenderer 搭在世界空间；
        //    这里只负责 uGUI 的信息层（关卡提示、订单卡、鱼篓条、道具卡）。
        //    尺寸统一取自 GameplayMetrics，构建期与运行期修补共用同一套数字。

        // 1) 关卡提示在鱼塘中央短暂显示，随后上浮淡出。
        view.levelText = UIWidgets.Text("LevelText", page, "第4关",
            32f, theme.captionText, TextAlignmentOptions.Center, font);
        Place(view.levelText.rectTransform, new Vector2(0.5f, 0.5f),
            new Vector2(980f, GameplayMetrics.DayBarHeight), Vector2.zero);
        view.levelText.fontStyle = FontStyles.Bold;
        UIWidgets.Outline(view.levelText, new Color(0.23f, 0.10f, 0.03f, 1f), 0.16f);

        // 2) 订单托盘等宽居中。
        view.orderCards = new OrderCardView[FishPondGame.OrderSlots];
        for (int i = 0; i < view.orderCards.Length; i++)
            view.orderCards[i] = BuildOrderCard(page, theme, font, sprite, i);

        // 3) 剩余鱼篓条：比天数条窄，居中。
        Image basketBar = PlaceTop(UIWidgets.Image("BasketBar", page, Color.white,
            theme.barSprite != null ? theme.barSprite : sprite), top, GameplayMetrics.BasketBarWidth,
            GameplayMetrics.BasketBarHeight, 0f, -GameplayMetrics.BasketBarTop);
        basketBar.enabled = false;
        view.basketText = UIWidgets.Text("BasketText", basketBar.rectTransform, "剩余鱼篓：5/5",
            30f, theme.textPrimary, TextAlignmentOptions.Center, font);
        Place(view.basketText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(360f, GameplayMetrics.BasketBarHeight), Vector2.zero);
        view.basketText.fontStyle = FontStyles.Bold;

        // 4) 物件层锚点：鱼塘 / 奶油板 / 暂存格的真实矩形由 uGUI 决定（顶部固定、底部让给工具栏），
        //    PondSpriteLayer 只按这三块矩形铺 SpriteRenderer，换机型时两层不会各算一套而错位。
        LayoutPondAnchors(view);

        // 6) 底部四个道具卡：参考图整图按钮（自带文字），左上角次数角标。整排贴页面底。
        view.toolButtons = new Button[4];
        view.toolCounts = new TMP_Text[4];
        string[] toolLabels = { "移除", "鱼篓", "打乱", "地震" };
        for (int i = 0; i < 4; i++)
        {
            Sprite sceneSprite = GameplayToolSprite(theme, i);
            bool sceneTool = sceneSprite != null;
            Sprite toolSprite = sceneTool ? sceneSprite : theme.toolSprite != null ? theme.toolSprite : sprite;
            Button button = UIWidgets.Button("Tool_" + toolLabels[i], page, null, font,
                Color.white, theme.primary, 24f, toolSprite);
            LayoutGameplayTool(button, i, view.toolButtons.Length, sceneTool);
            button.image.type = sceneTool ? Image.Type.Simple : Image.Type.Sliced;
            button.image.preserveAspect = sceneTool;
            RectTransform br = button.GetComponent<RectTransform>();

            Image icon = UIWidgets.Image("Icon", br, Color.white,
                theme.toolSprites != null && i < theme.toolSprites.Length ? theme.toolSprites[i] : sprite);
            icon.preserveAspect = true;
            icon.type = Image.Type.Simple;
            icon.gameObject.SetActive(!sceneTool);
            RectTransform ir = icon.rectTransform;
            ir.anchorMin = ir.anchorMax = new Vector2(0.5f, 1f);
            ir.pivot = new Vector2(0.5f, 1f);
            ir.sizeDelta = new Vector2(100f, 100f);
            ir.anchoredPosition = new Vector2(0f, -14f);

            TMP_Text label = UIWidgets.Text("Caption", br, toolLabels[i], 40f, theme.textPrimary,
                TextAlignmentOptions.Center, font);
            RectTransform lr = label.rectTransform;
            lr.anchorMin = new Vector2(0f, 0f);
            lr.anchorMax = new Vector2(1f, 0f);
            lr.pivot = new Vector2(0.5f, 0f);
            lr.sizeDelta = new Vector2(0f, 56f);
            lr.anchoredPosition = new Vector2(0f, 14f);
            label.fontStyle = FontStyles.Bold;
            UIWidgets.Outline(label, theme.captionText, 0.14f);
            label.gameObject.SetActive(!sceneTool);

            // 次数角标：绿色圆角方块压在卡片左上角。
            Image badge = UIWidgets.Image("Count", br, Color.white,
                theme.badgeSprite != null ? theme.badgeSprite : theme.circleSprite);
            RectTransform bg = badge.rectTransform;
            bg.anchorMin = bg.anchorMax = new Vector2(0f, 1f);
            bg.pivot = new Vector2(0.5f, 0.5f);
            bg.sizeDelta = new Vector2(49f, 49f);
            bg.anchoredPosition = new Vector2(26f, -26f);
            badge.type = Image.Type.Sliced;
            view.toolCounts[i] = UIWidgets.Text("Value", bg, "1", 26f, Color.white,
                TextAlignmentOptions.Center, font);
            view.toolCounts[i].fontStyle = FontStyles.Bold;

            view.toolButtons[i] = button;
        }

        pages[(int)PageId.Gameplay] = page.GetComponent<UIView>();
        return view;
    }

    internal static Sprite GameplayToolSprite(UITheme theme, int index)
    {
        Sprite[] sprites = theme != null ? theme.sceneToolSprites : null;
        return sprites != null && index < sprites.Length ? sprites[index] : null;
    }

    internal static void LayoutGameplayTool(Button button, int index, int count, bool sceneTool)
    {
        RectTransform rect = (RectTransform)button.transform;
        const float centerY = GameplayMetrics.ToolBottom + GameplayMetrics.ToolHeight * 0.5f;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = sceneTool
            ? new Vector2(GameplayMetrics.ToolWidth, GameplayMetrics.ToolHeight)
            : new Vector2(176f, 176f);
        float x = (index - (count - 1) * 0.5f) * GameplayMetrics.ToolSpacing;
        rect.anchoredPosition = new Vector2(x, sceneTool ? centerY : GameplayMetrics.ToolBottom + 88f);
    }

    /// <summary>按「顶部锚点 + 中心 pivot」摆一个元素，y 为负值表示从页面顶边往下。</summary>
    private static T PlaceTop<T>(T graphic, Vector2 anchor, float width, float height, float x, float y)
        where T : Graphic
    {
        RectTransform rt = graphic.rectTransform;
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(width, height);
        rt.anchoredPosition = new Vector2(x, y - height * 0.5f);
        return graphic;
    }

    /// <summary>更新鱼塘、底板、暂存格行共用的物件层锚点。</summary>
    public static void LayoutPondAnchors(GameplayPageView view)
    {
        RectTransform page = (RectTransform)view.transform;
        Vector2 topLeft = new Vector2(0f, 1f);
        float pondSideInset = (RefWidth - GameplayMetrics.PondWidth) * 0.5f;
        float slotSideInset = GameplayMetrics.SlotSideInset;
        float slotTop = GameplayMetrics.SlotTop;

        view.boardRect = LayoutAnchor(view.boardRect, "SpriteBoard", page, StretchMin, StretchMax,
            new Vector2(0f, GameplayMetrics.BottomInset - GameplayMetrics.BoardPad), Vector2.zero);
        view.pondRect = LayoutAnchor(view.pondRect, "SpritePond", page, StretchMin, StretchMax,
            new Vector2(pondSideInset, GameplayMetrics.BottomInset), new Vector2(-pondSideInset, -GameplayMetrics.PondTop));
        view.slotsRect = LayoutAnchor(view.slotsRect, "SpriteSlots", page, topLeft, StretchMax,
            new Vector2(slotSideInset, -(slotTop + GameplayMetrics.SlotHeight)), new Vector2(-slotSideInset, -slotTop));
    }

    private static RectTransform LayoutAnchor(RectTransform rect, string name, RectTransform page,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
    {
        if (rect == null) return UIWidgets.Rect(name, page, anchorMin, anchorMax, offsetMin, offsetMax);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
        return rect;
    }

    /// <summary>创建订单托盘的信息节点，由玩法页统一排版。</summary>
    internal static void LayoutOrderCard(RectTransform rect, int slot)
    {
        const float width = GameplayMetrics.OrderCardWidth;
        const float height = GameplayMetrics.OrderCardHeight;
        const float scale = GameplayMetrics.OrderCardScale;
        const float spacing = width * scale + GameplayMetrics.OrderCardGap;
        float x = (slot - (FishPondGame.OrderSlots - 1) * 0.5f) * spacing;
        Place(rect, new Vector2(0.5f, 1f), new Vector2(width, height),
            new Vector2(x, -GameplayMetrics.OrderCardTop - height * 0.5f));
        rect.localScale = new Vector3(scale, scale, 1f);
    }

    internal static OrderCardView BuildOrderCard(Transform parent, UITheme theme, TMP_FontAsset font,
        Sprite sprite, int index)
    {
        Sprite tray = PondPlayArt.ActiveTray;
        if (tray == null) tray = theme.cardSprite != null ? theme.cardSprite : sprite;
        Image card = UIWidgets.Image("Order_" + index, parent, Color.white, tray);
        RectTransform rt = card.rectTransform;
        LayoutOrderCard(rt, index);
        card.enabled = false;
        OrderCardView view = card.gameObject.AddComponent<OrderCardView>();

        Vector2 center = new Vector2(0.5f, 0.5f);
        Sprite tricycle = OrderCartArt.Get(index % OrderCartArt.Count);
        view.tricycleImage = UIWidgets.Image("Tricycle", rt, Color.white, tricycle);
        view.tricycleImage.preserveAspect = true;
        Place(view.tricycleImage.rectTransform, center, new Vector2(184.8f, 163.8f), Vector2.zero);
        Sprite badge = PondPlayArt.OrderBadge != null ? PondPlayArt.OrderBadge : PondPlayArt.OrderCountBadge;
        view.countBadge = UIWidgets.Image("CountBadge", rt, OrderCardView.BadgeTint, badge);
        view.countBadge.type = Image.Type.Simple;
        Place(view.countBadge.rectTransform, center, new Vector2(135f, 135f), new Vector2(47f, 70f));
        view.countBadge.rectTransform.localScale = new Vector3(0.98f, 0.98f, 1f);
        view.countBadge.raycastTarget = false;

        RectTransform fishViewport = UIWidgets.Fixed("FishViewport", view.countBadge.rectTransform,
            center, new Vector2(108f, 70f), new Vector2(0f, 20f));
        OrderCardView.EnsureFishIconBackground(fishViewport);
        RectMask2D fishMask = fishViewport.gameObject.AddComponent<RectMask2D>();
        fishMask.softness = new Vector2Int(8, 8);

        view.icon = UIWidgets.Image("Icon", fishViewport, Color.white, null);
        Place(view.icon.rectTransform, center, new Vector2(126f, 86f), Vector2.zero);
        view.icon.preserveAspect = true;
        view.icon.type = Image.Type.Simple;

        view.needText = UIWidgets.Text("Need", view.countBadge.rectTransform, "0/3", 30f, theme.textPrimary,
            TextAlignmentOptions.Center, font);
        Place(view.needText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(124f, 34f), new Vector2(0f, -27f));
        view.needText.fontStyle = FontStyles.Bold;
        view.needText.raycastTarget = false;

        if (index >= FishPondGame.InitialOrderSlots)
        {
            view.EnsureUnlockButton(theme, font);
            view.countBadge.gameObject.SetActive(false);
            view.tricycleImage.gameObject.SetActive(false);
        }
        return view;
    }

    public static ResultPageView BuildResultPage(Transform parent, UITheme theme, TMP_FontAsset font, Sprite sprite, UIView[] pages)
    {
        RectTransform page = NewPage("ResultPage", PageId.Result, parent);
        ResultPageView view = page.gameObject.AddComponent<ResultPageView>();
        BuildResultPageContent(page, view, theme, font, sprite);
        pages[(int)PageId.Result] = page.GetComponent<UIView>();
        return view;
    }

    /// <summary>
    /// 结算页内容：顶部大标题 + 「失败」和「胜利」两套独立面板。
    /// 两套面板都是静态节点（烘焙进 prefab），运行时只切 SetActive，不生成任何节点。
    /// 单独拆成公开方法，便于对已生成/已烘焙进场景的旧 prefab 做增量升级（保持 GUID 不变）。
    /// </summary>
    public static void BuildResultPageContent(RectTransform page, ResultPageView view,
        UITheme theme, TMP_FontAsset font, Sprite sprite)
    {
        if (page == null || view == null) return;

        UIWidgets.Image("Backdrop", page, new Color(0.1f, 0.07f, 0.04f, 0.66f), null, raycast: true);

        // 页面大标题：失败/胜利共用，运行时更新文案。
        view.title = UIWidgets.Text("PageTitle", page, "游戏失败", 76f, theme.textPrimary,
            TextAlignmentOptions.Center, font);
        Place(view.title.rectTransform, new Vector2(0.5f, 1f), new Vector2(860f, 120f), new Vector2(0f, -320f));
        view.title.gameObject.SetActive(false);

        // ---------------- 失败面板 ----------------
        Button failClose;
        RectTransform failPanel = BuildResultPanel(page, "FailPanel", "游戏失败", theme, font, sprite, out failClose);
        view.failPanel = failPanel.gameObject;
        view.failCloseButton = failClose;

        view.countdownText = UIWidgets.Text("Countdown", failPanel, "5", 140f, theme.primary,
            TextAlignmentOptions.Center, font);
        Place(view.countdownText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(600f, 220f), new Vector2(0f, 140f));

        GameObject reviveGroup = new GameObject("ReviveGroup", typeof(RectTransform));
        RectTransform reviveRt = (RectTransform)reviveGroup.transform;
        reviveRt.SetParent(failPanel, false);
        Place(reviveRt, new Vector2(0.5f, 0.5f), new Vector2(700f, 130f), new Vector2(0f, -85f));
        view.reviveGroup = reviveGroup;

        Sprite buttonArt = theme.popupButtonSprite != null ? theme.popupButtonSprite : sprite;
        view.adReviveButton = BuildResultButton("AdRevive", reviveRt, "广告复活", theme, font, buttonArt, 30f);
        PlaceButton(view.adReviveButton, reviveRt, new Vector2(0.5f, 0.5f), new Vector2(300f, 110f), new Vector2(-175f, 0f));
        BuildBadge(view.adReviveButton, "广告", theme.primary, font);

        view.shareReviveButton = BuildResultButton("ShareRevive", reviveRt, "分享复活", theme, font, buttonArt, 30f);
        PlaceButton(view.shareReviveButton, reviveRt, new Vector2(0.5f, 0.5f), new Vector2(300f, 110f), new Vector2(175f, 0f));
        BuildBadge(view.shareReviveButton, "分享", theme.success, font);

        view.settleButton = BuildResultButton("Settle", failPanel, "结算奖励", theme, font, buttonArt, 34f);
        PlaceButton(view.settleButton, failPanel, new Vector2(0.5f, 0f), new Vector2(440f, 110f), new Vector2(0f, 165f));

        // ---------------- 胜利面板 ----------------
        Button winClose;
        RectTransform winPanel = BuildResultPanel(page, "WinPanel", "通关奖励", theme, font, sprite, out winClose);
        view.winPanel = winPanel.gameObject;
        view.winCloseButton = winClose;

        TMP_Text winSummary = UIWidgets.Text("WinSummary", winPanel, "又完成了一次挑战", 38f,
            theme.textPrimary, TextAlignmentOptions.Center, font);
        Place(winSummary.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(720f, 76f), new Vector2(0f, 270f));

        view.winCoinText = BuildResultReward(winPanel, "CoinValue", CurrencyRichText.Coin("×200"), 155f, theme, font);
        view.winTicketText = BuildResultReward(winPanel, "TicketValue", CurrencyRichText.Ticket("×1"), 40f, theme, font);

        view.doubleAdButton = BuildResultButton("DoubleAd", winPanel, "双倍领取", theme, font, buttonArt, 30f);
        PlaceButton(view.doubleAdButton, winPanel, new Vector2(0.5f, 0.5f), new Vector2(300f, 110f), new Vector2(-175f, -120f));
        BuildBadge(view.doubleAdButton, "广告", theme.primary, font);

        view.doubleShareButton = BuildResultButton("DoubleShare", winPanel, "双倍领取", theme, font, buttonArt, 30f);
        PlaceButton(view.doubleShareButton, winPanel, new Vector2(0.5f, 0.5f), new Vector2(300f, 110f), new Vector2(175f, -120f));
        BuildBadge(view.doubleShareButton, "分享", theme.success, font);

        view.continueButton = BuildResultButton("Continue", winPanel, "稍后再说", theme, font, buttonArt, 34f);
        PlaceButton(view.continueButton, winPanel, new Vector2(0.5f, 0f), new Vector2(440f, 110f), new Vector2(0f, 165f));

        view.winPanel.SetActive(false);
    }

    /// <summary>结算页的一块面板：底板 + 顶部标题栏（标题 + 右侧 X）。</summary>
    private static RectTransform BuildResultPanel(RectTransform page, string name, string headerTitle,
        UITheme theme, TMP_FontAsset font, Sprite sprite, out Button closeButton)
    {
        Image panelImage = UIWidgets.Image(name, page, Color.white,
            theme.popupBoardSprite != null ? theme.popupBoardSprite : sprite);
        panelImage.type = Image.Type.Simple;
        RectTransform panel = Place(panelImage.rectTransform, new Vector2(0.5f, 0.5f),
            new Vector2(850f, 1040f), new Vector2(0f, 20f));
        BuildPopupTitle("HeaderTitle", panel, headerTitle, theme, font);

        Sprite resultWood = theme.popupButtonSprite != null ? theme.popupButtonSprite : sprite;
        closeButton = UIWidgets.Button("CloseX", panel, "X", font, theme.primary,
            Color.white, 34f, resultWood);
        closeButton.image.type = Image.Type.Simple;
        PlaceButton(closeButton, panel, new Vector2(1f, 1f), new Vector2(64f, 64f), new Vector2(-62f, -59f));
        RentPoolPopupStyle.StyleClose(closeButton, theme);
        return panel;
    }

    private static Button BuildResultButton(string name, Transform parent, string label, UITheme theme,
        TMP_FontAsset font, Sprite art, float fontSize)
    {
        Button button = UIWidgets.Button(name, parent, label, font,
            theme.popupButtonSprite != null ? Color.white : theme.buttonBackground, theme.primary, fontSize, art);
        if (theme.popupButtonSprite != null) button.image.type = Image.Type.Simple;
        return button;
    }

    private static TMP_Text BuildResultReward(RectTransform panel, string name, string value,
        float y, UITheme theme, TMP_FontAsset font)
    {
        TMP_Text amount = UIWidgets.Text(name, panel, value, 60f, theme.primary, TextAlignmentOptions.Center, font);
        amount.fontStyle = FontStyles.Bold;
        SetModalTextSizeRange(amount, 38f, 60f);
        CurrencyRichText.Bind(amount);
        Place(amount.rectTransform, new Vector2(.5f, .5f), new Vector2(360f, 96f), new Vector2(0f, y));
        return amount;
    }

    /// <summary>按钮左上角的来源角标（广告 / 分享），与参考图一致。</summary>
    private static void BuildBadge(Button button, string label, Color color, TMP_FontAsset font)
    {
        if (button == null) return;
        RectTransform badge = UIWidgets.Fixed("Badge", button.transform, new Vector2(0f, 1f),
            new Vector2(60f, 60f), new Vector2(24f, -6f));
        Image badgeImage = badge.gameObject.AddComponent<Image>();
        badgeImage.color = color;
        badgeImage.raycastTarget = false;
        TMP_Text text = UIWidgets.Text("BadgeLabel", badge, label, 20f, Color.white,
            TextAlignmentOptions.Center, font);
        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.one;
        text.rectTransform.offsetMin = Vector2.zero;
        text.rectTransform.offsetMax = Vector2.zero;
    }

    /// <summary>把节点摆成「固定锚点 + 固定尺寸」的居中布局。</summary>
    private static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 size, Vector2 position)
    {
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = position;
        return rt;
    }

    public static void BuildGenericPages(Transform parent, UITheme theme, TMP_FontAsset font, Sprite sprite, UIView[] pages)
    {
        PageId[] ids = { PageId.Rank, PageId.Task, PageId.Gallery, PageId.Shop };
        BuildGenericPagesForIds(parent, theme, font, sprite, pages, ids);
    }

    /// <summary>按指定 id 构建通用页，用于把每个页面保存为独立 prefab。</summary>
    public static void BuildGenericPagesForIds(Transform parent, UITheme theme, TMP_FontAsset font,
        Sprite sprite, UIView[] pages, PageId[] ids)
    {
        PageId[] allIds = { PageId.Rank, PageId.Task, PageId.Gallery, PageId.Shop };
        string[] titles = { "排行榜", "任务", "图鉴", "兑换商城" };
        foreach (PageId id in ids)
        {
            int slot = System.Array.IndexOf(allIds, id);
            if (slot < 0) continue;
            string title = titles[slot];
            RectTransform page = NewPage(id + "Page", id, parent);
            GenericPageView view = page.gameObject.AddComponent<GenericPageView>();
            view.background = UIWidgets.Image("Background", page, theme.cardBackground, null);
            PageTitle(page, title, theme);
            view.title = page.Find("Title")?.GetComponent<TMP_Text>();
            view.closeButton = UIWidgets.Button("Close", page, "关闭", font, theme.buttonBackground, theme.textPrimary, 24f, sprite);
            PlaceButton(view.closeButton, page, new Vector2(1f, 1f), new Vector2(84f, 80f), new Vector2(-90f, -60f));
            RentPoolPopupStyle.StyleClose(view.closeButton, theme);
            view.content = UIWidgets.Rect("Content", page, new Vector2(0f, 0f), new Vector2(1f, 1f),
                new Vector2(60f, 60f), new Vector2(-60f, -130f));
            for (int row = 0; row < 6; row++)
            {
                Image rowImage = UIWidgets.Image("Row" + row, view.content, theme.buttonBackground, sprite);
                RectTransform rr = rowImage.rectTransform;
                rr.anchorMin = rr.anchorMax = new Vector2(0.5f, 1f);
                rr.pivot = new Vector2(0.5f, 1f);
                rr.sizeDelta = new Vector2(900f, 130f);
                rr.anchoredPosition = new Vector2(0f, -row * 150f);
                UIWidgets.Text("Label", rr, title + " 项目 " + (row + 1), 26f,
                    theme.textSecondary, TextAlignmentOptions.MidlineLeft, font);
            }
            pages[(int)id] = page.GetComponent<UIView>();
        }
    }

    /// <summary>
    /// 主界面右上角的「任务条」：左=任务按钮（打开面板），右=当前任务信息
    /// （完成后直接点右侧即可领取，不再单独放领取按钮）。
    /// 整条 700×150 静态烘焙，运行时只改文字和红点；锚点贴右边缘，右边缘距屏幕右缘 36px。
    /// </summary>
    public static TaskFloatView BuildTaskFloat(RectTransform parent, UITheme theme, TMP_FontAsset font, Sprite sprite)
    {
        // 参考图右上角的奶油色任务卡：右边缘距屏幕右缘 38，顶边落在标题下方。
        // 标题占「页面顶 + 58 ~ 190」，页面层本身下移了 HudHeight，所以卡片从 348 起，正好让开标题。
        RectTransform rt = UIWidgets.Rect("TaskFloat", parent, new Vector2(1f, 1f), new Vector2(1f, 1f),
            Vector2.zero, Vector2.zero);
        rt.pivot = new Vector2(1f, 1f);
        rt.sizeDelta = new Vector2(500f, 158f);
        rt.anchoredPosition = new Vector2(-38f, -348f);

        Image image = rt.gameObject.AddComponent<Image>();
        image.sprite = theme.cardSprite != null ? theme.cardSprite : sprite;
        image.type = Image.Type.Sliced;
        image.color = Color.white;
        image.raycastTarget = true;
        // 整条底板就是「右侧任务信息区」的点击区：左按钮叠在上面单独接管点击。
        Button body = rt.gameObject.AddComponent<Button>();
        body.targetGraphic = image;
        UIButtonBounce.Attach(body);

        TaskFloatView view = rt.gameObject.AddComponent<TaskFloatView>();
        view.root = rt;
        view.background = image;
        view.bodyButton = body;

        // 左：奖励票（原画票券 + ×20），点它打开任务面板。
        view.openButton = UIWidgets.Button("Open", rt, null, font, Color.white, theme.primary, 24f, null);
        RectTransform open = view.openButton.GetComponent<RectTransform>();
        open.anchorMin = open.anchorMax = new Vector2(0f, 0.5f);
        open.pivot = new Vector2(0f, 0.5f);
        open.sizeDelta = new Vector2(146f, 158f);
        open.anchoredPosition = new Vector2(4f, 0f);
        view.openButton.image.color = new Color(1f, 1f, 1f, 0f);

        RectTransform ticketRt = UIWidgets.Fixed("Ticket", open, new Vector2(0.5f, 0.5f), new Vector2(104f, 74f), new Vector2(0f, 22f));
        Image ticket = ticketRt.gameObject.AddComponent<Image>();
        ticket.sprite = theme.iconTicket;
        ticket.preserveAspect = true;
        ticket.raycastTarget = false;

        TMP_Text amount = UIWidgets.Text("Amount", open, "×20", 30f, theme.primary, TextAlignmentOptions.Center, font);
        amount.fontStyle = FontStyles.Bold;
        Place(amount.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(120f, 40f), new Vector2(0f, -40f));

        // 右：任务名 + 进度（自动换行成两行，和参考图一致）。
        view.title = UIWidgets.Text("Title", rt, "完成1局摸鱼（0/1）", 32f, theme.primary,
            TextAlignmentOptions.Center, font);
        view.title.fontStyle = FontStyles.Bold;
        view.title.enableWordWrapping = true;
        Place(view.title.rectTransform, new Vector2(1f, 0.5f), new Vector2(322f, 122f), new Vector2(-175f, 0f));

        // 可领取红点：压在卡片右上角。
        RectTransform dotRt = UIWidgets.Fixed("Dot", rt, new Vector2(1f, 1f),
            new Vector2(24f, 24f), new Vector2(-14f, -14f));
        Image dot = dotRt.gameObject.AddComponent<Image>();
        dot.sprite = theme.circleSprite;
        dot.color = theme.dotColor;
        dot.raycastTarget = false;
        view.dot = dotRt.gameObject;
        dotRt.gameObject.SetActive(false);
        if (theme.mainMenu?.taskBanner != null) MainMenuLayout.StyleTaskBanner(view, theme.mainMenu);
        return view;
    }

    public static ModalView[] BuildModals(RectTransform parent, UITheme theme, TMP_FontAsset font, Sprite sprite, GameConfig config)
    {
        var result = new ModalView[3];
        for (int i = 0; i < result.Length; i++)
            result[i] = BuildModal(parent, "Modal" + i, theme, font, sprite);
        return result;
    }

    /// <summary>排行榜 / 任务 / 图鉴三个列表弹窗，顺序固定。</summary>
    public static ListModalView[] BuildListModals(RectTransform parent, UITheme theme, TMP_FontAsset font,
        Sprite sprite, Sprite circle)
    {
        return new[]
        {
            BuildListModal(parent, "ListRankModal", theme, font, sprite, circle, ListRowStyle.Rank, 16f),
            BuildListModal(parent, "ListTaskModal", theme, font, sprite, circle, ListRowStyle.Task, 16f),
            BuildListModal(parent, "ListGalleryModal", theme, font, sprite, circle, ListRowStyle.Gallery, 14f)
        };
    }

    /// <summary>构建单个独立弹窗，可作为独立 prefab 保存与编辑。</summary>
    public static ModalView BuildModal(RectTransform parent, string name, UITheme theme, TMP_FontAsset font, Sprite sprite)
    {
        var top = new Vector2(0.5f, 1f);
        var center = new Vector2(0.5f, 0.5f);
        var bottom = new Vector2(0.5f, 0f);
        var dark = new Color(0.43f, 0.27f, 0.15f, 1f);
        var secondary = new Color(0.41f, 0.31f, 0.20f, 1f);
        var cream = new Color(1f, 0.95f, 0.81f, 1f);

        RectTransform root = UIWidgets.Rect(name, parent, StretchMin, StretchMax, Vector2.zero, Vector2.zero);
        CanvasGroup group = root.gameObject.AddComponent<CanvasGroup>();
        Image backdrop = UIWidgets.Image("Backdrop", root, theme.backdrop, null);
        backdrop.raycastTarget = true;
        Button backdropButton = root.gameObject.AddComponent<Button>();
        backdropButton.targetGraphic = backdrop;
        UIButtonBounce.Attach(backdropButton);

        Image cardImage = UIWidgets.Image("Card", root, theme.cardBackground,
            theme.popupBoardSprite != null ? theme.popupBoardSprite : sprite);
        cardImage.type = Image.Type.Simple;
        RectTransform card = Place(cardImage.rectTransform, center, new Vector2(760f, 680f), Vector2.zero);
        UIPopAnim pop = card.gameObject.AddComponent<UIPopAnim>();

        ModalView view = root.gameObject.AddComponent<ModalView>();
        view.group = group;
        view.card = card;
        view.popAnim = pop;
        view.backdrop = backdropButton;
        view.title = UIWidgets.Text("Title", card, "弹窗", 52f, dark, TextAlignmentOptions.Center, font);
        view.title.fontStyle = FontStyles.Bold;
        SetModalTextSizeRange(view.title, 38f, 52f);
        Place(view.title.rectTransform, top, new Vector2(500f, 70f), new Vector2(0f, -67f));

        Image balanceBackground = UIWidgets.Image("ResourceBalanceBackground", card, Color.white, theme.popupRowSprite);
        RectTransform content = Place(balanceBackground.rectTransform, center, new Vector2(640f, 520f),
            new Vector2(0f, -40f));
        balanceBackground.transform.SetAsFirstSibling();
        view.resourceBalanceBackground = balanceBackground;
        view.resourceBalance = UIWidgets.Text("ResourceBalance", content, "", 44f, dark,
            TextAlignmentOptions.Center, font);
        view.resourceBalance.fontStyle = FontStyles.Bold;
        SetModalTextSizeRange(view.resourceBalance, 28f, 44f);
        Place(view.resourceBalance.rectTransform, center, new Vector2(448f, 62f), new Vector2(0f, 220f));
        CurrencyRichText.Bind(view.resourceBalance);
        view.resourceBalance.gameObject.SetActive(false);

        view.resourceGiftProgress = UIWidgets.Text("ResourceGiftProgress", content, "", 27f, secondary,
            TextAlignmentOptions.Center, font);
        SetModalTextSizeRange(view.resourceGiftProgress, 22f, 27f);
        Place(view.resourceGiftProgress.rectTransform, top, new Vector2(608f, 40f), new Vector2(0f, -106f));
        CurrencyRichText.Bind(view.resourceGiftProgress);
        view.resourceGiftProgress.gameObject.SetActive(false);

        view.message = UIWidgets.Text("Message", content, "", 31f, secondary, TextAlignmentOptions.Center, font);
        view.message.enableWordWrapping = true;
        view.message.lineSpacing = 8f;
        SetModalTextSizeRange(view.message, 23f, 31f);
        Place(view.message.rectTransform, center, new Vector2(620f, 150f), new Vector2(0f, 45f));
        CurrencyRichText.Bind(view.message);

        view.resourceStatus = UIWidgets.Text("ResourceStatus", content, "", 26f, new Color(0.68f, 0.25f, 0.19f, 1f),
            TextAlignmentOptions.Center, font);
        SetModalTextSizeRange(view.resourceStatus, 20f, 26f);
        Place(view.resourceStatus.rectTransform, center, new Vector2(620f, 40f), new Vector2(0f, -72f));
        view.resourceStatus.gameObject.SetActive(false);

        Sprite wood = theme.popupButtonSprite != null ? theme.popupButtonSprite : sprite;
        Color buttonColor = theme.popupButtonSprite != null ? Color.white : theme.primary;
        view.primary = UIWidgets.Button("Primary", content, "确定", font, buttonColor, cream, 32f, wood);
        view.secondary = UIWidgets.Button("Secondary", content, "取消", font, buttonColor, cream, 32f, wood);
        view.primary.image.type = Image.Type.Simple;
        view.secondary.image.type = Image.Type.Simple;
        Vector2 buttonSize = new Vector2(276f, 90f);
        PlaceButton(view.primary, content, bottom, buttonSize, new Vector2(-156f, 62f));
        PlaceButton(view.secondary, content, bottom, buttonSize, new Vector2(156f, 62f));
        view.primaryLabel = view.primary.GetComponentInChildren<TextMeshProUGUI>();
        view.secondaryLabel = view.secondary.GetComponentInChildren<TextMeshProUGUI>();
        view.primaryLabel.fontStyle = FontStyles.Bold;
        view.secondaryLabel.fontStyle = FontStyles.Bold;
        SetModalTextSizeRange(view.primaryLabel, 22f, 32f);
        SetModalTextSizeRange(view.secondaryLabel, 22f, 32f);
        BuildModalResourceAction(view.primary, font, cream, "Primary", out view.resourcePrimaryIcon,
            out view.resourcePrimaryLabel);
        BuildModalResourceAction(view.secondary, font, cream, "Secondary", out view.resourceSecondaryIcon,
            out view.resourceSecondaryLabel);

        view.close = UIWidgets.Button("Close", card, "X", font, theme.buttonBackground, theme.textPrimary, 24f, sprite);
        RentPoolPopupStyle.StyleClose(view.close, theme);
        PlaceButton(view.close, card, Vector2.one, new Vector2(64f, 64f), new Vector2(-62f, -59f));

        RectTransform toggles = UIWidgets.Fixed("Toggles", content, center, new Vector2(530f, 236f), new Vector2(0f, 70f));
        view.toggleRoot = toggles.gameObject;
        view.musicToggle = BuildModalToggle("Music", "音乐", 78f, toggles, theme, font, sprite);
        view.sfxToggle = BuildModalToggle("Sfx", "音效", 0f, toggles, theme, font, sprite);
        view.vibrationToggle = BuildModalToggle("Vibration", "震动", -78f, toggles, theme, font, sprite);
        toggles.gameObject.SetActive(false);

        root.gameObject.SetActive(false);
        return view;
    }

    private static void SetModalTextSizeRange(TMP_Text text, float min, float max)
    {
        text.enableAutoSizing = true;
        text.fontSizeMin = min;
        text.fontSizeMax = max;
    }

    private static void BuildModalResourceAction(Button button, TMP_FontAsset font, Color color, string action,
        out Image icon, out TMP_Text label)
    {
        var center = new Vector2(0.5f, 0.5f);
        icon = UIWidgets.Image("Resource" + action + "Icon", button.transform, Color.white, null);
        icon.preserveAspect = true;
        Place(icon.rectTransform, center, new Vector2(48f, 48f), new Vector2(-82f, 0f));
        icon.gameObject.SetActive(false);

        label = UIWidgets.Text("Resource" + action + "Label", button.transform, "", 31f, color,
            TextAlignmentOptions.Center, font);
        label.fontStyle = FontStyles.Bold;
        SetModalTextSizeRange(label, 22f, 31f);
        Place(label.rectTransform, center, new Vector2(164f, 60f), new Vector2(18f, 0f));
        CurrencyRichText.Bind(label);
        label.gameObject.SetActive(false);
    }

    private static Toggle BuildModalToggle(string name, string text, float y, Transform parent, UITheme theme,
        TMP_FontAsset font, Sprite sprite)
    {
        Toggle toggle = UIWidgets.Toggle(name, parent, text, font, theme.textPrimary, theme.primary, sprite, sprite);
        RectTransform rect = Place((RectTransform)toggle.transform, new Vector2(0.5f, 0.5f), new Vector2(530f, 62f),
            new Vector2(0f, y));
        Image row = rect.gameObject.AddComponent<Image>();
        row.sprite = theme.popupRowSprite != null ? theme.popupRowSprite : sprite;
        row.type = Image.Type.Sliced;
        row.raycastTarget = true;

        var right = new Vector2(1f, 0.5f);
        var switchPosition = new Vector2(-54f, 0f);
        Place(toggle.targetGraphic.rectTransform, right, new Vector2(42f, 42f), switchPosition);
        Place(toggle.graphic.rectTransform, right, new Vector2(22f, 22f), switchPosition);

        TMP_Text label = toggle.GetComponentInChildren<TextMeshProUGUI>();
        label.fontSize = 30f;
        label.rectTransform.offsetMin = new Vector2(40f, 0f);
        label.rectTransform.offsetMax = new Vector2(-100f, 0f);
        return toggle;
    }

    /// <summary>
    /// 列表弹窗里的一行模板。排行 / 任务 / 图鉴三种排版共用同一批节点，
    /// 由 <see cref="ListRowView.ApplyStyle"/> 在运行时切换布局与显隐。
    /// </summary>
    public static ListRowView BuildListRow(RectTransform parent, UITheme theme, TMP_FontAsset font,
        Sprite sprite, Sprite circle)
    {
        RectTransform root = UIWidgets.Rect("ListRow", parent, new Vector2(0f, 1f), new Vector2(1f, 1f),
            Vector2.zero, Vector2.zero);
        root.pivot = new Vector2(0.5f, 1f);
        root.sizeDelta = new Vector2(0f, 132f);
        LayoutElement layout = root.gameObject.AddComponent<LayoutElement>();
        layout.preferredHeight = 132f;
        layout.minHeight = 132f;

        ListRowView view = root.gameObject.AddComponent<ListRowView>();

        // 行底板：整行圆角底色，条目之间靠底色分隔而不是靠线。
        Image background = UIWidgets.Image("RowBackground", root,
            theme.popupRowSprite != null ? Color.white : theme.buttonBackground,
            theme.popupRowSprite != null ? theme.popupRowSprite : sprite);
        background.type = background.sprite != null && background.sprite.border.sqrMagnitude > 0f
            ? Image.Type.Sliced : Image.Type.Simple;
        background.preserveAspect = false;
        background.raycastTarget = false;
        view.rowBackground = background.gameObject;
        view.rowImage = background;
        view.rowColor = Color.white;
        view.taskCardColor = Color.white;

        // 整行点击区：覆盖整行的透明按钮，供一级目录「点条目进入图鉴详情」使用。
        // 用一个独立节点而不是直接挂在行底板上，避免与行内其它控件抢射线。
        // 透明图仍然要开 raycastTarget，否则 Button 收不到点击；不可点的风格由 SetRowClickable 关掉。
        Image hitArea = UIWidgets.Image("RowHit", root, new Color(0f, 0f, 0f, 0f), null);
        hitArea.raycastTarget = true;
        Button rowButton = hitArea.gameObject.AddComponent<Button>();
        rowButton.targetGraphic = hitArea;
        rowButton.transition = Selectable.Transition.None;
        UIButtonBounce.Attach(rowButton);
        view.rowButton = rowButton;

        // 行尾箭头「>」：提示该行可以点开下一级（图鉴目录用）。
        TMP_Text arrow = UIWidgets.Text("Arrow", root, ">", 40f, theme.textSecondary,
            TextAlignmentOptions.Center, font);
        RectTransform arrowRt = arrow.rectTransform;
        arrowRt.anchorMin = arrowRt.anchorMax = new Vector2(1f, 0.5f);
        arrowRt.pivot = new Vector2(0.5f, 0.5f);
        arrowRt.sizeDelta = new Vector2(56f, 56f);
        arrowRt.anchoredPosition = new Vector2(-44f, 0f);
        view.arrow = arrow;

        // 名次徽章：圆形底 + 居中数字。
        RectTransform rankRt = UIWidgets.Fixed("RankBadge", root, new Vector2(0f, 0.5f),
            new Vector2(72f, 72f), new Vector2(48f, 0f));
        Image rankBg = rankRt.gameObject.AddComponent<Image>();
        rankBg.sprite = circle;
        rankBg.type = Image.Type.Sliced;
        rankBg.color = theme.buttonBackground;
        rankBg.raycastTarget = false;
        TMP_Text rankText = UIWidgets.Text("RankText", rankRt, "1", 34f, theme.primary,
            TextAlignmentOptions.Center, font);
        view.rankNode = rankRt.gameObject;
        view.rankText = rankText;

        // 条目图标（头像 / 任务图标 / 图鉴图标共用一个槽位）。
        RectTransform iconRt = UIWidgets.Fixed("Icon", root, new Vector2(0f, 0.5f),
            new Vector2(104f, 104f), new Vector2(146f, 0f));
        Image icon = iconRt.gameObject.AddComponent<Image>();
        icon.sprite = sprite;
        icon.type = Image.Type.Sliced;
        icon.color = theme.placeholder;
        icon.raycastTarget = false;
        view.iconNode = iconRt.gameObject;
        view.icon = icon;

        // 任务名前的装饰点（参考图任务名前的叶子图标）：模板里用一个小圆点占位。
        RectTransform bulletRt = UIWidgets.Fixed("Bullet", root, new Vector2(0f, 1f),
            new Vector2(18f, 18f), new Vector2(34f, -32f));
        Image bullet = bulletRt.gameObject.AddComponent<Image>();
        bullet.sprite = circle;
        bullet.color = theme.primary;
        bullet.raycastTarget = false;
        view.bulletNode = bulletRt.gameObject;
        view.bullet = bullet;

        // 主标题与副标题：拉伸填充，横向范围由风格决定。
        TMP_Text title = UIWidgets.Text("Title", root, "", 30f, theme.textPrimary,
            TextAlignmentOptions.MidlineLeft, font);
        RectTransform titleRt = title.rectTransform;
        titleRt.anchorMin = new Vector2(0f, 0.5f);
        titleRt.anchorMax = new Vector2(1f, 0.5f);
        titleRt.offsetMin = new Vector2(212f, -22f);
        titleRt.offsetMax = new Vector2(-196f, 20f);
        view.title = title;

        TMP_Text subtitle = UIWidgets.Text("Subtitle", root, "", 24f, theme.textSecondary,
            TextAlignmentOptions.MidlineLeft, font);
        RectTransform subtitleRt = subtitle.rectTransform;
        subtitleRt.anchorMin = new Vector2(0f, 0.5f);
        subtitleRt.anchorMax = new Vector2(1f, 0.5f);
        subtitleRt.offsetMin = new Vector2(212f, -58f);
        subtitleRt.offsetMax = new Vector2(-196f, -28f);
        view.subtitle = subtitle;

        // 右侧数值（排行榜分数）。
        TMP_Text value = UIWidgets.Text("Value", root, "", 36f, theme.primary,
            TextAlignmentOptions.Right, font);
        RectTransform valueRt = value.rectTransform;
        valueRt.anchorMin = valueRt.anchorMax = new Vector2(1f, 0.5f);
        valueRt.pivot = new Vector2(0.5f, 0.5f);
        valueRt.sizeDelta = new Vector2(170f, 60f);
        valueRt.anchoredPosition = new Vector2(-95f, 0f);
        view.value = value;

        // 任务奖励：白色圆角方块 + 图标占位 + 右下角数量，右侧跟一行奖励名（参考图排版）。
        RectTransform rewardBoxRt = UIWidgets.Fixed("RewardBox", root, new Vector2(0f, 1f),
            new Vector2(100f, 100f), new Vector2(74f, -114f));
        Image rewardBox = rewardBoxRt.gameObject.AddComponent<Image>();
        rewardBox.sprite = sprite;
        rewardBox.type = sprite != null ? Image.Type.Sliced : Image.Type.Simple;
        rewardBox.color = theme.cardBackground;
        rewardBox.raycastTarget = false;
        view.rewardBoxNode = rewardBoxRt.gameObject;
        view.rewardBox = rewardBox;

        RectTransform rewardGlyphRt = UIWidgets.Fixed("RewardGlyph", rewardBoxRt, new Vector2(0.5f, 0.5f),
            new Vector2(56f, 56f), new Vector2(0f, 10f));
        Image rewardGlyph = rewardGlyphRt.gameObject.AddComponent<Image>();
        rewardGlyph.sprite = sprite;
        rewardGlyph.type = sprite != null ? Image.Type.Sliced : Image.Type.Simple;
        rewardGlyph.color = theme.placeholder;
        rewardGlyph.raycastTarget = false;
        view.rewardGlyph = rewardGlyph;

        // 数量：压在奖励方块右下角。
        TMP_Text reward = UIWidgets.Text("Reward", rewardBoxRt, "", 24f, theme.textPrimary,
            TextAlignmentOptions.BottomRight, font);
        RectTransform rewardRt = reward.rectTransform;
        rewardRt.anchorMin = rewardRt.anchorMax = new Vector2(1f, 0f);
        rewardRt.pivot = new Vector2(1f, 0f);
        rewardRt.sizeDelta = new Vector2(88f, 34f);
        rewardRt.anchoredPosition = new Vector2(-6f, 6f);
        view.reward = reward;

        TMP_Text rewardName = UIWidgets.Text("RewardName", root, "", 24f, theme.textSecondary,
            TextAlignmentOptions.MidlineLeft, font);
        RectTransform rewardNameRt = rewardName.rectTransform;
        rewardNameRt.anchorMin = rewardNameRt.anchorMax = new Vector2(0f, 1f);
        rewardNameRt.pivot = new Vector2(0.5f, 0.5f);
        rewardNameRt.sizeDelta = new Vector2(280f, 40f);
        rewardNameRt.anchoredPosition = new Vector2(280f, -104f);
        view.rewardName = rewardName;

        // 进度条（图鉴）：Track 铺满，Fill 以 fillAmount 表示比例。
        RectTransform progressRt = UIWidgets.Rect("Progress", root, new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(136f, 18f), new Vector2(-210f, 38f));
        Image track = UIWidgets.Image("Track", progressRt, theme.barBackground, sprite);
        track.raycastTarget = false;
        Image fill = UIWidgets.Image("Fill", progressRt, theme.primary, sprite);
        fill.raycastTarget = false;
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = 0;
        fill.fillAmount = 0f;
        view.progressNode = progressRt.gameObject;
        view.progressTrack = track;
        view.progressFill = fill;

        TMP_Text progressText = UIWidgets.Text("ProgressText", root, "", 24f, theme.textSecondary,
            TextAlignmentOptions.Right, font);
        RectTransform progressTextRt = progressText.rectTransform;
        progressTextRt.anchorMin = progressTextRt.anchorMax = new Vector2(1f, 0f);
        progressTextRt.pivot = new Vector2(0.5f, 0.5f);
        progressTextRt.sizeDelta = new Vector2(170f, 36f);
        progressTextRt.anchoredPosition = new Vector2(-105f, 28f);
        view.progressText = progressText;

        // 右下操作按钮（任务的「领取」/「已完成」）：项目木牌资源，贴行右侧居中。
        Button action = UIWidgets.Button("Action", root, "领取", font, theme.primary, Color.white, 28f,
            theme.popupButtonSprite != null ? theme.popupButtonSprite : sprite);
        if (action.targetGraphic is Image actionImg) actionImg.type = Image.Type.Simple;
        RectTransform actionRt = action.GetComponent<RectTransform>();
        actionRt.anchorMin = actionRt.anchorMax = new Vector2(1f, 0.5f);
        actionRt.pivot = new Vector2(0.5f, 0.5f);
        actionRt.sizeDelta = new Vector2(200f, 84f);
        actionRt.anchoredPosition = new Vector2(-124f, 0f);
        // 禁用状态由 Bind 直接换底色，避免 ColorTint 再把灰底压暗。
        ColorBlock actionColors = action.colors;
        actionColors.disabledColor = Color.white;
        action.colors = actionColors;
        view.action = action;
        view.actionImage = action.targetGraphic as Image;
        view.actionLabel = action.GetComponentInChildren<TextMeshProUGUI>();
        view.actionDisabledColor = theme.placeholder;

        return view;
    }

    /// <summary>
    /// 构建列表型弹窗：全屏遮罩 + 居中面板 + 标题 + 右上关闭 + 滚动列表 + 空态。
    /// 参考工程（RangWoHuangHuang）的任务 / 图鉴弹窗都是这种「遮罩 + 居中面板 + 滚动列表」结构。
    /// </summary>
    public static ListModalView BuildListModal(RectTransform parent, string name, UITheme theme,
        TMP_FontAsset font, Sprite sprite, Sprite circle, ListRowStyle style, float rowSpacing)
    {
        bool isGallery = style == ListRowStyle.Gallery;
        RectTransform root = UIWidgets.Rect(name, parent, StretchMin, StretchMax, Vector2.zero, Vector2.zero);
        CanvasGroup group = root.gameObject.AddComponent<CanvasGroup>();
        Image backdrop = UIWidgets.Image("Backdrop", root, theme.backdrop, null);
        backdrop.raycastTarget = true;
        Button backdropButton = root.gameObject.AddComponent<Button>();
        backdropButton.targetGraphic = backdrop;
        UIButtonBounce.Attach(backdropButton);

        Image cardImage = UIWidgets.Image("Card", root, isGallery ? Color.white : theme.cardBackground,
            theme.popupBoardSprite != null ? theme.popupBoardSprite : sprite);
        cardImage.type = Image.Type.Simple;
        RectTransform card = cardImage.rectTransform;
        card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.5f);
        card.sizeDelta = isGallery ? new Vector2(850f, 1190f) : new Vector2(760f, 1040f);
        card.anchoredPosition = Vector2.zero;
        RectTransform panel = BuildPopupContentBackground(card, theme, 86f);
        if (isGallery) panel.GetComponent<Image>().color = new Color(1f, .97f, .90f, .35f);
        UIPopAnim pop = card.gameObject.AddComponent<UIPopAnim>();

        ListModalView view = root.gameObject.AddComponent<ListModalView>();
        view.group = group;
        view.card = card;
        view.popAnim = pop;
        view.backdrop = backdropButton;
        view.style = style;
        view.accent = theme.primary;
        view.textPrimary = theme.textPrimary;
        view.textSecondary = theme.textSecondary;

        view.title = BuildPopupTitle("Title", card, isGallery ? "图鉴" : "标题", theme, font);

        view.close = UIWidgets.Button("Close", card, "X", font, theme.buttonBackground,
            theme.textPrimary, 26f, sprite);
        PlaceButton(view.close, card, new Vector2(1f, 1f), new Vector2(64f, 64f), new Vector2(-62f, -59f));
        RentPoolPopupStyle.StyleClose(view.close, theme);

        // 滚动列表：Viewport 用 Mask 裁切，Content 用 VerticalLayoutGroup 纵向排布并按内容自适应高度。
        RectTransform scrollRt = UIWidgets.Rect("Scroll", panel, StretchMin, StretchMax,
            new Vector2(12f, 14f), new Vector2(-12f, -14f));
        ScrollRect scroll = scrollRt.gameObject.AddComponent<ScrollRect>();
        Image viewportImage = UIWidgets.Image("Viewport", scrollRt, new Color(0f, 0f, 0f, 0.01f), null);
        viewportImage.raycastTarget = true;
        // 用 RectMask2D 做几何裁剪：Mask 依赖 stencil，离屏渲染 / 部分设备上会把整个视口裁没。
        RectMask2D mask = viewportImage.gameObject.AddComponent<RectMask2D>();
        mask.padding = Vector4.zero;
        RectTransform contentRt = UIWidgets.Rect("Content", viewportImage.rectTransform,
            new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);
        contentRt.pivot = new Vector2(0.5f, 1f);
        VerticalLayoutGroup group2 = contentRt.gameObject.AddComponent<VerticalLayoutGroup>();
        group2.spacing = rowSpacing;
        group2.childAlignment = TextAnchor.UpperCenter;
        group2.childControlWidth = true;
        group2.childControlHeight = true;
        group2.childForceExpandWidth = true;
        group2.childForceExpandHeight = false;
        ContentSizeFitter fitter = contentRt.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.content = contentRt;
        scroll.viewport = viewportImage.rectTransform;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.inertia = true;
        scroll.decelerationRate = 0.12f;
        scroll.scrollSensitivity = 40f;

        ListRowView rowTemplate = BuildListRow(contentRt, theme, font, sprite, circle);
        rowTemplate.gameObject.SetActive(false);
        view.rowTemplate = rowTemplate;
        view.viewport = viewportImage.rectTransform;
        view.content = contentRt;
        view.scroll = scroll;

        TMP_Text empty = UIWidgets.Text("EmptyLabel", panel, "暂无内容", 27f, theme.textSecondary,
            TextAlignmentOptions.Center, font);
        RectTransform emptyRt = empty.rectTransform;
        emptyRt.anchorMin = emptyRt.anchorMax = new Vector2(0.5f, 0.5f);
        emptyRt.sizeDelta = new Vector2(560f, 100f);
        emptyRt.anchoredPosition = Vector2.zero;
        empty.gameObject.SetActive(false);
        view.emptyNode = empty.gameObject;
        view.emptyLabel = empty;

        root.gameObject.SetActive(false);
        return view;
    }

    /// <summary>图鉴二级页使用静态格子，按分类和玩家收录状态切换内容。</summary>
    public static ModalView BuildGalleryGridModal(RectTransform parent, UITheme theme, TMP_FontAsset font,
        Sprite sprite, Sprite circle)
    {
        RectTransform root = UIWidgets.Rect("GalleryGridModal", parent, StretchMin, StretchMax,
            Vector2.zero, Vector2.zero);
        CanvasGroup group = root.gameObject.AddComponent<CanvasGroup>();
        Image backdrop = UIWidgets.Image("Backdrop", root, theme.backdrop, null);
        backdrop.raycastTarget = true;
        Button backdropButton = root.gameObject.AddComponent<Button>();
        backdropButton.targetGraphic = backdrop;
        UIButtonBounce.Attach(backdropButton);

        Image cardImage = UIWidgets.Image("Card", root, Color.white,
            theme.popupBoardSprite != null ? theme.popupBoardSprite : sprite);
        cardImage.type = Image.Type.Simple;
        RectTransform card = cardImage.rectTransform;
        card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.5f);
        card.sizeDelta = new Vector2(850f, 1190f);
        card.anchoredPosition = Vector2.zero;
        RectTransform panel = BuildPopupContentBackground(card, theme, 74f);
        panel.offsetMax = new Vector2(-44f, -160f);
        UIPopAnim pop = card.gameObject.AddComponent<UIPopAnim>();

        ModalView view = root.gameObject.AddComponent<ModalView>();
        view.group = group;
        view.card = card;
        view.popAnim = pop;
        view.backdrop = backdropButton;

        view.title = BuildPopupTitle("Title", card, GalleryCatalog.CategoryNames[0], theme, font);

        view.close = UIWidgets.Button("Close", card, "X", font, theme.primary, Color.white, 30f, sprite);
        PlaceButton(view.close, card, new Vector2(1f, 1f), new Vector2(64f, 64f), new Vector2(-62f, -59f));
        RentPoolPopupStyle.StyleClose(view.close, theme);

        Vector2 bottom = new Vector2(.5f, 0f);
        Vector2 buttonSize = new Vector2(276f, 76f);
        Sprite row = theme.popupRowSprite != null ? theme.popupRowSprite : sprite;
        Sprite gold = theme.yellowButtonSprite != null ? theme.yellowButtonSprite : sprite;
        view.primary = UIWidgets.Button("Primary", panel, "返回图鉴", font, Color.white,
            theme.textPrimary, 28f, row);
        PlaceButton(view.primary, panel, bottom, buttonSize, new Vector2(-153f, 50f));
        view.primaryLabel = view.primary.GetComponentInChildren<TMP_Text>();

        view.secondary = UIWidgets.Button("Secondary", panel, "一键领取", font, Color.white,
            theme.textPrimary, 28f, gold);
        PlaceButton(view.secondary, panel, bottom, buttonSize, new Vector2(153f, 50f));
        view.secondaryLabel = view.secondary.GetComponentInChildren<TMP_Text>();
        view.primaryLabel.fontStyle = view.secondaryLabel.fontStyle = FontStyles.Bold;
        view.secondary.interactable = false;

        view.message = UIWidgets.Text("Message", card, $"已收录 0/{GalleryCatalog.CountOf(0)}", 30f,
            theme.textPrimary, TextAlignmentOptions.Center, font);
        Place(view.message.rectTransform, new Vector2(.5f, 1f), new Vector2(680f, 42f), new Vector2(0f, -113f));

        float contentHeight = GalleryGridHeight;

        RectTransform scrollRt = UIWidgets.Rect("Scroll", panel, StretchMin, StretchMax,
            new Vector2(16f, 108f), new Vector2(-16f, -20f));
        ScrollRect scroll = scrollRt.gameObject.AddComponent<ScrollRect>();
        Image viewportImage = UIWidgets.Image("Viewport", scrollRt, new Color(0f, 0f, 0f, 0.01f), null);
        viewportImage.raycastTarget = true;
        // RectMask2D 做几何裁剪：Mask 依赖 stencil，离屏渲染 / 部分设备上会把整个视口裁没。
        RectMask2D mask = viewportImage.gameObject.AddComponent<RectMask2D>();
        mask.padding = Vector4.zero;

        // 内容区：固定尺寸并按行数撑高；格子位置全部按列/行算好写死，不依赖 LayoutGroup。
        RectTransform contentRt = UIWidgets.Rect("Content", viewportImage.rectTransform,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
        contentRt.pivot = new Vector2(0.5f, 0.5f);
        contentRt.sizeDelta = new Vector2(GalleryGridContentWidth, contentHeight);
        contentRt.anchoredPosition = new Vector2(0f, -contentHeight / 2f);

        scroll.content = contentRt;
        scroll.viewport = viewportImage.rectTransform;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.inertia = true;
        scroll.decelerationRate = 0.12f;
        scroll.scrollSensitivity = 40f;

        Sprite[] fishSprites = theme != null ? theme.galleryFishSprites : null;
        for (int i = 0; i < GalleryGridCellCount; i++)
        {
            Sprite fish = fishSprites != null && i < fishSprites.Length ? fishSprites[i] : null;
            BuildGalleryCell(contentRt, theme, font, sprite, circle, i, fish);
        }

        root.gameObject.SetActive(false);
        return view;
    }

    private static RectTransform BuildPopupContentBackground(RectTransform card, UITheme theme, float bottomInset)
    {
        Image image = UIWidgets.Image("ContentBackground", card, new Color(1f, .97f, .90f, 1f),
            theme.popupRowSprite);
        image.type = image.sprite != null && image.sprite.border.sqrMagnitude > 0f
            ? Image.Type.Sliced : Image.Type.Simple;
        image.rectTransform.offsetMin = new Vector2(44f, bottomInset);
        image.rectTransform.offsetMax = new Vector2(-44f, -132f);
        return image.rectTransform;
    }

    private static TMP_Text BuildPopupTitle(string name, RectTransform card, string title, UITheme theme, TMP_FontAsset font)
    {
        TMP_Text text = UIWidgets.Text(name, card, title, 52f, theme.primary, TextAlignmentOptions.Center, font);
        text.fontStyle = FontStyles.Bold;
        SetModalTextSizeRange(text, 36f, 52f);
        Place(text.rectTransform, new Vector2(.5f, 1f), new Vector2(500f, 70f), new Vector2(0f, -67f));
        return text;
    }

    private static void BuildGalleryCell(RectTransform parent, UITheme theme, TMP_FontAsset font,
        Sprite sprite, Sprite circle, int atlasIndex, Sprite fish)
    {
        Vector2 center = new Vector2(.5f, .5f);
        int slot = GalleryCatalog.IndexInCategory(atlasIndex);
        Vector2 position = new Vector2(
            (slot % GalleryGridColumns - (GalleryGridColumns - 1) * .5f) * (GalleryGridCellWidth + GalleryGridSpacingX),
            (GalleryGridHeight - GalleryGridCellHeight) * .5f -
                slot / GalleryGridColumns * (GalleryGridCellHeight + GalleryGridSpacingY));
        RectTransform cell = UIWidgets.Fixed("Cell_" + atlasIndex, parent, center,
            new Vector2(GalleryGridCellWidth, GalleryGridCellHeight), position);
        GalleryCellView view = cell.gameObject.AddComponent<GalleryCellView>();

        Image frame = cell.gameObject.AddComponent<Image>();
        frame.sprite = theme.popupRowSprite != null ? theme.popupRowSprite : sprite;
        frame.type = Image.Type.Sliced;
        frame.raycastTarget = false;

        Image icon = UIWidgets.Image("Icon", cell, Color.white, fish != null ? fish : sprite);
        icon.preserveAspect = true;
        Place(icon.rectTransform, center, new Vector2(162f, 113f), new Vector2(0f, 36f));

        TMP_Text unknown = UIWidgets.Text("Unknown", cell, "?", 56f, theme.textSecondary,
            TextAlignmentOptions.Center, font);
        Place(unknown.rectTransform, center, new Vector2(162f, 94f), new Vector2(0f, 35f));

        TMP_Text label = UIWidgets.Text("Label", cell, GalleryCatalog.NameOf(atlasIndex), 28f, theme.textPrimary,
            TextAlignmentOptions.Center, font);
        label.fontStyle = FontStyles.Bold;
        Place(label.rectTransform, center, new Vector2(180f, 37f), new Vector2(0f, -34f));

        TMP_Text status = UIWidgets.Text("Status", cell, "未解锁", 22f, theme.textSecondary,
            TextAlignmentOptions.Center, font);
        Place(status.rectTransform, center, new Vector2(180f, 38f), new Vector2(0f, -75f));

        Button claim = UIWidgets.Button("Claim", cell, "领取", font, Color.white, theme.textPrimary, 24f,
            theme.yellowButtonSprite != null ? theme.yellowButtonSprite : sprite);
        PlaceButton(claim, cell, center, new Vector2(160f, 42f), new Vector2(0f, -75f));

        RectTransform dotRt = UIWidgets.Fixed("Dot", cell, Vector2.one,
            new Vector2(20f, 20f), new Vector2(-12f, -12f));
        Image dot = dotRt.gameObject.AddComponent<Image>();
        dot.sprite = circle;
        dot.color = theme.dotColor;
        dot.raycastTarget = false;

        view.atlasIndex = atlasIndex;
        view.category = GalleryCatalog.CategoryOf(atlasIndex);
        view.cell = cell.gameObject;
        view.frame = frame;
        view.iconNode = icon.gameObject;
        view.icon = icon;
        view.unknownNode = unknown.gameObject;
        view.unknown = unknown;
        view.label = label;
        view.status = status;
        view.claimNode = claim.gameObject;
        view.claim = claim;
        view.claimLabel = claim.GetComponentInChildren<TMP_Text>();
        view.dotNode = dotRt.gameObject;
        view.ShowProgress(false, false, false);
        cell.gameObject.SetActive(view.category == 0);
    }

    private static float GalleryGridHeight
    {
        get
        {
            int rows = Mathf.CeilToInt(GalleryCatalog.MaxCategoryCount / (float)GalleryGridColumns);
            return rows * GalleryGridCellHeight + (rows - 1) * GalleryGridSpacingY;
        }
    }

    public static T BuildLayer<T>(string name, RectTransform parent) where T : MonoBehaviour
    {
        RectTransform rt = UIWidgets.Rect(name, parent, StretchMin, StretchMax, Vector2.zero, Vector2.zero);
        T view = rt.gameObject.AddComponent<T>();
        if (view is TicketDropView drop)
        {
            drop.layer = rt;
            drop.ticketTemplate = BuildFallingTicketTemplate(rt);
        }
        if (view is RewardFxView fx) fx.layer = rt;
        return view;
    }

    /// <summary>
    /// 兑换票的静态模板：放在 TicketDropLayer 下，预制体里可见，运行时由 Initialize 隐藏，
    /// 只作为 SpawnTicket 的生成模板。外观（精灵/颜色/尺寸/子节点）都在预制体里改。
    /// </summary>
    public static RectTransform BuildFallingTicketTemplate(RectTransform layer,
        Sprite sprite = null, Color? color = null)
    {
        RectTransform rt = UIWidgets.Fixed("FallingTicket", layer, new Vector2(0.5f, 0.5f),
            new Vector2(72f, 72f), Vector2.zero);
        Image image = rt.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.type = Image.Type.Simple;
        image.color = color ?? Color.white;
        image.raycastTarget = true;
        Button button = rt.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        UIButtonBounce.Attach(button);
        rt.gameObject.SetActive(true);
        return rt;
    }

    public static ToastView BuildToast(RectTransform parent, UITheme theme, TMP_FontAsset font, Sprite sprite)
    {
        RectTransform rt = UIWidgets.Rect("Toast", parent, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            Vector2.zero, Vector2.zero);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(620f, 86f);
        rt.anchoredPosition = new Vector2(0f, 180f);
        Image image = rt.gameObject.AddComponent<Image>();
        image.sprite = theme.popupRowSprite != null ? theme.popupRowSprite : sprite;
        image.type = Image.Type.Simple;
        image.color = new Color(1f, .97f, .90f, .98f);
        image.raycastTarget = false;
        CanvasGroup group = rt.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;
        ToastView view = rt.gameObject.AddComponent<ToastView>();
        view.group = group;
        view.label = UIWidgets.Text("Label", rt, "获得 " + CurrencyRichText.Coin("+200"), 34f,
            theme.primary, TextAlignmentOptions.Center, font);
        view.label.fontStyle = FontStyles.Bold;
        SetModalTextSizeRange(view.label, 22f, 34f);
        view.label.rectTransform.offsetMin = new Vector2(24f, 10f);
        view.label.rectTransform.offsetMax = new Vector2(-24f, -10f);
        CurrencyRichText.Bind(view.label);
        rt.gameObject.SetActive(false);
        return view;
    }
}
