using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>商城商品：用兑换票或金币兑换体力/金币/兑换票，每日限购。</summary>
public sealed class ShopProduct
{
    public string id;
    public string title;
    public string subtitle;

    /// <summary>支付货币：ticket 或 coin。</summary>
    public string costType;
    public int cost;

    /// <summary>发放货币：stamina / coin / ticket。</summary>
    public string rewardType;
    public int amount;

    /// <summary>每日限购次数，0 表示不限。</summary>
    public int dailyLimit;
}

/// <summary>
/// 兑换商城逻辑层：商品目录 + 购买服务。商品目录用代码常量（尚无配置资产需求），
/// 支付与发奖全部走 PlayerState 钱包，限购用独立 PlayerPrefs 键，不碰存档 schema。
/// </summary>
public sealed class ShopService
{
    private readonly PlayerState _state;

    public ShopService(PlayerState state)
    {
        _state = state;
    }

    /// <summary>商品目录，顺序即展示顺序。</summary>
    public static readonly ShopProduct[] Products =
    {
        new ShopProduct { id = "stamina_ticket", title = "体力补给", subtitle = "兑换票 ×1 → 体力 +10",
            costType = "ticket", cost = 1, rewardType = "stamina", amount = 10, dailyLimit = 3 },
        new ShopProduct { id = "stamina_coin", title = "金币买体力", subtitle = "金币 ×100 → 体力 +8",
            costType = "coin", cost = 100, rewardType = "stamina", amount = 8, dailyLimit = 2 },
        new ShopProduct { id = "coin_ticket", title = "票换金币", subtitle = "兑换票 ×2 → 金币 +300",
            costType = "ticket", cost = 2, rewardType = "coin", amount = 300, dailyLimit = 0 },
        new ShopProduct { id = "ticket_coin", title = "金币换票", subtitle = "金币 ×500 → 兑换票 +2",
            costType = "coin", cost = 500, rewardType = "ticket", amount = 2, dailyLimit = 2 },
    };

    public int BoughtToday(ShopProduct product)
    {
        if (product == null || string.IsNullOrEmpty(product.id) || product.dailyLimit <= 0) return 0;
        return PlayerPrefs.GetInt(CommercialRules.ShopBoughtKey(product.id, CommercialRules.TodayKey), 0);
    }

    public bool CanBuy(ShopProduct product)
    {
        if (product == null || string.IsNullOrEmpty(product.id) || product.cost <= 0
            || product.amount <= 0 || product.dailyLimit < 0 || !CanGrant(product)) return false;
        if (product.dailyLimit > 0 && BoughtToday(product) >= product.dailyLimit) return false;
        if (product.costType == "ticket") return _state.Tickets >= product.cost;
        if (product.costType == "coin") return _state.Coins >= product.cost;
        return false;
    }

    /// <summary>购买：先扣后发，任一环节失败都不记账。返回是否成功。</summary>
    public bool Buy(ShopProduct product)
    {
        if (!CanBuy(product)) return false;

        if (product.costType == "ticket") _state.AddTickets(-product.cost);
        else _state.AddCoins(-product.cost);

        switch (product.rewardType)
        {
            case "stamina": _state.AddStamina(product.amount); break;
            case "coin": _state.AddCoins(product.amount); break;
            case "ticket": _state.AddTickets(product.amount); break;
            default: return false;
        }

        if (product.dailyLimit > 0)
        {
            string key = CommercialRules.ShopBoughtKey(product.id, CommercialRules.TodayKey);
            PlayerPrefs.SetInt(key, PlayerPrefs.GetInt(key, 0) + 1);
            PlayerPrefs.Save();
        }

        GameAnalytics.Track(GameAnalytics.Event.ShopBuy,
            "product", product.id, "cost", product.cost.ToString(), "amount", product.amount.ToString());
        Debug.Log($"[Shop] bought {product.id}, cost={product.cost}, reward={product.rewardType}+{product.amount}");
        return true;
    }

    private bool CanGrant(ShopProduct product)
    {
        switch (product.rewardType)
        {
            case "stamina": return (long)_state.Stamina + product.amount <= int.MaxValue;
            case "coin": return (long)_state.Coins + product.amount <= int.MaxValue;
            case "ticket": return (long)_state.Tickets + product.amount <= int.MaxValue;
            default: return false;
        }
    }

    /// <summary>商品右侧按钮文案：显示每日限购、奖励容量和余额状态。</summary>
    public string ActionLabel(ShopProduct product)
    {
        if (product == null) return "不可兑换";
        if (product.dailyLimit > 0 && BoughtToday(product) >= product.dailyLimit) return "今日已兑完";
        if (!CanGrant(product)) return "余额已满";
        bool enough = product.costType == "ticket" ? _state.Tickets >= product.cost : _state.Coins >= product.cost;
        return enough ? "兑换" : "不足";
    }
}
