/// <summary>本局的模式：经典（消耗体力）/ 每日挑战（每天一次、免体力、固定鱼群）。</summary>
public enum GameMode
{
    Classic = 0,
    Daily = 1
}

/// <summary>
/// 跨场景保留的玩家进度。
/// 主界面（MainMenu）与游戏界面（Gameplay）是两个独立场景，切场景会销毁并重建整棵 UI，
/// 但体力 / 金币 / 兑换票 / 任务进度不能跟着重置，所以状态放在这里用静态字段持有。
/// 纯 C# 对象，不依赖 DontDestroyOnLoad 的 GameObject，场景切换后依然存活。
/// </summary>
public static class GameContext
{
    private static GameConfig _config;
    private static TaskConfig _taskConfig;

    public static PlayerState State { get; private set; }
    public static TaskSystem Tasks { get; private set; }

    /// <summary>商业化服务：离线收益 / 邀请裂变 / 兑换商城，与进度一样跨场景复用。</summary>
    public static OfflineRewardService Offline { get; private set; }
    public static InviteService Invite { get; private set; }
    public static ShopService Shop { get; private set; }

    /// <summary>
    /// 这一局要开什么模式。主界面点「每日挑战 / 经典模式」时写好，玩法场景读它开局；
    /// 回主界面时复位成 Classic，避免下一局误判。
    /// </summary>
    public static GameMode Mode = GameMode.Classic;

    /// <summary>首次进入任意场景时创建；之后切场景复用同一份实例。</summary>
    public static void Ensure(GameConfig config, TaskConfig taskConfig)
    {
        if (State != null && _config == config && _taskConfig == taskConfig) return;

        _config = config;
        _taskConfig = taskConfig;
        State = new PlayerState(config);
        Tasks = new TaskSystem(config, taskConfig, State);
        Offline = null;
        Invite = null;
        Shop = null;
    }

    /// <summary>
    /// 商业化服务装配：由 GameBootstrap 在拿到平台服务后调用， Editor 工具脚本无需调用。
    /// 服务持有 PlayerState 与广告/分享接口，跨场景随 GameContext 静态复用。
    /// </summary>
    public static void EnsureCommercial(IAdService ads, IShareService shares)
    {
        if (State == null) return;
        Offline = new OfflineRewardService(State, ads);
        Invite = new InviteService(State, shares);
        Shop = new ShopService(State);
    }

    /// <summary>彻底重置进度（调试或「退出到登录」时用）。</summary>
    public static void Reset()
    {
        _config = null;
        _taskConfig = null;
        State = null;
        Tasks = null;
        Offline = null;
        Invite = null;
        Shop = null;
    }
}
