using UnityEngine;

/// <summary>
/// 把 FrameworkDemo 的「积分商城」接到 Ade 的 IntegralGuideUI，和 Rent_Pool 一致：
/// Rent_Pool 是 IntegralGuideRedirect —— 积分商城页一被打开就弹这个面板，再把底层退回主界面；
/// 示例里没有独立的商城页，所以直接弹面板。
///
/// 这里不占场景节点：用 RuntimeInitializeOnLoadMethod 在进场景前把钩子挂上。
/// Ade 的 UI 只在完整启动链（GameBootstrap）里才会初始化资源表，示例场景没有那条链，
/// 所以第一次真的要开面板时才补 ResourcesManager.Init()，不用就不初始化。
/// </summary>
internal static class DemoIntegralLauncher
{
    /// <summary>压在 CommonUI 的 Toast(30) 之上，保证面板不会被主界面底图盖住。</summary>
    private const int PanelSortingOrder = 45;

    private static bool _ready;
    private static bool _failed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Install()
    {
        // 关掉域重载时静态状态会残留，这里重置一次。
        _ready = false;
        _failed = false;
        CommonUI.Samples.DemoIntegralPanel.Open = OpenIntegralGuide;
    }

    private static bool EnsureAdeResources()
    {
        if (_ready) return true;
        if (_failed) return false;

        try
        {
            if (Ade_Framework.ResourcesManager.Instance.ResPathData == null)
                Ade_Framework.ResourcesManager.Instance.Init();
            _ready = true;
            return true;
        }
        catch (System.Exception e)
        {
            _failed = true;
            Debug.LogWarning("[DemoIntegralLauncher] Ade 资源表初始化失败，积分商店打不开：" + e.Message);
            return false;
        }
    }

    private static void OpenIntegralGuide()
    {
        if (!EnsureAdeResources()) return;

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
