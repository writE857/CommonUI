using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>用世界空间精灵显示订单卡图形，订单文字和排版仍由原来的 UI 节点提供。</summary>
public sealed class PondOrderSpriteLayer
{
    private const int SortBackground = 3;
    private const float TruckDriveDuration = 1.2f;
    /// <summary>停稳之后到"装好货"之间的停顿。以前是等开门骨骼动画，现在图片没有门，只留一点节奏。</summary>
    private const float TruckDoorDuration = 0.12f;
    private const float TruckCloseDelay = 0.16f;
    private const float TruckTravelDistance = UILayoutFactory.RefWidth + GameplayMetrics.OrderCardWidth;

    private static Sprite _whiteSprite;
    private readonly List<CardGraphic> _graphics = new List<CardGraphic>();
    private readonly OrderCardView[] _cards;
    private readonly RectTransform[] _cardRects;
    private readonly Vector2[] _parkedPositions;
    private readonly int[] _parkedSiblingIndices;
    private readonly int[] _siblingRestoreOrder;
    private readonly int[] _transitionOrder;
    private readonly Image[] _tricycles;
    private readonly TruckPhase[] _truckPhases;
    private readonly float[] _truckElapsed;
    private readonly bool[] _truckVisible;
    private readonly PondOrder[] _orderIdentities;
    private readonly PondOrder[] _pendingOrders;
    private readonly Sprite[] _orderSprites;
    private readonly Sprite[] _pendingSprites;
    private readonly int[] _orderFilled;
    private readonly int[] _orderNeeds;
    private readonly int[] _pendingFilled;
    private readonly int[] _pendingNeeds;
    private readonly bool[] _pendingActive;
    private int _transitionSequence;

    public PondOrderSpriteLayer(Transform parent, OrderCardView[] cards)
    {
        int count = cards != null ? cards.Length : 0;
        _cards = cards;
        _cardRects = new RectTransform[count];
        _parkedPositions = new Vector2[count];
        _parkedSiblingIndices = new int[count];
        _siblingRestoreOrder = new int[count];
        _transitionOrder = new int[count];
        _tricycles = new Image[count];
        _truckPhases = new TruckPhase[count];
        _truckElapsed = new float[count];
        _truckVisible = new bool[count];
        _orderIdentities = new PondOrder[count];
        _pendingOrders = new PondOrder[count];
        _orderSprites = new Sprite[count];
        _pendingSprites = new Sprite[count];
        _orderFilled = new int[count];
        _orderNeeds = new int[count];
        _pendingFilled = new int[count];
        _pendingNeeds = new int[count];
        _pendingActive = new bool[count];
        if (count == 0) return;

        Transform group = AddChild(parent, "OrderCards");
        for (int i = 0; i < count; i++)
        {
            OrderCardView card = cards[i];
            if (card == null) continue;
            _cardRects[i] = card.transform as RectTransform;
            _parkedPositions[i] = _cardRects[i] != null ? _cardRects[i].anchoredPosition : Vector2.zero;
            _parkedSiblingIndices[i] = _cardRects[i] != null ? _cardRects[i].GetSiblingIndex() : i;
            _siblingRestoreOrder[i] = i;
            Transform cardGroup = AddChild(group, card.name);
            AddGraphic(cardGroup, "Background", card.GetComponent<Image>(), SortBackground, GraphicKind.Tray, i);

            Image truck = card.tricycleImage;
            if (truck != null)
            {
                // 洗牌袋保证五辆车都轮到再重复。
                truck.sprite = OrderCartArt.Next();
                truck.preserveAspect = true;
                truck.raycastTarget = false;
                truck.gameObject.SetActive(false);
                _tricycles[i] = truck;
            }
        }

        for (int i = 1; i < count; i++)
        {
            int slot = _siblingRestoreOrder[i];
            int previous = i - 1;
            while (previous >= 0 && _parkedSiblingIndices[_siblingRestoreOrder[previous]] > _parkedSiblingIndices[slot])
            {
                _siblingRestoreOrder[previous + 1] = _siblingRestoreOrder[previous];
                previous--;
            }
            _siblingRestoreOrder[previous + 1] = slot;
        }
    }

