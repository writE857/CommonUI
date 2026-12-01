using System.Collections;
using UnityEngine;

/// <summary>
/// 兑换商城页的转接层：旧的自研商城页一被打开，就弹出 Ade 的 IntegralGuideUI.prefab，
/// 并在下一帧把底层页面切回主界面，这样关掉弹窗后不会停在旧商城页上。
/// 「去兑换」的点击绑定仍然留在 CommonUIRoot.Actions 里，不改一行代码。
/// </summary>
public class IntegralGuideRedirect : MonoBehaviour
{
    private bool redirecting;

    private void OnEnable()
    {
        if (!Application.isPlaying || redirecting)
        {
            return;
        }

        redirecting = true;
        IntegralGuidePlane.Instance.Show();
        // 不能在 ShowPage(Shop) 的循环里再调 ShowPage(Main)：外层循环会把它覆盖回去。
        StartCoroutine(ReturnToMainNextFrame());
    }

    private void OnDisable()
    {
        redirecting = false;
    }

    private IEnumerator ReturnToMainNextFrame()
    {
        yield return null;
        CommonUIRoot root = FindObjectOfType<CommonUIRoot>();
        if (root != null)
        {
            root.ShowPage(PageId.Main);
        }
    }
}
