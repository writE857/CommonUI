using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// 排版核对工具：把「主界面 + 右上角任务条」渲染成 PNG，输出到 Logs/shots/。
/// 任务条把任务入口和当前任务信息合并成一条，出两张图分别看「可领取」和「进行中」。
/// 注意：必须去掉 -nographics，否则没有图形设备，渲染结果是空白。
/// </summary>
public static class TaskBarCapture
{
    private const string CanvasPrefab = "Assets/Prefabs/UI/CommonCanvas.prefab";
    private const string HudPrefab = "Assets/Prefabs/UI/Parts/HudBar.prefab";
    private const string MainPagePrefab = "Assets/Prefabs/UI/Parts/MainPage.prefab";
    private const string TaskFloatPrefab = "Assets/Prefabs/UI/Parts/TaskFloat.prefab";
    private const string OutputDir = "Logs/shots";

    /// <summary>截图主体（不退出编辑器）。</summary>
    public static void Capture()
    {
        Directory.CreateDirectory(OutputDir);
        GameObject canvasPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CanvasPrefab);
        if (canvasPrefab == null) throw new System.InvalidOperationException("CommonCanvas.prefab missing");

        GameObject canvasGo = (GameObject)PrefabUtility.InstantiatePrefab(canvasPrefab);
        Camera cam = new GameObject("ShotCam", typeof(Camera)).GetComponent<Camera>();
        RenderTexture rt = new RenderTexture(1080, 1920, 24, RenderTextureFormat.ARGB32);
        try
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.96f, 0.96f, 0.96f, 1f);
            cam.orthographic = true;
            cam.transform.position = new Vector3(0f, 0f, -1000f);
            cam.targetTexture = rt;

            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 100f;

            UIAssembly asm = canvasGo.GetComponent<UIAssembly>();
            Transform parent = asm.partsRoot != null ? asm.partsRoot : canvasGo.transform;

            // 背景美术：运行时由 CommonUIRoot 的装配流程铺满整屏，截图工具里手工补一张垫底。
            Sprite bgSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/Fishpond/bg_main.png");
            if (bgSprite != null)
            {
                var bgGo = new GameObject("Background", typeof(RectTransform), typeof(Image));
                var bgRt = (RectTransform)bgGo.transform;
                bgRt.SetParent(parent, false);
                bgRt.anchorMin = Vector2.zero;
                bgRt.anchorMax = Vector2.one;
                bgRt.offsetMin = Vector2.zero;
                bgRt.offsetMax = Vector2.zero;
                Image bgImage = bgGo.GetComponent<Image>();
                bgImage.sprite = bgSprite;
                bgImage.type = Image.Type.Simple;
                bgImage.raycastTarget = false;
                bgRt.SetAsFirstSibling();
            }

            Spawn(HudPrefab, parent);

            // 页面层和真实层级一致：HUD 高 120，页面整体下移 120，标题才不会压住顶栏。
            GameObject pagesGo = new GameObject("Pages", typeof(RectTransform));
            RectTransform pagesRt = (RectTransform)pagesGo.transform;
            pagesRt.SetParent(parent, false);
            pagesRt.anchorMin = Vector2.zero;
            pagesRt.anchorMax = Vector2.one;
            pagesRt.offsetMin = Vector2.zero;
            pagesRt.offsetMax = new Vector2(0f, -UILayoutFactory.HudHeight);
            Spawn(MainPagePrefab, pagesRt);

            GameObject taskGo = Spawn(TaskFloatPrefab, parent);
            TaskFloatView bar = taskGo.GetComponent<TaskFloatView>();
            if (bar == null) throw new System.InvalidOperationException("TaskFloatView missing");

            // 状态一：当前任务已完成 —— 红点亮起，点右侧信息区直接领取。
            SetState(bar, "完成一局经典模式", 1, 1, true);
            RenderTo(cam, rt, "taskbar_ready");

            // 状态二：任务进行中 —— 无红点，点右侧信息区打开任务面板。
            SetState(bar, "分享给好友", 0, 1, false);
            RenderTo(cam, rt, "taskbar_locked");

            Debug.Log("[TaskBarCapture] captured taskbar_ready / taskbar_locked");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(canvasGo);
            UnityEngine.Object.DestroyImmediate(cam.gameObject);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
        }
    }

    private static void SetState(TaskFloatView bar, string title, int current, int total, bool ready)
    {
        bar.title.text = $"{title}<color=#6B6B6B>（{current}/{total}）</color>";
        if (bar.dot != null) bar.dot.SetActive(ready);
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
        UnityEngine.Object.DestroyImmediate(tex);
        RenderTexture.active = null;
        Debug.Log("[TaskBarCapture] shot: " + name);
    }
}
