using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>把换皮后的 Ade UI 预制体渲染成 PNG，输出到 Logs/shots/ 供排版核对。</summary>
public static class AdeUICapture
{
    private const string OutputDir = "Logs/shots";

    public static void Capture()
    {
        string[] paths =
        {
            "Assets/Ade_Framework/Resources/Prefabs/UI/StartUIContent/ShareUI.prefab",
            "Assets/Ade_Framework/Resources/Prefabs/UI/StartUIContent/TaskUI/TaskUI.prefab",
            "Assets/Ade_Framework/Resources/Prefabs/UI/StartUIContent/AchievementUI/AchievementUI.prefab",
            "Assets/Ade_Framework/Resources/Prefabs/UI/StartUIContent/SigninUI/SigninUI.prefab",
            "Assets/Ade_Framework/Resources/Prefabs/UI/RankUI/RankUI.prefab",
            "Assets/Ade_Framework/Resources/Prefabs/UI/StartUIContent/SidebarUI.prefab",
            "Assets/Ade_Framework/Resources/Prefabs/UI/StartUIContent/FeedUI.prefab",
            "Assets/Ade_Framework/Resources/Prefabs/UI/StartUIContent/IntegralGuideUI/IntegralGuideUI.prefab",
        };
        string[] names = { "ade_share", "ade_task", "ade_achievement", "ade_signin", "ade_rank", "ade_sidebar", "ade_feed", "ade_integral" };

        Directory.CreateDirectory(OutputDir);
        // 当前场景里可能开着别的 UI，先临时关掉，避免叠到截图里。
        List<Canvas> sceneCanvases = new List<Canvas>(Object.FindObjectsOfType<Canvas>());
        foreach (Canvas canvas in sceneCanvases) canvas.enabled = false;
        List<Renderer> sceneRenderers = new List<Renderer>(Object.FindObjectsOfType<Renderer>());
        foreach (Renderer renderer in sceneRenderers) renderer.enabled = false;
        Camera cam = new GameObject("AdeShotCam", typeof(Camera)).GetComponent<Camera>();
        RenderTexture rt = new RenderTexture(1080, 1920, 24, RenderTextureFormat.ARGB32);
        try
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.38f, 0.52f, 0.34f, 1f);
            cam.orthographic = true;
            cam.transform.position = new Vector3(0f, 0f, -1000f);
            cam.targetTexture = rt;

            for (int i = 0; i < paths.Length; i++)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]);
                if (prefab == null) { Debug.LogWarning("[AdeUICapture] missing " + paths[i]); continue; }
                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                try
                {
                    Canvas canvas = inst.GetComponent<Canvas>();
                    if (canvas != null)
                    {
                        canvas.renderMode = RenderMode.ScreenSpaceCamera;
                        canvas.worldCamera = cam;
                        canvas.planeDistance = 100f;
                        canvas.sortingOrder = 10 + i;
                    }
                    inst.SetActive(true);
                    Canvas.ForceUpdateCanvases();
                    var request = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
                    if (UniversalRenderPipeline.SupportsRenderRequest(cam, request))
                        UniversalRenderPipeline.SubmitRenderRequest(cam, request);
                    else cam.Render();
                    Save(rt, OutputDir + "/" + names[i] + ".png");
                    Debug.Log("[AdeUICapture] shot " + names[i]);
                }
                finally
                {
                    Object.DestroyImmediate(inst);
                }
            }
        }
        finally
        {
            rt.Release();
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(cam.gameObject);
            foreach (Canvas canvas in sceneCanvases)
                if (canvas != null) canvas.enabled = true;
            foreach (Renderer renderer in sceneRenderers)
                if (renderer != null) renderer.enabled = true;
        }
    }

    /// <summary>带任务行的核对截图：只摆静态行，不依赖运行时配置，用来看行是否压出底板。</summary>
    public static void CaptureTaskFilled()
    {
        const string TaskPrefab = "Assets/Ade_Framework/Resources/Prefabs/UI/StartUIContent/TaskUI/TaskUI.prefab";
        const string RowPrefab = "Assets/Ade_Framework/Resources/Prefabs/UI/StartUIContent/TaskUI/TaskUIItem.prefab";
        GameObject panelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TaskPrefab);
        GameObject rowPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RowPrefab);
        if (panelPrefab == null || rowPrefab == null)
        {
            Debug.LogError("[AdeUICapture] 任务面板或行模板缺失。");
            return;
        }

        Directory.CreateDirectory(OutputDir);
        Camera cam = new GameObject("AdeShotCam", typeof(Camera)).GetComponent<Camera>();
        RenderTexture rt = new RenderTexture(1080, 1920, 24, RenderTextureFormat.ARGB32);
        try
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.38f, 0.52f, 0.34f, 1f);
            cam.orthographic = true;
            cam.transform.position = new Vector3(0f, 0f, -1000f);
            cam.targetTexture = rt;

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(panelPrefab);
            try
            {
                Canvas canvas = inst.GetComponent<Canvas>();
                if (canvas != null)
                {
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = cam;
                    canvas.planeDistance = 100f;
                }
                inst.SetActive(true);
                Transform content = FindChild(inst.transform, "TaskContent");
                if (content == null) throw new System.InvalidOperationException("TaskContent missing");
                string[] titles = { "完成一局经典模式", "分享给好友", "挑战一次" };
                string[] descriptions = { "完成任意一局经典模式", "分享游戏 1 次", "参与每日挑战 1 次" };
                for (int i = 0; i < titles.Length; i++)
                {
                    GameObject row = (GameObject)PrefabUtility.InstantiatePrefab(rowPrefab, content);
                    row.name = "TaskUIItem_" + i;
                    row.SetActive(true);
                    ((RectTransform)row.transform).sizeDelta = new Vector2(676f, 184f);
                    SetText(row.transform, "NameText", titles[i]);
                    SetText(row.transform, "DescriptionText", descriptions[i]);
                    SetText(row.transform, "ButText", "进行中");
                }
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(content as RectTransform);
                Canvas.ForceUpdateCanvases();
                var request = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
                if (UniversalRenderPipeline.SupportsRenderRequest(cam, request))
                    UniversalRenderPipeline.SubmitRenderRequest(cam, request);
                else cam.Render();
                Save(rt, OutputDir + "/ade_task_filled.png");
                Debug.Log("[AdeUICapture] shot ade_task_filled");
            }
            finally
            {
                Object.DestroyImmediate(inst);
            }
        }
        finally
        {
            rt.Release();
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(cam.gameObject);
        }
    }

    private static Transform FindChild(Transform parent, string name)
    {
        if (parent == null) return null;
        if (parent.name == name) return parent;
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform found = FindChild(parent.GetChild(i), name);
            if (found != null) return found;
        }
        return null;
    }

    private static void SetText(Transform root, string name, string value)
    {
        Transform node = FindChild(root, name);
        if (node == null) return;
        TMPro.TMP_Text tmp = node.GetComponent<TMPro.TMP_Text>();
        if (tmp != null) tmp.text = value;
    }

    private static void Save(RenderTexture rt, string path)
    {
        RenderTexture.active = rt;
        Texture2D tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0f, 0f, rt.width, rt.height), 0, 0);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        RenderTexture.active = null;
    }
}

