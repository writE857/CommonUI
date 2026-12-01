using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace CommonUI
{
    /// <summary>
    /// 声明式按钮绑定：在预制体 Inspector 里把本组件 onClick 拖到窗口的 public 方法。
    /// 不在代码里写集中式 Action 注册表；点击音只需订阅静态事件即可接入任意音频模块。
    /// </summary>
    [RequireComponent(typeof(Button))]
    public sealed class UIButtonBinding : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private UnityEvent onClick = new UnityEvent();
        [SerializeField] private bool playClickEvent = true;
        [SerializeField] private bool punchScale = true;

        public UnityEvent Click => onClick;

        /// <summary>全局点击音钩子；宿主项目订阅它播放音效，框架本身不依赖 AudioManager。</summary>
        public static event Action Clicked;

        /// <summary>供其他绑定组件统一触发点击音事件。</summary>
        public static void NotifyClicked()
        {
            if (Clicked != null) Clicked.Invoke();
        }

        private void Reset()
        {
            button = GetComponent<Button>();
        }

        private void OnEnable()
        {
            if (button == null) button = GetComponent<Button>();
            if (button != null) button.onClick.AddListener(HandleClick);
        }

        private void OnDisable()
        {
            if (button != null) button.onClick.RemoveListener(HandleClick);
        }

        private void HandleClick()
        {
            if (punchScale) StartCoroutine(Punch());
            if (playClickEvent) NotifyClicked();
            onClick.Invoke();
        }

        private IEnumerator Punch()
        {
            RectTransform rect = transform as RectTransform;
            if (rect == null) yield break;
            rect.localScale = Vector3.one * 0.94f;
            yield return null;
            rect.localScale = Vector3.one;
        }
    }
}
