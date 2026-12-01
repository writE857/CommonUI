using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 一个弹窗里「卡片 + 外框」分成了好几个兄弟节点时的弹出动效：
/// 不是分别缩放每个节点（那样两层会错开），而是把它们当成一个整体，
/// 围绕父节点的中心（父节点 pivot 的位置，也就是 localPosition 的原点）一起缩放，
/// 所以整块卡片的每一层始终严丝合缝。
/// 全屏黑色遮罩挂在父节点自己身上，不在 members 里，因此不会跟着缩。
/// 用法：
///   UIPanelPopGroup.Pop(root, 0.6f, 0.32f, 3.2f);              // 自动取所有直接子节点
///   UIPanelPopGroup.Pop(root, 0.6f, 0.32f, 3.2f, new []{ a, b }); // 只缩指定节点
/// 不依赖 DOTween，用 unscaledDeltaTime，暂停时也能正常弹。
/// </summary>
[DisallowMultipleComponent]
public sealed class UIPanelPopGroup : MonoBehaviour
{
    private class Member
    {
        public RectTransform rt;
        public Vector3 baseScale;
        public Vector3 basePos;
    }

    private readonly List<Member> members = new List<Member>();
    private Coroutine running;
    private bool captured;

    private void Awake()
    {
        Capture(null);
    }

    /// <summary>整体弹出。members 传空 = 用自身所有直接的 RectTransform 子节点。</summary>
    public static void Pop(RectTransform root, float from = 0.6f, float duration = 0.32f,
                           float bounce = 3.2f, RectTransform[] members = null)
    {
        if (root == null)
            return;

        UIPanelPopGroup group = root.GetComponent<UIPanelPopGroup>();
        if (group == null)
            group = root.gameObject.AddComponent<UIPanelPopGroup>();

        group.PlayPop(from, duration, bounce, members);
    }

    public void PlayPop(float from, float duration, float bounce, RectTransform[] explicitMembers = null)
    {
        Capture(explicitMembers);

        if (members.Count == 0)
            return;

        if (!isActiveAndEnabled)
        {
            Apply(1f);
            return;
        }

        if (running != null)
            StopCoroutine(running);

        float f = Mathf.Clamp(from, 0.05f, 0.99f);
        float d = Mathf.Max(0.01f, duration);
        float b = Mathf.Max(0.1f, bounce);
        Apply(f);
        running = StartCoroutine(PopRoutine(f, d, b));
    }

    /// <summary>整体收起。members 传空 = 沿用上次捕获的成员。</summary>
    public static void Shrink(RectTransform root, float to = 0.86f, float duration = 0.14f,
                              Action onComplete = null, RectTransform[] members = null)
    {
        if (root == null)
        {
            if (onComplete != null) onComplete();
            return;
        }

        UIPanelPopGroup group = root.GetComponent<UIPanelPopGroup>();
        if (group == null)
        {
            if (onComplete != null) onComplete();
            return;
        }

        group.PlayShrink(to, duration, onComplete, members);
    }

    public void PlayShrink(float to, float duration, Action onComplete, RectTransform[] explicitMembers = null)
    {
        Capture(explicitMembers);

        if (members.Count == 0)
        {
            if (onComplete != null) onComplete();
            return;
        }

        if (running != null)
        {
            StopCoroutine(running);
            running = null;
        }

        if (!isActiveAndEnabled)
        {
            Apply(1f);
            if (onComplete != null) onComplete();
            return;
        }

        float t = Mathf.Clamp(to, 0.05f, 0.99f);
        float d = Mathf.Max(0.01f, duration);
        running = StartCoroutine(ShrinkRoutine(t, d, onComplete));
    }

    /// <summary>立刻回到原始大小 / 位置（关闭界面时调用，避免下次打开从缩着的状态开始）。</summary>
    public void ResetScale()
    {
        if (running != null)
        {
            StopCoroutine(running);
            running = null;
        }
        Apply(1f);
    }

    private void OnDisable()
    {
        if (running != null)
        {
            StopCoroutine(running);
            running = null;
        }
    }

    private void Capture(RectTransform[] explicitMembers)
    {
        // 已经抓过基准，且这次没要求换成员，就沿用
        if (captured && explicitMembers == null && members.Count > 0)
            return;

        members.Clear();
        if (explicitMembers != null && explicitMembers.Length > 0)
        {
            foreach (RectTransform rt in explicitMembers)
            {
                if (rt != null && rt != transform)
                    AddMember(rt);
            }
        }
        else
        {
            for (int i = 0; i < transform.childCount; i++)
            {
                RectTransform rt = transform.GetChild(i) as RectTransform;
                if (rt != null && rt.gameObject.activeSelf)
                    AddMember(rt);
            }
        }

        captured = true;
    }

    private void AddMember(RectTransform rt)
    {
        members.Add(new Member { rt = rt, baseScale = rt.localScale, basePos = rt.localPosition });
    }

    private IEnumerator PopRoutine(float from, float duration, float bounce)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(elapsed / duration);
            Apply(Mathf.LerpUnclamped(from, 1f, EaseOutBack(k, bounce)));
            yield return null;
        }

        Apply(1f);
        running = null;
    }

    private IEnumerator ShrinkRoutine(float to, float duration, Action onComplete)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(elapsed / duration);
            Apply(Mathf.LerpUnclamped(1f, to, k * k)); // ease in：越缩越快
            yield return null;
        }

        // 复位，保证下次打开从正常大小开始（紧接着就会隐藏，看不到回弹）
        Apply(1f);
        running = null;
        if (onComplete != null) onComplete();
    }

    /// <summary>s = 缩放系数；位置按 s 同步放大，等效于「围绕父节点 pivot 缩放一个空父节点」。</summary>
    private void Apply(float s)
    {
        for (int i = 0; i < members.Count; i++)
        {
            Member m = members[i];
            if (m.rt == null)
                continue;
            m.rt.localScale = m.baseScale * s;
            m.rt.localPosition = m.basePos * s;
        }
    }

    private static float EaseOutBack(float k, float c1)
    {
        float c3 = c1 + 1f;
        float x = k - 1f;
        return 1f + c3 * x * x * x + c1 * x * x;
    }
}
