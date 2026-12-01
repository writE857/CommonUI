using UnityEngine;

/// <summary>
/// 通用弹窗窗口控制器（Modal0/1/2 与图鉴二级网格页共用一套 ModalView 结构）。
/// 四个按钮在预制体 Inspector 里绑到 <see cref="OnPrimaryClicked"/> 等方法；
/// 具体要执行什么由「打开弹窗的那个窗口」通过 SetupModal / SetActions 注入，
/// 因此代码里既没有集中式按钮注册表，也没有一个弹窗类被业务动作污染。
/// </summary>
public sealed class ModalController : UIWindowController
{
    private System.Action _primary;
    private System.Action _secondary;
    private System.Action _close;
    private System.Action _backdrop;

    /// <summary>
    /// 注入本次打开弹窗要执行的按钮动作。传 null 表示该按钮点了不做任何事（与原版空实现一致）。
    /// </summary>
    public void SetActions(System.Action primary = null, System.Action secondary = null,
        System.Action close = null, System.Action backdrop = null)
    {
        _primary = primary;
        _secondary = secondary;
        _close = close;
        _backdrop = backdrop;
    }

    public void OnPrimaryClicked()
    {
        System.Action action = _primary;
        if (action != null) action();
    }

    public void OnSecondaryClicked()
    {
        System.Action action = _secondary;
        if (action != null) action();
    }

    /// <summary>右上角 X。默认关掉栈顶弹窗；图鉴二级页注入「整个图鉴一起关」。</summary>
    public void OnCloseClicked()
    {
        System.Action action = _close;
        if (action != null) { action(); return; }
        if (Root != null) Root.CloseTopModal();
    }

    /// <summary>遮罩点击。默认等同右上角 X。</summary>
    public void OnBackdropClicked()
    {
        System.Action action = _backdrop;
        if (action != null) { action(); return; }
        if (Root != null) Root.CloseTopModal();
    }

    // 设置弹窗里的三个开关：预制体 Inspector 把 Toggle.onValueChanged 绑到这里。
    public void OnMusicToggle(bool value)
    {
        if (State != null) State.SetMusic(value);
    }

    public void OnSfxToggle(bool value)
    {
        if (State != null) State.SetSfx(value);
    }

    public void OnVibrationToggle(bool value)
    {
        if (State != null) State.SetVibration(value);
    }
}
