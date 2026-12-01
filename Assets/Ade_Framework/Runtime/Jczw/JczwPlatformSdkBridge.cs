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
    /// 平台小游戏 SDK 登录桥接接口。
    /// </summary>
    public interface IPlatformSdkBridge
    {
        /// <summary>
        /// 获取当前桥接器对应的平台。
        /// </summary>
        JczwPlatform Platform { get; }

        /// <summary>
        /// 请求平台 SDK 生成新的、仅可使用一次的登录 code。
        /// </summary>
        /// <param name="onSuccess">成功回调；参数为一次性登录 code，禁止记录日志或落盘。</param>
        /// <param name="onFailure">失败回调；参数为不含敏感字段的简短说明。</param>
        void RequestLoginCode(Action<string> onSuccess, Action<string> onFailure);
    }

#if Ade_TT
    /// <summary>
    /// 抖音小游戏 SDK 桥接器；仅在 <c>Ade_TT</c> 构建中编译平台调用。
    /// </summary>
    public sealed class DouyinPlatformSdkBridge : IPlatformSdkBridge
    {
        /// <summary>
        /// 获取抖音平台标识。
        /// </summary>
        public JczwPlatform Platform
        {
            get { return JczwPlatform.Douyin; }
        }

        /// <summary>
        /// 调用抖音 <c>TT.Login</c> 获取一次性登录 code。
        /// </summary>
        /// <param name="onSuccess">成功回调；参数为一次性登录 code。</param>
        /// <param name="onFailure">失败回调；参数为简短说明。</param>
        public void RequestLoginCode(Action<string> onSuccess, Action<string> onFailure)
        {
#if !UNITY_EDITOR && !Ade_Debug
            JczwLog.Info("SDK", "LOGIN_START platform=DOUYIN");
            TT.Login(
                (code, anonymousCode, isLogin) =>
                {
                    if (string.IsNullOrWhiteSpace(code))
                    {
                        JczwLog.Warning("SDK", "LOGIN_EMPTY_CODE platform=DOUYIN");
                        onFailure?.Invoke("Douyin login code is empty.");
                        return;
                    }
                    JczwLog.Info("SDK", "LOGIN_SUCCESS platform=DOUYIN");
                    onSuccess?.Invoke(code);
                },
                message =>
                {
                    JczwLog.Warning("SDK", "LOGIN_FAIL platform=DOUYIN");
                    onFailure?.Invoke(NormalizeError(message, "Douyin login failed."));
                },
                true);
#else
            JczwLog.Warning("SDK", "LOGIN_UNAVAILABLE platform=DOUYIN environment=EditorOrDebug");
            onFailure?.Invoke("Douyin login is unavailable in Editor or Ade_Debug builds.");
#endif
        }

        /// <summary>
        /// 规范化平台错误消息。
        /// </summary>
        /// <param name="message">平台 SDK 返回的消息。</param>
        /// <param name="fallback">消息为空时使用的默认文本。</param>
        /// <returns>可传递给业务层的简短消息。</returns>
        private static string NormalizeError(string message, string fallback)
        {
            return string.IsNullOrEmpty(message) ? fallback : message;
        }
    }
#endif

#if Ade_WX
    /// <summary>
    /// 微信小游戏 SDK 桥接器；仅在 <c>Ade_WX</c> 构建中编译平台调用。
    /// </summary>
    public sealed class WechatPlatformSdkBridge : IPlatformSdkBridge
    {
        /// <summary>
        /// 获取微信平台标识。
        /// </summary>
        public JczwPlatform Platform
        {
            get { return JczwPlatform.Wechat; }
        }

        /// <summary>
        /// 调用微信 <c>WX.Login</c> 获取一次性登录 code。
        /// </summary>
        /// <param name="onSuccess">成功回调；参数为一次性登录 code。</param>
        /// <param name="onFailure">失败回调；参数为简短说明。</param>
        public void RequestLoginCode(Action<string> onSuccess, Action<string> onFailure)
        {
#if !UNITY_EDITOR && !Ade_Debug
            JczwLog.Info("SDK", "LOGIN_START platform=WECHAT");
            WX.Login(new LoginOption
            {
                success = result =>
                {
                    if (string.IsNullOrWhiteSpace(result.code))
                    {
                        JczwLog.Warning("SDK", "LOGIN_EMPTY_CODE platform=WECHAT");
                        onFailure?.Invoke("Wechat login code is empty.");
                        return;
                    }

                    JczwLog.Info("SDK", "LOGIN_SUCCESS platform=WECHAT");
                    onSuccess?.Invoke(result.code);
                },
                fail = result =>
                {
                    JczwLog.Warning("SDK", "LOGIN_FAIL platform=WECHAT");
                    onFailure?.Invoke(
                        string.IsNullOrEmpty(result.errMsg) ? "Wechat login failed." : result.errMsg);
                }
            });
#else
            JczwLog.Warning("SDK", "LOGIN_UNAVAILABLE platform=WECHAT environment=EditorOrDebug");
            onFailure?.Invoke("Wechat login is unavailable in Editor or Ade_Debug builds.");
#endif
        }
    }
