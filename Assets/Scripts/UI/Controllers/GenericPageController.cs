using UnityEngine;

/// <summary>
/// 二级页窗口控制器（排行榜 / 任务 / 图鉴 / 商城共用 GenericPageView 结构）。
/// 页头右上角的 X 在预制体 Inspector 里绑到 <see cref="CloseToMain"/>。
/// </summary>
public sealed class GenericPageController : UIWindowController
{
    /// <summary>右上角 X：回主界面。</summary>
    public void CloseToMain()
    {
        if (Root != null) Root.ShowPage(PageId.Main);
    }
}
