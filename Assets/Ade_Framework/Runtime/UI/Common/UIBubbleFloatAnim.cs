using System.Collections;
using UnityEngine;

/// <summary>
/// 场景里挂在物体上的气泡 UI（建筑「升级」「领取奖励」这类）的出场动效：
/// 1) 显示时先「弹出来」——直接复用弹窗的 <see cref="UIPanelPopAnim"/>（缩放 + 回弹）；
/// 2) 弹完固定住之后，做上下正弦浮动，让气泡看起来是活的。
/// 只改自身 transform 的 localScale / localPosition，不需要 CanvasGroup，也不依赖父节点结构。
/// </summary>
[DisallowMultipleComponent]
public class UIBubbleFloatAnim : MonoBehaviour
{
    [Header("弹出（每次显示时）")]
    [Tooltip("关闭则只有浮动，没有弹出。")]
    [SerializeField] private bool playPop = true;
    [Tooltip("起始缩放比例，越小弹得越大。")]
    [SerializeField] private float popFrom = 0.5f;
    [Tooltip("弹到原始大小所需时间（秒）。")]
    [SerializeField] private float popDuration = 0.35f;
    [Tooltip("回弹强度，越大末尾冲过头越明显。")]
    [SerializeField] private float popBounce = 3.2f;

    [Header("上下浮动（弹完之后开始）")]
    [SerializeField] private bool floatEnabled = true;
    [Tooltip("浮动幅度，按自身高度的比例算：0.08 = 上下各浮动 8% 高度。")]
    [SerializeField] private float floatAmplitudeRatio = 0.08f;
    [Tooltip("一个完整上下往返的时间（秒）。")]
    [SerializeField] private float floatPeriod = 1.6f;
    [Tooltip("相位偏移 0~1，让多个气泡不会同步得像复制品。")]
    [Range(0f, 1f)]
    [SerializeField] private float floatPhase = 0f;
    [Tooltip("勾上后浮动不受 TimeScale 影响（暂停菜单打开时气泡依然在动）。")]
    [SerializeField] private bool ignoreTimeScale = true;

    private RectTransform rt;
    private Vector3 baseLocalPos;
    private bool inited;
    private Coroutine floatCo;

    private void Awake()
    {
        InitBase();
    }

    private void InitBase()
    {
        if (inited)
            return;
        rt = transform as RectTransform;
        baseLocalPos = transform.localPosition;
        inited = true;
    }

    private void OnEnable()
    {
        InitBase();

        // 上一次可能是缩着/飘着被关掉的，先复位
        transform.localPosition = baseLocalPos;

        if (playPop)
        {
            float from = (popFrom > 0.01f && popFrom < 0.99f) ? popFrom : 0.5f;
            float dur = (popDuration > 0.01f) ? popDuration : 0.35f;
            float bounce = (popBounce > 0.1f) ? popBounce : 3.2f;
            UIPanelPopAnim.Pop(rt, from, dur, bounce);
        }

        if (floatEnabled && isActiveAndEnabled)
        {
            if (floatCo != null)
                StopCoroutine(floatCo);
            floatCo = StartCoroutine(FloatRoutine(playPop ? popDuration : 0f));
        }
    }

    private void OnDisable()
    {
        if (floatCo != null)
        {
            StopCoroutine(floatCo);
            floatCo = null;
        }

        if (inited)
            transform.localPosition = baseLocalPos;
    }

    /// <summary>手动重播一次（弹出 + 浮动）。</summary>
    public void Replay()
    {
        if (!isActiveAndEnabled)
            return;
        OnDisable();
        OnEnable();
    }

    /// <summary>重新记录基准位置（父节点挪动过气泡之后调用）。</summary>
    public void ResetBasePosition()
    {
        baseLocalPos = transform.localPosition;
    }

    private IEnumerator FloatRoutine(float delay)
    {
        float amp = ResolveLocalAmplitude();
        if (amp <= 0f)
        {
            floatCo = null;
            yield break;
        }

        float period = (floatPeriod > 0.05f) ? floatPeriod : 1.6f;
        float phase = floatPhase * Mathf.PI * 2f;

        // 等弹出动画播完，避免和缩放/回弹抢视觉
        if (delay > 0f)
        {
            float waited = 0f;
            while (waited < delay)
            {
                waited += Delta();
                yield return null;
            }
        }

        float elapsed = 0f;
        while (true)
        {
            elapsed += Delta();
            float offset = Mathf.Sin(elapsed / period * Mathf.PI * 2f + phase) * amp;

            Vector3 p = baseLocalPos;
            p.y += offset;
            transform.localPosition = p;

            yield return null;
        }
    }

    /// <summary>
    /// 把「自身高度的比例」换算成父节点本地坐标下的位移。
    /// 气泡是世界空间 Canvas（根 scale 0.008 这种），直接给像素值不通用，所以按比例算。
    /// </summary>
    private float ResolveLocalAmplitude()
    {
        if (rt == null)
            return 0f;

        float worldHeight = Mathf.Abs(rt.rect.height) * Mathf.Abs(rt.lossyScale.y);
        float worldAmp = worldHeight * Mathf.Max(0f, floatAmplitudeRatio);

        float parentScaleY = 1f;
        if (transform.parent != null)
        {
            parentScaleY = Mathf.Abs(transform.parent.lossyScale.y);
            if (parentScaleY < 0.00001f)
                parentScaleY = 1f;
        }

        return worldAmp / parentScaleY;
    }

    private float Delta()
    {
        return ignoreTimeScale ? Time.unscaledDeltaTime : Time.deltaTime;
    }
}
