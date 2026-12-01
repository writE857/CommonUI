using UnityEngine;

namespace CommonUI
{
    /// <summary>
    /// 抖音 / 微信小游戏的「系统遮挡区」可视化辅助线。
    ///
    /// 小游戏的右上角胶囊按钮、顶部状态栏、底部手势条都是盖在 Canvas 之上的，
    /// 编辑器里看不见，排版时很容易把按钮摆到胶囊底下。这个组件把那几块区域画出来，
    /// 编辑模式下（Scene / Game 视图）都能看到，运行时自动隐藏。
    ///
    /// 数值单位是设计像素（1080×1920 设计空间，CanvasScaler 宽度匹配），
    /// 默认值按 iPhone 逻辑像素换算：1pt ≈ 2.88 设计像素。
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class MiniGameNavBarGuide : MonoBehaviour
    {
        // 遮挡区默认值的唯一来源：MiniGameNavBarGuide / MiniGameDebugOverlay / 编辑器调试窗口
        // 都从这里取，改一处三处同步，不会出现「辅助线画的和真机让位对不上」。
        public const float DesignWidth = 1080f;
        public const float DefaultStatusBarHeight = 127f;
        public static readonly Vector2 DefaultCapsuleSize = new Vector2(250f, 92f);
        public const float DefaultCapsuleRight = 20f;
        public const float DefaultCapsuleTopOffset = 139f;
        public static readonly Vector2 DefaultHomeIndicatorSize = new Vector2(386f, 14f);
        public const float DefaultHomeIndicatorBottom = 23f;

        /// <summary>胶囊按钮底边（设计像素）—— 顶栏内容落在它下面才算完全避开。</summary>
        public static float DefaultCapsuleBottom
        {
            get { return DefaultCapsuleTopOffset + DefaultCapsuleSize.y; }
        }

        [Header("设计像素（1080 宽）")]
        [Tooltip("顶部状态栏高度，44pt ≈ 127")]
        public float statusBarHeight = DefaultStatusBarHeight;

        [Tooltip("右上角胶囊按钮尺寸，87×32pt ≈ 250×92")]
        public Vector2 capsuleSize = DefaultCapsuleSize;

        [Tooltip("胶囊右侧留白，7pt ≈ 20")]
        public float capsuleRight = DefaultCapsuleRight;

        [Tooltip("胶囊顶边距屏幕顶，状态栏 + 4pt ≈ 139")]
        public float capsuleTopOffset = DefaultCapsuleTopOffset;

        [Tooltip("底部手势条尺寸，134×5pt ≈ 386×14")]
        public Vector2 homeIndicatorSize = DefaultHomeIndicatorSize;

        [Tooltip("手势条距屏幕底，8pt ≈ 23")]
        public float homeIndicatorBottom = DefaultHomeIndicatorBottom;

        [Header("显示")]
        [Tooltip("运行时自动隐藏（只是排版辅助，不该出现在游戏里）")]
        public bool hideWhilePlaying = true;

        [Header("节点")]
        public RectTransform statusBar;
        public RectTransform capsule;
        public RectTransform homeIndicator;

        private void Awake()
        {
            if (Application.isPlaying && hideWhilePlaying)
            {
                gameObject.SetActive(false);
                return;
            }
            Apply();
        }

        private void OnEnable()
        {
            if (Application.isPlaying && hideWhilePlaying) return;
            Apply();
        }

        private void OnValidate()
        {
            if (Application.isPlaying && hideWhilePlaying) return;
            Apply();
        }

        /// <summary>把三块遮挡区按当前数值摆好，改 Inspector 数值会实时生效。</summary>
        public void Apply()
        {
            if (statusBar != null)
            {
                statusBar.anchorMin = new Vector2(0f, 1f);
                statusBar.anchorMax = new Vector2(1f, 1f);
                statusBar.pivot = new Vector2(0.5f, 1f);
                statusBar.anchoredPosition = Vector2.zero;
                statusBar.sizeDelta = new Vector2(0f, statusBarHeight);
            }

            if (capsule != null)
            {
                capsule.anchorMin = new Vector2(1f, 1f);
                capsule.anchorMax = new Vector2(1f, 1f);
                capsule.pivot = new Vector2(1f, 1f);
                capsule.anchoredPosition = new Vector2(-capsuleRight, -capsuleTopOffset);
                capsule.sizeDelta = capsuleSize;
            }

            if (homeIndicator != null)
            {
                homeIndicator.anchorMin = new Vector2(0.5f, 0f);
                homeIndicator.anchorMax = new Vector2(0.5f, 0f);
                homeIndicator.pivot = new Vector2(0.5f, 0f);
                homeIndicator.anchoredPosition = new Vector2(0f, homeIndicatorBottom);
                homeIndicator.sizeDelta = homeIndicatorSize;
            }
        }

        /// <summary>胶囊底边距屏幕顶的距离 —— 顶栏内容的可用起点。</summary>
        public float CapsuleBottom => capsuleTopOffset + capsuleSize.y;
    }
}