    public void SetOrder(int slot, PondOrder order, Sprite sprite, int filled, int need)
    {
        if (slot < 0 || slot >= _truckPhases.Length) return;
        bool active = order != null && order.Active;
        TruckPhase phase = _truckPhases[slot];

        if (phase == TruckPhase.Hidden)
        {
            _orderIdentities[slot] = order;
            StoreOrder(slot, sprite, filled, need);
            ApplyOrderContent(slot, active);
            if (active) BeginEntry(slot);
            return;
        }

        if (ReferenceEquals(_orderIdentities[slot], order))
        {
            if (!active && phase != TruckPhase.Closing && phase != TruckPhase.Leaving)
            {
                QueueOrder(slot, order, sprite, filled, need, false);
                BeginClose(slot);
            }
            else if (active && phase != TruckPhase.Closing && phase != TruckPhase.Leaving)
            {
                StoreOrder(slot, sprite, filled, need);
                ApplyOrderContent(slot, true);
            }
            return;
        }

        QueueOrder(slot, order, sprite, filled, need, active);
        if (phase != TruckPhase.Closing && phase != TruckPhase.Leaving) BeginClose(slot);
    }

    public void Reset()
    {
        _transitionSequence = 0;
        for (int slot = 0; slot < _truckPhases.Length; slot++)
        {
            _truckPhases[slot] = TruckPhase.Hidden;
            _truckElapsed[slot] = 0f;
            _truckVisible[slot] = false;
            _transitionOrder[slot] = 0;
            _orderIdentities[slot] = null;
            _pendingOrders[slot] = null;
            _pendingActive[slot] = false;
            if (_cardRects[slot] != null) _cardRects[slot].anchoredPosition = _parkedPositions[slot];
            ApplyOrderContent(slot, false);
        }
        RestoreAllCardSiblings();
        RefreshTruckSortingOrders();
    }

    internal bool IsArriving(int slot) => _truckPhases[slot] == TruckPhase.Entering;

    public bool Advance(float elapsedSeconds)
    {
        bool moved = false;
        for (int slot = 0; slot < _truckPhases.Length; slot++)
        {
            if (_truckPhases[slot] == TruckPhase.Hidden || _truckPhases[slot] == TruckPhase.Parked) continue;
            _truckElapsed[slot] += elapsedSeconds;
            moved = true;

            switch (_truckPhases[slot])
            {
                case TruckPhase.Entering:
                {
                    float progress = Mathf.Clamp01(_truckElapsed[slot] / TruckDriveDuration);
                    Vector2 start = _parkedPositions[slot] + Vector2.right * TruckTravelDistance;
                    Vector2 position = Vector2.LerpUnclamped(start, _parkedPositions[slot], UIAnimation.OutCubic(progress));
                    position.y += Mathf.Sin(progress * Mathf.PI) * 5f;
                    _cardRects[slot].anchoredPosition = position;
                    if (progress >= 1f)
                    {
                        _cardRects[slot].anchoredPosition = _parkedPositions[slot];
                        _truckPhases[slot] = TruckPhase.Opening;
                        _truckElapsed[slot] = 0f;
                    }
                    break;
                }
                case TruckPhase.Opening:
                    if (_truckElapsed[slot] >= TruckDoorDuration)
                    {
                        _truckPhases[slot] = TruckPhase.Parked;
                        _truckElapsed[slot] = 0f;
                        RestoreCardSibling(slot);
                    }
                    break;
                case TruckPhase.Closing:
                    if (_truckElapsed[slot] >= TruckCloseDelay)
                    {
                        _truckPhases[slot] = TruckPhase.Leaving;
                        _truckElapsed[slot] = 0f;
                    }
                    break;
                case TruckPhase.Leaving:
                {
                    float progress = Mathf.Clamp01(_truckElapsed[slot] / TruckDriveDuration);
                    _cardRects[slot].anchoredPosition = _parkedPositions[slot] +
                        Vector2.left * (TruckTravelDistance * UIAnimation.Evaluate(UIEase.InQuad, progress));
                    if (progress >= 1f) FinishLeaving(slot);
                    break;
                }
            }
        }

        return moved;
    }

    private void QueueOrder(int slot, PondOrder order, Sprite sprite, int filled, int need, bool active)
    {
        _pendingOrders[slot] = order;
        _pendingSprites[slot] = sprite;
        _pendingFilled[slot] = filled;
        _pendingNeeds[slot] = need;
        _pendingActive[slot] = active;
    }

