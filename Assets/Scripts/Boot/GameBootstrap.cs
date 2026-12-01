using UnityEngine;
using UnityEngine.UI;
/// <summary>唯一装配入口：由场景中的 GameRoot 挂载，固定顺序初始化各系统。</summary>
public sealed class GameBootstrap : MonoBehaviour
{
    // AdeSDK 常驻单例只需初始化一次；静态标记跨场景保留，避免每个场景重复 Init。
    private static bool _adeFrameworkInited;

    [SerializeField] private GameConfig config;
    [SerializeField] private UITheme theme;
    [SerializeField] private TaskConfig tasks;
    [SerializeField] private GameObject canvasPrefab;
    [SerializeField] private MockPlatformServices platform;

    [Tooltip("本场景启动后显示的页面。主界面场景选 Main，游戏界面场景选 Gameplay。")]
    [SerializeField] private PageId bootPage = PageId.Main;

    private void Awake()
    {
        if (config == null || theme == null || tasks == null)
        {
            Debug.LogError("[GameBootstrap] config/theme/tasks missing");
            enabled = false;
            return;
        }
        if (platform == null) platform = gameObject.AddComponent<MockPlatformServices>();

        // 确保 Ade 框架已初始化：正常发布走 EntryScene → AdeSDK.Init；
        // 编辑器里直接打开 MainMenu/Gameplay 点 Play 时 EntryScene 不会跑，这里补一次
        // 无场景跳转的初始化（回调传 null，Init 内部 callback?.Invoke() 空安全），
        // 让运营按钮在任何启动路径下都能打开 Ade 真面板。
        EnsureAdeFrameworkReady();

        // 场景里已经烘焙好 UI（Hierarchy 里能直接看到）时直接复用，不再实例化第二份。
        CommonUIRoot root = GetComponentInChildren<CommonUIRoot>(true);
        if (root == null)
        {
            GameObject canvas = canvasPrefab != null
                ? Instantiate(canvasPrefab, transform)
                : CreateFallbackCanvas();
            root = canvas.GetComponent<CommonUIRoot>();
        }

        if (root == null)
        {
            Debug.LogError("[GameBootstrap] CommonUIRoot missing on canvas prefab");
            enabled = false;
            return;
        }

        // 进度走跨场景单例：从主界面切到游戏界面后，体力 / 金币 / 任务进度不会被重置。
        GameContext.Ensure(config, tasks);

        var state = GameContext.State;
        state.UpdateStaminaRecovery();
        var taskSystem = GameContext.Tasks;
        var session = new GameSession(config, state, taskSystem);

        // 广告/分享套埋点装饰器：所有投放位自动记点，业务调用点无需改动。
        var ads = new TrackedAdService(platform);
        var shares = new TrackedShareService(platform);
        GameContext.EnsureCommercial(ads, shares);
        GameContext.Offline.OnForeground();

        GameAnalytics.Track(GameAnalytics.Event.Launch, "page", bootPage.ToString());
        root.Initialize(config, theme, state, taskSystem, session, ads, shares, platform, bootPage);

        // 结算后立刻切场景时，Toast 会随旧场景一起销毁，这里补弹一次。
        SceneFlow.FlushPendingToast(root);
        SceneFlow.FlushPendingRewardFlight(root);

        Debug.Log("[GameBootstrap] ready, unity=2022.3.62f3, scene=" +
                  UnityEngine.SceneManagement.SceneManager.GetActiveScene().name +
                  ", page=" + bootPage +
                  ", stamina=" + state.Stamina + "/" + state.MaxStamina +
                  ", coins=" + state.Coins + ", tickets=" + state.Tickets);
    }

    private static void EnsureAdeFrameworkReady()
    {
        // AdeSDK 是常驻单例，整套框架（广告/配置/音频/GlobalCanvas）只需初始化一次。
        try
        {
            if (!_adeFrameworkInited)
            {
                Ade_Framework.AdeSDK.Instance.Init(null);
                _adeFrameworkInited = true;
            }
        }
        catch (System.Exception error)
        {
            Debug.LogWarning("[GameBootstrap] Ade 框架初始化失败，运营按钮回退自研弹窗：" + error.Message);
        }
    }

    private GameObject CreateFallbackCanvas()
    {
        Debug.LogWarning("[GameBootstrap] canvas prefab missing, building hierarchy at runtime");
        GameObject go = new GameObject("CommonCanvas", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CommonUIRoot));
        go.transform.SetParent(transform, false);
        CommonUIRoot root = go.GetComponent<CommonUIRoot>();
        UILayoutFactory.Build(root, theme, config);
        return go;
    }
}
