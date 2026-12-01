using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 按钮点击回弹效果：按下快速缩小 → 松开弹过头一点点 → 回正。
/// 同时把 Unity 默认 Button 的「按下变灰」颜色过渡中和掉（禁用状态的变灰仍保留），
/// 所以不用改每个按钮的 Transition，挂上这个组件就生效。
/// 用法：挂在 Button 所在的 GameObject 上，参数留默认即可；只想缩放某个子节点时，把 scaleTarget 指过去。
/// 不依赖 DOTween，用 unscaledDeltaTime 驱动，暂停（TimeScale = 0）时也能正常回弹。
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public sealed class UIButtonBounce : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    private enum Phase { Idle, Press, Hold, Pop, Settle }

    [Header("按下")]
    [Tooltip("按下后缩到原尺寸的多少：0.92 = 缩小 8%。")]
    [SerializeField, Range(0.7f, 1f)] private float pressScale = 0.92f;
    [Tooltip("按下缩小用时（秒），越短手感越干脆。")]
    [SerializeField, Range(0.01f, 0.3f)] private float pressDuration = 0.07f;

    [Header("松开回弹")]
    [Tooltip("回弹时冲过原尺寸多少：0.045 = 先放大 4.5% 再回正。")]
    [SerializeField, Range(0f, 0.2f)] private float releaseOvershoot = 0.045f;
    [Tooltip("冲到最大那一步的用时（秒）。")]
    [SerializeField, Range(0.01f, 0.3f)] private float releasePopDuration = 0.09f;
    [Tooltip("从最大回正到原始尺寸的用时（秒）。")]
    [SerializeField, Range(0.01f, 0.6f)] private float releaseSettleDuration = 0.16f;

    [Header("呼吸提示")]
    [SerializeField, Range(0f, 0.3f), Tooltip("呼吸时的最大放大幅度。")]
    private float breathingAmount = 0.06f;
    [SerializeField, Range(0.3f, 3f), Tooltip("一次完整呼吸的时长（秒）。")]
    private float breathingDuration = 1.2f;

    [Header("其它")]
    [Tooltip("要缩放的目标，留空 = 自己。")]
    [SerializeField] private Transform scaleTarget;
    [Tooltip("勾上则关掉 Button 默认的颜色过渡（按下/悬停变灰），禁用状态的变灰不受影响。")]
    [SerializeField] private bool muteColorTint = true;
    [Tooltip("勾上后不按“按下瞬间的当前缩放”刷新基准。缩放在别的动画里跑（气泡出入场弹动等）时勾上，免得动画中途点一下把基准记小、回弹后整体缩水。")]
    [SerializeField] private bool lockBaseScale = false;

    private Button button;
    private Transform target;
    private Vector3 baseScale = Vector3.one;
    private Transform scaleFollower;
    private Vector3 followerBaseScale = Vector3.one;
    private bool ready;
    private bool pressed;
    private bool scaleConflict;
    private UIPanelPopAnim targetAnim;   // 缩放在目标节点上的出入场弹动（气泡是运行时 AddComponent 的）
    private bool targetAnimLookedUp;

    private Phase phase = Phase.Idle;
    private float k = 1f;          // 当前缩放系数（相对 baseScale）
    private float fromK = 1f;
    private float toK = 1f;
    private float elapsed;
    private float duration;
    private bool breathing;
    private float breathingElapsed;
    private float breathingScale = 1f;
    private bool shaking;
    private float shakeElapsed;
    private Quaternion shakeRestRotation;
    private Quaternion shakeFollowerRestRotation;
    private const float ShakeDuration = 0.36f;
    private const float ShakeAngle = 8f;

    /// <summary>棋盘物品由选中逻辑主动播放，避免同一手势再触发一次按钮按压。</summary>
    public bool PointerInputEnabled { get; set; } = true;

    /// <summary>给现有 Button 安装按下回弹，并移除旧的点击后缩放反馈，避免两种动画争写尺寸。</summary>
    public static UIButtonBounce Attach(Button button)
    {
        if (button == null) return null;

        UIButtonFeedback previousFeedback = button.GetComponent<UIButtonFeedback>();
        if (previousFeedback != null)
        {
            previousFeedback.enabled = false;
            Destroy(previousFeedback);
        }

        UIButtonBounce bounce = button.GetComponent<UIButtonBounce>();
        return bounce != null ? bounce : button.gameObject.AddComponent<UIButtonBounce>();
    }

    /// <summary>安装当前层级中所有按钮的回弹反馈，包括暂时隐藏的按钮。</summary>
    public static void AttachHierarchy(Transform root)
    {
        if (root == null) return;
        foreach (Button button in root.GetComponentsInChildren<Button>(true))
            Attach(button);
    }

    /// <summary>棋盘图标使用更醒目的反馈，参数只应用到当前实例。</summary>
    public void ConfigureBoardItemFeedback(Transform overlay = null)
    {
        StopShake();
        PointerInputEnabled = false;
        pressScale = 0.82f;
        releaseOvershoot = 0.16f;
        releasePopDuration = 0.14f;
        releaseSettleDuration = 0.22f;
        breathingAmount = 0.18f;
        breathingDuration = 0.8f;
        if (scaleFollower != overlay)
        {
            if (scaleFollower != null)
                scaleFollower.localScale = followerBaseScale;
            scaleFollower = overlay;
            followerBaseScale = overlay != null ? overlay.localScale : Vector3.one;
        }
    }

    private void Awake()
    {
        button = GetComponent<Button>();
        target = scaleTarget != null ? scaleTarget : transform;
        baseScale = target.localScale;
        ready = true;

        // 同一节点上如果有别的动画也在写 localScale（弹窗弹出 / 气泡浮动），不要互相抢
        // CanvasGroup 一般挂在「整页容器 / 全屏遮罩」上：这类节点点一下会把整个界面连同
        // 遮罩一起缩一下，观感是界面整体抖，不是按钮回弹，所以同样不参与。
        scaleConflict = GetComponent<UIPanelPopAnim>() != null
                        || GetComponent<UIPanelPopGroup>() != null
                        || GetComponent<UIBubbleFloatAnim>() != null
                        || GetComponent<CanvasGroup>() != null;

        MuteColorTint();
    }

    private void OnEnable()
    {
        ResetFeedback();
    }

    private void OnDisable()
    {
        ResetFeedback();
    }

    private void Update()
    {
        if (shaking)
        {
            shakeElapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(shakeElapsed / ShakeDuration);
            if (progress >= 1f)
                StopShake();
            else
            {
                float angle = Mathf.Sin(progress * Mathf.PI * 4f) * ShakeAngle
                    * (1f - progress) * (1f - progress);
                Quaternion rotation = Quaternion.Euler(0f, 0f, angle);
                target.localRotation = shakeRestRotation * rotation;
                if (HasIndependentFollower())
                    scaleFollower.localRotation = shakeFollowerRestRotation * rotation;
            }
        }

        if (breathing)
        {
            breathingElapsed += Time.unscaledDeltaTime;
            // 所有候选物品从同一相位开始，增强提示时仍平滑恢复到基准大小。
            float wave = 0.5f - 0.5f * Mathf.Cos(breathingElapsed
                * (Mathf.PI * 2f / Mathf.Max(0.3f, breathingDuration)));
            breathingScale = 1f + breathingAmount * wave;
            ApplyScale();
        }

        if (phase == Phase.Idle || phase == Phase.Hold)
            return;

        elapsed += Time.unscaledDeltaTime;
        float t = duration <= 0.0001f ? 1f : Mathf.Clamp01(elapsed / duration);

        switch (phase)
        {
            case Phase.Press:
                k = Mathf.LerpUnclamped(fromK, toK, EaseOutQuad(t));
                ApplyScale();
                if (t >= 1f)
                {
                    if (pressed)
                        phase = Phase.Hold;
                    else
                        BeginPop();
                }
                break;

            case Phase.Pop:
                k = Mathf.LerpUnclamped(fromK, toK, EaseOutQuad(t));
                ApplyScale();
                if (t >= 1f)
                    BeginSettle();
                break;

            case Phase.Settle:
                k = Mathf.LerpUnclamped(fromK, 1f, EaseInOutQuad(t));
                ApplyScale();
                if (t >= 1f)
                {
                    k = 1f;
                    phase = Phase.Idle;
                    ApplyScale();
                }
                break;
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (!PointerInputEnabled || !CanPlay())
            return;

        // 有些按钮的缩放是运行时才改的（预制体里存的是 0 或者别的值），按下瞬间以“当前静止状态”为准；
        // 但缩放目标上有别的动画在跑时（气泡的出入场弹动）不能取当前值，
        // 否则刚好在动画中途点击就会把中间态记成基准，回弹后气泡永久缩水。
        if (!lockBaseScale && phase == Phase.Idle && !TargetHasScaleAnim())
            RefreshBaseScale();

        pressed = true;
        phase = Phase.Press;
        fromK = k;
        toK = Mathf.Clamp(pressScale, 0.5f, 1f);
        duration = Mathf.Max(0.01f, pressDuration);
        elapsed = 0f;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (PointerInputEnabled)
            Release();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        // 按住后手指滑出按钮：按「松开」处理，避免一直停在缩小状态
        if (PointerInputEnabled && pressed)
            Release();
    }

    /// <summary>代码里想手动播一次回弹（比如奖励飘出时）可以调这个。</summary>
    public void Punch()
    {
        if (!CanPlay())
            return;
        StopShake();
        pressed = false;
        k = Mathf.Clamp(pressScale, 0.5f, 1f);
        ApplyScale();
        BeginPop();
    }

    /// <summary>同类物品提示：轻微左右摆动一次，不改变位置或缩放。</summary>
    public void ShakeOnce()
    {
        if (!CanPlay())
            return;
        StopShake();
        shakeRestRotation = target.localRotation;
        if (HasIndependentFollower())
            shakeFollowerRestRotation = scaleFollower.localRotation;
        shakeElapsed = 0f;
        shaking = true;
    }

    private bool HasIndependentFollower() => scaleFollower != null && scaleFollower != target
        && !scaleFollower.IsChildOf(target);

    private void StopShake()
    {
        if (!shaking)
            return;
        shaking = false;
        if (target != null)
            target.localRotation = shakeRestRotation;
        if (HasIndependentFollower())
            scaleFollower.localRotation = shakeFollowerRestRotation;
    }

    /// <summary>控制持续呼吸缩放，供需要常驻提示的界面使用。</summary>
    public void SetBreathing(bool value)
    {
        if (breathing == value || (value && !CanPlay()))
            return;

        if (value && phase == Phase.Idle)
            RefreshBaseScale();
        breathing = value;
        breathingElapsed = 0f;
        breathingScale = 1f;
        ApplyScale();
    }

    /// <summary>换物品、开始拖动或隐藏时恢复基准，避免把动画中途的大小当成新尺寸。</summary>
    public void ResetFeedback()
    {
        StopShake();
        breathing = false;
        breathingElapsed = 0f;
        breathingScale = 1f;
        pressed = false;
        ResetScale();
    }

    private void Release()
    {
        pressed = false;
        if (!CanPlay())
        {
            ResetScale();
            return;
        }

        if (phase == Phase.Idle || phase == Phase.Press || phase == Phase.Hold)
            BeginPop();
    }

    private void BeginPop()
    {
        fromK = k;
        toK = 1f + Mathf.Max(0f, releaseOvershoot);
        duration = Mathf.Max(0.01f, releasePopDuration);
        elapsed = 0f;
        phase = Phase.Pop;
    }

    private void BeginSettle()
    {
        fromK = k;
        toK = 1f;
        duration = Mathf.Max(0.01f, releaseSettleDuration);
        elapsed = 0f;
        phase = Phase.Settle;
    }

    private void ResetScale()
    {
        phase = Phase.Idle;
        k = 1f;
        ApplyScale();
    }

    private bool CanPlay()
    {
        if (!ready || scaleConflict || target == null || !isActiveAndEnabled)
            return false;
        TargetHasScaleAnim();   // 顺便把 targetAnim 缓存填上，下面才能判断是否正在播
        if (button != null && !button.interactable)
            return false;
        // 目标正在播出场/收起弹动时先别抢缩放，否则两边各写各的 localScale，观感是抖一下
        if (targetAnim != null && targetAnim.IsPlaying)
            return false;
        return true;
    }

    /// <summary>缩放目标上是否有别的组件在写 localScale（气泡的浮动/出入场弹动等）。</summary>
    private bool TargetHasScaleAnim()
    {
        if (target == null || target == transform)
            return false;

        if (targetAnim == null && !targetAnimLookedUp)
        {
            targetAnim = target.GetComponent<UIPanelPopAnim>();   // 气泡的是运行时 AddComponent，查不到时下次再查
            targetAnimLookedUp = targetAnim != null;
        }

        if (targetAnim != null)
            return true;

        return target.GetComponent<UIBubbleFloatAnim>() != null
               || target.GetComponent<UIPanelPopGroup>() != null;
    }

    private void ApplyScale()
    {
        if (target == null || IsDegenerate(baseScale))
            return;
        float scale = k * breathingScale;
        target.localScale = Mathf.Approximately(scale, 1f) ? baseScale : baseScale * scale;
        // 蜘蛛网与物品是同格的独立节点，共用缩放系数以保留原来的尺寸比例和遮挡顺序。
        if (scaleFollower != null && scaleFollower != target && !scaleFollower.IsChildOf(target))
            scaleFollower.localScale = Mathf.Approximately(scale, 1f)
                ? followerBaseScale : followerBaseScale * scale;
    }

    /// <summary>缩放为 0 的隐藏按钮（预制体里存 0，等代码再打开）不参与回弹，也不要被这里写死成 0。</summary>
    private static bool IsDegenerate(Vector3 s)
    {
        return Mathf.Abs(s.x) < 0.0001f || Mathf.Abs(s.y) < 0.0001f;
    }

    /// <summary>记下按钮“正常显示时”的缩放；缩放到 0 的隐藏按钮不参与回弹。</summary>
    private void RefreshBaseScale()
    {
        if (target == null)
            return;
        Vector3 cur = target.localScale;
        if (Mathf.Abs(cur.x) > 0.0001f && Mathf.Abs(cur.y) > 0.0001f)
            baseScale = cur;
    }

    /// <summary>把 Button 的颜色过渡压成「什么状态都是常态」，只保留禁用态的灰度。</summary>
    private void MuteColorTint()
    {
        if (!muteColorTint || button == null)
            return;
        if (button.transition != Selectable.Transition.ColorTint)
            return;

        ColorBlock colors = button.colors;
        colors.highlightedColor = colors.normalColor;
        colors.pressedColor = colors.normalColor;
        colors.selectedColor = colors.normalColor;
        button.colors = colors;
    }

    private static float EaseOutQuad(float t)
    {
        float inv = 1f - t;
        return 1f - inv * inv;
    }

    private static float EaseInOutQuad(float t)
    {
        return t < 0.5f ? 2f * t * t : 1f - Mathf.Pow(-2f * t + 2f, 2f) * 0.5f;
    }
}
