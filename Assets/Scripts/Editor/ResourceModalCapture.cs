using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 资源弹窗排版核对：在 Play Mode 里走真实流程打开 体力补充 / 兑换票 / 金币 三个弹窗，
/// 渲染成 PNG 输出到 Logs/shots/，用于核对卡片比例、标题牌、按钮与文字是否重叠。
/// 用法：ScenePlayTest.PlayMainMenu 后，oneshot 写 ResourceModalCapture.Capture。
/// </summary>
public static class ResourceModalCapture
{
    private const string OutputDir = "Logs/shots";

    public static void Capture()
    {
        if (!EditorApplication.isPlaying)
        {
            Debug.LogError("[ResourceModalCapture] 需要 Play Mode");
            return;
        }

        CommonUIRoot root = Object.FindObjectOfType<CommonUIRoot>();
        if (root == null)
        {
            Debug.LogError("[ResourceModalCapture] CommonUIRoot 缺失");
            return;
        }

        Directory.CreateDirectory(OutputDir);

        CaptureOne(root, "OpenStamina", "体力补充", "resource_stamina.png");
        CaptureOne(root, "OpenTicket", "兑换票", "resource_ticket.png");
        CaptureOne(root, "OpenCoin", "金币", "resource_coin.png");

        Debug.Log("[ResourceModalCapture] 完成，已输出 3 张截图");
    }

    private static void CaptureOne(CommonUIRoot root, string methodName, string title, string fileName)
    {
        InvokePrivate(root, methodName);
        Canvas.ForceUpdateCanvases();

        ModalView found = null;
        foreach (ModalView modal in Object.FindObjectsOfType<ModalView>(true))
            if (modal != null && modal.gameObject.activeSelf && modal.title != null && modal.title.text == title)
                found = modal;
        if (found == null)
        {
            Debug.LogWarning("[ResourceModalCapture] 未找到弹窗：" + title);
            return;
        }

        RenderModal(found, fileName);
        Debug.Log($"[ResourceModalCapture] shot: {fileName}  card={found.card.sizeDelta}");
    }

    private static void RenderModal(ModalView modal, string fileName)
    {
        GameObject camGo = new GameObject("ResourceShotCam", typeof(Camera), typeof(UniversalAdditionalCameraData));
        Camera cam = camGo.GetComponent<Camera>();
        RenderTexture rt = new RenderTexture(1080, 1920, 24, RenderTextureFormat.ARGB32);
        try
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.78f, 0.82f, 0.70f, 1f);
            cam.orthographic = true;
            cam.orthographicSize = 5f;
            cam.transform.position = new Vector3(0f, 0f, -1000f);
            cam.targetTexture = rt;

            Canvas canvas = modal.GetComponentInParent<Canvas>();
            RenderMode oldMode = canvas.renderMode;
            Camera oldCam = canvas.worldCamera;
            float oldPlane = canvas.planeDistance;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 100f;
            Canvas.ForceUpdateCanvases();

            cam.Render();
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(OutputDir + "/" + fileName, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            RenderTexture.active = null;

            canvas.renderMode = oldMode;
            canvas.worldCamera = oldCam;
            canvas.planeDistance = oldPlane;
        }
        finally
        {
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(camGo);
        }
    }

    private static void InvokePrivate(CommonUIRoot root, string name)
    {
        MethodInfo method = typeof(CommonUIRoot).GetMethod(name,
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        if (method == null) throw new System.InvalidOperationException("method not found: " + name);
        method.Invoke(root, null);
    }
}
