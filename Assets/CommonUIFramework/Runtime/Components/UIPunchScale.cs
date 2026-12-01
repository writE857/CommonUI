using System.Collections;
using UnityEngine;

namespace CommonUI
{
    /// <summary>
    /// 缩放脉冲：奖励图标弹出、红点呼吸、按钮强调。
    /// 放在模板里，挂在任何 UI 节点上就能用；也可以由代码在发奖时调用 <see cref="Punch"/>。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UIPunchScale : MonoBehaviour
    {
        [Tooltip("一次脉冲的时长（秒）")]
        [SerializeField, Min(0.01f)] private float duration = 0.28f;

        [Tooltip("放大到的倍数")]
        [SerializeField, Min(1f)] private float peak = 1.18f;

        [Tooltip("打开时自动脉冲一次")]
        [SerializeField] private bool playOnEnable = true;

        [Tooltip("持续呼吸（红点用），忽略 Play")]
        [SerializeField] private bool loop;

        [SerializeField, Min(0.05f)] private float loopPeriod = 1.1f;

        private Vector3 _baseScale;
        private Coroutine _routine;
        private bool _captured;

        private void Awake()
        {
            Capture();
        }

        private void OnEnable()
        {
            Capture();
            if (loop) StartLoop();
            else if (playOnEnable) Punch();
        }

        private void OnDisable()
        {
            StopRoutine();
            if (_captured) transform.localScale = _baseScale;
        }

        private void Capture()
        {
            if (_captured) return;
            _baseScale = transform.localScale;
            if (_baseScale.sqrMagnitude < 0.0001f) _baseScale = Vector3.one;
            _captured = true;
        }

        /// <summary>放一次脉冲。</summary>
        public void Punch()
        {
            if (!isActiveAndEnabled) return;
            Capture();
            StopRoutine();
            _routine = StartCoroutine(PunchRoutine());
        }

        private void StartLoop()
        {
            Capture();
            StopRoutine();
            _routine = StartCoroutine(LoopRoutine());
        }

        private void StopRoutine()
        {
            if (_routine == null) return;
            StopCoroutine(_routine);
            _routine = null;
        }

        private IEnumerator PunchRoutine()
        {
            float half = duration * 0.35f;
            float back = duration - half;

            for (float t = 0f; t < half; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / half);
                transform.localScale = _baseScale * Mathf.Lerp(1f, peak, k);
                yield return null;
            }
            for (float t = 0f; t < back; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / back);
                transform.localScale = _baseScale * Mathf.Lerp(peak, 1f, k);
                yield return null;
            }

            transform.localScale = _baseScale;
            _routine = null;
        }

        private IEnumerator LoopRoutine()
        {
            while (true)
            {
                float t = 0f;
                while (t < loopPeriod)
                {
                    t += Time.unscaledDeltaTime;
                    float phase = (Mathf.Sin(t / loopPeriod * Mathf.PI * 2f) + 1f) * 0.5f;
                    transform.localScale = _baseScale * Mathf.Lerp(1f, peak, phase);
                    yield return null;
                }
            }
        }
    }
}
