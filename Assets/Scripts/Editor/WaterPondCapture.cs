using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>渲染经典鱼塘场景（含水体层）成 PNG，核对水面是否正确落在池图上。</summary>
public static class WaterPondCapture
{
    private const string OutDir = "Logs/shots";

    public static void Capture()
    {
        Directory.CreateDirectory(OutDir);
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/PondPlay/ClassicPond.prefab");
        if (prefab == null) { Debug.LogError("[WaterPondCapture] prefab missing"); return; }

        // 临时隐藏场景里其它渲染器，避免干扰。
        Renderer[] sceneRenderers = Object.FindObjectsOfType<Renderer>();
        foreach (Renderer r in sceneRenderers) r.enabled = false;

        GameObject camGo = new GameObject("WaterShotCam", typeof(Camera));
        Camera cam = camGo.GetComponent<Camera>();
        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        RenderTexture rt = new RenderTexture(1080, 1920, 24, RenderTextureFormat.ARGB32);
        try
        {
            // 场景背景是 10.8 x 19.2 的精灵，pixelsPerUnit=100；正交相机取 10.8 高宽比。
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.38f, 0.52f, 0.34f, 1f);
            cam.orthographic = true;
            cam.orthographicSize = 9.6f;
            cam.transform.position = new Vector3(0f, 0f, -100f);
            cam.targetTexture = rt;

            // 背景精灵自己按 10.8x19.2 铺在原点；水面 Quad 默认 1x1，
            // 这里按池塘大致区域（宽 8.6、高 6.0、中心下移 1.2）摆一次用于核对。
            Transform water = inst.transform.Find("WaterSurface");
            if (water != null)
                water.localScale = new Vector3(8.6f, 6.0f, 1f);
            else
                Debug.LogWarning("[WaterPondCapture] WaterSurface not found");

            var req = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
            if (UniversalRenderPipeline.SupportsRenderRequest(cam, req))
                UniversalRenderPipeline.SubmitRenderRequest(cam, req);
            else cam.Render();

            string path = OutDir + "/water_classic.png";
            Save(rt, path);
            Debug.Log("[WaterPondCapture] shot " + path);
        }
        finally
        {
            Object.DestroyImmediate(inst);
            Object.DestroyImmediate(camGo);
            foreach (Renderer r in sceneRenderers) if (r != null) r.enabled = true;
            rt.Release();
        }
    }

    private static void Save(RenderTexture rt, string path)
    {
        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = rt;
        Texture2D tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        RenderTexture.active = prev;
        Object.DestroyImmediate(tex);
    }
}
