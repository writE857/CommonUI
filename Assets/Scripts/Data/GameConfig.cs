using UnityEngine;

// @trace NUM-001, NUM-002, UI-014, MECH-001
[CreateAssetMenu(fileName = "GameConfig", menuName = "Common UI/Game Config")]
public sealed class GameConfig : ScriptableObject
{
    [Header("体力")]
    [Min(1), Tooltip("体力随时间自然恢复的上限，领取奖励可以超过。")] public int maxStamina = 30;
    [Min(1f)] public float staminaRecoverSeconds = 60f;
    [Min(0)] public int startStaminaCost = 5;
    [Min(0)] public int adStaminaReward = 10;
    [Min(0)] public int shareStaminaReward = 10;
    [Min(0)] public int adCoinReward = 200;

    [Header("兑换票 / 奖励")]
    [Min(0)] public int adTicketReward = 1;
    [Min(0)] public int shareTicketReward = 1;
    [Min(1)] public int giftTicketGoal = 150;
    [Min(1)] public int doubleRewardMultiplier = 2;
    [Min(0)] public int settlementCoinReward = 100;

    [Header("胜利奖励")]
    [Min(0)] public int winCoinReward = 200;
    [Min(0)] public int winTicketReward = 1;

    [Header("每日挑战（每天一次，免体力，固定鱼群）")]
    [Tooltip("鱼篓初始容量：比经典模式少 1 格，更容易爆篓。")]
    [Range(1, 8)] public int dailyBasketCapacity = 4;
    [Min(0)] public int dailyCoinReward = 200;
    [Min(0)] public int dailyTicketReward = 2;

    [Header("结算 / 掉落")]
    [Min(0f)] public float failCountdownSeconds = 5f;
    [Min(0.5f)] public float ticketDropIntervalSeconds = 8f;
    [Min(0.5f)] public float ticketDropFallSeconds = 3.5f;
    [Min(1)] public int maxActiveTickets = 1;

    [Header("摸鱼玩法（对齐网页版）")]
    [Tooltip("显示在玩法页的关卡编号；经典模式和每日挑战每局各有 120 条鱼、8 种鱼，每种完成 5 张订单。")]
    [Range(1, 9)] public int pondLevel = 4;

    [Header("布局（竖屏）")]
    public Vector2 referenceResolution = new Vector2(1080f, 1920f);
    [Min(20f)] public float minTouchSize = 44f;

    [Header("动画（参考 Lyrics_Connect 的轻量补间约定）")]
    [Min(0f)] public float popDuration = 0.28f;
    [Range(0.05f, 0.99f)] public float popFrom = 0.7f;
    [Min(0.1f)] public float popBounce = 2.6f;
    [Min(0f)] public float fadeDuration = 0.18f;

    private void OnValidate()
    {
        maxStamina = Mathf.Max(1, maxStamina);
        staminaRecoverSeconds = Mathf.Max(1f, staminaRecoverSeconds);
        startStaminaCost = Mathf.Clamp(startStaminaCost, 0, maxStamina);
        adStaminaReward = Mathf.Max(0, adStaminaReward);
        shareStaminaReward = Mathf.Max(0, shareStaminaReward);
        adCoinReward = Mathf.Max(0, adCoinReward);
        adTicketReward = Mathf.Max(0, adTicketReward);
        shareTicketReward = Mathf.Max(0, shareTicketReward);
        giftTicketGoal = Mathf.Max(1, giftTicketGoal);
        doubleRewardMultiplier = Mathf.Max(1, doubleRewardMultiplier);
        winCoinReward = Mathf.Max(0, winCoinReward);
        winTicketReward = Mathf.Max(0, winTicketReward);
        dailyBasketCapacity = Mathf.Clamp(dailyBasketCapacity, 1, 8);
        dailyCoinReward = Mathf.Max(0, dailyCoinReward);
        dailyTicketReward = Mathf.Max(0, dailyTicketReward);
        failCountdownSeconds = Mathf.Max(0f, failCountdownSeconds);
        ticketDropIntervalSeconds = Mathf.Max(0.5f, ticketDropIntervalSeconds);
        ticketDropFallSeconds = Mathf.Max(0.5f, ticketDropFallSeconds);
        maxActiveTickets = Mathf.Max(1, maxActiveTickets);
        minTouchSize = Mathf.Max(20f, minTouchSize);
        referenceResolution = new Vector2(Mathf.Max(360f, referenceResolution.x), Mathf.Max(480f, referenceResolution.y));
    }
}
