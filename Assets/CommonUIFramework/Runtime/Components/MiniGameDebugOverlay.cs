using UnityEngine;
using UnityEngine.UI;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace CommonUI
{
    /// <summary>
    /// 抖音 / 微信小游戏的「系统遮挡区」**运行时**叠加层。
    ///
    /// 半透明色块直接盖在游戏画面上，标出状态栏、右上胶囊按钮、底部手势条和安全区边界，
    /// 用来在真机 / Play 模式下验证排版有没有被挡住。它自己是一个独立的高排序 Canvas
    /// （sortingOrder 32000，压在 CommonUI 的全部窗口层和 Ade 面板之上），
    /// 所有色块 <c>raycastTarget = false</c>，不会吃掉点击。
    ///
    /// 显示开关：
    /// - 编辑器 / 开发包默认显示，正式包默认关闭；
    /// - 键盘 <c>F1</c> 切换（编辑器 / PC / 接了键盘的设备）；
    /// - 触屏「三指同点」切换（真机没法按键盘）。
    ///
    /// 小游戏宿主里胶囊位置是**真值**：走 jslib 的 <c>tt.getMenuButtonBoundingClientRect()</c>，
    /// 拿不到（编辑器 / 桌面）才退回 <see cref="MiniGameNavBarGuide"/> 里那套设计像素默认值。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MiniGameDebugOverlay : MonoBehaviour
    {
        /// <summary>压在 CommonUI 的 System(40) 和 Ade 的 10000 之上，32767 是 Canvas 上限。</summary>
        private const int SortingOrder = 32000;

        private static readonly Color StatusBarColor = new Color(1f, 0.78f, 0.20f, 0.30f);
        private static readonly Color CapsuleColor = new Color(1f, 0.24f, 0.18f, 0.48f);
        private static readonly Color HomeIndicatorColor = new Color(0.22f, 0.62f, 1f, 0.40f);
        private static readonly Color SafeAreaColor = new Color(0.35f, 0.90f, 0.45f, 0.75f);
        private const float SafeAreaLineWidth = 3f;

        private static MiniGameDebugOverlay _instance;
        private static bool _visible;

        private GameObject _root;
        private RectTransform _statusBar;
        private RectTransform _capsule;
        private RectTransform _homeIndicator;
        private RectTransform _safeAreaFrame;
        private bool _threeFingerLatch;
        private Vector2Int _lastScreen;

        /// <summary>显示 / 隐藏叠加层。隐藏时只是把 Canvas 关掉，不销毁。</summary>
        public static bool Visible
        {
            get { return _visible; }
            set
            {
                _visible = value;
                if (_instance != null && _instance._root != null) _instance._root.SetActive(value);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (_instance != null) return;

            GameObject host = new GameObject("[MiniGameDebugOverlay]");
            DontDestroyOnLoad(host);
            _instance = host.AddComponent<MiniGameDebugOverlay>();
            _instance.Build();
            _instance.Refresh();

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Visible = true;
#else
            Visible = false;
#endif
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F1)) Visible = !Visible;

            // 真机没有键盘：三指同点切换（按下那一刻只触发一次，松手才能再触发）。
            if (Input.touchCount >= 3)
            {
                if (!_threeFingerLatch)
                {
                    _threeFingerLatch = true;
                    Visible = !Visible;
                }
            }
            else if (Input.touchCount == 0)
            {
                _threeFingerLatch = false;
            }

            Vector2Int screen = new Vector2Int(Screen.width, Screen.height);
            if (screen != _lastScreen) Refresh();
        }

        // ------------------------------------------------------------ 构建

        private void Build()
        {
            _root = new GameObject("Overlay", typeof(RectTransform), typeof(Canvas));
            _root.transform.SetParent(transform, false);

            Canvas canvas = _root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = SortingOrder;

            RectTransform rect = (RectTransform)_root.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            _statusBar = CreateBand(_root.transform, "StatusBar", StatusBarColor);
            _capsule = CreateBand(_root.transform, "Capsule", CapsuleColor);
            _homeIndicator = CreateBand(_root.transform, "HomeIndicator", HomeIndicatorColor);
            _safeAreaFrame = CreateFrame(_root.transform, "SafeAreaFrame", SafeAreaColor);
        }

        private static RectTransform CreateBand(Transform parent, string name, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);

            Image image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;

            return (RectTransform)go.transform;
        }

        /// <summary>安全区边框：四条细条合成一个容器，跟着安全区矩形走。</summary>
        private static RectTransform CreateFrame(Transform parent, string name, Color color)
        {
            RectTransform frame = CreateBand(parent, name, new Color(0f, 0f, 0f, 0f)); // 容器本身不画

            CreateEdge(frame, "Top", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -SafeAreaLineWidth), color);
            CreateEdge(frame, "Bottom", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, SafeAreaLineWidth), color);
            CreateEdge(frame, "Left", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(SafeAreaLineWidth, 0f), color);
            CreateEdge(frame, "Right", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-SafeAreaLineWidth, 0f), color);

            // 子节点按父级尺寸拉伸，父级本身要撑满才有效
            frame.anchorMin = Vector2.zero;
            frame.anchorMax = Vector2.one;
            frame.offsetMin = Vector2.zero;
            frame.offsetMax = Vector2.zero;

            return frame;
        }

        private static void CreateEdge(RectTransform parent, string name, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 size, Color color)
        {
            RectTransform edge = CreateBand(parent, name, color);
            edge.anchorMin = anchorMin;
            edge.anchorMax = anchorMax;
            edge.pivot = new Vector2((anchorMin.x + anchorMax.x) * 0.5f, (anchorMin.y + anchorMax.y) * 0.5f);
            edge.anchoredPosition = Vector2.zero;
            edge.sizeDelta = size;
        }

        // ------------------------------------------------------------ 刷新

        private void Refresh()
        {
            if (_root == null) return;

            int screenWidth = Mathf.Max(1, Screen.width);
            int screenHeight = Mathf.Max(1, Screen.height);
            _lastScreen = new Vector2Int(screenWidth, screenHeight);

            // 设计空间高度：CanvasScaler 是宽度匹配，1080 宽固定，高度随屏幕比例变。
            float designHeight = MiniGameNavBarGuide.DesignWidth * screenHeight / screenWidth;

            float statusBarPx;
            bool hasCapsule = TryGetHostCapsule(out Rect capsule, out statusBarPx);

            if (!hasCapsule) statusBarPx = MiniGameNavBarGuide.DefaultStatusBarHeight * screenHeight / designHeight;

            // 状态栏
            SetBand(_statusBar, 0f, 1f - statusBarPx / screenHeight, 1f, 1f);

            // 胶囊
            if (hasCapsule)
            {
                SetBand(_capsule,
                    capsule.xMin / screenWidth, 1f - capsule.yMax / screenHeight,
                    capsule.xMax / screenWidth, 1f - capsule.yMin / screenHeight);
            }
            else
            {
                float xMax = 1f - MiniGameNavBarGuide.DefaultCapsuleRight / MiniGameNavBarGuide.DesignWidth;
                float xMin = xMax - MiniGameNavBarGuide.DefaultCapsuleSize.x / MiniGameNavBarGuide.DesignWidth;
                float yMax = 1f - MiniGameNavBarGuide.DefaultCapsuleTopOffset / designHeight;
                float yMin = yMax - MiniGameNavBarGuide.DefaultCapsuleSize.y / designHeight;
                SetBand(_capsule, xMin, yMin, xMax, yMax);
            }

            // 底部手势条
            float halfWidth = MiniGameNavBarGuide.DefaultHomeIndicatorSize.x * 0.5f / MiniGameNavBarGuide.DesignWidth;
            float bottom = MiniGameNavBarGuide.DefaultHomeIndicatorBottom / designHeight;
            float top = bottom + MiniGameNavBarGuide.DefaultHomeIndicatorSize.y / designHeight;
            SetBand(_homeIndicator, 0.5f - halfWidth, bottom, 0.5f + halfWidth, top);

            // 安全区边框（UISafeArea 用的同一套数据，顶边在宿主下已经含胶囊底边）
            bool fromHost;
            Rect safe = UISafeArea.NormalizedSafeArea(out fromHost);
            SetBand(_safeAreaFrame, safe.xMin, safe.yMin, safe.xMax, safe.yMax);
        }

        private static void SetBand(RectTransform target, float xMin, float yMin, float xMax, float yMax)
        {
            if (target == null) return;
            target.anchorMin = new Vector2(xMin, yMin);
            target.anchorMax = new Vector2(xMax, yMax);
            target.offsetMin = Vector2.zero;
            target.offsetMax = Vector2.zero;
        }

        /// <summary>
        /// 取小游戏宿主的真实胶囊矩形（逻辑像素，原点在左上角）。拿不到返回 false，
        /// 调用方退回设计像素默认值。
        /// </summary>
        private static bool TryGetHostCapsule(out Rect capsule, out float statusBarPx)
        {
            capsule = new Rect();
            statusBarPx = 0f;

#if UNITY_WEBGL && !UNITY_EDITOR
            float xMin, yMin, xMax, yMax, statusBar;
            if (CommonUI_GetMenuButtonRect(out xMin, out yMin, out xMax, out yMax, out statusBar) == 0) return false;

            float screenWidth = Mathf.Max(1, Screen.width);
            float screenHeight = Mathf.Max(1, Screen.height);

            // 宿主给的是 0~1 的归一化值（原点左下，Unity 习惯），换算回逻辑像素。
            capsule = Rect.MinMaxRect(xMin * screenWidth, yMin * screenHeight, xMax * screenWidth, yMax * screenHeight);
            statusBarPx = statusBar * screenHeight;
            return capsule.width > 0f && capsule.height > 0f;
#else
            return false;
#endif
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern int CommonUI_GetMenuButtonRect(out float xMin, out float yMin, out float xMax, out float yMax, out float statusBarNormalized);
#endif
    }
}
