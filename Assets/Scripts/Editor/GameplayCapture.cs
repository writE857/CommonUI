using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// 玩法页排版核对：渲染「刚开局」与「摸了几条」两张 1080×1920 截图到 Logs/shots/。
/// 用法：Unity.exe -batchmode -quit -projectPath &lt;工程&gt; -executeMethod GameplayCapture.Capture
/// 不要加 -nographics，否则没有图形设备，出图是空白。
/// </summary>
public static class GameplayCapture
{
    private const string CanvasPrefab = "Assets/Prefabs/UI/CommonCanvas.prefab";
    private const string HudPrefab = "Assets/Prefabs/UI/Parts/HudBar.prefab";
    private const string GameplayPrefab = "Assets/Prefabs/UI/Parts/GameplayPage.prefab";
    private const string ThemePath = "Assets/Settings/UI/UITheme.asset";
    private const string ConfigPath = "Assets/Settings/UI/GameConfig.asset";
    private const string TaskPath = "Assets/Settings/UI/TaskConfig.asset";
    private const string OutputDir = "Logs/shots";

    public static void Capture() => CaptureSamples(false);

    public static void CaptureClassic()
    {
        GameContext.Mode = GameMode.Classic;
        CaptureSamples(false);
    }

    public static void CaptureShake() => CaptureSamples(true);

    private static void CaptureSamples(bool shake)
    {
        Directory.CreateDirectory(OutputDir);
        GameObject canvasPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CanvasPrefab);
        if (canvasPrefab == null) throw new System.InvalidOperationException("CommonCanvas.prefab missing");

