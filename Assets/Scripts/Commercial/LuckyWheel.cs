using System;
using Ade_Framework;
using Ade_Framework.Integration;
using Ade_Framework.Jczw;

public enum WheelPrizeKind { Tickets = 1, Stamina, Coins }

internal readonly struct WheelPrize
{
    public readonly WheelPrizeKind Kind;
    public readonly int Amount;
    public readonly decimal Weight;

    public WheelPrize(WheelPrizeKind kind, int amount, decimal weight)
    {
        Kind = kind;
        Amount = amount;
        Weight = weight;
    }

    public string Name => Kind == WheelPrizeKind.Tickets ? "兑换票" : Kind == WheelPrizeKind.Stamina ? "体力" : "金币";
}

internal static class LuckyWheel
{
    public const int CoinCost = 100;
    public const int CoinSpinsPerDay = 3;
    public const int DailyLimit = 40;
    public const int SectorCount = 8;
    public const float SectorAngle = 360f / SectorCount;

    public static readonly WheelPrize[] DefaultPrizes =
    {
        new WheelPrize(WheelPrizeKind.Tickets, 200, 1m),
        new WheelPrize(WheelPrizeKind.Tickets, 50, 5m),
        new WheelPrize(WheelPrizeKind.Tickets, 10, 10m),
        new WheelPrize(WheelPrizeKind.Tickets, 5, 34m),
        new WheelPrize(WheelPrizeKind.Stamina, 5, 20m),
        new WheelPrize(WheelPrizeKind.Stamina, 10, 15m),
        new WheelPrize(WheelPrizeKind.Stamina, 15, 10m),
        new WheelPrize(WheelPrizeKind.Stamina, 100, 5m)
    };

    public static string CurrentDay()
    {
        var now = DateTimeOffset.UtcNow;
        if (ConfigManager.TryGetInstance(out var manager)
            && manager.TryGetConfig(nameof(AdeDateConfig), out AdeDateConfig config)
            && config.TryGetCurrentServerTime(out var serverTime)) now = serverTime;
        return AdeOperationsState.GetDailyPeriodKey(now);
    }

    public static decimal TotalWeight(WheelPrize[] prizes)
    {
        decimal total = 0m;
        foreach (var prize in prizes) total += prize.Weight;
        return total;
    }

    public static int Select(WheelPrize[] prizes, double sample)
    {
        decimal remaining = (decimal)sample * TotalWeight(prizes);
        int last = 0;
        for (int i = 0; i < prizes.Length; i++)
        {
            if (prizes[i].Weight <= 0m) continue;
            last = i;
            if (remaining < prizes[i].Weight) return i;
            remaining -= prizes[i].Weight;
        }
        return last;
    }

    public static bool TryReadConfig(JczwLotteryConfigData config, long projectId, out WheelPrize[] prizes)
    {
        prizes = null;
        if (config?.items == null || projectId <= 0 || config.project_id != projectId
            || config.item_count != SectorCount || config.items.Length != SectorCount
            || config.probability_total <= 0m) return false;

        var items = new WheelPrize[SectorCount];
        var seen = new bool[SectorCount];
        decimal total = 0m;
        for (int i = 0; i < items.Length; i++)
        {
            var item = config.items[i];
            if (item == null || item.ID < 101 || item.ID >= 101 + SectorCount || seen[item.ID - 101]
                || item.Probability < 0m || item.Probability > config.probability_total || item.CreditsUnm < 0
                || item.RewardID == null || item.RewardCount == null
                || item.RewardID.Length != item.RewardCount.Length || item.Probability > config.probability_total - total) return false;
            seen[item.ID - 101] = true;

            WheelPrizeKind kind;
            int amount;
            if (item.CreditsUnm > 0 && item.RewardID.Length == 0)
            {
                kind = WheelPrizeKind.Tickets;
                amount = item.CreditsUnm;
            }
            else if (item.CreditsUnm == 0 && item.RewardID.Length == 1
                && (item.RewardID[0] == 101 || item.RewardID[0] == 102) && item.RewardCount[0] > 0)
            {
                kind = item.RewardID[0] == 101 ? WheelPrizeKind.Coins : WheelPrizeKind.Stamina;
                amount = item.RewardCount[0];
            }
            else return false;

            items[i] = new WheelPrize(kind, amount, item.Probability);
            total += item.Probability;
        }

        if (total != config.probability_total) return false;
        prizes = items;
        return true;
    }
}
