using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
/// <summary>
/// 排版核对工具：把排行榜 / 任务 / 图鉴三个列表弹窗渲染成 PNG，输出到 Logs/shots/。
/// 改了列表弹窗的排版代码后跑一次，肉眼确认效果，不必进播放模式。
/// 批处理入口：CommonUI.EditorTools.ListModalCapture.CaptureBatch
/// 注意：必须去掉 -nographics，否则没有图形设备，渲染结果是空白。
/// </summary>
public static class ListModalCapture
{
    private const string CanvasPrefab = "Assets/Prefabs/UI/CommonCanvas.prefab";
    private const string OutputDir = "Logs/shots";

    public static void CaptureBatch()
    {
        try
        {
            Capture();
            EditorApplication.Exit(0);
        }
        catch (System.Exception e)
        {
            Debug.LogError("[ListModalCapture] failed: " + e);
            EditorApplication.Exit(1);
        }
    }

    /// <summary>截图主体（不退出编辑器）：工程被编辑器占用时可在编辑器里直接调用。</summary>
    public static void Capture()
    {
        try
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
                string[] names = { "rank", "task", "gallery" };
                var listInstances = new System.Collections.Generic.List<GameObject>();
                    for (int i = 0; i < asm.listModalPrefabs.Length; i++)
                    {
                        // 弹窗各自带整屏遮罩，叠加会越叠越黑，出图前先把上一个收起来。
                        foreach (GameObject prev in listInstances)
                            if (prev != null) prev.SetActive(false);

                        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(asm.listModalPrefabs[i], asm.partsRoot);
                    listInstances.Add(inst);
                    ListModalView view = inst.GetComponentInChildren<ListModalView>(true);
                    view.gameObject.SetActive(true);
                    view.title.text = i == 0 ? "排行榜" : (i == 1 ? "任务" : "图鉴");
                    view.SetRows(Sample(i));
                    Canvas.ForceUpdateCanvases();
                    LayoutRebuilder.ForceRebuildLayoutImmediate(view.content);
                    Canvas.ForceUpdateCanvases();
                    Render(cam, rt);
                    Save(rt, OutputDir + "/list_" + names[i] + ".png");
                    Debug.Log("[ListModalCapture] shot: " + names[i]);
                }

                // 图鉴二级网格页：静态 prefab，按分类筛选显隐（与运行时一致）。
                // 40 个格子按「分类内序号」定位，不同分类的同序号会重叠，
                // 必须像运行时那样只显示一个分类，否则图标与名称会叠在一起。
                if (asm.galleryGridPrefab != null)
                {
                    foreach (GameObject listInst in listInstances)
                        if (listInst != null) listInst.SetActive(false);

                    GameObject gridInst = (GameObject)PrefabUtility.InstantiatePrefab(asm.galleryGridPrefab, asm.partsRoot);
                    ModalView grid = gridInst.GetComponentInChildren<ModalView>(true);
                    grid.gameObject.SetActive(true);
                    GalleryCellView[] cells = grid.GetComponentsInChildren<GalleryCellView>(true);

                    // 依次截图：鱼类（12）、甲壳动物（5）、头足类（1）作为代表。
                    int[] shots = { 0, 2, 8 };
                    foreach (int category in shots)
                    {
                        foreach (GalleryCellView cell in cells)
                            if (cell.cell != null)
                                cell.cell.SetActive(cell.category == category);
                        if (grid.title != null)
                            grid.title.text = GalleryCatalog.CategoryNames[category];
                        Canvas.ForceUpdateCanvases();
                        LayoutRebuilder.ForceRebuildLayoutImmediate(grid.card);
                        Canvas.ForceUpdateCanvases();
                        Render(cam, rt);
                        Save(rt, OutputDir + "/list_gallery_grid_" + category + ".png");
                        Debug.Log("[ListModalCapture] shot: gallery_grid_" + category + " (" + GalleryCatalog.CategoryNames[category] + ")");
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(canvasGo);
                UnityEngine.Object.DestroyImmediate(cam.gameObject);
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError("[ListModalCapture] failed: " + e);
            throw;
        }
    }

    private static void Render(Camera cam, RenderTexture rt)
    {
        var request = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
        if (UniversalRenderPipeline.SupportsRenderRequest(cam, request))
            UniversalRenderPipeline.SubmitRenderRequest(cam, request);
        else
            cam.Render();
    }

    private static void Save(RenderTexture rt, string path)
    {
        RenderTexture.active = rt;
        Texture2D tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0f, 0f, rt.width, rt.height), 0, 0);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        RenderTexture.active = null;
    }

    private static List<ListRowData> Sample(int index)
    {
        var rows = new List<ListRowData>();
        if (index == 0)
        {
            string[] names = { "玩家一", "玩家二", "玩家三", "玩家四", "玩家五" };
            int[] scores = { 1000, 800, 600, 420, 260 };
            for (int i = 0; i < names.Length; i++)
                rows.Add(new ListRowData
                {
                    rank = i + 1,
                    title = names[i],
                    subtitle = "Lv." + (20 - i * 2),
                    value = scores[i].ToString(),
                    icon = true,
                    progress = -1f
                });
        }
        else if (index == 1)
        {
            // 任务卡片：已完成可领 / 未完成置灰 / 已领取三种状态各来一条。
            rows.Add(new ListRowData { title = "完成一局经典模式", progress = 1f, progressText = "（1/1）", icon = true, reward = "×20", rewardName = "金币", action = true, actionLabel = "领取", actionEnabled = true });
            rows.Add(new ListRowData { title = "分享给好友", progress = 0f, progressText = "（0/1）", icon = true, reward = "×1", rewardName = "兑换票", action = true, actionLabel = "未完成", actionEnabled = false });
            rows.Add(new ListRowData { title = "挑战一次", progress = 1f, progressText = "（1/1）", icon = true, reward = "×10", rewardName = "金币", action = true, actionLabel = "已完成", actionEnabled = false });
        }
        else
        {
            // 图鉴一级目录：10 个生物分类，左侧用该类代表素材图标。
            Sprite[] atlas = null;
            UITheme theme = AssetDatabase.LoadAssetAtPath<UITheme>("Assets/Settings/UI/UITheme.asset");
            if (theme != null) atlas = theme.galleryFishSprites;
            for (int i = 0; i < GalleryCatalog.CategoryCount; i++)
            {
                int count = GalleryCatalog.CountOf(i);
                int[] members = GalleryCatalog.CategorySpecies[i];
                Sprite iconSprite = atlas != null && members != null && members.Length > 0 && members[0] < atlas.Length
                    ? atlas[members[0]] : null;
                rows.Add(new ListRowData
                {
                    title = GalleryCatalog.CategoryNames[i],
                    subtitle = GalleryCatalog.CategoryNotes[i],
                    value = count.ToString(),
                    progress = count > 0 ? 1f / count : 0f,
                    progressText = "1/" + count,
                    icon = true,
                    iconSprite = iconSprite
                });
            }
        }
        return rows;
    }
}
