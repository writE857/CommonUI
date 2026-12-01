using System;
using UnityEngine;
// @trace NUM-002, UI-014
public sealed class GameSession
{
    private readonly GameConfig _config;
    private readonly PlayerState _state;
    private readonly TaskSystem _tasks;
    private bool _winBaseRewardPaid;
    private bool _winBonusClaimed;

    public event Action Failed;

    /// <summary>通关（胜利）时触发，由 UI 层切到胜利结算。</summary>
    public event Action Won;

    public GameSession(GameConfig config, PlayerState state, TaskSystem tasks)
    {
        _config = config;
        _state = state;
        _tasks = tasks;
    }

    /// <summary>扣体力并开始一局；体力不足时返回 false，由 UI 层弹体力补充弹窗。</summary>
    public bool TryStart()
    {
        if (!_state.TrySpendStamina(_config.startStaminaCost)) return false;
        _tasks.Report("game_start", 1);
        Debug.Log($"[GameSession] started, stamina={_state.Stamina}/{_state.MaxStamina}");
        return true;
    }

    public void SimulateFail()
    {
        _tasks.Report("game_fail", 1);
        Failed?.Invoke();
    }

    /// <summary>失败结算的金币：经典模式给安慰奖，每日挑战免体力进入所以不给。</summary>
    public int SettleCoins => IsDaily ? 0 : Mathf.Max(0, _config.settlementCoinReward);

    public void Settle()
    {
        int coins = SettleCoins;
        _state.AddCoins(coins);
        Debug.Log($"[GameSession] settled, daily={IsDaily}, coins+={coins}");
    }

    /// <summary>演示用：直接判定本局通关，触发胜利结算。</summary>
    public void SimulateWin()
    {
        _tasks.Report("game_win", 1);
        Debug.Log("[GameSession] won");
        Won?.Invoke();
    }

    /// <summary>本局是否为每日挑战（奖励走 GameConfig 的 daily* 数值）。</summary>
    public bool IsDaily => GameContext.Mode == GameMode.Daily;

    /// <summary>通关金币数：每日挑战用 dailyCoinReward，经典模式用 winCoinReward；doubled 再乘倍率。</summary>
    public int WinCoinAmount(bool doubled)
    {
        int baseCoins = IsDaily ? _config.dailyCoinReward : _config.winCoinReward;
        int multiplier = doubled ? Mathf.Max(1, _config.doubleRewardMultiplier) : 1;
        long total = (long)Mathf.Max(0, baseCoins) * multiplier;
        return (int)Math.Min(int.MaxValue, total);
    }

    /// <summary>通关兑换票数（每日挑战多给一张）。</summary>
    public int WinTicketAmount => Mathf.Max(0, IsDaily ? _config.dailyTicketReward : _config.winTicketReward);
    public bool WinBonusClaimed => _winBonusClaimed;

    /// <summary>
    /// 领取通关奖励。doubled 为 true 时金币按 doubleRewardMultiplier 翻倍（兑换票不翻倍）。
    /// 返回实际发放的金币数，供 Toast 文案使用。
    /// </summary>
    public int ClaimWinReward(bool doubled)
    {
        AwardWinReward(out int baseCoins, out int tickets);
        int bonusCoins = doubled ? ClaimWinBonus() : 0;
        Debug.Log($"[GameSession] win reward claimed, daily={IsDaily}, doubled={doubled}, coins+={baseCoins + bonusCoins}, tickets+={tickets}");
        return baseCoins + bonusCoins;
    }

    /// <summary>通关时先发基础金币和兑换票，重复触发结算只会发放一次。</summary>
    public void AwardWinReward(out int coins, out int tickets)
    {
        coins = 0;
        tickets = 0;
        if (_winBaseRewardPaid) return;
        _winBaseRewardPaid = true;

        int coinBefore = _state.Coins;
        int ticketBefore = _state.Tickets;
        _state.AddCoins(WinCoinAmount(false));
        if (WinTicketAmount > 0) _state.AddTickets(WinTicketAmount);
        coins = _state.Coins - coinBefore;
        tickets = _state.Tickets - ticketBefore;
    }

    /// <summary>广告或分享双倍领取只发额外金币，通关基础奖励和兑换票不会重复发。</summary>
    public int ClaimWinBonus()
    {
        if (_winBonusClaimed) return 0;
        AwardWinReward(out _, out _);
        _winBonusClaimed = true;
        int bonus = Mathf.Max(0, WinCoinAmount(true) - WinCoinAmount(false));
        int before = _state.Coins;
        _state.AddCoins(bonus);
        return _state.Coins - before;
    }
}
