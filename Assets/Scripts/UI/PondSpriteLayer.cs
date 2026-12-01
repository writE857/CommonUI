using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 玩法页的物件层：奶油板、鱼塘底图、鱼、暂存格，全部用 SpriteRenderer 渲染在世界空间。
///
/// 为什么脱离 Canvas：uGUI 的 Image 挂在 Canvas 下，任何一次尺寸或显隐变化都会触发整块
/// Canvas 的 batch 重建；物件层是玩法里变动最频繁的部分（每次摸鱼都要改显隐和层级）。
/// 鱼的运动由三维刚体计算，鱼身精灵和点击轮廓按画布尺寸投影。
///
/// 坐标怎么来：**不再自己算**。uGUI 里放三块空的 RectTransform（奶油板 / 鱼塘 / 暂存格行），
/// 这里读它们的世界矩形来摆 Sprite。换分辨率、换长宽比、加安全区，只要 uGUI 布局是对的，
/// 物件层就一定对得上——之前写死 1080×1920 + PPU 的算法在 19.5:9 手机上会整层放大并下沉。
/// </summary>
public sealed partial class PondSpriteLayer : MonoBehaviour
{
    private const float GrassRoadTop = 197f;
    private const float SandRoadTop = 81f;
    private const float SandStoneRingTop = 291f;
    private const float SandRedLineBottom = 152f;
    private const float SlotFishRatio = 0.885f;
    private static readonly Vector2 BasketFishRatio = new Vector2(0.78f, 0.62f);
    private const float BasketFishMinSizeRatio = 0.9f;
    private const float BasketFishOffset = 0.18f;
    private const float FishRevealDuration = 0.16f;
    private const float FishEntryDuration = 1.2f;
    private const float FishEntryRise = 26f;
    private const float FishOverlapMargin = 4f;

    /// <summary>目标覆盖率：36 条鱼的可见墨水量占池塘矩形（圆角折算后）的比例。</summary>
    private const float TargetInkCoverage = 0.58f;

    // Canvas 的 sortingOrder 是 100，鱼、暂存格和飞行层都在它下面。
    private const int SortPageBase = 0;
    private const int SortWood = 0;
    private const int SortBoard = 1;
    private const int SortPond = 2;
    private const int SortFish = 10;      // 10 ~ 45，底层到表层
    private const int SortSurfacedFish = SortFish + FishPondGame.VisibleFishPoolSize;
    private const int SortSlotBg = 60;    // 60 ~ 67
    private const int SortSlotFish = 70;  // 70 ~ 77
    private const int SortFlight = 90;

    private static readonly int FishSurfaceProperty = Shader.PropertyToID("_FishSurface");
    private static readonly int ToolRippleProperty = Shader.PropertyToID("_ToolRipple");
    private static Sprite _white;

    private SpriteRenderer _pageBase;
    private SpriteRenderer _wood;
    private SpriteRenderer _board;
    private SpriteRenderer _pond;

    private PondSceneView _sceneView;
    private bool _sandScene;
    private bool _hasBasketArt;
    private SpriteRenderer[] _fish;
    private Transform[] _fishRoots;
    private Vector3[] _fishVisualBaseScales;
    private PolygonCollider2D[] _fishColliders;
    private PondFishButton[] _fishButtons;
    private bool[] _fishPoolSlotUsed;
    private SpriteRenderer[] _slotBgs;
    private SpriteRenderer[] _slotFish;
    private SpriteRenderer _flyingFish;
    private MaterialPropertyBlock _fishSurfaceProperties;
    private MaterialPropertyBlock _toolWaterProperties;
    private PondOrderSpriteLayer _orderSprites;
    private readonly PondFishMotion _motion = new PondFishMotion();
    private readonly List<Vector2> _outline = new List<Vector2>();
    private readonly Bounds[] _fishBounds = new Bounds[FishPondGame.VisibleFishPoolSize];
    private readonly bool[] _fishCovered = new bool[FishPondGame.VisibleFishPoolSize];
    private readonly float[] _fishReveal = new float[FishPondGame.VisibleFishPoolSize];
    private readonly float[] _fishEntryProgress = new float[FishPondGame.VisibleFishPoolSize];
    private int[] _fishSlotById;
    private int[] _fishIdBySlot;
    private bool _fishOcclusionDirty;
    private bool _initializeFishOcclusion = true;
    private bool _fishRevealAnimating;
    private bool _fishEntryAnimating;
    private float _shuffleDive;
    private float _quakeJolt;
    private float _quakeLift;

    private RectTransform _boardRect;
    private RectTransform _pondRect;
    private RectTransform _slotsRect;

    private int _capacity = -1;
    private int _surfacedFishIndex = -1;
    private Vector2 _basketFishSize;
    private float _basketFishOffsetY;
    private float _fishSwimTime;
    private Vector2 _lastPageSize;
    private float _lastUnit;
    private Vector3 _pondCenter;

    /// <summary>点击某条鱼时回调索引，业务判定仍在 GameplayPageView。</summary>
    public Action<int> FishClicked;

    public int FishCount => _fish != null ? _fish.Length : 0;
    internal bool HasSceneArt => _sceneView != null && _sceneView.HasBackground;

    /// <summary>鱼塘底图的渲染器（自检用：核对它和 uGUI 锚点矩形是否重合）。</summary>
    public SpriteRenderer PondRenderer => _pond;

    /// <summary>1 设计像素对应多少世界单位。按页面宽度反推，不依赖 CanvasScaler 的具体配置。</summary>
    private float Unit
    {
        get
        {
            RectTransform page = PageRect;
            if (page == null || page.rect.width <= 0f) return 1f / UILayoutFactory.SpritePixelsPerUnit;
            return page.lossyScale.x * (page.rect.width / UILayoutFactory.RefWidth);
        }
    }

    /// <summary>页面根矩形（三块锚点的父级）。</summary>
    private RectTransform PageRect => _boardRect != null ? _boardRect.parent as RectTransform : null;

