using System;

namespace CommonUI.Samples
{
    /// <summary>激励类型。</summary>
    public enum RewardChannel
    {
        /// <summary>激励视频（看广告得奖励）。</summary>
        RewardedVideo = 0,

        /// <summary>分享给好友。</summary>
        Share = 1,

        /// <summary>订阅 / 关注。</summary>
        Subscribe = 2,

        /// <summary>添加桌面入口。</summary>
        DesktopEntry = 3
    }

    /// <summary>
    /// 激励的统一出口。模板里没有接抖音 / 微信 SDK，所以默认走「模拟成功」：
    /// 编辑器里点一下就直接回调成功，业务侧照常发放资源，便于把整条链路跑通。
    /// 接真实 SDK 时只改 <see cref="Request"/> 一个方法，所有调用点都不用动。
    /// </summary>
    public static class RewardCenter
    {
        /// <summary>是否处于模拟模式（模板默认 true）。</summary>
        public static bool Simulated { get; set; } = true;

        /// <summary>上报用；模拟模式下只打日志。</summary>
        public static event Action<RewardChannel, bool> Completed;

        /// <summary>
        /// 请求一次激励。<paramref name="completed"/> 的参数表示是否成功。
        /// 模拟模式：同步回调成功。
        /// </summary>
        public static void Request(RewardChannel channel, Action<bool> completed, string placement = null)
        {
            bool success = Simulate(channel, placement);
            Completed?.Invoke(channel, success);
            completed?.Invoke(success);
        }

        /// <summary>往当前界面弹一条提示。</summary>
        public static void Toast(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            UIManager.Instance.Open("ToastWindow", message);
        }

        private static bool Simulate(RewardChannel channel, string placement)
        {
            if (!Simulated)
            {
                // 这里替换成真实 SDK 调用，例如：
                //   TT.CreateRewardedVideoAd(...)  → 播放结束后回调成功/失败
                //   ADManager.Instance.ShowReward(onSuccess, onFail)
                UnityEngine.Debug.LogWarning("[RewardCenter] 未接 SDK，按失败处理：" + channel);
                return false;
            }

            UnityEngine.Debug.Log("[RewardCenter] 模拟激励成功：" + channel +
                                  (string.IsNullOrEmpty(placement) ? string.Empty : " / " + placement));
            return true;
        }
    }
}
