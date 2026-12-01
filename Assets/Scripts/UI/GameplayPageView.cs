using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 玩法页（摸鱼）：把网页版的「点鱼 → 鱼篓 → 订单 → 结算」搬到 uGUI。
/// 订单文字由 uGUI 显示，卡片图形和捞鱼转场交给世界精灵层。
/// </summary>
public sealed class GameplayPageView : MonoBehaviour
{
    private const float LevelIntroDuration = 2.4f;
    private const float LevelIntroRise = 72f;

    [Header("信息条")]
    public TMP_Text levelText;
    public TMP_Text basketText;

    [Header("订单位（前两格默认开放）")]
    public OrderCardView[] orderCards;

    [Header("物件层锚点：奶油板 / 鱼塘 / 暂存格")]
    public RectTransform boardRect;
    public RectTransform pondRect;
    public RectTransform slotsRect;

    // 鱼塘与鱼篓格子由 PondSpriteLayer 在世界空间用 SpriteRenderer 渲染，
    // 不再是 Canvas 下的 Image；实例在 BeginRound 时按需创建。

    [Header("工具栏：移除 / 鱼篓 / 打乱 / 地震")]
    public Button[] toolButtons;
    public TMP_Text[] toolCounts;

    /// <summary>一局结束（true=过关，false=鱼篓爆了）。</summary>
    public event Action<bool> RoundEnded;

    /// <summary>需要给玩家一句提示（道具不够 / 不适用）。</summary>
    public event Action<string> TipRequested;
    public event Action<PondTool> ToolRewardRequested;
    public event Action<int> OrderUnlockRequested;

    private FishPondGame _game;
    private UITheme _theme;
    private GameConfig _config;
    private bool _running;
    private bool _daily;
    private bool _catching;
    private bool _toolRewardOpen;
    private bool _resultOverlayOpen;
    private bool _orderUnlockPending;
    private Coroutine _anim;
    private PondSpriteLayer _pondLayer;
    private readonly List<PondTransfer> _transfers = new List<PondTransfer>();
    private readonly List<int> _visibleBasket = new List<int>(FishPondGame.MaxCapacity);
    private readonly List<Sprite> _roundFishSprites = new List<Sprite>();
    private readonly Button[] _orderUnlockButtons = new Button[FishPondGame.OrderSlots];
    private Vector3 _gravity;
    private bool _hasGravitySample;
    private float _nextSensorShake;
    private bool _orderSlotsPrepared;
    private bool _levelLabelPrepared;
    private Coroutine _levelIntroAnim;
    private Vector2 _levelIntroStartPosition;
    private Color _levelIntroBaseColor;

    public FishPondGame Game => _game;
    public bool Running => _running;
    public bool HasSceneArt => _pondLayer != null && _pondLayer.HasSceneArt;
    /// <summary>本局是不是每日挑战（鱼群固定、鱼篓 4 格、奖励加倍）。</summary>
    public bool Daily => _daily;

    private bool PondInputBlocked => _toolRewardOpen || _resultOverlayOpen || _orderUnlockPending;

    internal void SetOrderUnlockPending(bool pending)
    {
        _orderUnlockPending = pending;
        _hasGravitySample = false;
        foreach (Button button in _orderUnlockButtons)
            if (button != null) button.interactable = !pending;
    }

    internal void SetToolRewardOpen(bool open)
    {
        if (_toolRewardOpen == open) return;
        _toolRewardOpen = open;
        _hasGravitySample = false;
    }

    internal void SetResultOverlayOpen(bool open)
    {
        if (_resultOverlayOpen == open) return;
        _resultOverlayOpen = open;
        _hasGravitySample = false;
    }

    public void Configure(UITheme theme, GameConfig config)
    {
        _theme = theme;
        _config = config;
        EnsureLayout();
    }

    /// <summary>
    /// 更新局内排版，并给旧版 prefab 补齐精灵层锚点。
    /// </summary>
    public void EnsureLayout()
    {
        RectTransform page = (RectTransform)transform;
        page.anchorMin = Vector2.zero;
        page.anchorMax = Vector2.one;
        page.offsetMin = Vector2.zero;
        page.offsetMax = Vector2.zero;

        UILayoutFactory.LayoutPondAnchors(this);
        PrepareOrderCards(page);
        PrepareStatusAndTools();
    }