    private void StoreOrder(int slot, Sprite sprite, int filled, int need)
    {
        _orderSprites[slot] = sprite;
        _orderFilled[slot] = filled;
        _orderNeeds[slot] = need;
    }

    private void BeginEntry(int slot)
    {
        _truckVisible[slot] = true;
        _truckPhases[slot] = TruckPhase.Entering;
        _truckElapsed[slot] = 0f;
        if (_cardRects[slot] != null)
            _cardRects[slot].anchoredPosition = _parkedPositions[slot] + Vector2.right * TruckTravelDistance;
        // 每次开进来换一辆：订单刷新后视觉上就是"换了一辆车来收货"。
        if (_tricycles[slot] != null) _tricycles[slot].sprite = OrderCartArt.Next();
        PromoteCardToFront(slot);
    }

    private void BeginClose(int slot)
    {
        _truckPhases[slot] = TruckPhase.Closing;
        _truckElapsed[slot] = 0f;
        PromoteCardToFront(slot);
    }

    private void FinishLeaving(int slot)
    {
        _truckVisible[slot] = false;
        _truckPhases[slot] = TruckPhase.Hidden;
        _truckElapsed[slot] = 0f;
        _cardRects[slot].anchoredPosition = _parkedPositions[slot];
        RestoreCardSibling(slot);

        PondOrder nextOrder = _pendingOrders[slot];
        bool nextActive = _pendingActive[slot];
        _orderIdentities[slot] = nextOrder;
        StoreOrder(slot, _pendingSprites[slot], _pendingFilled[slot], _pendingNeeds[slot]);
        ApplyOrderContent(slot, nextActive);
        _pendingOrders[slot] = null;
        _pendingSprites[slot] = null;
        _pendingFilled[slot] = 0;
        _pendingNeeds[slot] = 0;
        _pendingActive[slot] = false;

        if (nextActive) BeginEntry(slot);
    }

    private void PromoteCardToFront(int slot)
    {
        if (_cardRects[slot] != null) _cardRects[slot].SetAsLastSibling();
        _transitionOrder[slot] = ++_transitionSequence;
        RefreshTruckSortingOrders();
    }

    private void RestoreCardSibling(int slot)
    {
        if (_cardRects[slot] != null) _cardRects[slot].SetSiblingIndex(_parkedSiblingIndices[slot]);
        _transitionOrder[slot] = 0;
        RefreshTruckSortingOrders();
    }

    private void RestoreAllCardSiblings()
    {
        for (int i = 0; i < _siblingRestoreOrder.Length; i++)
        {
            int slot = _siblingRestoreOrder[i];
            if (_cardRects[slot] != null) _cardRects[slot].SetSiblingIndex(_parkedSiblingIndices[slot]);
        }
    }

    private void RefreshTruckSortingOrders()
    {
        // 车辆已经是 UI Image，层级由卡片自身的 SiblingIndex 决定，不再需要 MeshRenderer 排序。
    }

    private void ApplyOrderContent(int slot, bool active)
    {
        OrderCardView card = _cards[slot];
        if (card == null) return;

        if (card.countBadge != null) card.countBadge.gameObject.SetActive(active);
        if (card.icon != null)
        {
            card.icon.sprite = active ? _orderSprites[slot] : null;
            card.icon.enabled = active && card.icon.sprite != null;
        }
        if (card.needText != null)
        {
            card.needText.text = active
                ? $"{_orderFilled[slot]}/{Mathf.Max(1, _orderNeeds[slot])}"
                : string.Empty;
            card.needText.gameObject.SetActive(active);
            if (card.countBadge != null) card.needText.transform.SetAsLastSibling();
        }
    }

    public void Apply()
    {
        foreach (CardGraphic graphic in _graphics)
        {
            Image source = graphic.Source;
            SpriteRenderer renderer = graphic.Renderer;
            if (renderer == null) continue;
            // 保留 Image 的排版和显隐状态，图形只由对应的精灵绘制。
            if (source != null) source.canvasRenderer.SetAlpha(0f);

            renderer.enabled = false;
            if (graphic.CardIndex >= 0 && graphic.CardIndex < _tricycles.Length &&
                _tricycles[graphic.CardIndex] != null)
            {
                OrderCardView card = _cards[graphic.CardIndex];
                bool visible = _truckVisible[graphic.CardIndex] &&
                    card != null && card.gameObject.activeInHierarchy;
                Image truck = _tricycles[graphic.CardIndex];
                if (truck.gameObject.activeSelf != visible) truck.gameObject.SetActive(visible);
            }
        }
    }

