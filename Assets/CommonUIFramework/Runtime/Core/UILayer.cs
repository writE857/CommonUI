namespace CommonUI
{
    /// <summary>
    /// UI 层级。值越大越靠上；每个窗口自带 Canvas，通过 sortingOrder 与本枚举对应。
    /// Hud 夹在 Page 和 Dialog 之间：常驻顶栏要盖住页面的整块背景，但不能盖住弹窗和它的遮罩。
    /// </summary>
    public enum UILayer
    {
        Scene = 0,
        Page = 10,
        Hud = 15,
        Dialog = 20,
        Toast = 30,
        System = 40
    }
}