#endif

#if UNITY_EDITOR
    /// <summary>
    /// 仅供 Unity Editor 自动化或 UI 联调使用的平台 Mock Bridge。
    /// </summary>
    /// <remarks>
    /// 该类型不会进入正式构建。Mock code 不应被当作真实平台身份提交到正式服务端。
    /// </remarks>
    public sealed class EditorMockPlatformSdkBridge : IPlatformSdkBridge
    {
        /// <summary>
        /// 生成 Mock code 的委托。
        /// </summary>
        private readonly Func<string> codeFactory;

        /// <summary>
        /// 创建 Editor Mock Bridge。
        /// </summary>
        /// <param name="platform">需要模拟的平台。</param>
        /// <param name="codeFactory">每次请求时生成新 Mock code 的函数。</param>
        public EditorMockPlatformSdkBridge(JczwPlatform platform, Func<string> codeFactory)
        {
            Platform = platform;
            this.codeFactory = codeFactory;
        }

        /// <summary>
        /// 获取当前模拟的平台。
        /// </summary>
        public JczwPlatform Platform { get; private set; }

        /// <summary>
        /// 从注入的工厂读取一次性 Mock code。
        /// </summary>
        /// <param name="onSuccess">成功回调。</param>
        /// <param name="onFailure">失败回调。</param>
        public void RequestLoginCode(Action<string> onSuccess, Action<string> onFailure)
        {
            JczwLog.Info("SDK", "MOCK_LOGIN_START platform=" + Platform);
            string code = codeFactory == null ? string.Empty : codeFactory();
            if (string.IsNullOrWhiteSpace(code))
            {
                JczwLog.Warning("SDK", "MOCK_LOGIN_EMPTY_CODE platform=" + Platform);
                onFailure?.Invoke("Editor mock login code is empty.");
                return;
            }

            JczwLog.Info("SDK", "MOCK_LOGIN_SUCCESS platform=" + Platform);
            onSuccess?.Invoke(code);
        }
    }
#endif

    /// <summary>
    /// 根据构建宏创建平台 SDK Bridge。
    /// </summary>
    public static class JczwPlatformSdkBridgeFactory
    {
        /// <summary>
        /// 创建当前构建平台对应的 SDK Bridge。
        /// </summary>
        /// <returns>平台 Bridge；无正式运行环境时返回明确失败的占位实现。</returns>
        public static IPlatformSdkBridge CreateForCurrentBuild()
        {
#if Ade_TT && !UNITY_EDITOR && !Ade_Debug
            return new DouyinPlatformSdkBridge();
#elif Ade_WX && !UNITY_EDITOR 
            return new WechatPlatformSdkBridge();
#else
            JczwPlatform platform;
            if (!JczwBuildPlatform.TryGetPlatform(out platform))
            {
                platform = JczwPlatform.Douyin;
            }

            return new UnsupportedPlatformSdkBridge(platform);
#endif
        }

        /// <summary>
        /// 当前环境不允许真实平台登录时使用的占位 Bridge。
        /// </summary>
        private sealed class UnsupportedPlatformSdkBridge : IPlatformSdkBridge
        {
            /// <summary>
            /// 创建占位 Bridge。
            /// </summary>
            /// <param name="platform">需要报告的平台。</param>
            public UnsupportedPlatformSdkBridge(JczwPlatform platform)
            {
                Platform = platform;
            }

            /// <summary>
            /// 获取占位 Bridge 对应的平台。
            /// </summary>
            public JczwPlatform Platform { get; private set; }

            /// <summary>
            /// 返回当前环境不支持真实平台登录的错误。
            /// </summary>
            /// <param name="onSuccess">不会调用的成功回调。</param>
            /// <param name="onFailure">失败回调。</param>
            public void RequestLoginCode(Action<string> onSuccess, Action<string> onFailure)
            {
                JczwLog.Warning("SDK", "LOGIN_UNAVAILABLE platform=" + Platform);
                onFailure?.Invoke("Platform login requires a real Ade_TT or Ade_WX mini-game build.");
            }
        }
    }
}
