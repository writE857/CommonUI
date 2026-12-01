using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 负责在全局画布 Top 层播放金币爆开并飞向目标点的动画。
/// </summary>
public sealed class CoinFlyEffect : MonoBehaviour
{
    private const float Stagger = 0.035f;
    private const float BurstDistance = 145f;

    /// <summary>
    /// 当前全局金币动画控制器实例。
    /// </summary>
    public static CoinFlyEffect Instance => instance;

    /// <summary>
    /// 要显示的金币图片。请在 Inspector 中配置金币 Sprite。
    /// </summary>
    [SerializeField, InspectorName("金币图片"), Tooltip("金币奖励动画使用的图片，请配置金币 Sprite。")]
    private Sprite coinSprite = null;

    /// <summary>
    /// 票券奖励动画使用的图片，请在 Inspector 中配置票券 Sprite。
    /// </summary>
    [SerializeField, InspectorName("票券图片"), Tooltip("票券奖励飞行动画使用的图片，请配置票券 Sprite。")]
    private Sprite ticketSprite = null;

    /// <summary>
    /// 已配置的票券图片，供调用方指定本批动画的图片。
    /// </summary>
    public Sprite TicketSprite => ticketSprite;

    /// <summary>
    /// 未指定金币数量时使用的默认数量。
    /// </summary>
    [SerializeField, Min(1), InspectorName("默认显示数量"), Tooltip("未指定数量时显示的图片数量，仅影响动画表现。")]
    private int defaultCoinCount = 10;

    /// <summary>
    /// 未指定时使用的默认爆散时长，单位为秒。
    /// </summary>
    [SerializeField, Min(0f), InspectorName("默认爆散时长（秒）"), Tooltip("图片从起点向四周爆散的默认时长，单位为秒。")]
    private float defaultExplosionDuration = 0.24f;

    /// <summary>
    /// 未指定时使用的默认爆散速度，单位为 Top 层本地 UI 参考单位每秒，受画布缩放影响。
    /// </summary>
    [SerializeField, Min(0f), InspectorName("默认爆散速度"), Tooltip("默认爆散速度，单位为 Top 层本地 UI 参考单位每秒，受画布缩放影响。")]
    private float defaultExplosionSpeed = BurstDistance / 0.24f;

    /// <summary>
    /// 未指定时使用的默认飞行时长，单位为秒。
    /// </summary>
    [SerializeField, Min(0f), InspectorName("默认飞行时长（秒）"), Tooltip("爆散结束后飞向目标点的默认时长，单位为秒。")]
    private float defaultFlyDuration = 0.62f;

    /// <summary>
    /// 运行时金币图片的尺寸，单位为 Top 层本地 UI 参考单位，受画布缩放影响。
    /// </summary>
    [SerializeField, Min(1f), InspectorName("图片尺寸"), Tooltip("动画图片的宽高尺寸，单位为 Top 层本地 UI 参考单位，受画布缩放影响。")]
    private float coinSize = 58f;

    /// <summary>
    /// 单批动画最多允许创建的金币数量，避免异常参数造成过量对象。
    /// </summary>
    [SerializeField, Min(1), InspectorName("单批最大显示数量"), Tooltip("每批动画允许显示的最大图片数量，超过时按此上限播放，仅影响动画表现。")]
    private int maximumCoinCount = 200;

    /// <summary>
    /// 运行时复用的金币图片对象列表。
    /// </summary>
    private readonly List<Image> inactiveCoins = new List<Image>();

    /// <summary>
    /// 当前正在播放的金币列表。
    /// </summary>
    private readonly List<CoinItem> activeCoins = new List<CoinItem>();

    /// <summary>
    /// 本帧已自然完成的批次，在金币遍历结束后统一执行回调。
    /// </summary>
    private readonly List<CoinBatch> completedBatches = new List<CoinBatch>();

    /// <summary>
    /// Top 层的本地坐标区域。
    /// </summary>
    private RectTransform effectRect;

    /// <summary>
    /// 全局控制器实例的静态引用。
    /// </summary>
    private static CoinFlyEffect instance;