    private void PrepareOrderCards(RectTransform page)
    {
        if (_orderSlotsPrepared || _theme == null) return;
        _orderSlotsPrepared = true;

        bool layoutMissing = orderCards == null || orderCards.Length != FishPondGame.OrderSlots;
        if (layoutMissing) Array.Resize(ref orderCards, FishPondGame.OrderSlots);
        TMP_FontAsset font = _theme.ResolvedFont;
        for (int i = 0; i < orderCards.Length; i++)
        {
            OrderCardView card = orderCards[i];
            if (card == null)
                card = orderCards[i] = UILayoutFactory.BuildOrderCard(page, _theme, font, _theme.roundedSprite, i);
            RectTransform rt = (RectTransform)card.transform;
            if (rt.parent != page) rt.SetParent(page, false);
            if (layoutMissing) UILayoutFactory.LayoutOrderCard(rt, i);

            Image cardImage = card.GetComponent<Image>();
            if (cardImage != null) cardImage.color = Color.white;
            if (card.avatar != null) card.avatar.gameObject.SetActive(false);
            if (card.progressText != null) card.progressText.gameObject.SetActive(false);

            bool createdCountBadge = card.countBadge == null;
            if (createdCountBadge)
            {
                Sprite badgeSprite = PondPlayArt.OrderBadge != null ? PondPlayArt.OrderBadge : PondPlayArt.OrderCountBadge;
                card.countBadge = UIWidgets.Image("CountBadge", rt, OrderCardView.BadgeTint, badgeSprite);
                card.countBadge.raycastTarget = false;
            }

            // 徽章的外观和位置以 prefab 为准：换图、换色、挪位只在「运行时新建」时兜底。
            // 之前这里每次开局都无条件重写，Order_0/1/2 在设计器里对好的版一进游戏就被抹平了。
            card.countBadge.type = Image.Type.Simple;
            card.countBadge.preserveAspect = false;
            if (card.countBadge.sprite == null)
            {
                Sprite fallback = PondPlayArt.OrderBadge != null ? PondPlayArt.OrderBadge : PondPlayArt.OrderCountBadge;
                if (fallback != null) card.countBadge.sprite = fallback;
            }

            RectTransform badge = card.countBadge.rectTransform;
            if (badge.parent != rt) badge.SetParent(rt, true);
            if (createdCountBadge)
            {
                card.countBadge.color = OrderCardView.BadgeTint;
                badge.anchorMin = badge.anchorMax = new Vector2(0.5f, 0.5f);
                badge.pivot = new Vector2(0.5f, 0.5f);
                badge.sizeDelta = new Vector2(135f, 135f);
                badge.localScale = new Vector3(0.98f, 0.98f, 1f);
                badge.anchoredPosition = new Vector2(47f, 70f);
            }
            badge.SetAsLastSibling();

            RectTransform fishViewport = badge.Find("FishViewport") as RectTransform;
            bool createdViewport = fishViewport == null;
            if (createdViewport)
            {
                fishViewport = UIWidgets.Fixed("FishViewport", badge, new Vector2(0.5f, 0.5f),
                    new Vector2(108f, 70f), new Vector2(0f, 20f));
            }
            fishViewport.anchorMin = fishViewport.anchorMax = new Vector2(0.5f, 0.5f);
            fishViewport.pivot = new Vector2(0.5f, 0.5f);
            if (createdViewport)
            {
                fishViewport.sizeDelta = new Vector2(108f, 70f);
                fishViewport.anchoredPosition = new Vector2(0f, 20f);
            }
            OrderCardView.EnsureFishIconBackground(fishViewport);
            RectMask2D fishMask = fishViewport.GetComponent<RectMask2D>();
            if (fishMask == null) fishMask = fishViewport.gameObject.AddComponent<RectMask2D>();
            fishMask.softness = new Vector2Int(8, 8);

            if (card.icon != null)
            {
                card.icon.gameObject.SetActive(true);
                RectTransform icon = card.icon.rectTransform;
                if (icon.parent != fishViewport) icon.SetParent(fishViewport, false);
                icon.anchorMin = icon.anchorMax = new Vector2(0.5f, 0.5f);
                icon.pivot = new Vector2(0.5f, 0.5f);
                icon.sizeDelta = new Vector2(126f, 86f);
                icon.anchoredPosition = Vector2.zero;
                card.icon.preserveAspect = true;
                card.icon.raycastTarget = false;
            }

            if (card.progressText != null)
            {
                card.progressText.gameObject.SetActive(false);
            }

            if (card.needText != null)
            {
                RectTransform progress = card.needText.rectTransform;
                // 文字必须挂在徽章上：留在 FishViewport 里会被它的 RectMask2D 当鱼身裁掉。
                // 真要挪节点时用 worldPositionStays = true，避免位置跳一下；位置本身沿用 prefab 的值。
                if (progress.parent != badge) progress.SetParent(badge, true);
                progress.anchorMin = progress.anchorMax = new Vector2(0.5f, 0.5f);
                progress.pivot = new Vector2(0.5f, 0.5f);
                card.needText.fontSize = 30f;
                card.needText.fontSizeMin = 24f;
                card.needText.fontSizeMax = 30f;
                card.needText.fontStyle = FontStyles.Bold;
                if (_theme != null)
                {
                    card.needText.color = _theme.textPrimary;
                }
                if (_theme != null && _theme.ResolvedFont != null)
                    card.needText.font = _theme.ResolvedFont;
                card.needText.gameObject.SetActive(true);
                progress.SetAsLastSibling();
            }

            bool startsLocked = i >= FishPondGame.InitialOrderSlots;
            if (startsLocked)
            {
                int slot = i;
                Button unlock = card.EnsureUnlockButton(_theme, font);
                _orderUnlockButtons[slot] = unlock;
                unlock.onClick.AddListener(() => OnOrderUnlockClicked(slot));
                unlock.transform.SetAsLastSibling();
                card.countBadge.gameObject.SetActive(false);
                if (card.tricycleImage != null) card.tricycleImage.gameObject.SetActive(false);
            }
            if (card.lockedMask != null) card.lockedMask.SetActive(startsLocked);
        }
    }

