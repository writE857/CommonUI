using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// 弹窗卡片的弹出 / 收起缩放动画。
/// 只缩放传入的卡片节点（panel），不缩放全屏遮罩；使用 unscaledDeltaTime，不受 TimeScale 影响。
/// 用法：
///   UIPanelPopAnim.Pop(panel, 0.7f, 0.3f, 2.6f);                       // 打开
///   UIPanelPopAnim.Shrink(panel, 0.78f, 0.12f, () => Hide());           // 关闭
/// </summary>
[DisallowMultipleComponent]
public sealed class UIPanelPopAnim : MonoBehaviour
{
    private RectTransform rt;
    private Vector3 baseScale = Vector3.one;
    private Coroutine running;

    private void Awake()
    {
        rt = transform as RectTransform;
        baseScale = transform.localScale;
    }

    /// <summary>是否正在播弹出/收起动画（别的组件要写同一节点的 localScale 时先问一下）。</summary>
    public bool IsPlaying { get { return running != null; } }

    public static UIPanelPopAnim Ensure(RectTransform target)
    {
        if (target == null) return null;
        UIPanelPopAnim anim = target.GetComponent<UIPanelPopAnim>();
        if (anim == null) anim = target.gameObject.AddComponent<UIPanelPopAnim>();
        return anim;
    }

    /// <summary>打开：从 from 放大到原始大小，bounce 越大回弹越明显（建议 1.7~3）。</summary>
    public static void Pop(RectTransform target, float from = 0.7f, float duration = 0.3f, float bounce = 2.6f)
    {
        UIPanelPopAnim anim = Ensure(target);
        if (anim != null) anim.PlayPop(from, duration, bounce);
    }

    /// <summary>关闭：从原始大小缩到 to，结束后回调（用于 SetActive(false)）。</summary>
    public static void Shrink(RectTransform target, float to = 0.78f, float duration = 0.12f, Action onComplete = null)
    {
        UIPanelPopAnim anim = Ensure(target);
        if (anim != null)
            anim.PlayShrink(to, duration, onComplete);
        else if (onComplete != null)
            onComplete();
    }

    public void PlayPop(float from, float duration, float bounce)
    {
        Bind();
        if (rt == null) return;
        StopRunning();

        // 节点未激活时不能起协程，直接落到目标状态
        if (!isActiveAndEnabled)
        {
            rt.localScale = baseScale;
            return;
        }

        running = StartCoroutine(PopRoutine(from, duration, bounce));
    }

    public void PlayShrink(float to, float duration, Action onComplete)
    {
        Bind();
        if (rt == null)
        {
            if (onComplete != null) onComplete();
            return;
        }
        StopRunning();

        if (!isActiveAndEnabled)
        {
            rt.localScale = baseScale;
            if (onComplete != null) onComplete();
            return;
        }

        running = StartCoroutine(ShrinkRoutine(to, duration, onComplete));
    }

    private void Bind()
    {
        if (rt == null) rt = transform as RectTransform;
    }

    private void StopRunning()
    {
        if (running != null)
        {
            StopCoroutine(running);
            running = null;
        }
    }

    private IEnumerator PopRoutine(float from, float duration, float bounce)
    {
        duration = Mathf.Max(0.01f, duration);
        from = Mathf.Clamp(from, 0.05f, 0.99f);
        bounce = Mathf.Max(0.1f, bounce);

        Vector3 fromScale = baseScale * from;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(elapsed / duration);
            float eased = EaseOutBack(k, bounce);
            rt.localScale = Vector3.LerpUnclamped(fromScale, baseScale, eased);
            yield return null;
        }

        rt.localScale = baseScale;
        running = null;
    }

    private IEnumerator ShrinkRoutine(float to, float duration, Action onComplete)
    {
        duration = Mathf.Max(0.01f, duration);
        to = Mathf.Clamp(to, 0.05f, 0.99f);

        Vector3 toScale = baseScale * to;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(elapsed / duration);
            float eased = k * k; // ease in：越缩越快
            rt.localScale = Vector3.LerpUnclamped(baseScale, toScale, eased);
            yield return null;
        }

        // 复位，保证下次打开从正常大小开始
        rt.localScale = baseScale;
        running = null;
        if (onComplete != null) onComplete();
    }

    private static float EaseOutBack(float k, float c1)
    {
        float c3 = c1 + 1f;
        float x = k - 1f;
        return 1f + c3 * x * x * x + c1 * x * x;
    }
}
