using System;
using System.Collections.Generic;
using UnityEngine;
using Ade_Framework.Configuration;

#if Ade_TT
using TTSDK;
#endif

namespace Ade_Framework.Jczw
{
    public interface IDouyinMiniProgramBridge
    {
        void Navigate(Action onSuccess, Action<string> onFailure);
    }

    public sealed class DouyinMiniProgramBridge : IDouyinMiniProgramBridge
    {
        public void Navigate(Action onSuccess, Action<string> onFailure)
        {
#if Ade_TT && !UNITY_EDITOR && !Ade_Debug
            try
            {
                AdeMiniProgramConfig config = AdeGameConfigManager.Current.douyin?.miniProgram;
                if (config == null || string.IsNullOrWhiteSpace(config.appId))
                {
                    onFailure?.Invoke("请在当前游戏配置中填写抖音目标小程序 AppID。");
                    return;
                }
                string transferId = Guid.NewGuid().ToString("N");
                JczwLog.Info("Claim", "NAVIGATE_START platform=DOUYIN transferId=" + transferId);
                TT.NavigateToMiniProgram(new NavigateToMiniProgramParam
                {
                    AppId = config.appId,
                    Path = config.path ?? string.Empty,
                    ExtraData = new Dictionary<string, string>
                    {
                        { "source", "mini_game" },
                        { "jump_test", "v1" },
                        { "transfer_id", transferId }
                    },
                    EnvVersion = config.UseDouyinLatestVersion ? EnvVersionEnum.Latest : EnvVersionEnum.Current,
                    Success = _ =>
                    {
                        JczwLog.Info("Claim", "NAVIGATE_SUCCESS platform=DOUYIN");
                        onSuccess?.Invoke();
                    },
                    Fail = error =>
                    {
                        int errorCode = error == null ? 0 : error.ErrorCode;
                        string errorMessage = error == null || string.IsNullOrWhiteSpace(error.ErrMsg)
                            ? "Douyin mini-program navigation failed."
                            : error.ErrMsg;
                        JczwLog.Warning("Claim", "NAVIGATE_FAIL platform=DOUYIN errorCode=" + errorCode);
                        onFailure?.Invoke(errorMessage);
                    },
                    Complete = () =>
                    {
                        JczwLog.Info("Claim", "NAVIGATE_COMPLETE platform=DOUYIN");
                    }
                });
            }
            catch (Exception exception)
            {
                JczwLog.Warning("Claim", "NAVIGATE_EXCEPTION platform=DOUYIN type="
                    + exception.GetType().Name);
                onFailure?.Invoke("Douyin mini-program navigation failed unexpectedly.");
            }
#else
            onFailure?.Invoke("Douyin mini-program navigation requires a real Douyin build.");
#endif
        }
    }
}
