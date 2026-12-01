using System;

#if Ade_TT && Ade_WX
#error JCZW 只能启用一个平台宏：Ade_TT（抖音）或 Ade_WX（微信）。
#elif Ade_TT
using TTSDK;
#elif Ade_WX
using WeChatWASM;
#endif

namespace Ade_Framework.Jczw
{
    /// <summary>
    /// 读取平台授权后的真实昵称；抖音首次未授权时主动申请，拒绝或失败时返回空字符串。
    /// </summary>
    public interface IPlatformNicknameProvider
    {
        void RequestAuthorizedNickname(Action<string> onCompleted);
    }

#if Ade_TT
    /// <summary>
    /// 抖音小游戏授权昵称读取器。
    /// </summary>
    public sealed class DouyinPlatformNicknameProvider : IPlatformNicknameProvider
    {
        // 同次运行只主动申请一次，登录重试不能反复弹窗；已授权后仍可正常刷新昵称。
        private bool authorizationRequested;
        private bool requestInProgress;
        private Action<string> pendingCallbacks;

        public void RequestAuthorizedNickname(Action<string> onCompleted)
        {
#if !UNITY_EDITOR && !Ade_Debug
            pendingCallbacks += onCompleted;
            if (requestInProgress)
                return;
            requestInProgress = true;
            bool hasCompleted = false;
            Action<string> completeOnce = nickname =>
            {
                if (hasCompleted)
                {
                    return;
                }

                hasCompleted = true;
                string normalized = JczwNickname.Normalize(nickname);
                JczwLog.Info("SDK", "NICKNAME_RESULT platform=DOUYIN present="
                    + (!string.IsNullOrEmpty(normalized)) + " length=" + normalized.Length);
                var callbacks = pendingCallbacks;
                pendingCallbacks = null;
                requestInProgress = false;
                if (callbacks == null)
                    return;
                foreach (Action<string> callback in callbacks.GetInvocationList())
                {
                    try { callback(normalized); }
                    catch { JczwLog.Warning("SDK", "NICKNAME_CALLBACK_EXCEPTION platform=DOUYIN"); }
                }
            };

            bool readingNickname = false;
            Action readNickname = () =>
            {
                if (hasCompleted || readingNickname)
                    return;
                readingNickname = true;
                try
                {
                    TT.GetUserInfo(
                        delegate(ref TTUserInfo userInfo)
                        {
                            completeOnce(userInfo == null ? string.Empty : userInfo.nickName);
                        },
                        message =>
                        {
                            JczwLog.Warning("SDK", "NICKNAME_READ_FAIL platform=DOUYIN");
                            completeOnce(string.Empty);
                        });
                }
                catch
                {
                    JczwLog.Warning("SDK", "NICKNAME_READ_EXCEPTION platform=DOUYIN");
                    completeOnce(string.Empty);
                }
            };

            // 启动首次读取直接交给平台申请授权；已授权时平台直接成功，不再次弹窗。
            // 不再让 GetUserInfoAuth 的失败或无回调跳过本次主动申请。
            if (!authorizationRequested)
            {
                authorizationRequested = true;
                JczwLog.Info("SDK", "NICKNAME_AUTH_REQUEST platform=DOUYIN scope=scope.userInfo");
                bool authorizationCompleted = false;
                try
                {
                    TT.Authorize("scope.userInfo",
                        (scope, data) =>
                        {
                            if (hasCompleted || authorizationCompleted)
                                return;
                            authorizationCompleted = true;
                            JczwLog.Info("SDK", "NICKNAME_AUTH_GRANTED platform=DOUYIN");
                            readNickname();
                        },
                        (scope, message) =>
                        {
                            if (hasCompleted || authorizationCompleted)
                                return;
                            authorizationCompleted = true;
                            JczwLog.Warning("SDK", "NICKNAME_AUTH_REQUEST_FAIL platform=DOUYIN");
                            completeOnce(string.Empty);
                        });
                }
                catch
                {
                    JczwLog.Warning("SDK", "NICKNAME_AUTH_REQUEST_EXCEPTION platform=DOUYIN");
                    completeOnce(string.Empty);
                }
                return;
            }

            bool authChecked = false;
            try
            {
                TT.GetUserInfoAuth(
                    authorized =>
                    {
                        if (hasCompleted || authChecked)
                            return;
                        authChecked = true;
                        JczwLog.Info("SDK", "NICKNAME_AUTHORIZED platform=DOUYIN value=" + authorized);
                        if (authorized)
                        {
                            readNickname();
                            return;
                        }
                        JczwLog.Info("SDK", "NICKNAME_AUTH_REQUEST_SKIPPED platform=DOUYIN reason=ALREADY_REQUESTED");
                        completeOnce(string.Empty);
                    },
                    message =>
                    {
                        if (authChecked || hasCompleted)
                            return;
                        authChecked = true;
                        JczwLog.Warning("SDK", "NICKNAME_AUTH_CHECK_FAIL platform=DOUYIN");
                        completeOnce(string.Empty);
                    });
            }
            catch
            {
                JczwLog.Warning("SDK", "NICKNAME_AUTH_CHECK_EXCEPTION platform=DOUYIN");
                completeOnce(string.Empty);
            }
#else
            onCompleted?.Invoke(string.Empty);
#endif
        }
    }
#endif

#if Ade_WX
    /// <summary>
    /// 微信小游戏授权昵称读取器。
    /// </summary>
    public sealed class WechatPlatformNicknameProvider : IPlatformNicknameProvider
    {
        public void RequestAuthorizedNickname(Action<string> onCompleted)
        {
#if !UNITY_EDITOR && !Ade_Debug
            bool hasCompleted = false;
            Action<string> completeOnce = nickname =>
            {
                if (hasCompleted)
                {
                    return;
                }

                hasCompleted = true;
                onCompleted?.Invoke(JczwNickname.Normalize(nickname));
            };

            try
            {
                WX.GetSetting(new GetSettingOption
                {
                    success = result =>
                    {
                        bool authorized = result.authSetting != null
                            && result.authSetting.ContainsKey("scope.userInfo")
                            && result.authSetting["scope.userInfo"];
                        if (!authorized)
                        {
                            JczwLog.Info("SDK", "NICKNAME_AUTHORIZED platform=WECHAT value=false");
                            completeOnce(string.Empty);
                            return;
                        }

                        WX.GetUserInfo(new GetUserInfoOption
                        {
                            success = userInfoResult => completeOnce(
                                userInfoResult.userInfo == null
                                    ? string.Empty
                                    : userInfoResult.userInfo.nickName),
                            fail = userInfoError =>
                            {
                                JczwLog.Warning("SDK", "NICKNAME_READ_FAIL platform=WECHAT");
                                completeOnce(string.Empty);
                            }
                        });
                    },
                    fail = result =>
                    {
                        JczwLog.Warning("SDK", "NICKNAME_AUTH_CHECK_FAIL platform=WECHAT");
                        completeOnce(string.Empty);
                    }
                });
            }
            catch
            {
                JczwLog.Warning("SDK", "NICKNAME_AUTH_CHECK_EXCEPTION platform=WECHAT");
                completeOnce(string.Empty);
            }
#else
            onCompleted?.Invoke(string.Empty);
#endif
        }
    }
#endif

    /// <summary>
    /// 当前构建平台的昵称读取器工厂。
    /// </summary>
    public static class JczwPlatformNicknameProviderFactory
    {
        public static IPlatformNicknameProvider CreateForCurrentBuild()
        {
#if UNITY_EDITOR
            return new EmptyPlatformNicknameProvider();
#elif Ade_TT
            return new DouyinPlatformNicknameProvider();
#elif Ade_WX
            return new WechatPlatformNicknameProvider();
#else
            return new EmptyPlatformNicknameProvider();
#endif
        }

        private sealed class EmptyPlatformNicknameProvider : IPlatformNicknameProvider
        {
            public void RequestAuthorizedNickname(Action<string> onCompleted)
            {
                onCompleted?.Invoke(string.Empty);
            }
        }
    }
}
