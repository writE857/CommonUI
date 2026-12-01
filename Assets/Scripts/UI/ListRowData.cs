/// <summary>列表弹窗的一行数据。所有字段可选，按需显示对应的节点。</summary>
public struct ListRowData
{
    /// <summary>名次，大于 0 时才显示名次徽章。</summary>
    public int rank;

    /// <summary>主标题（昵称 / 任务名 / 图鉴名）。</summary>
    public string title;

    /// <summary>次要说明（副标题 / 任务描述）。</summary>
    public string subtitle;

    /// <summary>右侧数值（分数 / 数量）。</summary>
    public string value;

    /// <summary>奖励数量文字，显示在奖励图标右下角，例如「×20」。</summary>
    public string reward;

    /// <summary>奖励名称，显示在奖励图标右侧，例如「金币」。</summary>
    public string rewardName;

    /// <summary>进度文字，例如「3/10」。</summary>
    public string progressText;

    /// <summary>进度比例 0~1；小于 0 表示不显示进度条。</summary>
    public float progress;

    /// <summary>是否显示图标占位。</summary>
    public bool icon;
    /// <summary>图标 sprite；为空时保留占位色块。</summary>
    public UnityEngine.Sprite iconSprite;

    /// <summary>是否显示右侧操作按钮。</summary>
    public bool action;

    /// <summary>操作按钮文字。</summary>
    public string actionLabel;

    /// <summary>操作按钮是否可点（条件未达成 / 已领完时为 false，按钮置灰）。</summary>
    public bool actionEnabled;
}