    private void PrepareStatusAndTools()
    {
        if (levelText != null && !_levelLabelPrepared)
        {
            RectTransform page = (RectTransform)transform;
            RectTransform label = levelText.rectTransform;
            label.SetParent(page, false);
            label.anchorMin = label.anchorMax = new Vector2(0.5f, 0.5f);
            label.pivot = new Vector2(0.5f, 0.5f);
            label.sizeDelta = new Vector2(980f, GameplayMetrics.DayBarHeight);
            label.anchoredPosition = pondRect != null
                ? (Vector2)page.InverseTransformPoint(pondRect.TransformPoint(pondRect.rect.center))
                : Vector2.zero;
            levelText.fontSize = 32f;
            levelText.fontStyle = FontStyles.Bold;
            levelText.raycastTarget = false;
            UIWidgets.Outline(levelText, new Color(0.23f, 0.10f, 0.03f, 1f), 0.16f);
            _levelIntroStartPosition = label.anchoredPosition;
            _levelIntroBaseColor = levelText.color;
            levelText.color = new Color(_levelIntroBaseColor.r, _levelIntroBaseColor.g,
                _levelIntroBaseColor.b, 0f);
            _levelLabelPrepared = true;
        }

        if (basketText != null)
        {
            RectTransform basketBarRect = basketText.transform.parent as RectTransform;
            Image basketBar = basketBarRect != null ? basketBarRect.GetComponent<Image>() : null;
            if (basketBar != null) basketBar.enabled = false;
            if (basketBarRect != null)
            {
                basketBarRect.anchorMin = basketBarRect.anchorMax = new Vector2(0.5f, 1f);
                basketBarRect.pivot = new Vector2(0.5f, 0.5f);
                basketBarRect.sizeDelta = new Vector2(GameplayMetrics.BasketBarWidth, GameplayMetrics.BasketBarHeight);
                basketBarRect.anchoredPosition = new Vector2(0f, -(GameplayMetrics.BasketBarTop + GameplayMetrics.BasketBarHeight * 0.5f));
            }
            RectTransform label = basketText.rectTransform;
            label.anchorMin = label.anchorMax = new Vector2(0.5f, 0.5f);
            label.pivot = new Vector2(0.5f, 0.5f);
            label.sizeDelta = new Vector2(360f, GameplayMetrics.BasketBarHeight);
            label.anchoredPosition = Vector2.zero;
            basketText.fontSize = 30f;
            basketText.fontStyle = FontStyles.Bold;
            if (_theme != null) basketText.color = _theme.textPrimary;
        }

        if (toolButtons == null) return;
        for (int i = 0; i < toolButtons.Length; i++)
        {
            Button button = toolButtons[i];
            if (button == null) continue;
            Sprite sceneSprite = UILayoutFactory.GameplayToolSprite(_theme, i);
            bool sceneTool = sceneSprite != null;
            Sprite fallback = i == toolButtons.Length - 1 ? PondPlayArt.ToolBlue : PondPlayArt.ToolGreen;
            button.image.sprite = sceneTool ? sceneSprite : fallback != null ? fallback : button.image.sprite;
            button.image.type = Image.Type.Simple;
            button.image.preserveAspect = sceneTool;
            UILayoutFactory.LayoutGameplayTool(button, i, toolButtons.Length, sceneTool);

            RectTransform icon = button.transform.Find("Icon") as RectTransform;
            if (icon != null)
            {
                icon.gameObject.SetActive(!sceneTool);
                if (!sceneTool)
                {
                    icon.anchorMin = icon.anchorMax = new Vector2(0.5f, 0.5f);
                    PlaceCentered(icon, new Vector2(0f, 13f), new Vector2(105f, 105f));
                }
            }
            RectTransform caption = button.transform.Find("Caption") as RectTransform;
            if (caption != null)
            {
                caption.gameObject.SetActive(!sceneTool);
                caption.sizeDelta = new Vector2(0f, 48f);
                caption.anchoredPosition = new Vector2(0f, 4f);
                TMP_Text text = caption.GetComponent<TMP_Text>();
                if (text != null) text.fontSize = 34f;
            }
        }
    }

