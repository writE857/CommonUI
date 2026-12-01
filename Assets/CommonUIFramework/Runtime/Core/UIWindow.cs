using System.Collections;
using UnityEngine;

namespace CommonUI
{
    /// <summary>
    /// 窗口基类：一个窗口 = 一个预制体 = 一个本类子类。
    /// 生命周期由 UIManager 调用；按钮/开关的事件在预制体 Inspector 里声明式绑定到本类的 public 方法。
    /// </summary>
    public abstract class UIWindow : MonoBehaviour
    {
        [Header("窗口身份")]
        [SerializeField] private string windowKey;
        [SerializeField] private UILayer layer = UILayer.Page;
        [SerializeField] private bool exclusiveLayer;

        [Header("外观")]
        [SerializeField] private bool playAnimation = true;
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private RectTransform panelRoot;

        [Header("动画（每个窗口预制体单独调，不用改代码）")]
        [Tooltip("开窗时长（秒）")]
        [SerializeField, Min(0.01f)] private float openDuration = 0.18f;

        [Tooltip("关窗时长（秒）")]
        [SerializeField, Min(0.01f)] private float closeDuration = 0.12f;

        [Tooltip("开窗起始缩放")]
        [SerializeField, Range(0.5f, 1f)] private float openFromScale = 0.88f;

        [Tooltip("关窗结束缩放")]
        [SerializeField, Range(0.5f, 1f)] private float closeToScale = 0.92f;

        [Tooltip("开窗起始透明度")]
        [SerializeField, Range(0f, 1f)] private float openFromAlpha = 0f;

        [Tooltip("缓动曲线")]
        [SerializeField] private UIEase ease = UIEase.EaseOutCubic;

        public string Key => string.IsNullOrEmpty(windowKey) ? GetType().Name : windowKey;
        public UILayer Layer => layer;
        public bool ExclusiveLayer => exclusiveLayer;
        public bool IsOpen { get; private set; }
        public RectTransform Panel => panelRoot != null ? panelRoot : transform as RectTransform;
        public CanvasGroup Group => canvasGroup;

        private Coroutine _animation;

        /// <summary>只由 UIManager 在【运行时实例化】后调用一次：一律先隐藏，等 Open 再显示。</summary>
        public void Prepare()
        {
            CacheRefs();
            HideImmediate();
            OnInit();
        }

        /// <summary>
        /// 只由 UIManager 在【场景里烘焙好的实例】上调用。
        /// 尊重你在场景里勾的 active：勾着 = 开机就显示，取消勾选 = 开机是关着的。
        /// 所以场景本身就是唯一的事实来源，不需要任何启动脚本去 Open。
        /// </summary>
        public void AdoptFromScene()
        {
            CacheRefs();
            bool openInScene = gameObject.activeSelf;
            OnInit();

            if (!openInScene)
            {
                HideImmediate();
                return;
            }

            IsOpen = true;
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
                canvasGroup.interactable = true;
                canvasGroup.blocksRaycasts = true;
            }
            if (Panel != null) Panel.localScale = Vector3.one;
            OnOpen(null);
        }

        private void CacheRefs()
        {
            if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
            if (panelRoot == null) panelRoot = transform as RectTransform;
        }

        private void HideImmediate()
        {
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
                canvasGroup.interactable = false;
                canvasGroup.blocksRaycasts = false;
            }
            gameObject.SetActive(false);
        }

        protected virtual void OnInit() { }

        public void Open(object payload = null)
        {
            if (_animation != null) StopCoroutine(_animation);
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            IsOpen = true;

            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
                canvasGroup.interactable = true;
                canvasGroup.blocksRaycasts = true;
            }

            if (playAnimation && Panel != null)
            {
                Panel.localScale = Vector3.one * openFromScale;
                if (canvasGroup != null) canvasGroup.alpha = openFromAlpha;
                _animation = StartCoroutine(OpenAnimation());
            }

            OnOpen(payload);
        }

        private IEnumerator OpenAnimation()
        {
            float elapsed = 0f;
            while (elapsed < openDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float k = UIEaseUtility.Evaluate(ease, Mathf.Clamp01(elapsed / openDuration));
                if (canvasGroup != null) canvasGroup.alpha = Mathf.Lerp(openFromAlpha, 1f, k);
                Panel.localScale = Vector3.one * Mathf.Lerp(openFromScale, 1f, k);
                yield return null;
            }
            if (canvasGroup != null) canvasGroup.alpha = 1f;
            Panel.localScale = Vector3.one;
            _animation = null;
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            OnClose();

            if (_animation != null) StopCoroutine(_animation);
            if (canvasGroup != null)
            {
                canvasGroup.interactable = false;
                canvasGroup.blocksRaycasts = false;
            }

            if (!playAnimation || Panel == null || !gameObject.activeInHierarchy)
            {
                Hide();
                return;
            }
            _animation = StartCoroutine(CloseAnimation());
        }

        private IEnumerator CloseAnimation()
        {
            float elapsed = 0f;
            float fromAlpha = canvasGroup != null ? canvasGroup.alpha : 1f;
            while (elapsed < closeDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float k = UIEaseUtility.Evaluate(ease, Mathf.Clamp01(elapsed / closeDuration));
                if (canvasGroup != null) canvasGroup.alpha = Mathf.Lerp(fromAlpha, 0f, k);
                Panel.localScale = Vector3.one * Mathf.Lerp(1f, closeToScale, k);
                yield return null;
            }
            Hide();
        }

        private void Hide()
        {
            _animation = null;
            gameObject.SetActive(false);
        }

        /// <summary>打开时调用。payload 由调用方约定（字符串 / 数值 / 自定义数据对象）。</summary>
        protected virtual void OnOpen(object payload) { }

        /// <summary>关闭时调用，先于退场动画。</summary>
        protected virtual void OnClose() { }

        public void Refresh()
        {
            if (IsOpen) OnRefresh();
        }

        protected virtual void OnRefresh() { }

        /// <summary>窗口内部弹 Toast 的便利方法，不引入任何业务逻辑依赖。</summary>
        protected void ShowToast(string message)
        {
            UIManager.Instance.Open("ToastWindow", message);
        }
    }
}
