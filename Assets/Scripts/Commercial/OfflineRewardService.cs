using System;
using UnityEngine;

/// <summary>
/// 离线收益：按上次在线时间折算金币，可直领或看广告翻倍，每天限一次。
/// 数据走独立 PlayerPrefs 键，不进 PlayerSaveData；发奖最终落到 PlayerState.AddCoins。
/// </summary>
public sealed class OfflineRewardService
{
    private readonly PlayerState _state;
    private readonly IAdService _ads;

    public OfflineRewardService(PlayerState state, IAdService ads)
    {
        _state = state;
        _ads = ads;
    }

    /// <summary>冷启动标记，避免场景切换时的 MarkActive 覆盖掉本局要结算的 lastSeen。</summary>
    private static bool _sessionStarted;

    private static string LastSeen
    {
        get => PlayerPrefs.GetString(CommercialRules.OfflineLastSeenKey, string.Empty);
        set => PlayerPrefs.SetString(CommercialRules.OfflineLastSeenKey, value);
    }

    /// <summary>今天是否已经领取过离线收益。</summary>
    public bool ClaimedToday => PlayerPrefs.GetString(CommercialRules.OfflineClaimDateKey, string.Empty)
                                == CommercialRules.TodayKey;

    /// <summary>当前可领金币数；无离线时长或今天已领时为 0。</summary>
    public int PendingCoins
    {
        get
        {
            if (ClaimedToday) return 0;
            string raw = LastSeen;
            if (string.IsNullOrEmpty(raw) || !long.TryParse(raw, out long ticks)) return 0;

            DateTime last = new DateTime(ticks, DateTimeKind.Utc);
            double seconds = (DateTime.UtcNow - last).TotalSeconds;
            if (seconds < CommercialRules.OfflineMinSeconds) return 0;

            int capped = (int)Math.Min(seconds, CommercialRules.OfflineMaxSeconds);
            return Mathf.Max(1, capped / CommercialRules.OfflineSecondsPerCoin);
        }
    }

    /// <summary>
    /// 进入前台时调用：冷启动时计算离线收益后写 now；同一进程内后续场景加载不覆盖。
    /// 计算必须在 MarkActive 之前完成，否则离线时长会被清零。
    /// </summary>
    public void OnForeground()
    {
        if (_sessionStarted) return;
        _sessionStarted = true;

        int pending = PendingCoins;
        if (pending > 0)
        {
            Debug.Log($"[OfflineReward] pending coins={pending}");
            GameAnalytics.Track(GameAnalytics.Event.OfflineOpen, "coins", pending.ToString());
        }
        MarkActive();
    }

    /// <summary>记下当前时间作为下次离线收益的起点。领取成功后也会调用。</summary>
    public void MarkActive()
    {
        LastSeen = DateTime.UtcNow.Ticks.ToString();
        PlayerPrefs.Save();
    }

    public bool CanClaim => PendingCoins > 0;

    /// <summary>直接领取基础档。</summary>
    public bool Claim()
    {
        int coins = PendingCoins;
        if (coins <= 0) return false;
        Grant(coins, "1");
        return true;
    }

    /// <summary>看广告翻倍领取；广告未完成则不发奖。</summary>
    public void ClaimDouble()
    {
        int coins = PendingCoins;
        if (coins <= 0) return;
        _ads.Play("offline_double_ad", success =>
        {
            if (!success)
            {
                Debug.Log("[OfflineReward] double ad not completed, no reward");
                return;
            }
            Grant(coins * CommercialRules.OfflineAdMultiplier, "2");
        });
    }

    private void Grant(int coins, string multiplier)
    {
        _state.AddCoins(coins);
        PlayerPrefs.SetString(CommercialRules.OfflineClaimDateKey, CommercialRules.TodayKey);
        MarkActive();
        GameAnalytics.Track(GameAnalytics.Event.OfflineClaim,
            "coins", coins.ToString(), "multiplier", multiplier);
        Debug.Log($"[OfflineReward] claimed coins={coins}, multiplier={multiplier}");
    }
}