    private static void PlaceCentered(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
    }

    /// <summary>开一局新的（进玩法场景时调用）。</summary>
    public void BeginRound()
    {
        if (_theme == null || _config == null)
        {
            Debug.LogWarning("[GameplayPageView] theme/config not configured");
            return;
        }

        if (_anim != null) { StopCoroutine(_anim); _anim = null; }
        StopLevelIntro();
        _catching = false;
        _hasGravitySample = false;
        _nextSensorShake = 0f;
        if (_game != null) _game.Changed -= Render;
        EnsureLayout();

        // 每日挑战：同一天固定同一套鱼群（种子按日期算），鱼篓也少一格。
        _daily = GameContext.Mode == GameMode.Daily;
        int seed = _daily ? DailySeed() : Environment.TickCount;
        int capacity = _daily ? _config.dailyBasketCapacity : 5;

        // 先备好本局素材池，再把鱼种数交给规则层：池子里有多少种素材，
        // 这一局就出多少种鱼（海产 21 / 淡水 19），不再固定只抽 8 种。
        SelectRoundFishSprites(seed);
        _game = new FishPondGame(seed);
        _game.Start(_config.pondLevel, capacity, Mathf.Max(1, _roundFishSprites.Count));
        _game.Changed += Render;
        _running = true;

        PondSpriteLayer layer = EnsurePondLayer();
        // 经典用草地，每日挑战用沙滩。鱼群边界随各自的池塘美术调整。
        layer.ApplySceneMode(_daily ? GameMode.Daily : GameMode.Classic);
        layer.CalibrateDensity(_roundFishSprites);
        layer.SetCapacity(capacity);
        layer.HideAllFish();

        for (int i = 0; i < toolButtons.Length; i++)
        {
            int index = i;
            if (toolButtons[i] == null) continue;
            toolButtons[i].onClick.RemoveAllListeners();
            toolButtons[i].onClick.AddListener(() => OnToolClicked((PondTool)index));
        }

        Render();
        layer.SettleInitialFish();
        ShowLevelIntro();
    }

    /// <summary>每日挑战的固定种子：同一天进去永远是同一套鱼群。</summary>
    private static int DailySeed()
    {
        DateTime today = DateTime.Now;
        return today.Year * 10000 + today.Month * 100 + today.Day;
    }