    /// <summary>1×1 白色精灵，用于纯色底板；尺寸一律靠 localScale 拉伸，和 PPU 无关。</summary>
    private static Sprite White
    {
        get
        {
            if (_white != null) return _white;
            var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            tex.SetPixel(0, 0, Color.white);
            tex.Apply();
            tex.hideFlags = HideFlags.DontSave;
            _white = Sprite.Create(tex, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f),
                UILayoutFactory.SpritePixelsPerUnit);
            _white.hideFlags = HideFlags.DontSave;
            return _white;
        }
    }

    /// <summary>按主题建出所有渲染器；位置在 Bind 之后由 Layout 决定。</summary>
    public void Build(UITheme theme)
    {
        transform.position = Vector3.zero;
        transform.rotation = Quaternion.identity;
        transform.localScale = Vector3.one;

        _wood = NewQuad("WoodBackdrop", PondPlayArt.Wood, Color.white, SortWood);
        _pageBase = NewQuad("PageBase", null, new Color(0.96f, 0.96f, 0.96f, 1f), SortPageBase);
        _board = NewQuad("Board", theme != null ? theme.boardSprite : null, Color.white, SortBoard);
        _pond = NewQuad("Pond", theme != null ? theme.pondSprite : null, Color.white, SortPond);
        BuildFish();
        BuildSlots(theme);
        _flyingFish = NewQuad("FlyingFish", null, Color.white, SortFlight);
        _flyingFish.enabled = false;
    }

    /// <summary>绑定 uGUI 里的三块锚点矩形，随后立刻按它们排一次。</summary>
    public void Bind(RectTransform board, RectTransform pond, RectTransform slots, OrderCardView[] orders = null)
    {
        // 三块锚点缺一不可：早期版本没有它们，Layout 会整体早退，Sprite 全部留在世界原点
        // 按 1 单位原始尺寸重叠——表现就是整屏发黑、只剩最上面一条鱼。宁可报错也不要静默画错。
        if (board == null || pond == null || slots == null)
        {
            Debug.LogError("[PondSpriteLayer] 锚点缺失（board=" + (board != null) +
                ", pond=" + (pond != null) + ", slots=" + (slots != null) +
                "），物件层未排版。请确认 GameplayPageView.EnsureLayout 已执行。");
            return;
        }

        _boardRect = board;
        _pondRect = pond;
        _slotsRect = slots;
        _orderSprites = new PondOrderSpriteLayer(transform, orders);
        Layout();
    }

    /// <summary>按锚点矩形重排整层（换分辨率、安全区变化时也会被 LateUpdate 调）。</summary>
    public void Layout()
    {
        if (_boardRect == null || _pondRect == null || _slotsRect == null) return;

        // 整层的根始终摆在原点，下面 fish / slot 才能用 localPosition（世界位置直接换算）。
        transform.position = Vector3.zero;
        transform.rotation = Quaternion.identity;
        transform.localScale = Vector3.one;

        RectTransform fullRect = PageRect != null && PageRect.parent != null
            ? PageRect.parent.parent as RectTransform : PageRect;
        if (fullRect == null) fullRect = PageRect;

        if (HasSceneArt)
        {
            LayoutScene(fullRect);
            LayoutScenePond(fullRect);
        }
        else
        {
            FitToRect(_pageBase, PageRect, false);
            FitToRect(_wood, fullRect, false);
            FitToRect(_board, _boardRect, true);
        }

        FitToRect(_pond, _pondRect, true);
        FitWaterSurface(_pondRect);
        LayoutFish();
        RefreshOrders();
        // 容量没变时 SetCapacity 会早退，这里强制重排格子位置。
        PlaceSlots(_capacity > 0 ? _capacity : 0);

        _lastPageSize = PageRect != null ? PageRect.rect.size : Vector2.zero;
        _lastUnit = Unit;
    }

    /// <summary>
    /// 按模式切换场景底图：经典=草地（自带坑），每日挑战=沙滩（叠石头坑圈）。
    /// </summary>
    public void ApplySceneMode(GameMode mode)
    {
        bool sand = mode == GameMode.Daily;
        if (_sceneView == null || _sandScene != sand)
        {
            if (_sceneView != null)
            {
                _sceneView.gameObject.SetActive(false);
                if (Application.isPlaying) Destroy(_sceneView.gameObject);
                else DestroyImmediate(_sceneView.gameObject);
            }

            string path = sand ? "PondPlay/DailyPond" : "PondPlay/ClassicPond";
            GameObject prefab = Resources.Load<GameObject>(path);
            _sceneView = null;
            if (prefab != null && prefab.TryGetComponent(out PondSceneView _))
            {
                GameObject instance = Instantiate(prefab, transform, false);
                instance.name = prefab.name;
                _sceneView = instance.GetComponent<PondSceneView>();
            }
            else
            {
                Debug.LogError("[PondSpriteLayer] 鱼塘场景预制体缺失或未绑定 PondSceneView：" + path);
            }
            _sandScene = sand;
        }

        bool useFallback = !HasSceneArt;
        bool hasWood = PondPlayArt.Wood != null;
        _pageBase.enabled = useFallback && !hasWood;
        _wood.enabled = useFallback && hasWood;
        _board.enabled = useFallback && !hasWood;
        _pond.enabled = useFallback;
        Layout();
    }

    private void LayoutScene(RectTransform fullRect)
    {
        FitToRect(_sceneView.Background, fullRect, false);
        float width = fullRect.rect.width * fullRect.lossyScale.x;
        float height = fullRect.rect.height * fullRect.lossyScale.y;
        Vector3 center = fullRect.TransformPoint(fullRect.rect.center);
        float top = center.y + height * 0.5f;
        float bottom = center.y - height * 0.5f;
        FitSceneStrip(_sceneView.Road, center.x, top - (_sandScene ? SandRoadTop : GrassRoadTop) * Unit, width, true);
        FitSceneStrip(_sceneView.StoneRing, center.x, top - SandStoneRingTop * Unit, width, true);
        FitSceneStrip(_sceneView.RedLine, center.x, bottom + SandRedLineBottom * Unit, width, false);
    }

    /// <summary>
    /// 把水体 Quad 对齐到池塘区域。
    /// 经典：池图是 1195×1195 的方图，必须 1:1 等比缩放（不能拉成椭圆），边长不小于 11 个世界单位。
    /// 每日挑战：没有池图，水是叠在沙滩上的"退潮后的海"——横向铺满整页，
    /// 纵向从石头圈上方（留出退潮泡沫带）一直铺到页面底边，
    /// 水线位置和泡沫痕由深度图的 alpha 决定。
    /// </summary>
    private void FitWaterSurface(RectTransform rect)
    {
        MeshRenderer water = _sceneView != null ? _sceneView.WaterSurface : null;
        if (water == null || rect == null) return;

        Vector3 pos = water.transform.position;

        if (_sandScene)
        {
            RectTransform page = PageRect;
            if (page == null) return;
            Vector2 pageSize = Vector2.Scale(page.rect.size, page.lossyScale);
            Vector3 pageCenter = page.TransformPoint(page.rect.center);

            float pageTop = pageCenter.y + pageSize.y * 0.5f;
            float pageBottom = pageCenter.y - pageSize.y * 0.5f;
            float waterTop = pageTop - GameplayMetrics.SandWaterTop * Unit;
            float height = Mathf.Max(0.01f, waterTop - pageBottom);

            water.transform.localRotation = Quaternion.identity;
            water.transform.position = new Vector3(pageCenter.x, waterTop - height * 0.5f, pos.z);
            water.transform.localScale = new Vector3(pageSize.x, height, 1f);
            return;
        }

        Vector2 size = Vector2.Scale(rect.rect.size, rect.lossyScale);
        Vector3 center = rect.TransformPoint(rect.rect.center);
        water.transform.position = new Vector3(center.x, center.y, pos.z);
        // 内置 Quad 是 1×1；取长边并保底 11，保证池图是正方形且铺满横向。
        float side = Mathf.Max(11f, Mathf.Max(size.x, size.y));
        water.transform.localScale = new Vector3(side, side, 1f);
    }

    private static void FitSceneStrip(SpriteRenderer renderer, float x, float edge, float width, bool fromTop)
    {
        if (renderer == null || !renderer.enabled || renderer.sprite == null) return;
        Vector2 pixels = renderer.sprite.rect.size;
        float height = width * pixels.y / pixels.x;
        renderer.transform.position = new Vector3(x, edge + (fromTop ? -height : height) * 0.5f, 0f);
        FitSimple(renderer, renderer.sprite, width, height);
    }

    private void LayoutScenePond(RectTransform fullRect)
    {
        float top = _sandScene ? GameplayMetrics.SandPondTop : fullRect.rect.height * GameplayMetrics.GrassPondTop;
        float bottom = _sandScene ? GameplayMetrics.SandPondBottom
            : fullRect.rect.height * (1f - GameplayMetrics.GrassPondBottom);
        Vector2 min = _pondRect.offsetMin;
        Vector2 max = _pondRect.offsetMax;
        min.y = bottom;
        max.y = UILayoutFactory.HudHeight - Mathf.Max(top, UILayoutFactory.HudHeight + GameplayMetrics.PondTop);
        _pondRect.offsetMin = min;
        _pondRect.offsetMax = max;
    }

    private void BuildFish()
    {
        int count = FishPondGame.VisibleFishPoolSize;
        Material surfaceMaterial = Resources.Load<Material>("PondPlay/FishSurface");
        if (surfaceMaterial != null) _fishSurfaceProperties = new MaterialPropertyBlock();
        _fish = new SpriteRenderer[count];
        _fishRoots = new Transform[count];
        _fishVisualBaseScales = new Vector3[count];
        _fishColliders = new PolygonCollider2D[count];
        _fishButtons = new PondFishButton[count];
        _fishPoolSlotUsed = new bool[count];
        _fishSlotById = new int[FishPondGame.PondFishCount];
        _fishIdBySlot = new int[count];
        for (int i = 0; i < _fishSlotById.Length; i++) _fishSlotById[i] = -1;
        for (int i = 0; i < _fishIdBySlot.Length; i++) _fishIdBySlot[i] = -1;

        for (int i = 0; i < count; i++)
        {
            // 根节点跟随鱼在池里的位置和朝向，子级只做小幅摆动。
            var fishRoot = new GameObject("Fish_" + i);
            fishRoot.transform.SetParent(transform, false);
            fishRoot.SetActive(false);

            var collider = fishRoot.AddComponent<PolygonCollider2D>();
            var button = fishRoot.AddComponent<PondFishButton>();
            button.Index = i;
            button.Clicked = OnFishClicked;

            var visual = new GameObject("Visual");
            visual.transform.SetParent(fishRoot.transform, false);
            var sr = visual.AddComponent<SpriteRenderer>();
            if (surfaceMaterial != null) sr.sharedMaterial = surfaceMaterial;
            sr.sprite = White;
            sr.color = Color.white;
            sr.sortingOrder = SortFish + _motion.DrawRank(i);
            _fishVisualBaseScales[i] = Vector3.one;

            UpdateFishOutline(collider, sr.sprite, 1f);
            _motion.SetShape(i, sr.sprite);
            _fishRoots[i] = fishRoot.transform;
            _fish[i] = sr;
            _fishColliders[i] = collider;
            _fishButtons[i] = button;
        }
    }

    private void BuildSlots(UITheme theme)
    {
        int max = FishPondGame.MaxCapacity;
        _slotBgs = new SpriteRenderer[max];
        _slotFish = new SpriteRenderer[max];
        Sprite basket = theme != null ? theme.sceneBasket : null;
        _hasBasketArt = basket != null;
        Sprite slot = basket != null ? basket : PondPlayArt.Dish != null ? PondPlayArt.Dish : theme != null ? theme.slotSprite : null;

        for (int i = 0; i < max; i++)
        {
            SpriteRenderer bg = NewQuad("Slot_" + i, slot, Color.white, SortSlotBg + i);
            bg.gameObject.SetActive(false);
            _slotBgs[i] = bg;

            SpriteRenderer fish = NewQuad("SlotFish_" + i, null, Color.white, SortSlotFish + i);
            fish.gameObject.SetActive(false);
            _slotFish[i] = fish;
        }
    }

    /// <summary>
    /// 按本局实际抽到的八种鱼反算整池倍率。
    /// 池子里同时只有 36 条，八种虾米和八种大鱼的可见面积能差四五倍，
    /// 固定倍率必然一局空荡荡、一局挤爆；这里按「目标覆盖面积 ÷ 本局平均面积」定倍率。
    /// </summary>
    public void CalibrateDensity(IList<Sprite> species)
    {
        if (_pondRect == null || PageRect == null)
        {
            PondGrid.ResetRoundDensity();
            return;
        }
        if (species == null || species.Count == 0)
        {
            PondGrid.ResetRoundDensity();
            LayoutFish();
            return;
        }

        float sum = 0f;
        for (int i = 0; i < species.Count; i++) sum += PondGrid.RawAreaOf(species[i]);
        float average = sum / species.Count;

        // 池塘矩形按设计像素算（和鱼类尺寸表同一把尺子），圆角水面打八五折。
        float u = Unit;
        var size = new Vector2(_pondRect.rect.width * _pondRect.lossyScale.x,
            _pondRect.rect.height * _pondRect.lossyScale.y) / u;
        float target = size.x * size.y * 0.85f * TargetInkCoverage;
        float total = average * FishPondGame.VisibleFishPoolSize;
        PondGrid.SetRoundDensity(Mathf.Sqrt(target / Mathf.Max(1f, total)));
        LayoutFish();
    }

    /// <summary>把鱼塘边界和刚体位置映射到画布。</summary>
    private void LayoutFish()
    {
        if (_fish == null || _pondRect == null) return;
        if (_cruiseSlot >= 0) PauseFishCruise();

        float u = Unit;
        _pondCenter = _pondRect.TransformPoint(_pondRect.rect.center);

        Vector2 size = new Vector2(_pondRect.rect.width * _pondRect.lossyScale.x,
            _pondRect.rect.height * _pondRect.lossyScale.y) / u;
        _motion.Layout(size);

        for (int i = 0; i < _fish.Length; i++)
        {
            SpriteRenderer sr = _fish[i];
            if (sr == null) continue;

            PlaceFish(i, u);
            float fit = FitFish(sr, sr.sprite, _motion.SizeScale(i), i);
            // 换分辨率会重排尺寸，点击轮廓要和鱼身一起缩放。
            UpdateFishOutline(_fishColliders[i], sr.sprite, fit);
        }
        _fishOcclusionDirty = true;
    }

    public bool Shake(Vector2 strength)
    {
        if (_fish == null || !_motion.Shake(strength)) return false;
        PauseFishCruise(3.2f);
        return true;
    }

    internal void SetSurfacedFish(int index)
    {
        if (_surfacedFishIndex == index) return;
        _surfacedFishIndex = index;
        _fishOcclusionDirty = true;
    }

    internal void SurfaceFish(int index, Sprite sprite)
    {
        if (_fishSlotById == null || index < 0 || index >= _fishSlotById.Length || sprite == null) return;
        SetSurfacedFish(index);
        if (_fishSlotById[index] < 0 && Array.IndexOf(_fishIdBySlot, -1) < 0)
        {
            // 目标在后备鱼群时，先让最底层的一条鱼腾出画面位置。
            int deepest = 0;
            for (int slot = 1; slot < _fishIdBySlot.Length; slot++)
                if (_motion.DrawRank(slot) < _motion.DrawRank(deepest)) deepest = slot;
            ReleaseFishSlot(_fishIdBySlot[deepest], deepest);
        }

        SetFish(index, sprite, true);
        int targetSlot = _fishSlotById[index];
        if (targetSlot < 0) return;
        _fishEntryProgress[targetSlot] = 1f;
        _fishButtons[targetSlot].enabled = true;
        PlaceFish(targetSlot, Unit);
    }

    internal IEnumerator AnimateShuffle(Action updateFish)
    {
        const float duration = 0.62f;
        const float turn = 0.44f;
        bool swapped = false;
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            float t = elapsed / duration;
            if (!swapped && t >= turn)
            {
                _shuffleDive = 1f;
                updateFish();
                swapped = true;
            }
            else
            {
                _shuffleDive = t < turn ? Mathf.SmoothStep(0f, 1f, t / turn)
                    : 1f - Mathf.SmoothStep(0f, 1f, (t - turn) / (1f - turn));
            }
            SetToolRipple(_pondCenter, t, 0.62f);
            yield return null;
        }
        if (!swapped) updateFish();
        ResetToolTransition();
    }

    internal IEnumerator AnimateQuake()
    {
        const float duration = 0.58f;
        int slot = _surfacedFishIndex < 0 ? -1 : _fishSlotById[_surfacedFishIndex];
        Vector3 epicenter = slot >= 0 ? _fishRoots[slot].position : _pondCenter;
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            float t = elapsed / duration;
            float decay = 1f - t;
            _quakeJolt = Mathf.Sin(t * 9f * Mathf.PI) * decay * decay;
            _quakeLift = Mathf.Sin(Mathf.PI * Mathf.Clamp01((t - 0.08f) / 0.8f));
            SetToolRipple(epicenter, t, 0.95f);
            yield return null;
        }
        ResetToolTransition();
    }

    private void SetToolRipple(Vector3 origin, float progress, float strength)
    {
        MeshRenderer water = _sceneView != null ? _sceneView.WaterSurface : null;
        if (water == null || water.sharedMaterial == null || !water.sharedMaterial.HasProperty(ToolRippleProperty))
            return;

        if (_toolWaterProperties == null) _toolWaterProperties = new MaterialPropertyBlock();
        Vector3 local = water.transform.InverseTransformPoint(origin);
        water.GetPropertyBlock(_toolWaterProperties);
        _toolWaterProperties.SetVector(ToolRippleProperty, new Vector4(local.x + .5f, local.y + .5f, progress, strength));
        water.SetPropertyBlock(_toolWaterProperties);
    }

    private void ResetToolTransition()
    {
        _shuffleDive = _quakeJolt = _quakeLift = 0f;
        _fishOcclusionDirty = true;
        if (_toolWaterProperties != null) SetToolRipple(_pondCenter, 0f, 0f);
    }

    public void RefreshOrders() => _orderSprites?.Apply();

    internal bool IsOrderArriving(int slot) => _orderSprites?.IsArriving(slot) == true;

    internal void SetOrder(int slot, PondOrder order, Sprite sprite, int filled, int need) =>
        _orderSprites?.SetOrder(slot, order, sprite, filled, need);

    internal void SettleInitialFish()
    {
        _motion.SettleInitial();
        _fishOcclusionDirty = true;
        AdvanceMotion(0f);
    }

    public void AdvanceMotion(float elapsedSeconds)
    {
        _fishSwimTime += Mathf.Max(0f, elapsedSeconds);
        AdvanceFishSwim(Unit);
        bool moved = _motion.Advance(elapsedSeconds);
        AdvanceFishCruise(elapsedSeconds, moved);
        bool ordersMoved = _orderSprites != null && _orderSprites.Advance(elapsedSeconds);
        bool updateOcclusion = moved || _fishOcclusionDirty;
        if (!updateOcclusion && !_fishRevealAnimating && !_fishEntryAnimating && _shuffleDive <= 0f)
        {
            if (ordersMoved) _orderSprites.Apply();
            return;
        }

        float unit = Unit;
        if (updateOcclusion || _shuffleDive > 0f)
        {
            for (int i = 0; i < _fish.Length; i++)
                if (IsFishVisible(_fish[i])) PlaceFish(i, unit);
            if (updateOcclusion) UpdateFishOcclusion(unit);
        }

        bool snap = _initializeFishOcclusion;
        _initializeFishOcclusion = false;
        if (_fishEntryAnimating)
        {
            _fishEntryAnimating = false;
            for (int i = 0; i < _fish.Length; i++)
            {
                if (!IsFishVisible(_fish[i]) || _fishEntryProgress[i] >= 1f) continue;
                _fishEntryProgress[i] = Mathf.MoveTowards(_fishEntryProgress[i], 1f,
                    elapsedSeconds / FishEntryDuration);
                _fishEntryAnimating |= _fishEntryProgress[i] < 1f;
                if (_fishEntryProgress[i] >= 1f)
                    _fishButtons[i].enabled = true;
                PlaceFish(i, unit);
            }
        }

        if (_fishRevealAnimating)
        {
            _fishRevealAnimating = false;
            for (int i = 0; i < _fish.Length; i++)
            {
                if (!IsFishVisible(_fish[i])) continue;
                float target = _fishCovered[i] ? 0f : 1f;
                if (_fishReveal[i] == target) continue;
                _fishReveal[i] = snap ? target :
                    Mathf.MoveTowards(_fishReveal[i], target, elapsedSeconds / FishRevealDuration);
                _fishRevealAnimating |= _fishReveal[i] != target;
                PlaceFish(i, unit);
            }
        }

        if (ordersMoved) _orderSprites.Apply();
    }

    public void AdvanceOrderAnimations(float elapsedSeconds)
    {
        if (_orderSprites != null && _orderSprites.Advance(elapsedSeconds)) _orderSprites.Apply();
    }

    private void UpdateFishOcclusion(float unit)
    {
        _fishOcclusionDirty = false;
        // 点击和遮挡共用鱼身轮廓。先同步这一帧的摆动，再判断前面的鱼压住了谁。
        Physics2D.SyncTransforms();
        for (int i = 0; i < _fish.Length; i++)
            if (IsFishVisible(_fish[i])) _fishBounds[i] = _fishColliders[i].bounds;

        for (int i = 0; i < _fish.Length; i++)
        {
            if (!IsFishVisible(_fish[i])) continue;
            bool covered = false;
            if (_fishIdBySlot[i] != _surfacedFishIndex)
            {
                for (int j = 0; j < _fish.Length; j++)
                {
                    if (!IsFishVisible(_fish[j]) || _fish[j].sortingOrder <= _fish[i].sortingOrder ||
                        !OverlapsInPond(_fishBounds[i], _fishBounds[j])) continue;

                    ColliderDistance2D overlap = _fishColliders[i].Distance(_fishColliders[j]);
                    // 擦过鱼鳍边缘时不反复切换水深。
                    float threshold = (_fishCovered[i] ? 0.75f : FishOverlapMargin) * unit;
                    if (!overlap.isOverlapped || overlap.distance >= -threshold) continue;
                    covered = true;
                    break;
                }
            }

            _fishCovered[i] = covered;
            _fishRevealAnimating |= _fishReveal[i] != (covered ? 0f : 1f);
        }
    }

    private static bool IsFishVisible(SpriteRenderer fish)
    {
        return fish.enabled && fish.gameObject.activeInHierarchy;
    }

    private static bool OverlapsInPond(Bounds first, Bounds second)
    {
        // Z 只负责绘制和点击排序，遮挡按鱼塘平面的 X / Y 判断。
        return Mathf.Abs(first.center.x - second.center.x) < first.extents.x + second.extents.x &&
               Mathf.Abs(first.center.y - second.center.y) < first.extents.y + second.extents.y;
    }

    private void PlaceFish(int index, float unit)
    {
        SpriteRenderer fish = _fish[index];
        bool surfaced = _fishIdBySlot[index] == _surfacedFishIndex;
        fish.sortingOrder = surfaced ? SortSurfacedFish : SortFish + _motion.DrawRank(index);
        float reveal = surfaced ? 1f : Mathf.SmoothStep(0f, 1f, _fishReveal[index]);
        float entryReveal = Mathf.SmoothStep(0f, 1f, _fishEntryProgress[index]);
        Color color = Color.Lerp(new Color(0.78f, 0.90f, 1f, 0.92f), Color.white, reveal);
        color.a *= entryReveal * (1f - _shuffleDive);
        fish.color = color;
        Vector2 point = (Vector2)_pondCenter + _motion.Position(index) * unit;
        point.y -= FishEntryRise * unit * (1f - entryReveal);
        float depth = -(fish.sortingOrder - SortFish) * 0.001f;
        _fishRoots[index].transform.SetLocalPositionAndRotation(new Vector3(point.x, point.y, depth),
            Quaternion.Euler(0f, 0f, _motion.Rotation(index)));
        ApplyFishSwimPose(index, unit);
    }

    private void AdvanceFishSwim(float unit)
    {
        if (_fish == null) return;
        for (int i = 0; i < _fish.Length; i++)
        {
            if (!IsFishVisible(_fish[i])) continue;
            ApplyFishSwimPose(i, unit);
        }
    }

    private void ApplyFishSwimPose(int index, float unit)
    {
        // 各鱼错开周期，轻微漂移、摆身和缩放形成连续游动感。
        float phase = _fishSwimTime * (Mathf.PI * 2f / (1.8f + (index % 5) * 0.14f)) + index * 1.73f;
        Transform visual = _fish[index].transform;
        Vector3 swim = new Vector3(
            Mathf.Sin(phase) * 1.5f * unit,
            Mathf.Sin(phase * 0.72f + 0.6f) * 2.2f * unit,
            0f);
        float lift = _fishIdBySlot[index] == _surfacedFishIndex ? _quakeLift : 0f;
        float lean = Mathf.Sin(phase + 0.8f) * 2.2f + _shuffleDive * 22f + _quakeJolt * 5f;
        if (_shuffleDive > 0f || _quakeJolt != 0f || lift > 0f)
        {
            Transform root = _fishRoots[index];
            Vector2 relative = root.position - _pondCenter;
            Vector2 turn = new Vector2(relative.y, -relative.x);
            Vector2 offset = (turn * 0.14f - relative * 0.16f + Vector2.down * (28f * unit)) * _shuffleDive
                + new Vector2(9f * _quakeJolt, 24f * lift) * unit;
            swim += Quaternion.Inverse(root.localRotation) * (Vector3)offset;
        }

        visual.localPosition = swim;
        visual.localRotation = Quaternion.Euler(0f, 0f, lean);
        float swell = 1f - 0.18f * _shuffleDive + 0.16f * lift;
        visual.localScale = Vector3.Scale(_fishVisualBaseScales[index],
            new Vector3(swell + Mathf.Sin(phase * 1.35f) * (index == _cruiseSlot ? 0.038f : 0.018f), swell, 1f));
    }

    /// <summary>
    /// 按鱼种表里的目标面积缩放鱼身可见内容，使不同留白和分辨率的素材维持相对体型。
    /// </summary>
    private float FitFish(SpriteRenderer renderer, Sprite sprite, float sizeScale, int index)
    {
        if (renderer == null) return 1f;
        if (sprite != null) renderer.sprite = sprite;
        if (renderer.sprite == null) return 1f;
        float scale = PondGrid.FishScaleToSize(renderer.sprite, Unit * sizeScale);
        renderer.transform.localScale = new Vector3(scale, scale, 1f);
        _fishVisualBaseScales[index] = renderer.transform.localScale;
        return scale;
    }

    /// <summary>把精灵内容等比塞进 box（世界尺寸），用于暂存格 / 飞行中的鱼。</summary>
    private static void FitFishToBox(SpriteRenderer renderer, Sprite sprite, Vector2 box, float minSizeRatio)
    {
        if (renderer == null) return;
        if (sprite != null) renderer.sprite = sprite;
        if (renderer.sprite == null) return;
        float scale = PondGrid.FishScaleToFit(renderer.sprite, box, minSizeRatio);
        renderer.transform.localScale = new Vector3(scale, scale, 1f);
    }

    private float SlotFishMinSizeRatio => _hasBasketArt ? BasketFishMinSizeRatio : 0.7f;

    /// <summary>按当前容量重排暂存格：可见格子整体居中，和 uGUI 时期的 HorizontalLayoutGroup 表现一致。</summary>
    public void SetCapacity(int capacity)
    {
        if (_slotBgs == null) return;
        capacity = Mathf.Clamp(capacity, 0, _slotBgs.Length);
        // Render 每次都会调进来，容量没变就不用反复 SetActive 重排。
        if (_capacity == capacity) return;
        PlaceSlots(capacity);
    }

    private void PlaceSlots(int capacity)
    {
        if (_slotBgs == null || _slotsRect == null) return;
        _capacity = capacity;

        float u = Unit;
        Vector2 available = Vector2.Scale(_slotsRect.rect.size, _slotsRect.lossyScale);
        float preferredHeight = _hasBasketArt
            ? GameplayMetrics.SlotWidth * _slotBgs[0].sprite.rect.height / _slotBgs[0].sprite.rect.width
            : 72f;
        Vector2 preferred = new Vector2(GameplayMetrics.SlotWidth, preferredHeight) * u;
        int visibleSlots = _hasBasketArt ? _slotBgs.Length : capacity;
        int gaps = Mathf.Max(0, visibleSlots - 1);
        float preferredGap = GameplayMetrics.SlotGap * u;
        float preferredWidth = Mathf.Max(1, visibleSlots) * preferred.x + gaps * preferredGap;
        float rowScale = Mathf.Clamp01(Mathf.Min(available.x / preferredWidth, available.y / preferred.y));
        Vector2 slotSize = preferred * rowScale;
        _basketFishSize = _hasBasketArt ? Vector2.Scale(slotSize, BasketFishRatio) : slotSize * SlotFishRatio;
        _basketFishOffsetY = _hasBasketArt ? slotSize.y * BasketFishOffset : 0f;
        float slotWidth = slotSize.x;
        float gap = preferredGap * rowScale;
        float totalW = visibleSlots * slotWidth + gaps * gap;
        float firstX = -totalW * 0.5f + slotWidth * 0.5f;

        Vector3 center = _slotsRect.TransformPoint(_slotsRect.rect.center);

        for (int i = 0; i < _slotBgs.Length; i++)
        {
            bool usable = i < capacity;
            _slotBgs[i].gameObject.SetActive(i < visibleSlots);
            if (!usable) _slotFish[i].gameObject.SetActive(false);
            if (i >= visibleSlots) continue;

            float x = center.x + firstX + i * (slotWidth + gap);
            _slotBgs[i].transform.localPosition = new Vector3(x, center.y, 0f);
            _slotBgs[i].color = usable ? Color.white : new Color(0.64f, 0.64f, 0.64f, 1f);
            FitSimple(_slotBgs[i], _slotBgs[i].sprite, slotSize.x, slotSize.y);

            // 鱼要压在底板之上，同时比底板更靠近相机，避免点击穿透到底板。
            // 显隐不在这里改：装了鱼没有由 Render 决定，重排时只更新位置和尺寸。
            _slotFish[i].transform.position = BasketPosition(i);
            FitFishToBox(_slotFish[i], _slotFish[i].sprite, _basketFishSize, SlotFishMinSizeRatio);
        }
    }

    /// <summary>更新鱼的显隐和鱼种。</summary>
    public void SetFish(int index, Sprite sprite, bool visible)
    {
        if (_fish == null || _fishSlotById == null || index < 0 || index >= _fishSlotById.Length) return;
        int slot = _fishSlotById[index];
        if (!visible)
        {
            if (slot >= 0) ReleaseFishSlot(index, slot);
            return;
        }

        bool newSlot = slot < 0;
        if (newSlot) slot = AcquireFishSlot(index);
        if (slot < 0) return;

        bool enterAtBottom = false;
        if (newSlot)
        {
            enterAtBottom = _fishPoolSlotUsed[slot];
            _fishPoolSlotUsed[slot] = true;
            _fishEntryProgress[slot] = enterAtBottom ? 0f : 1f;
            _fishEntryAnimating |= enterAtBottom;
        }

        SpriteRenderer sr = _fish[slot];
        if (sr == null) return;
        if (!sr.gameObject.activeSelf) sr.gameObject.SetActive(true);
        sr.enabled = true;
        _fishColliders[slot].enabled = true;
        PondFishButton button = _fishButtons[slot];
        button.Index = index;
        button.enabled = _fishEntryProgress[slot] >= 1f;

        float u = Unit;
        bool changedSprite = sprite != null && sr.sprite != sprite;
        if (changedSprite)
        {
            if (slot == _cruiseSlot) PauseFishCruise();
            sr.sprite = sprite;
            float fit = FitFish(sr, sprite, _motion.SizeScale(slot), slot);
            UpdateFishOutline(_fishColliders[slot], sprite, fit);
            _motion.SetShape(slot, sprite);
            _fishOcclusionDirty = true;
        }

        if (newSlot || changedSprite) ConfigureFishSurface(sr, index);
        _fishRoots[slot].gameObject.SetActive(true);
        _motion.SetFish(slot, true, transform, enterAtBottom);
        PlaceFish(slot, u);
    }

    private void ConfigureFishSurface(SpriteRenderer fish, int fishId)
    {
        if (_fishSurfaceProperties == null) return;

        Sprite sprite = fish.sprite;
        Vector2 size = PondGrid.FishContentSize(sprite);
        float phase = Mathf.Repeat(fishId * 0.618034f + 0.37f, 1f);
        // Only standalone, full-texture sprites can sample beyond the silhouette safely.
        Texture2D texture = sprite.texture;
        bool canSampleOutside = !sprite.packed && sprite.rect == new Rect(0f, 0f, texture.width, texture.height);
        fish.GetPropertyBlock(_fishSurfaceProperties);
        _fishSurfaceProperties.SetVector(FishSurfaceProperty,
            new Vector4(Mathf.Max(size.x, size.y), phase, canSampleOutside ? 1f : 0f, 0f));
        fish.SetPropertyBlock(_fishSurfaceProperties);
    }

    private int AcquireFishSlot(int fishId)
    {
        for (int slot = 0; slot < _fishIdBySlot.Length; slot++)
        {
            if (_fishIdBySlot[slot] >= 0) continue;
            _fishSlotById[fishId] = slot;
            _fishIdBySlot[slot] = fishId;
            _fishOcclusionDirty = true;
            return slot;
        }
        return -1;
    }

    private void ReleaseFishSlot(int fishId, int slot)
    {
        if (slot == _cruiseSlot) PauseFishCruise();
        _motion.SetFish(slot, false, transform);
        _fishRoots[slot].gameObject.SetActive(false);
        _fishSlotById[fishId] = -1;
        _fishIdBySlot[slot] = -1;
        if (_surfacedFishIndex == fishId) _surfacedFishIndex = -1;
        _fishCovered[slot] = false;
        _fishReveal[slot] = 0f;
        _fishEntryProgress[slot] = 1f;
        _fishOcclusionDirty = true;
    }

    /// <summary>
    /// 点击 / 遮挡轮廓。鱼身缩放后必须同步缩轮廓，否则会点到大半格空气。
    /// 这些鱼精灵没有烘焙物理轮廓，退回「不透明内容」的外接框。
    /// </summary>
    private void UpdateFishOutline(PolygonCollider2D collider, Sprite sprite, float scale)
    {
        int paths = sprite.GetPhysicsShapeCount();
        collider.pathCount = Mathf.Max(1, paths);
        if (paths == 0)
        {
            Vector2 half = PondGrid.FishContentSize(sprite) * (0.5f * scale);
            collider.SetPath(0, new[]
            {
                new Vector2(-half.x, -half.y), new Vector2(half.x, -half.y),
                new Vector2(half.x, half.y), new Vector2(-half.x, half.y)
            });
            return;
        }
        for (int i = 0; i < paths; i++)
        {
            sprite.GetPhysicsShape(i, _outline);
            for (int point = 0; point < _outline.Count; point++)
                _outline[point] *= scale;
            collider.SetPath(i, _outline);
        }
    }

    /// <summary>取对象池中某个可见鱼槽的 Transform。</summary>
    public Transform FishTransform(int index)
    {
        if (_fish == null || index < 0 || index >= _fish.Length) return null;
        return _fishRoots[index];
    }

    public int VisibleFishIdAt(int slot)
    {
        return _fishIdBySlot != null && slot >= 0 && slot < _fishIdBySlot.Length
            ? _fishIdBySlot[slot] : -1;
    }

    /// <summary>更新暂存格里的一条鱼。</summary>
    public void SetBasketFish(int index, Sprite sprite, bool visible)
    {
        if (_slotFish == null || index < 0 || index >= _slotFish.Length) return;
        SpriteRenderer sr = _slotFish[index];
        if (sr == null) return;

        sr.gameObject.SetActive(visible);
        if (!visible) return;
        sr.enabled = true;
        sr.transform.position = BasketPosition(index);

        if (sprite != null)
        {
            FitFishToBox(sr, sprite, _basketFishSize, SlotFishMinSizeRatio);
        }
    }

    internal IEnumerator FlyTransfer(PondTransfer transfer, Sprite sprite, RectTransform orderTarget)
    {
        bool fromBasket = transfer.type == PondTransferKind.BasketToOrder;
        bool intoBasket = transfer.type == PondTransferKind.PondToBasket;
        int fishSlot = fromBasket ? -1 : _fishSlotById[transfer.sourceIndex];
        if (!fromBasket && fishSlot < 0) yield break;
        SpriteRenderer source = fromBasket ? _slotFish[transfer.sourceIndex] : _fish[fishSlot];
        Vector3 from = source.transform.position;
        Quaternion rotation = source.transform.rotation;
        Vector2 size = Vector2.Scale(PondGrid.FishContentSize(source.sprite), source.transform.lossyScale);
        Color startColor = source.color;
        source.enabled = false;
        if (!fromBasket)
        {
            _fishColliders[fishSlot].enabled = false;
            _motion.SetFish(fishSlot, false, transform);
            _fishOcclusionDirty = true;
        }
        if (sprite == null || (!intoBasket && orderTarget == null))
        {
            if (!fromBasket) ReleaseFishSlot(transfer.sourceIndex, fishSlot);
            yield break;
        }

        _flyingFish.enabled = true;
        float duration = fromBasket ? 0.19f : 0.29f;
        for (float elapsed = 0f; ; elapsed += Time.unscaledDeltaTime)
        {
            float time = Mathf.Clamp01(elapsed / duration);
            float travel = UIAnimation.OutCubic(time);
            Vector3 target = intoBasket ? BasketPosition(transfer.targetIndex) : orderTarget.TransformPoint(orderTarget.rect.center);
            Vector3 position = Vector3.Lerp(from, target, travel);
            position.x += Mathf.Sin(Mathf.PI * time) * 45f * Unit * (target.x < from.x ? -1f : 1f);
            position.z = -0.08f;
            _flyingFish.transform.SetPositionAndRotation(position, Quaternion.Slerp(rotation, Quaternion.identity, travel));
            _flyingFish.color = Color.Lerp(startColor, Color.white, travel);

            Vector2 targetSize = intoBasket
                ? BasketFishSize(sprite)
                : OrderFlightFishSize(orderTarget, sprite);
            Vector2 flightSize = Vector2.Lerp(size, targetSize, travel) * (1f + 0.13f * Mathf.Sin(Mathf.PI * time));
            FitFishToBox(_flyingFish, sprite, flightSize, 1f);
            if (time >= 1f) break;
            yield return null;
        }
        StopTransfer();
        if (!fromBasket) ReleaseFishSlot(transfer.sourceIndex, fishSlot);
    }

    internal IEnumerator SlideBasket(int removedIndex, int remaining)
    {
        if (removedIndex >= remaining) yield break;
        const float duration = 0.11f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            float progress = UIAnimation.OutCubic(elapsed / duration);
            for (int i = removedIndex; i < remaining; i++)
                _slotFish[i + 1].transform.position = Vector3.Lerp(BasketPosition(i + 1), BasketPosition(i), progress);
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    internal void StopTransfer()
    {
        if (_flyingFish == null) return;
        _flyingFish.enabled = false;
        _flyingFish.sprite = null;
    }

    private static Vector2 OrderFlightFishSize(RectTransform target, Sprite sprite)
    {
        Vector2 box = Vector2.Scale(target.rect.size, target.lossyScale);
        return PondGrid.FishContentSize(sprite) * PondGrid.FishScaleToFit(sprite, box);
    }

    private Vector3 BasketPosition(int index) =>
        _slotBgs[index].transform.position + new Vector3(0f, _basketFishOffsetY, -0.001f);

    private Vector2 BasketFishSize(Sprite sprite)
    {
        return PondGrid.FishContentSize(sprite) * PondGrid.FishScaleToFit(sprite, _basketFishSize, SlotFishMinSizeRatio);
    }

    /// <summary>开局清场：所有鱼和暂存鱼先隐藏，等 Render 重新铺。</summary>
    public void HideAllFish()
    {
        StopTransfer();
        ResetToolTransition();
        PauseFishCruise();
        _surfacedFishIndex = -1;
        _initializeFishOcclusion = true;
        _fishRevealAnimating = false;
        _fishEntryAnimating = false;
        Array.Clear(_fishCovered, 0, _fishCovered.Length);
        Array.Clear(_fishReveal, 0, _fishReveal.Length);
        Array.Clear(_fishEntryProgress, 0, _fishEntryProgress.Length);
        if (_fishSlotById != null)
            for (int i = 0; i < _fishSlotById.Length; i++) _fishSlotById[i] = -1;
        if (_fishIdBySlot != null)
            for (int i = 0; i < _fishIdBySlot.Length; i++) _fishIdBySlot[i] = -1;
        if (_fishPoolSlotUsed != null) Array.Clear(_fishPoolSlotUsed, 0, _fishPoolSlotUsed.Length);
        _motion.Reset();
        LayoutFish();
        if (_fish != null)
            for (int i = 0; i < _fish.Length; i++)
                if (_fishRoots[i] != null) _fishRoots[i].gameObject.SetActive(false);

        if (_slotFish != null)
            for (int i = 0; i < _slotFish.Length; i++)
                if (_slotFish[i] != null) _slotFish[i].gameObject.SetActive(false);

        _orderSprites?.Reset();
    }

    /// <summary>页面切换时整层显隐，避免主界面/结算页还挂着鱼塘。</summary>
    public void SetVisible(bool visible)
    {
        if (!visible)
        {
            StopTransfer();
            ResetToolTransition();
            PauseFishCruise();
        }
        if (gameObject.activeSelf != visible) gameObject.SetActive(visible);
        if (visible) RefreshOrders();
    }

    private void OnDestroy() => _motion.Dispose();

    private void FixedUpdate() => _motion.FixedStep();

    private void LateUpdate()
    {
        // 屏幕尺寸或安全区变化会让 uGUI 重排，物件层必须跟着重算一次。
        RectTransform page = PageRect;
        if (page == null) return;
        if (page.rect.size != _lastPageSize || !Mathf.Approximately(Unit, _lastUnit)) Layout();
        AdvanceMotion(Time.unscaledDeltaTime);
    }

    private void OnFishClicked(int index)
    {
        FishClicked?.Invoke(index);
    }

    private SpriteRenderer NewQuad(string name, Sprite sprite, Color color, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite != null ? sprite : White;
        sr.color = color;
        sr.sortingOrder = order;
        return sr;
    }

    /// <summary>把渲染器摆到锚点矩形的正中央，尺寸取矩形的世界尺寸。</summary>
    private void FitToRect(SpriteRenderer sr, RectTransform rect, bool sliced)
    {
        if (sr == null || rect == null) return;
        Vector3 scale = rect.lossyScale;
        var size = new Vector2(rect.rect.width * scale.x, rect.rect.height * scale.y);
        sr.transform.SetPositionAndRotation(rect.TransformPoint(rect.rect.center), Quaternion.identity);
        if (sliced) FitSliced(sr, sr.sprite, size.x, size.y);
        else FitSimple(sr, sr.sprite, size.x, size.y);
    }

    /// <summary>拉伸到指定世界尺寸。改的是 localScale，所以 Collider2D 会跟着一起缩放。</summary>
    private static void FitSimple(SpriteRenderer sr, Sprite sprite, float worldW, float worldH)
    {
        if (sr == null) return;
        if (sprite != null) sr.sprite = sprite;
        if (sr.sprite == null) return;
        Vector2 native = sr.sprite.bounds.size;
        if (native.x <= 0f || native.y <= 0f) return;
        sr.transform.localScale = new Vector3(worldW / native.x, worldH / native.y, 1f);
    }

    /// <summary>
    /// 九宫格精灵优先用 Sliced（边框不变形）；没有 border 的资源退回 Simple 拉伸，
    /// 否则 Unity 会报 "Sprite has no borders" 并且画出错位。
    /// </summary>
    private static void FitSliced(SpriteRenderer sr, Sprite sprite, float worldW, float worldH)
    {
        if (sr == null) return;
        if (sprite != null) sr.sprite = sprite;

        bool hasBorder = sr.sprite != null && sr.sprite.border != Vector4.zero;

        // 退化兜底：border 占满纹理时中间区为 0，SpriteRenderer 的 Sliced 只画四角。
        // 这种情况退回 Simple 拉伸，至少尺寸和位置是对的。
        if (hasBorder && sr.sprite.texture != null)
        {
            Vector4 b = sr.sprite.border;
            float texW = sr.sprite.texture.width;
            float texH = sr.sprite.texture.height;
            if (b.x + b.z >= texW * 0.98f || b.y + b.w >= texH * 0.98f) hasBorder = false;
        }

        if (hasBorder)
        {
            sr.drawMode = SpriteDrawMode.Sliced;
            sr.size = new Vector2(worldW, worldH);
            sr.transform.localScale = Vector3.one;
        }
        else
        {
            sr.drawMode = SpriteDrawMode.Simple;
            FitSimple(sr, sr.sprite, worldW, worldH);
        }
    }

}
