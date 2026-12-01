using UnityEngine;

/// <summary>
/// 把 FrameworkDemo 的「积分商城」接到 Ade 的 IntegralGuideUI，和 Rent_Pool 一致：
/// Rent_Pool 是 IntegralGuideRedirect —— 积分商城页一被打开就弹这个面板，再把底层退回主界面；
/// 示例里没有独立的商城页，所以直接弹面板。
///
/// Ade 的 UI 只在完整启动链（GameBootstrap）里才会初始化资源表，示例场景没有那条链，
/// 所以这里先把 ResourcesManager 的路径表补齐，否则 LoadSync 会直接空引用。
/// </summary>
public sealed class DemoIntegralBridge : MonoBehaviour
{
    /// <summary>压在 CommonUI 的 Toast(30) 之上，保证面板不会被主界面底图盖住。</summary>
    private const int PanelSortingOrder = 45;

    private bool _ready;

    private void Awake()
    {
        EnsureAdeResources();
        CommonUI.Samples.DemoIntegralPanel.Open = OpenIntegralGuide;
    }

    private void OnDestroy()
    {
        CommonUI.Samples.DemoIntegralPanel.Open = null;
    }

    private void EnsureAdeResources()
    {
        try
        {
            if (Ade_Framework.ResourcesManager.Instance.ResPathData == null)
                Ade_Framework.ResourcesManager.Instance.Init();
            _ready = true;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[DemoIntegralBridge] Ade 资源表初始化失败，积分商店打不开：" + e.Message, this);
        }
    }

    private void OpenIntegralGuide()
    {
        if (!_ready)
        {
            Debug.LogWarning("[DemoIntegralBridge] Ade 未就绪，跳过打开面板", this);
            return;
        }

        Ade_Framework.GlobalCanvas canvas = Ade_Framework.GlobalCanvas.Instance;
        canvas.OpenUI(PathDataNameClass.IntegralGuideUI, Ade_Framework.UILayer.Middle);

        // Ade 面板自带的 Canvas 排序是 0，会被 CommonUI 的页面层盖住，这里抬到最上面。
        Ade_Framework.UIBase panel;
        if (!canvas.UIGameObjects.TryGetValue(PathDataNameClass.IntegralGuideUI, out panel) || panel == null) return;

        Canvas panelCanvas = panel.GetComponent<Canvas>();
        if (panelCanvas == null) panelCanvas = panel.GetComponentInChildren<Canvas>(true);
        if (panelCanvas != null) panelCanvas.sortingOrder = PanelSortingOrder;
    }
}