    /// <summary>失败复活：清空鱼篓继续。</summary>
    public void Revive()
    {
        if (_game == null) { BeginRound(); return; }
        _game.Revive();
        _running = true;
        Render();
    }

    private void OnEnable()
    {
        // 玩法页重新激活时恢复重绘监听。
        if (_game != null)
        {
            _game.Changed -= Render;
            _game.Changed += Render;
        }
        if (_pondLayer != null) _pondLayer.SetVisible(true);
        if (_game != null) Render();
    }

    private void OnDisable()
    {
        if (_game != null) _game.Changed -= Render;
        if (_anim != null) { StopCoroutine(_anim); _anim = null; }
        StopLevelIntro();
        _catching = false;
        _hasGravitySample = false;
        // 物件层在 Canvas 之外，不会跟着页面一起隐藏，必须手动关掉。
        if (_pondLayer != null) _pondLayer.SetVisible(false);
    }

    private void Update()
    {
        if (!_running || _catching || PondInputBlocked) return;

#if UNITY_EDITOR || UNITY_STANDALONE
        if (UnityEngine.Input.GetKeyDown(KeyCode.S)) ShakePond(new Vector2(1f, 0.45f));
#endif
        if (!SystemInfo.supportsAccelerometer) return;
        Vector3 sample = UnityEngine.Input.acceleration;
        if (!_hasGravitySample)
        {
            _gravity = sample;
            _hasGravitySample = true;
            return;
        }

        Vector3 impulse = sample - _gravity;
        _gravity = Vector3.Lerp(_gravity, sample, 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime));
        if (Time.unscaledTime < _nextSensorShake || impulse.sqrMagnitude < 0.55f * 0.55f) return;
        Vector2 direction = new Vector2(impulse.x, impulse.y);
        if (direction.sqrMagnitude < 0.01f) direction = Vector2.up * Mathf.Sign(impulse.z);
        if (ShakePond(direction.normalized * Mathf.Clamp(impulse.magnitude, 0.45f, 1f)))
            _nextSensorShake = Time.unscaledTime + 0.25f;
    }

    public bool ShakePond(Vector2 strength)
    {
        return _running && !_catching && !PondInputBlocked && _game != null && !_game.Won && !_game.Lost &&
            _pondLayer != null && _pondLayer.Shake(strength);
    }

    private void OnDestroy()
    {
        if (_pondLayer == null) return;
        if (Application.isPlaying) Destroy(_pondLayer.gameObject);
        else DestroyImmediate(_pondLayer.gameObject);
    }

    /// <summary>
    /// 物件层挂在 Canvas 之外：Canvas 是 Screen Space - Camera，Sprite 要按世界坐标
    /// 参与同一套 sortingLayer 排序；挂在 Canvas 下会被 RectTransform 的锚点体系接管。
    /// </summary>
    private PondSpriteLayer EnsurePondLayer()
    {
        if (_pondLayer != null) return _pondLayer;

        // 挂到场景根（parent = null），不挂在 Canvas 或它上层的容器下：
        // 物件层用世界坐标定位，一旦父级有位移/缩放，localPosition 就会整体偏移。
        var go = new GameObject("PondSpriteLayer");
        go.transform.SetParent(null, false);

        _pondLayer = go.AddComponent<PondSpriteLayer>();
        _pondLayer.Build(_theme);
        // 物件层不自己算坐标：直接吃 uGUI 里的三块锚点矩形，任何分辨率/比例都对得上。
        // 先强制排一次版，保证读到的 rect 已经是当前屏幕下的最终值。
        Canvas.ForceUpdateCanvases();
        _pondLayer.Bind(boardRect, pondRect, slotsRect, orderCards);
        _pondLayer.FishClicked = OnFishClicked;
        _pondLayer.CanSwim = () => _running && !_catching;
        return _pondLayer;
    }

    private void OnFishClicked(int index)
    {
        if (!_running || PondInputBlocked || _game == null) return;
        if (_game.Won || _game.Lost) return;

        if (_catching || _pondLayer == null) return;
        PondFish fish = _game.FindFish(index);
        if (fish == null || !fish.active) return;

        _catching = true;
        _transfers.Clear();
        if (!_game.Catch(index, _transfers)) { _catching = false; return; }
        int atlasIndex = GalleryCatalog.IndexOfFishSprite(KindSprite(fish.kind)?.name);
        GameContext.State?.DiscoverGallerySpecies(atlasIndex);
        _anim = StartCoroutine(PlayTransfers());
    }

    private IEnumerator PlayTransfers(int unlockedSlot = -1)
    {
        _pondLayer.SetCapacity(_game.Capacity);
        foreach (PondTransfer transfer in _transfers)
        {
            if (transfer.type != PondTransferKind.ReplaceOrder)
            {
                if (transfer.type == PondTransferKind.BasketToOrder && transfer.targetIndex == unlockedSlot)
                    while (_pondLayer.IsOrderArriving(unlockedSlot))
                        yield return null;

                RectTransform target = transfer.type == PondTransferKind.PondToBasket
                    ? null : OrderTarget(transfer.targetIndex);
                yield return _pondLayer.FlyTransfer(transfer, KindSprite(transfer.kind), target);
            }

            switch (transfer.type)
            {
                case PondTransferKind.PondToBasket:
                    _visibleBasket.Add(transfer.kind);
                    RenderBasket();
                    break;
                case PondTransferKind.BasketToOrder:
                    _visibleBasket.RemoveAt(transfer.sourceIndex);
                    RenderOrder(transfer.targetIndex, transfer.kind, transfer.filled, transfer.need);
                    yield return _pondLayer.SlideBasket(transfer.sourceIndex, _visibleBasket.Count);
                    RenderBasket();
                    break;
                default:
                    RenderOrder(transfer.targetIndex, transfer.kind, transfer.filled, transfer.need);
                    break;
            }
            // 最后一条鱼飞到车上后，短暂展示已完成的数量再换单。
            if ((transfer.type == PondTransferKind.PondToOrder || transfer.type == PondTransferKind.BasketToOrder)
                && transfer.filled >= transfer.need)
                yield return new WaitForSecondsRealtime(0.22f);
        }

        FinishPondAction();
    }

    private RectTransform OrderTarget(int slot)
    {
        if (orderCards == null || slot < 0 || slot >= orderCards.Length) return null;
        OrderCardView card = orderCards[slot];
        return card != null && card.icon != null ? card.icon.rectTransform : null;
    }

    private void OnOrderUnlockClicked(int slot)
    {
        if (!_running || _catching || PondInputBlocked || _game == null) return;
        OrderUnlockRequested?.Invoke(slot);
    }

    internal bool UnlockOrderSlot(int slot)
    {
        if (!_running || _catching || PondInputBlocked || _game == null || _pondLayer == null) return false;
        _transfers.Clear();
        _catching = true;
        if (!_game.UnlockOrderSlot(slot, _transfers))
        {
            _catching = false;
            return false;
        }

        _anim = StartCoroutine(PlayTransfers(slot));
        return true;
    }

    private void OnToolClicked(PondTool tool)
    {
        if (!_running || _catching || PondInputBlocked || _game == null || _game.Won || _game.Lost) return;

        int index = (int)tool;
        if (index < 0 || index >= _game.ToolCharges.Length) return;
        if (tool == PondTool.Basket && _game.Capacity >= FishPondGame.MaxCapacity)
        {
            TipRequested?.Invoke("鱼篓已加到上限");
            return;
        }

        if (_game.ToolCharges[index] <= 0)
        {
            ToolRewardRequested?.Invoke(tool);
            return;
        }

        _transfers.Clear();
        _catching = true;
        if (!_game.UseTool(tool, _transfers))
        {
            _catching = false;
            string tip = tool == PondTool.Remove ? "鱼篓是空的"
                : tool == PondTool.Basket ? "鱼篓已加到上限"
                : tool == PondTool.Quake ? "订单要的鱼已经摸完了"
                : "没有可以打乱的鱼";
            TipRequested?.Invoke(tip);
            return;
        }

        _pondLayer?.PauseFishCruise();
        if (tool == PondTool.Quake && _pondLayer != null)
        {
            PondFish target = _game.FindFish(_game.SurfacedFishId);
            if (target != null)
                _pondLayer.SurfaceFish(target.id, KindSprite(target.kind));
            _pondLayer.Shake(new Vector2(0.65f, 0.8f));
        }

        if (Application.isPlaying && _pondLayer != null && (tool == PondTool.Shuffle || tool == PondTool.Quake))
        {
            RenderToolCounts();
            _anim = StartCoroutine(PlayPondTool(tool));
            return;
        }

        if (_transfers.Count > 0)
        {
            _anim = StartCoroutine(PlayTransfers());
            return;
        }
        FinishPondAction();
    }

    private IEnumerator PlayPondTool(PondTool tool)
    {
        if (tool == PondTool.Shuffle)
            yield return _pondLayer.AnimateShuffle(RenderPondFish);
        else
            yield return _pondLayer.AnimateQuake();

        if (_transfers.Count > 0)
            yield return PlayTransfers();
        else
            FinishPondAction();
    }

    private void FinishPondAction()
    {
        _anim = null;
        _catching = false;
        Render();
        CheckEnd();
    }

    private void CheckEnd()
    {
        if (_game == null) return;
        if (!_game.Won && !_game.Lost) return;

        _running = false;
        RoundEnded?.Invoke(_game.Won);
    }

    /// <summary>按当前局面重绘（鱼、订单、鱼篓、道具次数）。</summary>
    public void Render()
    {
        if (_game == null || _catching) return;

        // 订单用尽后显示空盘。
        if (orderCards != null)
        {
            for (int i = 0; i < orderCards.Length; i++)
            {
                PondOrder order = i < _game.Orders.Length ? _game.Orders[i] : null;
                SetOrderCard(i, order != null && order.Active ? order.kind : -1, order?.filled ?? 0, order?.need ?? 0);
            }
            _pondLayer?.RefreshOrders();
        }

        RenderPondFish();
        _visibleBasket.Clear();
        _visibleBasket.AddRange(_game.Basket);
        RenderBasket();
        RenderToolCounts();
    }

    private void RenderPondFish()
    {
        if (_pondLayer == null) return;
        _pondLayer.SetSurfacedFish(_game.SurfacedFishId);
        foreach (PondFish fish in _game.Fish)
            _pondLayer.SetFish(fish.id, fish.active ? KindSprite(fish.kind) : null, fish.active);
    }

    private void RenderToolCounts()
    {
        if (toolCounts == null) return;
        for (int i = 0; i < toolCounts.Length; i++)
        {
            if (toolCounts[i] == null) continue;
            toolCounts[i].text = _game.ToolCharges[i].ToString();
            // 用完后把角标变灰，仍能点开获取道具的弹窗。
            Image badge = toolCounts[i].transform.parent != null
                ? toolCounts[i].transform.parent.GetComponent<Image>() : null;
            if (badge != null)
                badge.color = _game.ToolCharges[i] > 0 ? Color.white : new Color(0.72f, 0.72f, 0.72f, 1f);
        }
    }

    private void ShowLevelIntro()
    {
        if (levelText == null || _game == null) return;
        StopLevelIntro();

        RectTransform page = (RectTransform)transform;
        RectTransform label = levelText.rectTransform;
        _levelIntroStartPosition = pondRect != null
            ? (Vector2)page.InverseTransformPoint(pondRect.TransformPoint(pondRect.rect.center))
            : _levelIntroStartPosition;
        label.anchoredPosition = _levelIntroStartPosition;
        levelText.text = $"第{_game.Level}关";
        levelText.color = _levelIntroBaseColor;
        _levelIntroAnim = StartCoroutine(AnimateLevelIntro());
    }

    private IEnumerator AnimateLevelIntro()
    {
        RectTransform label = levelText.rectTransform;
        float elapsed = 0f;
        while (elapsed < LevelIntroDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / LevelIntroDuration);
            float riseProgress = UIAnimation.OutCubic(progress);
            label.anchoredPosition = _levelIntroStartPosition + Vector2.up * (LevelIntroRise * riseProgress);

            Color color = _levelIntroBaseColor;
            color.a *= 1f - progress;
            levelText.color = color;
            yield return null;
        }

        Color hidden = _levelIntroBaseColor;
        hidden.a = 0f;
        levelText.color = hidden;
        _levelIntroAnim = null;
    }

    private void StopLevelIntro()
    {
        if (_levelIntroAnim != null)
        {
            StopCoroutine(_levelIntroAnim);
            _levelIntroAnim = null;
        }

        if (levelText == null || !_levelLabelPrepared) return;
        Color hidden = _levelIntroBaseColor;
        hidden.a = 0f;
        levelText.color = hidden;
    }

    private void RenderOrder(int slot, int kind, int filled, int need)
    {
        SetOrderCard(slot, kind, filled, need);
        _pondLayer?.RefreshOrders();
    }

    private void SetOrderCard(int slot, int kind, int filled, int need)
    {
        if (orderCards == null || slot >= orderCards.Length || orderCards[slot] == null) return;
        bool active = kind >= 0;
        Sprite sprite = active ? KindSprite(kind) : null;
        PondOrder order = _game != null && slot < _game.Orders.Length ? _game.Orders[slot] : null;
        GameObject lockedMask = orderCards[slot].lockedMask;
        if (lockedMask != null) lockedMask.SetActive(order?.locked == true);
        _pondLayer?.SetOrder(slot, order, sprite, filled, need);
    }

    private void RenderBasket()
    {
        if (basketText != null)
            basketText.text = $"剩余鱼篓：{Mathf.Max(0, _game.Capacity - _visibleBasket.Count)}/{_game.Capacity}";
        if (_pondLayer == null) return;
        _pondLayer.SetCapacity(_game.Capacity);
        for (int i = 0; i < FishPondGame.MaxCapacity; i++)
        {
            bool filled = i < _visibleBasket.Count && i < _game.Capacity;
            _pondLayer.SetBasketFish(i, filled ? KindSprite(_visibleBasket[i]) : null, filled);
        }
    }

    private void SelectRoundFishSprites(int seed)
    {
        _roundFishSprites.Clear();
        Sprite[] habitat = _daily ? _theme.seaFishSprites : _theme.riverFishSprites;
        if (habitat == null) return;
        foreach (Sprite sprite in habitat)
            if (sprite != null) _roundFishSprites.Add(sprite);

        // 整池素材都上场（海产 21 种、淡水 19 种），不再只抽 8 种。
        // 洗牌只是让 kind 0 别永远是素材数组里的第一条，顺便让订单顺序每局不同。
        var random = new System.Random(seed);
        for (int i = _roundFishSprites.Count - 1; i > 0; i--)
        {
            int next = random.Next(i + 1);
            Sprite sprite = _roundFishSprites[i];
            _roundFishSprites[i] = _roundFishSprites[next];
            _roundFishSprites[next] = sprite;
        }
    }

    private Sprite KindSprite(int kind)
    {
        if (_theme == null) return null;
        if (kind >= 0 && kind < _roundFishSprites.Count)
            return _roundFishSprites[kind];
        return null;
    }

    /// <summary>截图 / 自测用：给前 n 张订单各交一条鱼，展示进行中的进度。</summary>
    public void DebugServe(int orders)
    {
        if (_game == null) return;
        int served = 0;
        for (int i = 0; i < _game.Orders.Length && served < orders; i++)
        {
            PondOrder order = _game.Orders[i];
            if (!order.Active || order.filled >= order.need) continue;
            PondFish fish = _game.Fish.Find(f => f.active && f.kind == order.kind);
            if (fish == null) continue;
            if (_game.Catch(fish.id)) served++;
        }
        Render();
    }

    /// <summary>截图 / 自测用：捞 n 条订单不要的鱼，把鱼篓填起来。</summary>
    public void DebugFillBasket(int count)
    {
        if (_game == null) return;
        int wanted = 0;
        for (int i = 0; i < _game.Orders.Length; i++)
            if (_game.Orders[i].Active) wanted |= 1 << _game.Orders[i].kind;
        for (int i = 0; i < _game.Fish.Count && count > 0; i++)
        {
            PondFish fish = _game.Fish[i];
            if (!fish.active || (wanted & (1 << fish.kind)) != 0) continue;
            if (_game.Catch(fish.id)) count--;
        }
        Render();
        CheckEnd();
    }

    /// <summary>截图 / 自测用：直接连捞 n 条，跳过点击动画。</summary>
    public void DebugCatch(int count)
    {
        if (_game == null) return;
        for (int i = 0; i < _game.Fish.Count && count > 0; i++)
        {
            PondFish fish = _game.Fish[i];
            if (!fish.active) continue;
            if (_game.Catch(fish.id)) count--;
        }
        Render();
        CheckEnd();
    }
}