    private void AddGraphic(Transform cardGroup, string name, Image source, int order, GraphicKind kind, int cardIndex)
    {
        if (source != null) _graphics.Add(new CardGraphic(source, AddRenderer(cardGroup, name, order), kind, cardIndex));
    }

    private static SpriteRenderer AddRenderer(Transform parent, string name, int order)
    {
        SpriteRenderer renderer = AddChild(parent, name).gameObject.AddComponent<SpriteRenderer>();
        renderer.sortingOrder = order;
        renderer.enabled = false;
        return renderer;
    }

    private static Transform AddChild(Transform parent, string name)
    {
        Transform child = new GameObject(name).transform;
        child.SetParent(parent, false);
        return child;
    }

    private static void FitGraphic(Image source, SpriteRenderer renderer, Sprite sprite)
    {
        RectTransform anchor = source.rectTransform;
        Rect rect = source.GetPixelAdjustedRect();
        if (rect.width <= 0f || rect.height <= 0f)
        {
            renderer.enabled = false;
            return;
        }

        Vector2 spritePixels = sprite.rect.size;
        bool sliced = source.type == Image.Type.Sliced && sprite.border != Vector4.zero;
        if (!sliced && source.preserveAspect)
        {
            float fit = Mathf.Min(rect.width / spritePixels.x, rect.height / spritePixels.y);
            Vector2 size = spritePixels * fit;
            rect.position += Vector2.Scale(rect.size - size, anchor.pivot);
            rect.size = size;
        }

        Vector2 scale;
        if (sliced)
        {
            Vector4 border = sprite.border;
            Vector2 borderUnits = new Vector2(border.x + border.z, border.y + border.w) / sprite.pixelsPerUnit;
            float uiScale = sprite.pixelsPerUnit / (source.pixelsPerUnit * source.pixelsPerUnitMultiplier);
            scale = new Vector2(
                borderUnits.x > 0f ? Mathf.Min(uiScale, rect.width / borderUnits.x) : uiScale,
                borderUnits.y > 0f ? Mathf.Min(uiScale, rect.height / borderUnits.y) : uiScale);
            renderer.drawMode = SpriteDrawMode.Sliced;
            renderer.size = new Vector2(rect.width / scale.x, rect.height / scale.y);
        }
        else
        {
            renderer.drawMode = SpriteDrawMode.Simple;
            scale = new Vector2(rect.width / spritePixels.x, rect.height / spritePixels.y) * sprite.pixelsPerUnit;
        }

        Vector2 pivot = new Vector2(sprite.pivot.x / spritePixels.x, sprite.pivot.y / spritePixels.y);
        Vector2 anchorPoint = rect.position + Vector2.Scale(rect.size, pivot);
        Transform target = renderer.transform;
        target.SetPositionAndRotation(anchor.TransformPoint(anchorPoint), anchor.rotation);
        Vector3 anchorScale = anchor.lossyScale;
        Vector3 parentScale = target.parent.lossyScale;
        target.localScale = new Vector3(anchorScale.x * scale.x / parentScale.x, anchorScale.y * scale.y / parentScale.y, 1f);
    }

    private static Sprite WhiteSprite()
    {
        if (_whiteSprite != null) return _whiteSprite;
        var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave };
        texture.SetPixel(0, 0, Color.white);
        texture.Apply();
        _whiteSprite = Sprite.Create(texture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f));
        _whiteSprite.hideFlags = HideFlags.DontSave;
        return _whiteSprite;
    }

    private readonly struct CardGraphic
    {
        public readonly Image Source;
        public readonly SpriteRenderer Renderer;
        public readonly GraphicKind Kind;
        public readonly int CardIndex;

        public CardGraphic(Image source, SpriteRenderer renderer, GraphicKind kind, int cardIndex)
        {
            Source = source;
            Renderer = renderer;
            Kind = kind;
            CardIndex = cardIndex;
        }
    }

    private enum GraphicKind { Tray }

    private enum TruckPhase { Hidden, Entering, Opening, Parked, Closing, Leaving }
}