    /// <summary>
    /// 初始化金币动画控制器并缓存 Top 层坐标区域。
    /// </summary>
    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(this);
            return;
        }

        instance = this;
        effectRect = transform as RectTransform;
    }

    /// <summary>
    /// 每帧推进所有金币的爆散和飞行状态，遍历结束后再执行本帧完成批次的回调。
    /// </summary>
    private void Update()
    {
        if (activeCoins.Count == 0)
            return;

        float deltaTime = Time.unscaledDeltaTime;
        for (int i = activeCoins.Count - 1; i >= 0; i--)
        {
            CoinItem coin = activeCoins[i];
            // 创建当帧的耗时包含动画开始前的时间，先保留起点供画布首次渲染。
            if (coin.batch.StartFrame == Time.frameCount)
                continue;

            if (coin.Advance(deltaTime))
            {
                activeCoins.RemoveAt(i);
                RecycleCoin(coin.image);
                coin.batch.RemainingCount--;
                if (coin.batch.RemainingCount == 0)
                    completedBatches.Add(coin.batch);
            }
        }

        if (completedBatches.Count == 0)
            return;

        CoinBatch[] completedSnapshot = completedBatches.ToArray();
        completedBatches.Clear();
        for (int i = 0; i < completedSnapshot.Length; i++)
        {
            try
            {
                completedSnapshot[i].Complete();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }
        }
    }

    public void ConfigureSprites(Sprite coins, Sprite tickets)
    {
        coinSprite = coins;
        ticketSprite = tickets;
    }

    /// <summary>从屏幕像素坐标播放奖励动画，允许起点和落点来自不同画布。</summary>
    public bool PlayFromScreen(Vector2 from, Vector2 to, int count, Sprite sprite = null)
    {
        if (!EnsureReady() || !TryScreenToLocal(from, out Vector2 startPosition)
            || !TryScreenToLocal(to, out Vector2 targetPosition))
            return false;

        Sprite batchSprite = sprite != null ? sprite : coinSprite;
        if (batchSprite == null)
            return false;

        StartBatch(startPosition, targetPosition, count, batchSprite, defaultExplosionDuration,
            defaultExplosionSpeed, defaultFlyDuration, null);
        return true;
    }

    /// <summary>
    /// 销毁控制器时清理所有运行时金币对象。
    /// </summary>
    private void OnDestroy()
    {
        activeCoins.Clear();
        for (int i = 0; i < inactiveCoins.Count; i++)
        {
            if (inactiveCoins[i] != null)
                Destroy(inactiveCoins[i].gameObject);
        }

        inactiveCoins.Clear();
        if (ReferenceEquals(instance, this))
            instance = null;
    }

    /// <summary>
    /// 禁用控制器时停止当前动画并隐藏金币对象，但不触发结束回调。
    /// </summary>
    private void OnDisable()
    {
        for (int i = activeCoins.Count - 1; i >= 0; i--)
        {
            RecycleCoin(activeCoins[i].image);
        }

        activeCoins.Clear();
    }

    /// <summary>
    /// 使用 Inspector 中的默认参数播放金币动画。
    /// </summary>
    /// <param name="explosionWorldPosition">爆炸起点的 UI 世界坐标。</param>
    /// <param name="targetWorldPosition">金币飞行目标点的 UI 世界坐标。</param>
    /// <param name="onComplete">全部金币到达目标点后的结束回调。</param>
    public void StartCoinAnimation(
        Vector3 explosionWorldPosition,
        Vector3 targetWorldPosition,
        Action onComplete)
    {
        StartCoinAnimation(
            explosionWorldPosition,
            targetWorldPosition,
            onComplete,
            defaultCoinCount,
            defaultExplosionDuration,
            defaultExplosionSpeed,
            defaultFlyDuration);
    }

    /// <summary>
    /// 使用传入参数播放金币动画。坐标必须是 UI 控件的世界坐标。
    /// </summary>
    /// <param name="explosionWorldPosition">爆炸起点的 UI 世界坐标。</param>
    /// <param name="targetWorldPosition">金币飞行目标点的 UI 世界坐标。</param>
    /// <param name="onComplete">全部金币到达目标点后的结束回调。</param>
    /// <param name="coinCount">爆出的金币数量，小于等于零时使用默认数量。</param>
    /// <param name="explosionDuration">金币向四周爆散的时长，单位为秒。</param>
    /// <param name="explosionSpeed">金币爆散速度，单位为 Top 层本地 UI 参考单位每秒，受画布缩放影响。</param>
    /// <param name="flyDuration">金币从爆散位置飞到目标点的时长，单位为秒。</param>
    /// <param name="spriteOverride">仅本批动画使用的图片；为空时使用控制器配置的金币图片。</param>
    public void StartCoinAnimation(
        Vector3 explosionWorldPosition,
        Vector3 targetWorldPosition,
        Action onComplete,
        int coinCount = -1,
        float explosionDuration = -1f,
        float explosionSpeed = -1f,
        float flyDuration = -1f,
        Sprite spriteOverride = null)
    {
        if (onComplete == null)
        {
            Debug.LogError("CoinFlyEffect：结束回调不能为空。", this);
            return;
        }

        if (!EnsureReady())
        {
            onComplete();
            return;
        }

        Sprite batchSprite = spriteOverride != null ? spriteOverride : coinSprite;
        if (batchSprite == null)
        {
            Debug.LogError("CoinFlyEffect：请先在 Inspector 中配置金币图片。", this);
            onComplete();
            return;
        }

        if (!TryWorldToLocal(explosionWorldPosition, out Vector2 startPosition)
            || !TryWorldToLocal(targetWorldPosition, out Vector2 targetPosition))
        {
            Debug.LogError("CoinFlyEffect：无法把 UI 世界坐标转换为 Top 层坐标。", this);
            onComplete();
            return;
        }

        float burstDuration = explosionDuration >= 0f ? explosionDuration : defaultExplosionDuration;
        float burstSpeed = explosionSpeed >= 0f ? explosionSpeed : defaultExplosionSpeed;
        float arrivalDuration = flyDuration >= 0f ? flyDuration : defaultFlyDuration;
        StartBatch(startPosition, targetPosition, coinCount, batchSprite, burstDuration,
            burstSpeed, arrivalDuration, onComplete);
    }

    private void StartBatch(Vector2 startPosition, Vector2 targetPosition, int count, Sprite sprite,
        float burstDuration, float burstSpeed, float arrivalDuration, Action onComplete)
    {
        count = Mathf.Clamp(count > 0 ? count : defaultCoinCount, 1, Mathf.Max(1, maximumCoinCount));
        float burstDistance = burstSpeed * burstDuration;
        CoinBatch batch = new CoinBatch(count, onComplete);

        for (int i = 0; i < count; i++)
        {
            Image image = GetCoinImage(sprite);
            RectTransform imageRect = image.rectTransform;
            float angle = i / (float)count * Mathf.PI * 2f + UnityEngine.Random.Range(-0.35f, 0.35f);
            Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            float distance = burstDistance * UnityEngine.Random.Range(90f / BurstDistance, 200f / BurstDistance);
            Vector2 burstPosition = startPosition + direction * distance;
            Vector2 flight = targetPosition - burstPosition;
            Vector2 side = new Vector2(-flight.y, flight.x).normalized;
            Vector2 controlPoint = (burstPosition + targetPosition) * 0.5f
                + side * UnityEngine.Random.Range(-90f, 90f);

            CoinItem coin = new CoinItem(
                batch,
                image,
                startPosition,
                burstPosition,
                controlPoint,
                targetPosition,
                Mathf.Max(0f, burstDuration),
                Mathf.Max(0f, arrivalDuration),
                UnityEngine.Random.Range(-220f, 220f),
                i * Stagger);
            imageRect.sizeDelta = Vector2.one * Mathf.Max(1f, coinSize);
            imageRect.localPosition = startPosition;
            imageRect.localRotation = Quaternion.identity;
            imageRect.localScale = Vector3.zero;
            image.gameObject.SetActive(true);
            activeCoins.Add(coin);
        }
    }

    /// <summary>
    /// 使用参数顺序播放金币动画，便于按“起点、数量、爆散、目标点、飞行时长、回调”调用。
    /// </summary>
    /// <param name="explosionWorldPosition">爆炸起点的 UI 世界坐标。</param>
    /// <param name="coinCount">爆出的金币数量。</param>
    /// <param name="explosionDuration">金币向四周爆散的时长，单位为秒。</param>
    /// <param name="explosionSpeed">金币爆散速度，单位为 Top 层本地 UI 参考单位每秒，受画布缩放影响。</param>
    /// <param name="targetWorldPosition">金币飞行目标点的 UI 世界坐标。</param>
    /// <param name="flyDuration">金币从爆散位置飞到目标点的时长，单位为秒。</param>
    /// <param name="onComplete">全部金币到达目标点后的结束回调。</param>
    /// <param name="spriteOverride">仅本批动画使用的图片；为空时使用控制器配置的金币图片。</param>
    public void StartCoinAnimation(
        Vector3 explosionWorldPosition,
        int coinCount,
        float explosionDuration,
        float explosionSpeed,
        Vector3 targetWorldPosition,
        float flyDuration,
        Action onComplete,
        Sprite spriteOverride = null)
    {
        StartCoinAnimation(
            explosionWorldPosition,
            targetWorldPosition,
            onComplete,
            coinCount,
            explosionDuration,
            explosionSpeed,
            flyDuration,
            spriteOverride);
    }

    /// <summary>
    /// 判断控制器是否已具备播放金币动画所需的 Top 层坐标区域。
    /// </summary>
    /// <returns>具备播放条件时返回 true，否则返回 false。</returns>
    public bool IsReady()
    {
        return effectRect != null && isActiveAndEnabled;
    }

    /// <summary>
    /// 检查并初始化运行时需要的 Top 层坐标区域。
    /// </summary>
    /// <returns>初始化成功时返回 true，否则返回 false。</returns>
    private bool EnsureReady()
    {
        if (effectRect == null)
            effectRect = transform as RectTransform;
        return IsReady();
    }

    /// <summary>
    /// 把 UI 世界坐标转换为 Top 层的局部坐标。
    /// </summary>
    /// <param name="worldPosition">要转换的 UI 世界坐标。</param>
    /// <param name="localPosition">转换得到的 Top 层局部坐标。</param>
    /// <returns>转换成功时返回 true，否则返回 false。</returns>
    private bool TryWorldToLocal(Vector3 worldPosition, out Vector2 localPosition)
    {
        localPosition = Vector2.zero;
        Canvas canvas = effectRect != null ? effectRect.GetComponentInParent<Canvas>() : null;
        if (canvas == null)
            return false;

        Camera eventCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        Vector2 screenPosition = RectTransformUtility.WorldToScreenPoint(eventCamera, worldPosition);
        return RectTransformUtility.ScreenPointToLocalPointInRectangle(
            effectRect,
            screenPosition,
            eventCamera,
            out localPosition);
    }

    private bool TryScreenToLocal(Vector2 screenPosition, out Vector2 localPosition)
    {
        Canvas canvas = effectRect.GetComponentInParent<Canvas>();
        Camera eventCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? canvas.worldCamera : null;
        return RectTransformUtility.ScreenPointToLocalPointInRectangle(
            effectRect, screenPosition, eventCamera, out localPosition);
    }

    /// <summary>
    /// 获取一个可复用的金币图片对象，并重设本批图片、UI 图层和显示属性。
    /// </summary>
    /// <param name="sprite">仅当前批次使用的图片。</param>
    /// <returns>可用于播放的金币图片对象。</returns>
    private Image GetCoinImage(Sprite sprite)
    {
        Image image;
        if (inactiveCoins.Count > 0)
        {
            int lastIndex = inactiveCoins.Count - 1;
            image = inactiveCoins[lastIndex];
            inactiveCoins.RemoveAt(lastIndex);
        }
        else
        {
            GameObject coinObject = new GameObject("CoinFlyEffectItem", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            coinObject.transform.SetParent(effectRect, false);
            image = coinObject.GetComponent<Image>();
        }

        image.gameObject.layer = gameObject.layer;
        RectTransform imageRect = image.rectTransform;
        imageRect.anchorMin = Vector2.one * 0.5f;
        imageRect.anchorMax = Vector2.one * 0.5f;
        imageRect.pivot = Vector2.one * 0.5f;
        imageRect.localScale = Vector3.one;
        image.sprite = sprite;
        image.color = Color.white;
        image.raycastTarget = false;
        image.preserveAspect = true;
        return image;
    }

    /// <summary>
    /// 隐藏并保存一个已完成的金币图片对象，以便下一次动画复用。
    /// </summary>
    /// <param name="image">要回收的金币图片对象。</param>
    private void RecycleCoin(Image image)
    {
        if (image == null)
            return;

        image.gameObject.SetActive(false);
        image.transform.SetParent(effectRect, false);
        inactiveCoins.Add(image);
    }

    /// <summary>
    /// 表示一批金币及其完成回调。
    /// </summary>
    private sealed class CoinBatch
    {
        /// <summary>
        /// 当前批次创建时的帧编号，创建当帧不推进动画以保证首次显示。
        /// </summary>
        public readonly int StartFrame;

        /// <summary>
        /// 尚未到达目标点的金币数量。
        /// </summary>
        public int RemainingCount;

        /// <summary>
        /// 当前批次的结束回调。
        /// </summary>
        private readonly Action complete;

        /// <summary>
        /// 当前批次是否已经执行过结束回调。
        /// </summary>
        private bool completed;

        /// <summary>
        /// 创建金币批次状态。
        /// </summary>
        /// <param name="remainingCount">金币数量。</param>
        /// <param name="complete">结束回调。</param>
        public CoinBatch(int remainingCount, Action complete)
        {
            StartFrame = Time.frameCount;
            RemainingCount = remainingCount;
            this.complete = complete;
        }

        /// <summary>
        /// 执行当前批次的结束回调，同一批次最多执行一次。
        /// </summary>
        public void Complete()
        {
            if (completed)
                return;

            completed = true;
            complete?.Invoke();
        }
    }

    /// <summary>
    /// 保存单个金币的动画状态。
    /// </summary>
    private sealed class CoinItem
    {
        public readonly CoinBatch batch;
        public readonly Image image;

        private readonly Vector2 startPosition;
        private readonly Vector2 burstPosition;
        private readonly Vector2 controlPoint;
        private readonly Vector2 targetPosition;
        private readonly float burstDuration;
        private readonly float flyDuration;
        private readonly float spin;
        private float elapsed;

        public CoinItem(
            CoinBatch batch,
            Image image,
            Vector2 startPosition,
            Vector2 burstPosition,
            Vector2 controlPoint,
            Vector2 targetPosition,
            float burstDuration,
            float flyDuration,
            float spin,
            float delay)
        {
            this.batch = batch;
            this.image = image;
            this.startPosition = startPosition;
            this.burstPosition = burstPosition;
            this.controlPoint = controlPoint;
            this.targetPosition = targetPosition;
            this.burstDuration = burstDuration;
            this.flyDuration = flyDuration;
            this.spin = spin;
            elapsed = -delay;
        }

        public bool Advance(float deltaTime)
        {
            elapsed += deltaTime;
            if (elapsed < 0f)
                return false;

            RectTransform rect = image.rectTransform;
            if (elapsed < burstDuration)
            {
                float remaining = 1f - elapsed / burstDuration;
                float progress = 1f - remaining * remaining * remaining;
                rect.localPosition = Vector2.Lerp(startPosition, burstPosition, progress);
                rect.localScale = Vector3.one * Mathf.Lerp(0.35f, 1.12f, progress);
                rect.localRotation = Quaternion.Euler(0f, 0f, spin * progress * 0.35f);
                return false;
            }

            float flightTime = elapsed - burstDuration;
            if (flightTime >= flyDuration)
            {
                rect.localPosition = targetPosition;
                return true;
            }

            float flightProgress = flightTime / flyDuration;
            float curveProgress = flightProgress * flightProgress;
            float curveRemaining = 1f - curveProgress;
            rect.localPosition = curveRemaining * curveRemaining * burstPosition
                + 2f * curveRemaining * curveProgress * controlPoint
                + curveProgress * curveProgress * targetPosition;
            float scale = flightProgress < 0.82f
                ? Mathf.Lerp(1.12f, 0.94f, flightProgress / 0.82f)
                : Mathf.Lerp(0.94f, 0.45f, (flightProgress - 0.82f) / 0.18f);
            rect.localScale = Vector3.one * scale;
            rect.localRotation = Quaternion.Euler(0f, 0f, spin * (0.35f + flightProgress));
            return false;
        }
    }
}
