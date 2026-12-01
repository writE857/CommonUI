using UnityEngine;

/// <summary>
/// 窗口控制器基类。挂在 Rent_Pool 原版窗口预制体上，负责本窗口自己的按钮/事件。
/// 所有跨窗口、跨服务调用都通过 CommonUIRoot.Instance（服务宿主），按钮绑定写在预制体 Inspector。
/// </summary>
public abstract class UIWindowController : MonoBehaviour
{
    protected CommonUIRoot Root => CommonUIRoot.Instance;
    protected GameConfig Config => Root != null ? Root.Config : null;
    protected UITheme Theme => Root != null ? Root.Theme : null;
    protected PlayerState State => Root != null ? Root.State : null;
    protected TaskSystem Tasks => Root != null ? Root.Tasks : null;
    protected GameSession Session => Root != null ? Root.Session : null;

    protected void ShowToast(string message)
    {
        if (Root != null) Root.ShowToast(message);
    }

    protected void RefreshRoot()
    {
        if (Root != null) Root.Refresh();
    }
}
