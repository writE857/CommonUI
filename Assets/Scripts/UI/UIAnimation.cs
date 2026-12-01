using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public enum UIEase { Linear, OutCubic, InQuad, OutBack }

/// <summary>
/// 参考 Lyrics_Connect 的补间约定：全部走 unscaledDeltaTime，时长<=0 直接落终值，
/// 用 OutBack 做回弹。协程驱动，不引入第三方 Tween 包。
/// </summary>
public static class UIAnimation
{
    public static IEnumerator Fade(CanvasGroup group, float to, float duration)
    {
        if (group == null) yield break;
        float from = group.alpha;
        if (duration <= 0f) { group.alpha = to; yield break; }
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / duration);
            group.alpha = Mathf.LerpUnclamped(from, to, OutCubic(k));
            yield return null;
        }
        group.alpha = to;
    }

    public static IEnumerator ScaleTo(Transform target, Vector3 from, Vector3 to, float duration, UIEase ease)
    {
        if (target == null) yield break;
        if (duration <= 0f) { target.localScale = to; yield break; }
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / duration);
            target.localScale = Vector3.LerpUnclamped(from, to, Evaluate(ease, k));
            yield return null;
        }
        target.localScale = to;
    }

    public static IEnumerator AnchoredMove(RectTransform rt, Vector2 from, Vector2 to, float duration, UIEase ease)
    {
        if (rt == null) yield break;
        if (duration <= 0f) { rt.anchoredPosition = to; yield break; }
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / duration);
            rt.anchoredPosition = Vector2.LerpUnclamped(from, to, Evaluate(ease, k));
            yield return null;
        }
        rt.anchoredPosition = to;
    }

    public static IEnumerator FlyToWorld(RectTransform rt, Vector3 toWorld, float duration)
    {
        if (rt == null) yield break;
        Vector3 from = rt.position;
        if (duration <= 0f) { rt.position = toWorld; yield break; }
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / duration);
            rt.position = Vector3.LerpUnclamped(from, toWorld, OutCubic(k));
            yield return null;
        }
        rt.position = toWorld;
    }

    public static float Evaluate(UIEase ease, float t)
    {
        switch (ease)
        {
            case UIEase.OutCubic: return OutCubic(t);
            case UIEase.InQuad: return t * t;
            case UIEase.OutBack: return OutBack(t, 1.7f);
            default: return t;
        }
    }

    public static float OutCubic(float t)
    {
        float p = 1f - Mathf.Clamp01(t);
        return 1f - p * p * p;
    }

    public static float OutBack(float t, float overshoot)
    {
        float c1 = Mathf.Max(0.1f, overshoot);
        float c3 = c1 + 1f;
        float p = t - 1f;
        return 1f + c3 * p * p * p + c1 * p * p;
    }
}
