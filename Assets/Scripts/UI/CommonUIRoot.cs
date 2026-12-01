using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
/// <summary>通用 UI 模板的顶层控制器：页面切换、弹窗栈、状态刷新与模块装配。</summary>
public sealed partial class CommonUIRoot : MonoBehaviour
{
    public static CommonUIRoot Instance { get; private set; }

    [SerializeField] private HudView hud;
    [SerializeField] private UIView[] pages;
    [SerializeField] private ModalView[] modals;
    [SerializeField] private ListModalView[] listModals;
    [SerializeField] private ModalView galleryGridModal;
    [SerializeField] private MainPageView mainPage;
    [SerializeField] private GameplayPageView gameplayPage;
    [SerializeField] private ResultPageView resultPage;
    [SerializeField] private TaskFloatView taskFloat;
    [SerializeField] private TicketDropView ticketDrop;
    [SerializeField] private ToastView toast;
    [SerializeField] private RewardFxView rewardFx;

    private GameConfig _config;
    private UITheme _theme;
    private PlayerState _state;
    private TaskSystem _tasks;
    private GameSession _session;
    private IAdService _ads;
    private IShareService _shares;
    private IDouyinService _douyin;

    private readonly List<ModalView> _modalStack = new List<ModalView>();
    private readonly List<ListModalView> _listModalStack = new List<ListModalView>();
    private PageId _currentPage;
    private bool _gameplayStarted;
    private GameObject _canvasBackground;
    private Coroutine _toastRoutine;
    private Coroutine _resultRoutine;
    private Coroutine _ticketDropRoutine;
    private float _nextStaminaHudUpdate;

    public GameConfig Config => _config;
    public UITheme Theme => _theme;
    public PlayerState State => _state;
    public TaskSystem Tasks => _tasks;
    public GameSession Session => _session;
    public IAdService Ads => _ads;
    public IShareService Shares => _shares;
    public IDouyinService Douyin => _douyin;
    public PageId CurrentPage => _currentPage;

    internal static bool ShowHomeOperations
    {
        get
        {
#if Ade_Debug
            return false;
#else
            return true;
#endif
        }
    }

    private HudView ActiveHud => _currentPage == PageId.Main && mainPage != null && mainPage.menuHud != null
        ? mainPage.menuHud : hud;

    public void Bind(HudView hudView, UIView[] pageViews, ModalView[] modalViews,
        ListModalView[] listModalViews, ModalView galleryGrid,
        MainPageView main, GameplayPageView gameplay, ResultPageView result,
        TaskFloatView floatingTask, TicketDropView drop, ToastView toastView, RewardFxView fx)
    {
        hud = hudView;
        pages = pageViews;
        modals = modalViews;
        listModals = listModalViews;
        galleryGridModal = galleryGrid;
        mainPage = main;
        gameplayPage = gameplay;
        resultPage = result;
        taskFloat = floatingTask;
        ticketDrop = drop;
        toast = toastView;
        rewardFx = fx;
    }

