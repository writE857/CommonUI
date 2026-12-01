#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif
using UnityEngine;

namespace CommonUI
{
    /// <summary>
    /// 把节点贴合屏幕安全区。用归一化锚点实现，与 CanvasScaler 的匹配方式无关。
    ///
    /// 小游戏（抖音 / 微信）里右上角有一个系统胶囊按钮，它盖在 Canvas 之上、且不属于
    /// <see cref="Screen.safeArea"/>，所以单靠 Unity 的安全区会让顶栏被压住。
    /// 这里在 WebGL 下再向宿主问一次真实安全区（含胶囊底边），与 Unity 的取交集。
    /// 编辑器里拿不到宿主信息，用 <see cref="MiniGameNavBarGuide"/> 画辅助框来对齐。
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class UISafeArea : MonoBehaviour
    {
        [Tooltip("没有宿主安全区信息时（编辑器 / 桌面），额外从顶部让出的高度，单位是设计像素（1080 宽）。\n" +
                 "用于把顶栏压到抖音胶囊按钮下方：胶囊底边 = capsuleTopOffset + capsuleSize.y。\n" +
                 "小游戏宿主下胶囊底边已经折算进安全区，这里会自动跳过，不会重复让位。")]
        [SerializeField, Min(0f)] private float editorTopReserve = 0f;

        private RectTransform _rect;
        private Vector2 _lastScreen;
        private Rect _lastSafe;

        private void OnEnable()
        {
            _rect = transform as RectTransform;
            Apply();
        }

        private void Update()
        {
            Vector2 screen = new Vector2(Screen.width, Screen.height);
            if (screen != _lastScreen || Screen.safeArea != _lastSafe) Apply();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (focused) Apply();
        }

        private void OnValidate()
        {
            if (isActiveAndEnabled) Apply();
        }

        public void Apply()
        {
            if (_rect == null) _rect = transform as RectTransform;
            if (_rect == null || Screen.width <= 0 || Screen.height <= 0) return;

            _lastScreen = new Vector2(Screen.width, Screen.height);
            _lastSafe = Screen.safeArea;

            bool fromHost;
            Rect safe = NormalizedSafeArea(out fromHost);

            // 编辑器 / 桌面没有宿主，拿不到胶囊底边，用设计像素的常量补上，
            // 保证「编辑器里看到的排版 = 真机上的排版」。
            if (!fromHost && editorTopReserve > 0f)
            {
                float canvasHeight = _rect.parent is RectTransform parent && parent.rect.height > 0f
                    ? parent.rect.height
                    : 1920f;
                float normalized = Mathf.Clamp(editorTopReserve / canvasHeight, 0f, 1f);
                safe = Rect.MinMaxRect(safe.xMin, safe.yMin, safe.xMax, Mathf.Max(safe.yMin, safe.yMax - normalized));
            }

            _rect.anchorMin = safe.min;
            _rect.anchorMax = safe.max;
            _rect.offsetMin = Vector2.zero;
            _rect.offsetMax = Vector2.zero;
        }

        /// <summary>归一化安全区（0~1）。<paramref name="fromHost"/> 表示这一帧是否用上了小游戏宿主的值。</summary>
        public static Rect NormalizedSafeArea(out bool fromHost)
        {
            fromHost = false;
            float width = Screen.width;
            float height = Screen.height;
            if (width <= 0f || height <= 0f) return new Rect(0f, 0f, 1f, 1f);

            Rect unity = Screen.safeArea;
            Rect safe = unity.width > 0f && unity.height > 0f
                ? Rect.MinMaxRect(unity.xMin / width, unity.yMin / height, unity.xMax / width, unity.yMax / height)
                : new Rect(0f, 0f, 1f, 1f);

#if UNITY_WEBGL && !UNITY_EDITOR
            if (CommonUI_GetHostSafeArea(out float left, out float bottom, out float right, out float top) != 0)
            {
                Rect host = Rect.MinMaxRect(left, bottom, right, top);
                Rect intersection = Rect.MinMaxRect(
                    Mathf.Max(safe.xMin, host.xMin), Mathf.Max(safe.yMin, host.yMin),
                    Mathf.Min(safe.xMax, host.xMax), Mathf.Min(safe.yMax, host.yMax));
                if (intersection.width > 0f && intersection.height > 0f)
                {
                    safe = intersection;
                    fromHost = true;
                }
            }
#endif

            return safe;
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern int CommonUI_GetHostSafeArea(out float left, out float bottom, out float right, out float top);
#endif
    }
}
