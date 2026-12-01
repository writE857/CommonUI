using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
/// <summary>
/// 排版核对：把结算页的失败 / 胜利两套面板和玩法页渲染成 PNG，输出到 Logs/shots/。
/// 只读工程资产、不改任何 prefab，跑完直接看图片核对布局。
/// 一次性任务入口：CommonUI.EditorTools.ResultPageCapture.Capture
/// 注意：必须去掉 -nographics，否则没有图形设备，渲染结果是空白。
/// </summary>
public static class ResultPageCapture
{
        private const string CanvasPrefab = "Assets/Prefabs/UI/CommonCanvas.prefab";
        private const string MainPagePrefab = "Assets/Prefabs/UI/Parts/MainPage.prefab";
        private const string ResultPagePrefab = "Assets/Prefabs/UI/Parts/ResultPage.prefab";
        private const string GameplayPagePrefab = "Assets/Prefabs/UI/Parts/GameplayPage.prefab";
        private const string OutputDir = "Logs/shots";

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
                Transform parent = asm.partsRoot != null ? asm.partsRoot : canvasGo.transform;

                    // 主页面：整体黑白配色观感。
                    GameObject main = Spawn(MainPagePrefab, parent, null);
                    Canvas.ForceUpdateCanvases();
                    Render(cam, rt);
                    Save(rt, OutputDir + "/page_main.png");
                    Debug.Log("[ResultPageCapture] shot: page_main");

                    // 玩法页：确认两个演示结算入口不重叠。
                    GameObject gameplay = Spawn(GameplayPagePrefab, parent, main);
                    Canvas.ForceUpdateCanvases();
                    Render(cam, rt);
                    Save(rt, OutputDir + "/page_gameplay.png");
                    Debug.Log("[ResultPageCapture] shot: page_gameplay");

                    // 结算页：先失败态，再胜利态。
                    GameObject result = Spawn(ResultPagePrefab, parent, gameplay);
                    ResultPageView view = result.GetComponent<ResultPageView>();
                    if (view == null) throw new System.InvalidOperationException("ResultPageView missing");

                    view.title.text = "游戏失败";
                    if (view.failPanel != null) view.failPanel.SetActive(true);
                    if (view.winPanel != null) view.winPanel.SetActive(false);
                    view.countdownText.text = "5";
                    Canvas.ForceUpdateCanvases();
                    Render(cam, rt);
                    Save(rt, OutputDir + "/result_fail.png");
                    Debug.Log("[ResultPageCapture] shot: result_fail");

                    view.title.text = "游戏胜利";
                    if (view.failPanel != null) view.failPanel.SetActive(false);
                    if (view.winPanel != null) view.winPanel.SetActive(true);
                    if (view.winCoinText != null) view.winCoinText.text = CurrencyRichText.Coin("×200");
                    if (view.winTicketText != null) view.winTicketText.text = CurrencyRichText.Ticket("×1");
                    Canvas.ForceUpdateCanvases();
                    Render(cam, rt);
                    Save(rt, OutputDir + "/result_win.png");
                    Debug.Log("[ResultPageCapture] shot: result_win");

                    // 分享好友弹窗：中间是分享奖励，底部「立即分享」。
                    if (asm.modalPrefabs != null && asm.modalPrefabs.Length > 0)
                    {
                        result.SetActive(false);
                        GameObject modalInst = (GameObject)PrefabUtility.InstantiatePrefab(asm.modalPrefabs[0], parent);
                        ModalView modal = modalInst.GetComponentInChildren<ModalView>(true);
                        modal.gameObject.SetActive(true);
                        modal.title.text = "分享好友";
                        modal.message.text = "兑换票 ×1\n分享给好友，双方各得一张";
                        modal.message.fontSize = 44f;
                        modal.message.color = new Color(0.07f, 0.07f, 0.07f, 1f);
                        modal.message.gameObject.SetActive(true);
                        modal.primaryLabel.text = "立即分享";
                        modal.secondaryLabel.text = "取消";
                        modal.primary.gameObject.SetActive(true);
                        modal.secondary.gameObject.SetActive(true);
                        if (modal.toggleRoot != null) modal.toggleRoot.SetActive(false);
                        Canvas.ForceUpdateCanvases();
                        Render(cam, rt);
                        Save(rt, OutputDir + "/modal_share.png");
                        Debug.Log("[ResultPageCapture] shot: modal_share");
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
            Debug.LogError("[ResultPageCapture] failed: " + e);
            throw;
        }
    }

    /// <summary>换一个页面/弹窗来出图：先把上一个收起来，避免整屏遮罩叠在一起。</summary>
    private static GameObject Spawn(string path, Transform parent, GameObject previous)
    {
        if (previous != null) previous.SetActive(false);
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) throw new System.InvalidOperationException("missing prefab: " + path);
        return (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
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
}
