using UnityEngine;

/// <summary>
/// 排行榜窗口控制器：Ade_TT 下交给 GlobalCanvas，否则打开排行榜列表弹窗。
/// 按钮由预制体 Inspector 绑定，代码里不注册 UnityEvent。
/// </summary>
public sealed class RankController : UIWindowController
{
    public void OpenRankModal()
    {
#if Ade_TT
        if (Ade_Framework.GlobalCanvas.Instance != null)
        {
            Ade_Framework.GlobalCanvas.Instance.OpenUI(nameof(RankUI), Ade_Framework.UILayer.MiddleTop);
            return;
        }
#endif
        ListModalView modal = Root.FindListModal(CommonUIRoot.ListModalIndex.Rank);
        if (modal == null) return;
        modal.onRowClicked = null;
        modal.onActionClicked = null;
        Root.OpenListModal(modal, "排行榜", CommonUIRoot.BuildRankRows());
    }
}