        UITheme theme = AssetDatabase.LoadAssetAtPath<UITheme>(ThemePath);
        GameConfig config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);
        if (theme == null || config == null) throw new System.InvalidOperationException("theme/config missing");

        GameObject canvasGo = (GameObject)PrefabUtility.InstantiatePrefab(canvasPrefab);
        Camera cam = new GameObject("ShotCam", typeof(Camera)).GetComponent<Camera>();
        RenderTexture rt = new RenderTexture(1080, 1920, 24, RenderTextureFormat.ARGB32);
        try
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.20f, 0.33f, 0.31f, 1f);
            cam.orthographic = true;
            // 和场景相机保持一致：PPU=100 时正交 size 必须覆盖 1920px 的设计高度。
            cam.orthographicSize = config.referenceResolution.y / (2f * UILayoutFactory.SpritePixelsPerUnit);
            cam.transform.position = new Vector3(0f, 0f, -1000f);
            cam.targetTexture = rt;

            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 100f;

            UIAssembly asm = canvasGo.GetComponent<UIAssembly>();
            Transform parent = asm.partsRoot != null ? asm.partsRoot : canvasGo.transform;

            // 玩法页的页底由 PondSpriteLayer（世界空间 Sprite）提供。
            // 必须和运行时 ShowPage 一致：关掉 Canvas 里那块不透明兜底，否则会把整个物件层盖住。
            Transform safe = parent != null ? parent.parent : null;
            if (safe != null)
            {
                Transform canvasBg = safe.Find("Background");
                if (canvasBg != null) canvasBg.gameObject.SetActive(false);
            }

            GameObject hudGo = Spawn(HudPrefab, parent);
            HudView hud = hudGo.GetComponentInChildren<HudView>(true);
            if (hud != null)
            {
                hud.backButton.gameObject.SetActive(false);
                hud.settingsButton.gameObject.SetActive(true);
            }

            GameObject pagesGo = new GameObject("Pages", typeof(RectTransform));
            RectTransform pagesRt = (RectTransform)pagesGo.transform;
            pagesRt.SetParent(parent, false);
            pagesRt.anchorMin = Vector2.zero;
            pagesRt.anchorMax = Vector2.one;
            pagesRt.offsetMin = Vector2.zero;
            pagesRt.offsetMax = new Vector2(0f, -UILayoutFactory.HudHeight);

            GameObject pageGo = Spawn(GameplayPrefab, pagesRt);
            GameplayPageView view = pageGo.GetComponent<GameplayPageView>();
            if (view == null) throw new System.InvalidOperationException("GameplayPageView missing");

            view.Configure(theme, config);
            view.BeginRound();
            AdvanceOrderTrucks();
            if (hud != null && hud.backdrop != null)
                hud.backdrop.gameObject.SetActive(PondPlayArt.Wood == null && !view.HasSceneArt);
            if (shake)
            {
                var layer = Object.FindObjectOfType<PondSpriteLayer>();
                RenderTo(cam, rt, "pond-shake-start");
                view.ShakePond(Vector2.right);
                for (int i = 0; i < 8; i++) layer.AdvanceMotion(1f / 60f);
                RenderTo(cam, rt, "pond-shake-moving");
                for (int i = 0; i < 180; i++) layer.AdvanceMotion(1f / 60f);
                RenderTo(cam, rt, "pond-shake-settled");
                Object.DestroyImmediate(layer.gameObject);
                return;
            }
            RenderTo(cam, rt, "pond_start");

            // 摸 9 条：能看到订单进度、鱼篓里攒的鱼、池塘变稀。
            view.DebugCatch(9);
            view.DebugServe(2);
            view.DebugFillBasket(2);
            RenderTo(cam, rt, "pond_mid");

            // 每日挑战：信息条改文案、鱼篓只有 4 格。
            GameContext.Mode = GameMode.Daily;
            view.BeginRound();
            AdvanceOrderTrucks();
            RenderTo(cam, rt, "pond_daily");
            GameContext.Mode = GameMode.Classic;

            Debug.Log("[GameplayCapture] captured pond_start / pond_mid / pond_daily");
        }
        finally
        {
            Object.DestroyImmediate(canvasGo);
            Object.DestroyImmediate(cam.gameObject);
            rt.Release();
            Object.DestroyImmediate(rt);
        }
    }

    private static void AdvanceOrderTrucks()
    {
        PondSpriteLayer layer = Object.FindObjectOfType<PondSpriteLayer>();
        if (layer == null) return;
        for (int frame = 0; frame < 120; frame++) layer.AdvanceOrderAnimations(1f / 60f);
    }

    /// <summary>
    /// 按运行时真实装配路径（CommonCanvas → Initialize → ShowPage(Gameplay)）渲染一张。
    /// 用来验证「页面挂在 Pages 容器里、顶栏没被盖住」这条链路，而不是手工搭层级。
    /// </summary>
    public static void CaptureRuntime() => CaptureRuntimeAt(1920, "pond_runtime", "main_runtime");

    /// <summary>19.5:9 手机（1080×2340）：验证「宽定高变」下鱼塘拉高、道具贴底、顶栏不被裁。</summary>
    public static void CaptureTall() => CaptureRuntimeAt(2340, "pond_tall", "main_tall");

    private static void CaptureRuntimeAt(int height, string pondShot, string mainShot)
    {
        Directory.CreateDirectory(OutputDir);
        UITheme theme = AssetDatabase.LoadAssetAtPath<UITheme>(ThemePath);
        GameConfig config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);
        TaskConfig tasks = AssetDatabase.LoadAssetAtPath<TaskConfig>(TaskPath);
        GameObject canvasPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CanvasPrefab);
        if (theme == null || config == null || tasks == null || canvasPrefab == null)
            throw new System.InvalidOperationException("runtime capture assets missing");

        GameObject canvasGo = (GameObject)PrefabUtility.InstantiatePrefab(canvasPrefab);
        Camera cam = new GameObject("ShotCam", typeof(Camera)).GetComponent<Camera>();
        RenderTexture rt = new RenderTexture(1080, height, 24, RenderTextureFormat.ARGB32);
        GameObject platformGo = null;
        try
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.20f, 0.33f, 0.31f, 1f);
            cam.orthographic = true;
            // 和场景相机保持一致：PPU=100 时正交 size 必须覆盖 1920px 的设计高度。
            cam.orthographicSize = config.referenceResolution.y / (2f * UILayoutFactory.SpritePixelsPerUnit);
            cam.transform.position = new Vector3(0f, 0f, -1000f);
            cam.targetTexture = rt;

            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 100f;

            platformGo = new GameObject("Platform");
            MockPlatformServices platform = platformGo.AddComponent<MockPlatformServices>();

            GameContext.Mode = GameMode.Classic;
            GameContext.Ensure(config, tasks);
            var state = GameContext.State;
            var session = new GameSession(config, state, GameContext.Tasks);
            CommonUIRoot root = canvasGo.GetComponent<CommonUIRoot>();
            root.Initialize(config, theme, state, GameContext.Tasks,
                session, platform, platform, platform, PageId.Gameplay);

            RenderTo(cam, rt, pondShot);

            // 再切回主界面：确认每日挑战按钮的实时文案（今日可挑战 / 今日已完成）。
            root.ShowPage(PageId.Main);
            RenderTo(cam, rt, mainShot);
            Debug.Log($"[GameplayCapture] captured {pondShot} / {mainShot} @1080x{height}");
        }
        finally
        {
            Object.DestroyImmediate(canvasGo);
            Object.DestroyImmediate(cam.gameObject);
            if (platformGo != null) Object.DestroyImmediate(platformGo);
            rt.Release();
            Object.DestroyImmediate(rt);
        }
    }

    private static GameObject Spawn(string path, Transform parent)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) throw new System.InvalidOperationException("prefab missing: " + path);
        return (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
    }

    private static void RenderTo(Camera cam, RenderTexture rt, string name)
    {
        Canvas.ForceUpdateCanvases();
        var request = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
        if (UniversalRenderPipeline.SupportsRenderRequest(cam, request))
            UniversalRenderPipeline.SubmitRenderRequest(cam, request);
        else
            cam.Render();

        RenderTexture.active = rt;
        Texture2D tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0f, 0f, rt.width, rt.height), 0, 0);
        tex.Apply();
        File.WriteAllBytes(OutputDir + "/" + name + ".png", tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        RenderTexture.active = null;
        Debug.Log("[GameplayCapture] shot: " + name);
    }
}
