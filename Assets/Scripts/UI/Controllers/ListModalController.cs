using UnityEngine;

/// <summary>
/// 列表型弹窗窗口控制器（排行榜 / 任务 / 图鉴一级目录）。
/// 行内容由数据驱动，按钮只负责关自己这一层。
/// </summary>
public sealed class ListModalController : UIWindowController
{
    public void OnCloseClicked()
    {
        if (Root != null) Root.CloseTopListModal();
    }

    public void OnBackdropClicked()
    {
        if (Root != null) Root.CloseTopListModal();
    }
}
