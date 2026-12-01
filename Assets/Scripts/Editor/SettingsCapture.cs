using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 串台核对工具（Play 模式下调用）：真实走一遍「兑换票弹窗 → 关闭 → 设置弹窗」，
/// 验证资源弹窗的专属节点（如「还差 N 张兑换票可兑换 精美礼品」）不会残留到设置界面。
/// 用法：先 ScenePlayTest.PlayMainMenu 进入播放模式，再 Temp/oneshot.txt 写 SettingsCapture.VerifyInPlayMode。
/// </summary>
public static class SettingsCapture
{
    /// <summary>播放模式下验证：打开兑换票再打开设置，断言无 Resource* 残留节点。</summary>
    public static void VerifyInPlayMode()
    {
        if (!EditorApplication.isPlaying)
        {
            Debug.LogError("[SettingsCapture] VerifyInPlayMode needs play mode");
            return;
        }

        CommonUIRoot root = Object.FindObjectOfType<CommonUIRoot>();
        if (root == null)
        {
            Debug.LogError("[SettingsCapture] CommonUIRoot missing");
            return;
        }

        // 1) 打开兑换票弹窗：这一步会创建并激活 ResourceGiftProgress 等专属节点。
        InvokePrivate(root, "OpenTicket");
        int ticketLeakNodes = CountActiveResourceNodes(root);
        Debug.Log($"[SettingsCapture] after OpenTicket: active Resource nodes = {ticketLeakNodes}");

        // 2) 直接关闭，再打开设置弹窗，走 SetupModal 的通用隐藏逻辑。
        // 注意：CloseTopModal 是异步 Shrink 动画，兑换票弹窗在统计瞬间可能仍 active，
        // 因此只统计标题为「设置」的那个 modal，避免把兑换票弹窗的专属节点误算进来。
        root.CloseTopModal();
        InvokePrivate(root, "OpenSettings");
        Canvas.ForceUpdateCanvases();

        ModalView settingsModal = null;
        foreach (ModalView modal in Object.FindObjectsOfType<ModalView>(true))
            if (modal != null && modal.gameObject.activeSelf && modal.title != null && modal.title.text == "设置")
                settingsModal = modal;
        if (settingsModal == null)
        {
            Debug.LogError("[SettingsCapture] settings modal not found");
            return;
        }

        int leaked = 0;
        Transform[] nodes = settingsModal.card.GetComponentsInChildren<Transform>(true);
        foreach (Transform node in nodes)
            if (node.gameObject.activeSelf && node.name.StartsWith("Resource", System.StringComparison.Ordinal))
            {
                leaked++;
                Debug.Log("[SettingsCapture]   leaked node: " + node.name);
            }
        Debug.Log($"[SettingsCapture] RESULT settings modal leaked Resource nodes = {leaked}");
    }

    private static int CountActiveResourceNodes(CommonUIRoot root)
    {
        int count = 0;
        ModalView[] modals = Object.FindObjectsOfType<ModalView>(true);
        foreach (ModalView modal in modals)
        {
            if (modal == null || modal.card == null || !modal.gameObject.activeSelf) continue;
            Transform[] nodes = modal.card.GetComponentsInChildren<Transform>(true);
            foreach (Transform node in nodes)
                if (node.gameObject.activeSelf && node.name.StartsWith("Resource", System.StringComparison.Ordinal))
                {
                    count++;
                    Debug.Log("[SettingsCapture]   active node: " + node.name);
                }
        }
        return count;
    }

    private static void InvokePrivate(CommonUIRoot root, string name)
    {
        MethodInfo method = typeof(CommonUIRoot).GetMethod(name,
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        if (method == null) throw new System.InvalidOperationException("method not found: " + name);
        method.Invoke(root, null);
    }
}
