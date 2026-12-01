/// <summary>
/// 玩法页的尺寸真源（设计像素，1080 宽画布）。
///
/// 为什么单独抽出来：同一套数字有两处消费者——
/// 1) 构建期 <see cref="UILayoutFactory.BuildGameplayPage"/> 生成 prefab；
/// 2) 运行期 <see cref="GameplayPageView.EnsureLayout"/> 修补缺失的锚点 / 贴底工具栏。
/// 如果两边各写一份，prefab 没重建时运行期就修不对，两层还会各自漂移。
/// </summary>
public static class GameplayMetrics
{
    /// <summary>关卡提示文字区域高度。</summary>
    public const float DayBarHeight = 48f;

    /// <summary>订单托盘。</summary>
    public const float OrderCardWidth = 310f;
    public const float OrderCardHeight = 155f;
    public const float OrderCardGap = 16f;
    public const float OrderCardTop = 115f;
    public const float OrderCardScale = 0.8f;

    /// <summary>剩余鱼篓条。</summary>
    public const float BasketBarWidth = 1005f;
    public const float BasketBarHeight = 32f;
    public const float BasketBarTop = 270f;

    /// <summary>鱼塘：顶部固定、底边让给工具栏，中间高度随屏幕拉伸。</summary>
    public const float PondTop = 445f;
    public const float PondWidth = 900f;
    public const float GrassPondTop = 0.38f;
    public const float GrassPondBottom = 0.86f;
    public const float SandPondTop = 800f;

    /// <summary>每日挑战的水面顶边：水线在石头圈中部，上方还要留退潮的泡沫痕。</summary>
    public const float SandWaterTop = 600f;

    /// <summary>每日挑战的鱼塘底边：整块都是水，鱼可以游到红珠线上方。</summary>
    public const float SandPondBottom = 380f;

    /// <summary>暂存格行：紧贴鱼篓条下方，整行居中。</summary>
    public const float SlotSideInset = 40f;
    public const float SlotTop = 300f;
    public const float SlotWidth = 115f;
    public const float SlotHeight = 135f;
    public const float SlotGap = 9f;

    /// <summary>底部道具卡：贴页面底，屏幕再高也不会悬空。</summary>
    public const float ToolWidth = 258f;
    public const float ToolHeight = 116f;
    public const float ToolSpacing = 270f;
    public const float ToolBottom = 28f;

    /// <summary>鱼塘下缘到道具卡上缘的间距。</summary>
    public const float GapPondTool = 54f;

    /// <summary>奶油板比鱼塘下缘多出的一点边。</summary>
    public const float BoardPad = 22f;

    /// <summary>页面底往上到鱼塘下缘的距离＝工具栏高度 + 间距。</summary>
    public const float BottomInset = ToolBottom + ToolHeight + GapPondTool;
}
