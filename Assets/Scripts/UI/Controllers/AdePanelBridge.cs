using UnityEngine;

/// <summary>
/// Ade 面板统一入口：主菜单各 Ade 面板的打开/关闭收敛到一个控制器，
/// 预制体按钮直接绑定下面的 public void 方法。
/// </summary>
public sealed class AdePanelBridge : UIWindowController
{
    /// <summary>统一打开 Ade 面板；layer 为 Ade_Framework.UILayer 的整型值。</summary>
    public void OpenAdePanel(string panelName, int layer)
    {
        if (Ade_Framework.GlobalCanvas.Instance == null)
        {
            Root.ShowToast("面板暂不可用");
            return;
        }
        Ade_Framework.GlobalCanvas.Instance.OpenUI(panelName, (Ade_Framework.UILayer)layer);
    }

    /// <summary>统一关闭 Ade 面板。</summary>
    public void CloseAdePanel(string panelName)
    {
        if (Ade_Framework.GlobalCanvas.Instance == null)
        {
            Root.ShowToast("面板暂不可用");
            return;
        }
        Ade_Framework.GlobalCanvas.Instance.CloseUI(panelName);
    }

    // 常用面板入口：预制体按钮直接绑定

    public void OpenRankAde() => OpenAdePanel(PathDataNameClass.RankUI, (int)Ade_Framework.UILayer.MiddleTop);

    public void OpenTaskAde() => OpenAdePanel(PathDataNameClass.TaskUI, (int)Ade_Framework.UILayer.Middle);

    public void OpenSigninAde() => OpenAdePanel(PathDataNameClass.SigninUI, (int)Ade_Framework.UILayer.Middle);

    public void OpenShareAde() => OpenAdePanel(PathDataNameClass.ShareUI, (int)Ade_Framework.UILayer.Middle);

    public void OpenSidebarAde() => OpenAdePanel(PathDataNameClass.SidebarUI, (int)Ade_Framework.UILayer.Middle);
}
