using System;
using System.Collections.Generic;
using UnityEngine;
using Ade_Framework.Configuration;

#if Ade_WX
using WeChatWASM;
#endif

namespace Ade_Framework.Jczw
{
    public interface IWechatMiniProgramBridge
    {
        void Navigate(Action onSuccess, Action<string> onFailure);
    }

    public sealed class WechatMiniProgramBridge : IWechatMiniProgramBridge
    {
        public void Navigate(Action onSuccess, Action<string> onFailure)
        {
#if Ade_WX && !UNITY_EDITOR
            AdeMiniProgramConfig config = AdeGameConfigManager.Current.wechat?.miniProgram;
            if (config == null || string.IsNullOrWhiteSpace(config.appId))
            {
                onFailure?.Invoke("请在当前游戏配置中填写微信目标小程序 AppID。");
                return;
            }
            WX.NavigateToMiniProgram(new NavigateToMiniProgramOption
            {
                appId = config.appId,
                path = config.path ?? string.Empty,
                extraData = new Dictionary<string, string>(),
                envVersion = config.WechatEnvironmentVersion,
                success = result =>
                {
                    JczwLog.Info("Claim", "NAVIGATE_SUCCESS platform=WECHAT");
                    onSuccess?.Invoke();
                },
                fail = result =>
                {
                    JczwLog.Warning("Claim", "NAVIGATE_FAIL platform=WECHAT");
                    onFailure?.Invoke(string.IsNullOrWhiteSpace(result.errMsg)
                        ? "Wechat mini-program navigation failed."
                        : result.errMsg);
                }
            });
#else
            onFailure?.Invoke("Wechat mini-program navigation requires a real Wechat build.");
#endif
        }
    }
}
