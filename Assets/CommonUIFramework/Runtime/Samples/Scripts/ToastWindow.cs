using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace CommonUI.Samples
{
    public sealed class ToastWindow : UIWindow
    {
        [SerializeField] private Text label;
        [SerializeField] private float duration = 1.8f;

        private Coroutine _closeRoutine;

        protected override void OnOpen(object payload)
        {
            if (label != null) label.text = payload as string ?? string.Empty;
            if (_closeRoutine != null) StopCoroutine(_closeRoutine);
            _closeRoutine = StartCoroutine(AutoClose());
        }

        protected override void OnClose()
        {
            if (_closeRoutine == null) return;
            StopCoroutine(_closeRoutine);
            _closeRoutine = null;
        }

        private IEnumerator AutoClose()
        {
            yield return new WaitForSecondsRealtime(duration);
            _closeRoutine = null;
            UIManager.Instance.Close(Key);
        }
    }
}
