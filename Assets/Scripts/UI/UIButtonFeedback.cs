using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>按钮点击反馈：横向压扁回弹，参考参考工程的 Squash，不受 TimeScale 影响。</summary>
[DisallowMultipleComponent]
public sealed class UIButtonFeedback : MonoBehaviour
{
    [SerializeField] private Button button;
    [SerializeField, Range(0.02f, 0.3f)] private float amount = 0.1f;
    [SerializeField, Min(0.05f)] private float duration = 0.2f;

    public void Bind(Button target) { button = target; }

    private void OnEnable()
    {
        if (button != null) button.onClick.AddListener(OnClick);
    }

    private void OnDisable()
    {
        if (button != null) button.onClick.RemoveListener(OnClick);
        transform.localScale = Vector3.one;
    }

    private void OnClick() { StartCoroutine(SquashRoutine()); }

    private IEnumerator SquashRoutine()
    {
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / duration);
            float s = Mathf.Sin(Mathf.PI * k) * amount;
            transform.localScale = new Vector3(1f + s, 1f - s * 0.82f, 1f);
            yield return null;
        }
        transform.localScale = Vector3.one;
    }
}
