using System;

/// <summary>
/// 商业化数值与存储键。集中在这里便于对标调参；全部使用独立 PlayerPrefs 键，
/// 不写进 PlayerSaveData，避免动存档 schema（version）与云档迁移。
/// </summary>
public static class CommercialRules
{
    // —— 离线收益 ——
    public const string OfflineLastSeenKey = "comm_offline_last_seen_utc";
    public const string OfflineClaimDateKey = "comm_offline_claim_date";
    /// <summary>离线满 1 分钟才开始给收益，避免切后台瞬间领奖。</summary>
    public const int OfflineMinSeconds = 60;
    /// <summary>离线收益上限 8 小时，防止长时间挂机刷金币。</summary>
    public const int OfflineMaxSeconds = 8 * 60 * 60;
    /// <summary>每 N 秒离线折算 1 金币。</summary>
    public const int OfflineSecondsPerCoin = 90;
    /// <summary>看广告翻倍倍率。</summary>
    public const int OfflineAdMultiplier = 2;

    // —— 邀请裂变 ——
    public const string InviteCodeKey = "comm_invite_code";
    public const string InviteBindKey = "comm_invite_bind_code";
    public const string InviteAssistDateKey = "comm_invite_assist_date";
    /// <summary>每次成功邀请助力返还的兑换票。</summary>
    public const int InviteAssistTickets = 1;
    /// <summary>邀请码长度（大写字母 + 数字，去掉易混字符）。</summary>
    public const int InviteCodeLength = 6;

    // —— 兑换商城限购 ——
    public const string ShopBoughtPrefix = "comm_shop_bought_";

    /// <summary>本地日期键，用于每日一次的限购/限领。</summary>
    public static string TodayKey => DateTime.Now.ToString("yyyyMMdd");

    /// <summary>商品当日已购数量键。</summary>
    public static string ShopBoughtKey(string productId, string date)
    {
        return ShopBoughtPrefix + productId + "_" + date;
    }
}
