/// <summary>列表行的排版风格。三种界面共用同一批节点，按风格显隐并重排。</summary>
public enum ListRowStyle
{
    /// <summary>排行：名次徽章 + 头像 + 昵称 + 右侧分数。</summary>
    Rank = 0,

    /// <summary>任务：左上任务名 / 右上奖励，左下描述 / 右下领取按钮。</summary>
    Task = 1,

    /// <summary>图鉴：左侧图标 + 名称 + 底部进度条。</summary>
    Gallery = 2
}
