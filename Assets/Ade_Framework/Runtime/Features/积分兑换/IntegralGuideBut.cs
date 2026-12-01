using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 兑换商城入口：点击直接打开 IntegralGuideUI.prefab（Ade 兑换引导弹窗）。
/// 平台判断、登录状态、小程序跳转都交给弹窗自身处理，入口不再做旧的那套显隐/导航逻辑。
/// </summary>
public class IntegralGuideBut : MonoBehaviour
{
    private Button guideButton;
    private bool isInitialized;

    private void Awake()
    {
        Initialize();
    }

    public void Initialize()
    {
        if (isInitialized)
        {
            return;
        }

        isInitialized = true;
        guideButton = GetComponent<Button>();
        if (guideButton == null)
        {
            gameObject.SetActive(false);
            return;
        }

        guideButton.onClick.RemoveListener(OpenGuide);
        guideButton.onClick.AddListener(OpenGuide);
        guideButton.interactable = true;
    }

    private void OnDestroy()
    {
        if (guideButton != null)
        {
            guideButton.onClick.RemoveListener(OpenGuide);
        }
    }

    private void OpenGuide()
    {
        IntegralGuidePlane.Instance.Show();
    }
}