    public void Initialize(GameConfig config, UITheme theme, PlayerState state, TaskSystem tasks,
        GameSession session, IAdService ads, IShareService shares, IDouyinService douyin,
        PageId bootPage = PageId.Main)
    {
        Instance = this;
        // 独立 prefab 模式：若尚未在预制体内绑定，则按装配清单实例化各页面并绑定。
        EnsureAssembled(theme);
        // 掉票模板只是生成用的静态配置，运行时不能显示；外观仍可在预制体里编辑。
        if (ticketDrop != null && ticketDrop.ticketTemplate != null
            && ticketDrop.ticketTemplate.gameObject.activeSelf)
            ticketDrop.ticketTemplate.gameObject.SetActive(false);
        if (taskFloat != null) CurrencyRichText.Bind(taskFloat.rewardText);
        if (toast != null) CurrencyRichText.Bind(toast.label);
        foreach (Button button in FindObjectsOfType<Button>(true))
            UIButtonBounce.Attach(button);

        _config = config;
        _theme = theme;
        _state = state;
        _tasks = tasks;
        _session = session;
        _ads = ads;
        _shares = shares;
        _douyin = douyin;

        EnsureStaminaRecoveryDisplay(hud);
        if (mainPage != null) EnsureStaminaRecoveryDisplay(mainPage.menuHud);

        // 资产可能比代码旧（编辑器没跑重建就直接 Build）：画布缩放、渲染模式、页面容器
        // 这三项在这里运行时兜底，否则会出现「顶栏被页面整条盖住」「整屏发黑」。
        ApplyCanvasProfile();
        EnsurePageLayer();
        if (rewardFx != null)
            rewardFx.Configure(SpriteFor(RewardKind.Coin), SpriteFor(RewardKind.Ticket));

        if (gameplayPage != null) gameplayPage.Configure(theme, config);

        state.Changed += Refresh;
        session.Failed += ShowFailResult;
        session.Won += ShowWinResult;
        WireActions();
#if Ade_Debug
        AdeRewardEvents.SidebarRewardClaimed += GrantDebugSidebarReward;
#endif

        if (modals != null)
            foreach (ModalView modal in modals)
                if (modal != null) modal.gameObject.SetActive(false);

        if (listModals != null)
            foreach (ListModalView modal in listModals)
                if (modal != null) modal.gameObject.SetActive(false);

        if (galleryGridModal != null) galleryGridModal.gameObject.SetActive(false);

        ShowPage(bootPage);
        Debug.Log("[CommonUIRoot] initialized, page=" + bootPage);
    }

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
#if Ade_Debug
        AdeRewardEvents.SidebarRewardClaimed -= GrantDebugSidebarReward;
#endif
        if (_state != null) _state.Changed -= Refresh;
        if (_session != null) _session.Failed -= ShowFailResult;
        if (_session != null) _session.Won -= ShowWinResult;
        if (gameplayPage != null)
        {
            gameplayPage.ToolRewardRequested -= OpenToolRewardModal;
            gameplayPage.OrderUnlockRequested -= RequestOrderUnlock;
        }
        if (_ticketDropRoutine != null) StopCoroutine(_ticketDropRoutine);
        if (_resultRoutine != null) StopCoroutine(_resultRoutine);
        if (_toastRoutine != null) StopCoroutine(_toastRoutine);
    }

    /// <summary>
    /// 画布配置运行时兜底：按宽度匹配（1080 设计宽恒定）＋ Screen Space - Camera ＋ 绑主相机。
    /// 这几项只写在 prefab 资产里时，预制体一旦没重建就会退回 0.5 折中匹配，
    /// 19.5:9 机型上画布只有 978 设计宽，1040 宽的天数条和 1056 宽的订单排会被裁掉两边。
    /// </summary>
    private void ApplyCanvasProfile()
    {
        CanvasScaler scaler = GetComponent<CanvasScaler>();
        if (scaler != null && _config != null)
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = _config.referenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0f;
        }

        CanvasScreenCameraBinder binder = GetComponent<CanvasScreenCameraBinder>();
        if (binder != null) binder.Apply();
    }

    /// <summary>
    /// 玩法页位于顶栏下方，结算页使用顶栏上方的全屏浮层。
    /// </summary>
    private void EnsurePageLayer()
    {
        if (gameplayPage == null) return;

        Transform pageTransform = gameplayPage.transform;
        RectTransform pageRt = pageTransform as RectTransform;
        RectTransform host = pageTransform.parent as RectTransform;
        if (pageRt == null || host == null) return;

        if (host.name == "Pages" && Mathf.Approximately(host.offsetMax.y, -UILayoutFactory.HudHeight))
        {
            PlaceResultOverlay(host);
            return;
        }

        RectTransform layer = UIWidgets.Rect("Pages", host, Vector2.zero, Vector2.one,
            Vector2.zero, new Vector2(0f, -UILayoutFactory.HudHeight));
        layer.SetSiblingIndex(pageRt.GetSiblingIndex());

        if (pages != null)
            foreach (UIView page in pages)
            {
                if (page == null || page.pageId == PageId.Main || page.pageId == PageId.Result) continue;
                RectTransform rt = (RectTransform)page.transform;
                rt.SetParent(layer, false);
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
            }

        PlaceResultOverlay(layer);
    }

    private void PlaceResultOverlay(RectTransform pageLayer)
    {
        if (resultPage == null || pageLayer.parent == null) return;

        RectTransform overlay = (RectTransform)resultPage.transform;
        Transform host = pageLayer.parent;
        int belowOverlay = pageLayer.GetSiblingIndex();
        if (hud != null && hud.transform.parent == host)
            belowOverlay = Mathf.Max(belowOverlay, hud.transform.GetSiblingIndex());

        if (overlay.parent != host)
        {
            overlay.SetParent(host, false);
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            overlay.offsetMin = Vector2.zero;
            overlay.offsetMax = Vector2.zero;
            overlay.SetSiblingIndex(belowOverlay + 1);
        }
        else if (overlay.GetSiblingIndex() < belowOverlay)
        {
            overlay.SetSiblingIndex(belowOverlay);
        }
    }

    internal UIView FindPage(PageId id)
    {
        if (pages == null) return null;
        for (int i = 0; i < pages.Length; i++)
            if (pages[i] != null && pages[i].pageId == id) return pages[i];
        return null;
    }

    public void ShowPage(PageId id)
    {
        if (!ShowHomeOperations && (id == PageId.Rank || id == PageId.Task ||
            id == PageId.Gallery || id == PageId.Shop))
            return;

        UIView target = FindPage(id);
        if (target == null) { Debug.LogWarning("[CommonUIRoot] page missing: " + id); return; }
        if (id != PageId.Main && _wheelPanel != null) _wheelPanel.Close();
        if (id != PageId.Gameplay) CloseToolRewardModal();

        bool keepGameplay = id == PageId.Result && _gameplayStarted && gameplayPage != null;
        bool showGameplayBackdrop = id == PageId.Gameplay || keepGameplay;
        if (gameplayPage != null) gameplayPage.SetResultOverlayOpen(keepGameplay);
        if (pages != null)
            foreach (UIView page in pages)
                if (page != null) page.gameObject.SetActive(page == target ||
                    (keepGameplay && page.pageId == PageId.Gameplay));

        _currentPage = id;

        // 第一次进玩法页才开新一局；从结算页复活回来只清鱼篓，不重开。
        if (id == PageId.Gameplay && !_gameplayStarted && gameplayPage != null)
        {
            _gameplayStarted = true;
            gameplayPage.BeginRound();
        }

        // 任务条只在主界面常驻：玩法页顶部是订单区，压上去会挡住顾客。
        if (taskFloat != null && taskFloat.root != null)
            taskFloat.root.gameObject.SetActive(ShowHomeOperations && id == PageId.Main);
        if (hud != null)
        {
            hud.gameObject.SetActive(id != PageId.Main || mainPage == null || mainPage.menuHud == null);
            if (hud.backButton != null) hud.backButton.gameObject.SetActive(id == PageId.Result && !keepGameplay);
            if (hud.settingsButton != null)
                hud.settingsButton.gameObject.SetActive(id == PageId.Main || showGameplayBackdrop);
            if (hud.backdrop != null)
            {
                bool hasScene = gameplayPage != null && gameplayPage.HasSceneArt;
                bool showBackdrop = showGameplayBackdrop && !hasScene && PondPlayArt.Wood == null;
                hud.backdrop.gameObject.SetActive(showBackdrop);
                hud.backdrop.enabled = showBackdrop;
            }
        }

        SyncCanvasBackground(id, showGameplayBackdrop);
        RegisterRewardTargets();
        Refresh();
        // 兑换票掉落只在主界面出现，避免飘进鱼塘画面。
        SyncTicketDrop(ShowHomeOperations && id == PageId.Main);
        Debug.Log("[CommonUIRoot] page -> " + id);
    }

    /// <summary>
    /// 玩法页的页底由 PondSpriteLayer（世界空间 Sprite）提供，Canvas 里那块纯色兜底必须让位。
    /// 它是整块不透明的 Image，跟着 Canvas 排在 sortingOrder 100，不关掉会把整个物件层盖住。
    /// </summary>
    private void SyncCanvasBackground(PageId id, bool showGameplayBackdrop)
    {
        if (_canvasBackground == null)
        {
            Transform safe = transform.Find("SafeArea");
            if (safe != null)
            {
                Transform bg = safe.Find("Background");
                if (bg != null) _canvasBackground = bg.gameObject;
            }
        }
        if (_canvasBackground == null) return;
        bool hasMainScenery = id == PageId.Main && mainPage != null
            && mainPage.GetComponentInChildren<MainMenuScenery>() != null;
        _canvasBackground.SetActive(!showGameplayBackdrop && !hasMainScenery);
    }

    public void OpenModal(System.Action<ModalView> configure, int preferredIndex = -1)
    {
        ModalView modal = null;
        if (modals != null && preferredIndex >= 0 && preferredIndex < modals.Length)
        {
            ModalView preferred = modals[preferredIndex];
            if (preferred != null && !preferred.gameObject.activeSelf) modal = preferred;
        }
        if (modal == null && modals != null)
            foreach (ModalView candidate in modals)
                if (candidate != null && !candidate.gameObject.activeSelf) { modal = candidate; break; }
        if (modal == null && modals != null && modals.Length > 0) modal = modals[0];
        if (modal == null) return;

        modal.gameObject.SetActive(true);
        modal.transform.SetAsLastSibling();
        // 关闭按钮由预制体 Inspector 绑到 ModalController.OnCloseClicked；只有老旧/新增的、
        // 没挂 ModalController 的弹窗才回退到代码注册，避免同一次点击被处理两遍。
        if (modal.GetComponent<ModalController>() == null)
        {
            if (modal.close != null && modal.close.onClick.GetPersistentEventCount() == 0)
                modal.close.onClick.AddListener(CloseTopModal);
            if (modal.backdrop != null && modal.backdrop.onClick.GetPersistentEventCount() == 0)
                modal.backdrop.onClick.AddListener(CloseTopModal);
        }
        if (modal.toggleRoot != null) modal.toggleRoot.SetActive(false);

        configure?.Invoke(modal);
        _modalStack.Remove(modal);
        _modalStack.Add(modal);
        if (modal.popAnim != null && _config != null)
            modal.popAnim.PlayPop(_config.popFrom, _config.popDuration, _config.popBounce);
    }

    public void CloseTopModal()
    {
        if (_modalStack.Count == 0) return;
        ModalView modal = _modalStack[_modalStack.Count - 1];
        _modalStack.RemoveAt(_modalStack.Count - 1);
        if (_resourceModal == modal) _resourceModal = null;
        if (modal.popAnim != null && _config != null)
            modal.popAnim.PlayShrink(0.78f, 0.12f, () => modal.gameObject.SetActive(false));
        else
            modal.gameObject.SetActive(false);
    }

    public void CloseAllModals()
    {
        if (_wheelPanel != null) _wheelPanel.Close();
        CloseToolRewardModal();
        while (_modalStack.Count > 0) CloseTopModal();
        while (_listModalStack.Count > 0) CloseTopListModal();
        if (galleryGridModal != null && galleryGridModal.gameObject.activeSelf)
            galleryGridModal.gameObject.SetActive(false);
        _galleryCategory = -1;
    }

    /// <summary>打开列表型弹窗（排行榜 / 任务 / 图鉴），并用给定数据重建列表。</summary>
    public void OpenListModal(ListModalView modal, string title, System.Collections.Generic.IList<ListRowData> rows)
    {
        if (modal == null) return;

        modal.gameObject.SetActive(true);
        if (modal.group != null) { modal.group.alpha = 1f; modal.group.blocksRaycasts = true; }
        if (modal.title != null) modal.title.text = title;
        modal.ApplyResponsive();
        modal.SetRows(rows);

        if (modal.GetComponent<ListModalController>() == null)
        {
            if (modal.close != null && modal.close.onClick.GetPersistentEventCount() == 0)
                modal.close.onClick.AddListener(CloseTopListModal);
            if (modal.backdrop != null && modal.backdrop.onClick.GetPersistentEventCount() == 0)
                modal.backdrop.onClick.AddListener(CloseTopListModal);
        }

        if (!_listModalStack.Contains(modal)) _listModalStack.Add(modal);
        if (modal.popAnim != null && _config != null)
            modal.popAnim.PlayPop(_config.popFrom, _config.popDuration, _config.popBounce);
    }

    public void CloseTopListModal()
    {
        if (_listModalStack.Count == 0) return;
        ListModalView modal = _listModalStack[_listModalStack.Count - 1];
        _listModalStack.RemoveAt(_listModalStack.Count - 1);
        if (modal.popAnim != null && _config != null)
            modal.popAnim.PlayShrink(0.78f, 0.12f, () => modal.gameObject.SetActive(false));
        else
            modal.gameObject.SetActive(false);
    }

    public void Refresh()
    {
        if (_state == null) return;
        RefreshResourceModal();
        RefreshGalleryGrid();
        if (hud == null) return;
        RefreshHud(hud);
        if (mainPage != null && mainPage.menuHud != null) RefreshHud(mainPage.menuHud);
        RefreshDailyButton();
        if (ShowHomeOperations)
        {
            RefreshTaskFloat();
            RefreshShopPage();
        }
    }

    private void RefreshHud(HudView view)
    {
        // HUD 木牌里已经有图标 Image，这里只写数值，不再叠富文本图标。
        view.staminaText.text = $"{_state.Stamina}/{_state.MaxStamina}";
        bool recovering = _state.Stamina < _state.MaxStamina;
        if (view.staminaRecoveryOverlay != null)
            view.staminaRecoveryOverlay.gameObject.SetActive(recovering);
        if (recovering && view.staminaRecoveryText != null)
            view.staminaRecoveryText.text = StaminaRecoveryTime();
        view.ticketText.text = _state.Tickets.ToString();
        view.coinText.text = _state.Coins.ToString();
    }

    internal string StaminaRecoveryTime()
    {
        int seconds = _state.StaminaRecoverySecondsRemaining;
        return $"{seconds / 60:00}:{seconds % 60:00}";
    }

    private void EnsureStaminaRecoveryDisplay(HudView view)
    {
        if (view == null || view.staminaBox == null) return;

        Transform box = view.staminaBox.transform;
        Transform existing = box.Find("StaminaRecoveryOverlay");
        if (existing == null)
        {
            var overlayObject = new GameObject("StaminaRecoveryOverlay",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            overlayObject.transform.SetParent(box, false);
            existing = overlayObject.transform;
        }

        RectTransform overlayRect = existing as RectTransform;
        overlayRect.anchorMin = new Vector2(0f, 1f);
        overlayRect.anchorMax = new Vector2(1f, 1f);
        overlayRect.pivot = new Vector2(0.5f, 1f);
        overlayRect.offsetMin = new Vector2(74f, 3f);
        overlayRect.offsetMax = new Vector2(-8f, 29f);

        view.staminaRecoveryOverlay = existing.GetComponent<Image>();
        view.staminaRecoveryOverlay.sprite = _theme.popupRowSprite;
        view.staminaRecoveryOverlay.color = Color.white;
        view.staminaRecoveryOverlay.type = Image.Type.Simple;
        view.staminaRecoveryOverlay.raycastTarget = false;

        Transform labelTransform = existing.Find("Value");
        if (labelTransform == null)
        {
            var labelObject = new GameObject("Value",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            labelObject.transform.SetParent(existing, false);
            labelTransform = labelObject.transform;
        }

        view.staminaRecoveryText = labelTransform.GetComponent<TMP_Text>();
        view.staminaRecoveryText.font = _theme.ResolvedFont;
        view.staminaRecoveryText.fontSize = 18f;
        view.staminaRecoveryText.fontSizeMin = 14f;
        view.staminaRecoveryText.fontSizeMax = 18f;
        view.staminaRecoveryText.enableAutoSizing = true;
        view.staminaRecoveryText.fontStyle = FontStyles.Bold;
        view.staminaRecoveryText.alignment = TextAlignmentOptions.Center;
        view.staminaRecoveryText.color = Color.black;
        view.staminaRecoveryText.raycastTarget = false;
        RectTransform labelRect = view.staminaRecoveryText.rectTransform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = new Vector2(2f, 0f);
        labelRect.offsetMax = new Vector2(-2f, 0f);
        existing.SetAsLastSibling();
        view.staminaRecoveryOverlay.gameObject.SetActive(_state.Stamina < _state.MaxStamina);
    }

    private void Update()
    {
        if (_state == null || Time.unscaledTime < _nextStaminaHudUpdate) return;
        _nextStaminaHudUpdate = Time.unscaledTime + 1f;
        if (_state.UpdateStaminaRecovery()) return;
        RefreshStaminaHud();
        if (_resourceModalKind == RewardKind.Stamina) RefreshResourceModal();
    }

    private void RefreshStaminaHud()
    {
        if (_state == null) return;
        if (hud != null) RefreshHud(hud);
        if (mainPage != null && mainPage.menuHud != null) RefreshHud(mainPage.menuHud);
    }

    /// <summary>每日挑战按钮状态：可打 → 显示奖励；打完 → 显示「今日已完成」（编辑器里永远可打）。</summary>
    private void RefreshDailyButton()
    {
        if (mainPage == null) return;
        bool available = _state.DailyChallengeAvailable;
        if (mainPage.dailyArtwork != null)
        {
            mainPage.dailyArtwork.enabled = available;
            mainPage.dailyLabel.enabled = !available;
            mainPage.dailySub.enabled = !available;
        }
        if (mainPage.dailyLabel != null) mainPage.dailyLabel.text = available ? "每日挑战" : "今日已完成";
        if (mainPage.dailySub != null)
            mainPage.dailySub.text = available ? $"金币 +{_config.dailyCoinReward}" : "明天再来";
    }

    public void ShowToast(string message)
    {
        if (toast == null || string.IsNullOrEmpty(message)) return;
        if (_toastRoutine != null) StopCoroutine(_toastRoutine);
        _toastRoutine = StartCoroutine(ToastRoutine(message));
    }

    private IEnumerator ToastRoutine(string message)
    {
        toast.label.text = message;
        toast.transform.SetAsLastSibling();
        toast.gameObject.SetActive(true);
        if (toast.group != null) toast.group.alpha = 0f;
        yield return UIAnimation.Fade(toast.group, 1f, _config.fadeDuration);
        yield return new WaitForSecondsRealtime(1.2f);
        yield return UIAnimation.Fade(toast.group, 0f, _config.fadeDuration);
        toast.gameObject.SetActive(false);
        _toastRoutine = null;
    }
}
