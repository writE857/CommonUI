#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif
using UnityEngine;

/// <summary>刘海/手势条安全区适配。</summary>
[DisallowMultipleComponent]
public sealed class SafeAreaFitter : MonoBehaviour
{
    private RectTransform _rect;
    private Vector2Int _lastSize;
    private Rect _lastUnityArea;

    private void OnEnable() => Apply();

    private void Update()
    {
        if (Screen.width != _lastSize.x || Screen.height != _lastSize.y ||
            Screen.safeArea != _lastUnityArea)
            Apply();
    }

    private void OnApplicationFocus(bool focused)
    {
        if (focused) Apply();
    }

    public void Apply()
    {
        if (_rect == null) _rect = transform as RectTransform;
        var size = new Vector2Int(Screen.width, Screen.height);
        if (_rect == null || size.x <= 0 || size.y <= 0) return;

        Rect unityArea = Screen.safeArea;
        _lastSize = size;
        _lastUnityArea = unityArea;
        Rect safe = unityArea.width > 0f && unityArea.height > 0f
            ? Rect.MinMaxRect(unityArea.xMin / size.x, unityArea.yMin / size.y,
                unityArea.xMax / size.x, unityArea.yMax / size.y)
            : new Rect(0f, 0f, 1f, 1f);

#if UNITY_WEBGL && !UNITY_EDITOR
        if (RentPool_GetHostSafeArea(out float left, out float bottom, out float right, out float top) != 0)
        {
            Rect intersection = Rect.MinMaxRect(Mathf.Max(safe.xMin, left), Mathf.Max(safe.yMin, bottom),
                Mathf.Min(safe.xMax, right), Mathf.Min(safe.yMax, top));
            if (intersection.width > 0f && intersection.height > 0f)
                safe = intersection;
        }
#endif

        _rect.anchorMin = safe.min;
        _rect.anchorMax = safe.max;
        _rect.offsetMin = Vector2.zero;
        _rect.offsetMax = Vector2.zero;
    }

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern int RentPool_GetHostSafeArea(out float left, out float bottom, out float right, out float top);
#endif
}
