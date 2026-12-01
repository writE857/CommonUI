using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class MainMenuCapture
{
    private const string ScenePath = "Assets/Scenes/MainMenu.unity";
    private const string GameplayPath = "Assets/Scenes/Gameplay.unity";
    private const string OutputDirectory = "Logs/shots";

    public static void Capture()
    {
        Scene source = SceneManager.GetSceneByPath(ScenePath);
        bool openedForCapture = !source.isLoaded;
        if (openedForCapture)
            source = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);

        Scene preview = EditorSceneManager.NewPreviewScene();
        try
        {
            GameBootstrap bootstrap = FindComponent<GameBootstrap>(source);
            if (bootstrap == null)
                throw new InvalidOperationException("MainMenu is missing GameBootstrap.");

            CommonUIRoot root = bootstrap.GetComponentInChildren<CommonUIRoot>(true);
            Camera sourceCamera = FindComponent<Camera>(source);
            if (root == null || sourceCamera == null)
                throw new InvalidOperationException("MainMenu is missing its UI root or camera.");

            ValidateBindings(bootstrap, root);
            GameObject canvasObject = Object.Instantiate(root.gameObject);
            SceneManager.MoveGameObjectToScene(canvasObject, preview);
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            if (canvas == null || scaler == null || scaler.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize)
                throw new InvalidOperationException("MainMenu is missing its screen-size CanvasScaler.");

            var cameraObject = new GameObject("Main Menu Capture Camera", typeof(Camera));
            SceneManager.MoveGameObjectToScene(cameraObject, preview);
            Camera camera = cameraObject.GetComponent<Camera>();
            camera.CopyFrom(sourceCamera);
            camera.transform.SetPositionAndRotation(sourceCamera.transform.position, sourceCamera.transform.rotation);
            camera.scene = preview;
            camera.enabled = false;

            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 2f;

            Directory.CreateDirectory(OutputDirectory);
            Render(camera, scaler, 1080, 1920, "main-menu-aligned.png");
            Render(camera, scaler, 900, 1950, "main-menu-aligned-tall.png");
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(preview);
            if (openedForCapture)
                EditorSceneManager.CloseScene(source, true);
        }
    }

    private static T FindComponent<T>(Scene scene) where T : Component
    {
        foreach (GameObject sceneRoot in scene.GetRootGameObjects())
        {
            T component = sceneRoot.GetComponentInChildren<T>(true);
            if (component != null)
                return component;
        }
        return null;
    }

    private static void ValidateBindings(GameBootstrap bootstrap, CommonUIRoot root)
    {
        var bootSettings = new SerializedObject(bootstrap);
        if (bootSettings.FindProperty("bootPage").enumValueIndex != (int)PageId.Main)
            throw new InvalidOperationException("MainMenu must start on PageId.Main.");

        var rootSettings = new SerializedObject(root);
        var main = rootSettings.FindProperty("mainPage").objectReferenceValue as MainPageView;
        if (main == null || !main.gameObject.activeInHierarchy || main.GetComponent<UIView>()?.pageId != PageId.Main)
            throw new InvalidOperationException("MainMenu is missing its active, bound main page.");

        Button[] buttons = { main.startButton, main.dailyButton, main.shareFriendButton, main.shopButton,
            main.subscribeButton, main.entryRewardButton, main.rankButton, main.taskButton, main.galleryButton };
        if (buttons.Any(button => button == null || !button.transform.IsChildOf(main.transform) ||
                !button.gameObject.activeInHierarchy || button.targetGraphic == null || !button.targetGraphic.raycastTarget) ||
            buttons.Distinct().Count() != buttons.Length)
            throw new InvalidOperationException("MainMenu needs nine distinct, active button bindings with raycast targets.");

        var sharedHud = rootSettings.FindProperty("hud").objectReferenceValue as HudView;
        var banner = rootSettings.FindProperty("taskFloat").objectReferenceValue as TaskFloatView;
        HudView menuHud = main.menuHud;
        if (sharedHud == null || sharedHud.gameObject.activeSelf || menuHud == null || !menuHud.gameObject.activeInHierarchy ||
            menuHud.ticketText == null || menuHud.coinText == null || menuHud.staminaText == null ||
            banner == null || !banner.gameObject.activeInHierarchy || banner.progressText == null ||
            banner.drawerToggle == null || !banner.drawerToggle.gameObject.activeInHierarchy)
            throw new InvalidOperationException("MainMenu is missing its active status bar or task reward display.");

        Button[] headerButtons = { menuHud.settingsButton, menuHud.ticketBox, menuHud.coinBox,
            menuHud.staminaBox, banner.openButton, banner.bodyButton, banner.drawerToggle };
        if (headerButtons.Any(button => button == null || !button.gameObject.activeInHierarchy ||
                button.targetGraphic == null || !button.targetGraphic.raycastTarget))
            throw new InvalidOperationException("MainMenu header and task actions must have active raycast targets.");

        string[] scenePaths = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
        if (scenePaths.FirstOrDefault() != ScenePath || !scenePaths.Contains(GameplayPath))
            throw new InvalidOperationException("MainMenu must be the first build scene and Gameplay must be enabled.");

        Debug.Log("[MainMenuCapture] Validated the main menu, 15 button bindings and build-scene routing.");
    }

    private static void Render(Camera camera, CanvasScaler scaler, int width, int height, string fileName)
    {
        float widthScale = width / scaler.referenceResolution.x;
        float heightScale = height / scaler.referenceResolution.y;
        float scale = Mathf.Pow(widthScale, 1f - scaler.matchWidthOrHeight) *
                      Mathf.Pow(heightScale, scaler.matchWidthOrHeight);
        if (scaler.screenMatchMode == CanvasScaler.ScreenMatchMode.Expand)
            scale = Mathf.Min(widthScale, heightScale);
        else if (scaler.screenMatchMode == CanvasScaler.ScreenMatchMode.Shrink)
            scale = Mathf.Max(widthScale, heightScale);

        RenderTexture previous = RenderTexture.active;
        RenderTexture target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
        Texture2D pixels = null;
        try
        {
            camera.targetTexture = target;
            // Use the same scale as a game window of this size, regardless of the editor's Game view size.
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = scale;
            Canvas.ForceUpdateCanvases();

            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            if (UniversalRenderPipeline.SupportsRenderRequest(camera, request))
                UniversalRenderPipeline.SubmitRenderRequest(camera, request);
            else
                camera.Render();

            RenderTexture.active = target;
            pixels = new Texture2D(width, height, TextureFormat.RGBA32, false);
            pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            pixels.Apply();

            Color origin = pixels.GetPixel(0, 0);
            bool hasContent = false;
            for (int y = 1; y < 8 && !hasContent; y++)
                for (int x = 1; x < 8 && !hasContent; x++)
                    hasContent = pixels.GetPixel(width * x / 8, height * y / 8) != origin;
            if (!hasContent)
                throw new InvalidOperationException($"MainMenu rendered a blank {width}x{height} frame.");

            string path = Path.Combine(OutputDirectory, fileName);
            File.WriteAllBytes(path, pixels.EncodeToPNG());
            Debug.Log($"[MainMenuCapture] Wrote {width}x{height} {path}.");
        }
        finally
        {
            RenderTexture.active = previous;
            camera.targetTexture = null;
            RenderTexture.ReleaseTemporary(target);
            if (pixels != null)
                Object.DestroyImmediate(pixels);
        }
    }
}
