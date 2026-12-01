using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Ade_Framework 
{
    //他的对象身上要挂Canvas Group
    public class UIBase : MonoBehaviour
    {
        protected CanvasGroup canvasGroup;

        public RectTransform _RectTransform;

        /// <summary>
        /// 是否由基类统一播放弹窗动效。自带独立动效的面板（如 CurrencyTipPopup）重写为 false。
        /// </summary>
        protected virtual bool UsePopupAnimation { get { return true; } }

        private Coroutine openAnimRoutine;
        private bool closing;

        public virtual void Init()
        {
            _RectTransform = GetComponent<RectTransform>();
            canvasGroup = GetComponent<CanvasGroup>();
            SetTriggerVisible(false);
        }
        public virtual void Open()
        {
            UIButtonClickSound.RegisterHierarchy(transform);
            closing = false;
            // 保证进入 Open 时节点已激活；UIPanelPopAnim 在非激活节点上无法起协程。
            gameObject.SetActive(true);
            SetTriggerVisible(true);
            transform.SetAsLastSibling();
            PlayOpenAnimation();
        }

        public virtual void Open(object[] data1)
        {
            Open();
        }

        public virtual void Close()
        {
            if (closing) return;
            if (UsePopupAnimation && isActiveAndEnabled && _RectTransform != null)
            {
                closing = true;
                // 收起过程中屏蔽点击，避免动画没播完就再次触发。
                if (canvasGroup != null) canvasGroup.blocksRaycasts = false;
                UIPanelPopAnim.Shrink(_RectTransform, 0.86f, 0.12f, HidePopup);
            }
            else
            {
                HidePopup();
            }
        }

        private void HidePopup()
        {
            closing = false;
            SetTriggerVisible(false);
            gameObject.SetActive(false);
        }

        private void PlayOpenAnimation()
        {
            if (!UsePopupAnimation || _RectTransform == null) return;
            if (openAnimRoutine != null) StopCoroutine(openAnimRoutine);
            openAnimRoutine = StartCoroutine(PlayOpenAnimationRoutine());
        }

        private System.Collections.IEnumerator PlayOpenAnimationRoutine()
        {
            // 等一帧：部分子类在 base.Open() 之后才做初始化/激活，等一帧再缩放更稳。
            yield return null;
            openAnimRoutine = null;
            if (this == null || !isActiveAndEnabled || _RectTransform == null) yield break;
            UIPanelPopAnim.Pop(_RectTransform, 0.82f, 0.22f, 2.4f);
        }

        public void SetTriggerVisible(bool SetVisible)
        {
            if (canvasGroup != null) canvasGroup.blocksRaycasts = SetVisible;
        }

        public void AddClickEvent(Button button, Action action, string audio = "UI")
        {
            UIButtonBounce.Attach(button);
            button.onClick.AddListener(() =>
            {
                AudioManager.Instance.PlaySFX(audio);
                action();
            });
        }
        public void AddClickEvent(Toggle toggle, Action<bool> action, string audio = "UI")
        {
            toggle.onValueChanged.AddListener((value) =>
            {
                AudioManager.Instance.PlaySFX(audio);
                action(value);
            });
        }
    }

}
