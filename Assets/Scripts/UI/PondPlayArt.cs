using UnityEngine;

/// <summary>局内页面的图形资源。</summary>
public static class PondPlayArt
{
    private const string Folder = "PondPlay/";

    public static Sprite Wood => Load("wood");
    public static Sprite ActiveTray => Load("tray");
    public static Sprite LockedTray => Load("tray_locked");
    public static Sprite Dish => Load("dish");
    public static Sprite OrderTag => Load("order_tag");
    public static Sprite OrderCountBadge => Load("order_count_badge");
    /// <summary>订单卡上的暖色标签牌，现用 Need.png 这张图。</summary>
    public static Sprite OrderBadge => Load("Need");
    public static Sprite OrderIconBackground => Load("order_icon_background");
    public static Sprite ToolGreen => Load("tool_green");
    public static Sprite ToolBlue => Load("tool_blue");

    private static Sprite Load(string name) => Resources.Load<Sprite>(Folder + name);
}
