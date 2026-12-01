using UnityEngine;
using UnityEngine.SceneManagement;
/// <summary>
/// 两个场景之间的跳转入口：主界面 ↔ 游戏界面。
/// 场景名必须与 Build Settings 里的名字一致（Assets/Scenes/MainMenu.unity / Gameplay.unity）。
/// </summary>
public static class SceneFlow
{
    public const string MainMenuScene = "MainMenu";
    public const string GameplayScene = "Gameplay";

    /// <summary>
    /// 跨场景 Toast：结算后立刻切场景，在旧场景弹的提示会跟着场景一起销毁，
    /// 所以先存一条文案，新场景 UI 初始化完成后再补弹。
    /// </summary>
    public static string PendingToast { get; set; }

    private static int pendingCoins;
    private static int pendingTickets;
    private static Vector2 pendingCoinOrigin;
    private static Vector2 pendingTicketOrigin;

    public static void QueueRewardFlight(int coins, Vector2 coinOrigin, int tickets, Vector2 ticketOrigin)
    {
        pendingCoins = coins;
        pendingCoinOrigin = coinOrigin;
        pendingTickets = tickets;
        pendingTicketOrigin = ticketOrigin;
    }

    public static void FlushPendingRewardFlight(CommonUIRoot root)
    {
        if (root == null || root.CurrentPage != PageId.Main || (pendingCoins <= 0 && pendingTickets <= 0))
            return;

        root.PlaySettlementReward(pendingCoins, pendingCoinOrigin, pendingTickets, pendingTicketOrigin);
        pendingCoins = 0;
        pendingTickets = 0;
    }

    /// <summary>进入游戏界面场景。</summary>
    public static void LoadGameplay()
    {
        Load(GameplayScene);
    }

    /// <summary>回到主界面场景。</summary>
    public static void LoadMainMenu()
    {
        // 回主界面等于退出本局，模式复位成经典，避免下一局误用每日挑战的规则和奖励。
        GameContext.Mode = GameMode.Classic;
        Load(MainMenuScene);
    }

    private static void Load(string sceneName)
    {
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError("[SceneFlow] scene not in Build Settings: " + sceneName +
                           "（请在 Build Settings 里勾选 Assets/Scenes/" + sceneName + ".unity）");
            return;
        }
        SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
    }

    /// <summary>新场景 UI 初始化完成后调用：把待补弹的 Toast 弹出来并清空。</summary>
    public static void FlushPendingToast(CommonUIRoot root)
    {
        if (root == null || string.IsNullOrEmpty(PendingToast)) return;
        string message = PendingToast;
        PendingToast = null;
        root.ShowToast(message);
    }
}
