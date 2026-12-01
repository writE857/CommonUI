using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace CommonUI
{
    /// <summary>与 UIButtonBinding 同思路的开关绑定，事件参数直接是 bool。</summary>
    [RequireComponent(typeof(Toggle))]
    public sealed class UIToggleBinding : MonoBehaviour
    {
        [Serializable]
        public sealed class BoolEvent : UnityEvent<bool> { }

        [SerializeField] private Toggle toggle;
        [SerializeField] private BoolEvent onValueChanged = new BoolEvent();

        public BoolEvent ValueChanged => onValueChanged;

        private void Reset()
        {
            toggle = GetComponent<Toggle>();
        }

        private void OnEnable()
        {
            if (toggle == null) toggle = GetComponent<Toggle>();
            if (toggle != null) toggle.onValueChanged.AddListener(Handle);
        }

        private void OnDisable()
        {
            if (toggle != null) toggle.onValueChanged.RemoveListener(Handle);
        }

        private void Handle(bool value)
        {
            UIButtonBinding.NotifyClicked();
            onValueChanged.Invoke(value);
        }
    }
}
