using System;
using Ade_Framework;
using UnityEngine;

namespace CommonUI.Samples
{
    /// <summary>
    /// 示例工程接 Ade 的启动钩子 —— 不占场景节点，也不摆任何管理器物体。
    ///
    /// 为什么需要它：Ade 的运营入口脚本（<c>ShareBut</c> / <c>IntegralGuideBut</c> / <c>FeedBut</c> /
    /// <c>SidebarBut</c>）以及弹窗体系，依赖 <c>ResourcesManager</c> / <c>ConfigManager</c> /
    /// <c>GlobalCanvas</c> 这些单例先 Init 过。正式项目里这一步由 GameBootstrap（或 Ade 自带的
    /// <c>Entry</c>）负责；框架示例场景没有启动链，所以在这里补一次，调用顺序和正式项目完全一致。
    ///
    /// 正式接入时：删掉这个类，改由你自己的启动脚本调用 <c>AdeSDK.Instance.Init(...)</c>。
    /// 已经初始化过（例如场景里有 GameBootstrap）时这里会自动跳过，不会重复 Init。
    /// </summary>
    internal static class AdeSampleBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            if (AdeSDK.Instance.IsPlatformSdkInitialized) return;

            try
            {
                // 传空回调：示例工程不需要「初始化完成后跳场景」，Ade 回调为空时不会做额外动作。
                AdeSDK.Instance.Init(Noop);
            }
            catch (Exception exception)
            {
                // 示例环境（编辑器 / 本地）可能缺配置、缺广告位，初始化失败不应该让整个示例挂掉，
                // 只降级成「运营入口点不开」。
                Debug.LogWarning("[CommonUI] Ade 初始化失败，运营入口会退化（示例环境正常现象）：" + exception.Message);
            }
        }

        private static void Noop() { }
    }
}
