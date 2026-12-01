using System;
using System.Collections;
using UnityEngine;

/// <summary>弹窗卡片 Pop / Shrink；只缩放卡片节点，不缩放遮罩。</summary>
[DisallowMultipleComponent]
public sealed class UIPopAnim : MonoBehaviour
{
    private RectTransform _rect;
    private Vector3 _baseScale = Vector3.one;
    private Coroutine _running;

    private void Awake() { Bind(); }

    private void Bind()
    {
        if (_rect == null)
        {
            _rect = transform as RectTransform;
            _baseScale = transform.localScale;
        }
    }

    public void PlayPop(float from, float duration, float bounce)
    {
        Bind();
        if (_running != null) StopCoroutine(_running);
        if (!isActiveAndEnabled) { transform.localScale = _baseScale; return; }
        _running = StartCoroutine(PopRoutine(Mathf.Clamp(from, 0.05f, 0.99f), Mathf.Max(0.01f, duration), bounce));
    }

    public void PlayShrink(float to, float duration, Action onComplete)
    {
        Bind();
        if (_running != null) StopCoroutine(_running);
        if (!isActiveAndEnabled) { onComplete?.Invoke(); return; }
        _running = StartCoroutine(ShrinkRoutine(Mathf.Clamp(to, 0.05f, 0.99f), Mathf.Max(0.01f, duration), onComplete));
    }

    private IEnumerator PopRoutine(float from, float duration, float bounce)
    {
        Vector3 start = _baseScale * from;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / duration);
            transform.localScale = Vector3.LerpUnclamped(start, _baseScale, UIAnimation.OutBack(k, bounce));
            yield return null;
        }
        transform.localScale = _baseScale;
        _running = null;
    }

    private IEnumerator ShrinkRoutine(float to, float duration, Action onComplete)
    {
        Vector3 end = _baseScale * to;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / duration);
            transform.localScale = Vector3.LerpUnclamped(_baseScale, end, k * k);
            yield return null;
        }
        transform.localScale = _baseScale;
        _running = null;
        onComplete?.Invoke();
    }
}
