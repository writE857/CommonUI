using System;
using Ade_Framework.Configuration;

#if Ade_TT && Ade_WX
#error JCZW 只能启用一个平台宏：Ade_TT（抖音）或 Ade_WX（微信）。
#endif

namespace Ade_Framework.Jczw
{
    /// <summary>
    /// JCZW Unity 客户端支持的平台。
    /// </summary>
    public enum JczwPlatform
    {
        /// <summary>
        /// 微信小游戏。
        /// </summary>
        Wechat = 0,

        /// <summary>
        /// 抖音小游戏。
        /// </summary>
        Douyin = 1
    }

    /// <summary>
    /// JCZW 登录流程状态。
    /// </summary>
    public enum JczwLoginState
    {
        /// <summary>
        /// 尚未开始登录。
        /// </summary>
        Idle = 0,

        /// <summary>
        /// 正在向平台 SDK 请求一次性登录 code。
        /// </summary>
        RequestingPlatformCode = 1,

        /// <summary>
        /// 正在使用平台 code 换取 JCZW 会话。
        /// </summary>
        ExchangingCode = 2,

        /// <summary>
        /// 正在校验当前用户并刷新券余额。
        /// </summary>
        ValidatingSession = 3,

        /// <summary>
        /// 会话已经完成校验，可进入业务流程。
        /// </summary>
        Ready = 4,

        /// <summary>
        /// 当前失败允许玩家稍后重试。
        /// </summary>
        FailedRetryable = 5,

        /// <summary>
        /// 当前失败需要修正客户端或服务端配置后再重试。
        /// </summary>
        FailedBlocking = 6
    }

    /// <summary>
    /// JCZW 后端接口路径和默认值。
    /// </summary>
    public static class JczwApiConstants
    {
        /// <summary>
        /// 正式环境 API 根地址。
        /// </summary>
        public const string DefaultApiBaseUrl = "https://jczw.online";

        /// <summary>
        /// 当前内部项目 ID。
        /// </summary>
        public const long DefaultProjectId = 1;

        /// <summary>
        /// Unity 小游戏固定应用类型。
        /// </summary>
        public const string MiniGameAppType = "MINI_GAME";

        /// <summary>
        /// UnityWebRequest 默认超时时间，单位为秒。
        /// </summary>
        public const int DefaultRequestTimeoutSeconds = 20;

        /// <summary>
        /// 云存档 data_json 经服务端规范化后的最大 UTF-8 字节数。
        /// </summary>
        public const int MaxUserDataJsonUtf8Bytes = 1048576;

        /// <summary>
        /// 健康检查接口路径。
        /// </summary>
        public const string HealthPath = "/api/health";

        /// <summary>
        /// 平台登录接口路径。
        /// </summary>
        public const string PlatformLoginPath = "/api/auth/platform-login";

        /// <summary>
        /// 当前用户身份校验接口路径。
        /// </summary>
        public const string UserMePath = "/api/user/me";

        /// <summary>
        /// 券余额查询接口路径。
        /// </summary>
        public const string CouponBalancePath = "/api/coupons/balance";

        /// <summary>
        /// 消耗一张券并登记小游戏事件的接口路径。
        /// </summary>
        public const string ConsumeCouponPath = "/api/game/events/consume-coupon";

        /// <summary>
        /// 当前项目用户云存档读取和完整替换接口路径。
        /// </summary>
        public const string UserDataPath = "/api/game/user-data";

        /// <summary>当前小游戏项目抽奖配置读取接口路径。</summary>
        public const string LotteryConfigPath = "/api/game/lottery/config";

        /// <summary>
        /// 抖音小游戏绑定码生成接口路径。
        /// </summary>
        public const string DouyinBindCodePath = "/api/game/douyin/bind-code";

        /// <summary>
        /// 当前玩家永久邀请 token 接口路径。
        /// </summary>
        public const string InviteTokenPath = "/api/invite/token";

        /// <summary>
        /// 当前玩家邀请成功数量接口路径。
        /// </summary>
        public const string InviteStatsPath = "/api/invite/stats";

        /// <summary>
        /// 当前玩家撤销邀请 token 接口路径。
        /// </summary>
        public const string InviteTokenRevokePath = "/api/invite/token/revoke";

        /// <summary>
        /// Unity 客户端游戏事件直报接口路径。
        /// </summary>
        public const string AchievementEventsQueryPath = "/api/game/events/available";
        public const string AchievementEventsClaimPath = "/api/game/events";

        /// <summary>
        /// 当前项目已启用的排行榜配置。
        /// </summary>
        public const string LeaderboardConfigsPath = "/api/game/leaderboards/configs";

        /// <summary>
        /// 上报当前周期排行榜成绩的路径模板。
        /// </summary>
        public const string LeaderboardReportPathTemplate = "/api/game/leaderboards/{0}/report";

        /// <summary>
        /// 查询当前玩家上一期排行榜名次的路径模板。
        /// </summary>
        public const string LeaderboardPreviousMePathTemplate = "/api/game/leaderboards/{0}/previous/me";

    }

    /// <summary>
    /// JCZW Unity 客户端运行配置。
    /// </summary>
    [Serializable]
    public sealed class JczwClientConfig
    {
        /// <summary>
        /// JCZW API 根地址；正式包必须使用 HTTPS。
        /// </summary>
        public string apiBaseUrl = JczwApiConstants.DefaultApiBaseUrl;

        /// <summary>
        /// JCZW 后端内部项目 ID。
        /// </summary>
        public long projectId = JczwApiConstants.DefaultProjectId;

        /// <summary>
        /// 平台登录接口使用的当前客户端整数版本号。
        /// </summary>
        public int clientVersionCode = 4;

        /// <summary>
        /// 当前构建对应的平台。
        /// </summary>
#if Ade_WX
        public JczwPlatform platform = JczwPlatform.Wechat;
#else
        public JczwPlatform platform = JczwPlatform.Douyin;
#endif

        /// <summary>
        /// 获取后端接口使用的平台字符串。
        /// </summary>
        public string PlatformCode
        {
            get { return platform == JczwPlatform.Wechat ? "WECHAT" : "DOUYIN"; }
        }

        /// <summary>
        /// 获取后端接口使用的应用类型。
        /// </summary>
        public string AppType
        {
            get { return JczwApiConstants.MiniGameAppType; }
        }

        /// <summary>
        /// 获取去除末尾斜杠后的 API 根地址。
        /// </summary>
        public string NormalizedApiBaseUrl
        {
            get { return string.IsNullOrEmpty(apiBaseUrl) ? string.Empty : apiBaseUrl.TrimEnd('/'); }
        }

        /// <summary>
        /// 按当前构建宏创建默认配置。
        /// </summary>
        /// <returns>与当前构建平台一致的客户端配置。</returns>
        public static JczwClientConfig CreateForCurrentBuild()
        {
            return AdeGameConfigManager.CreateJczwClientConfig();
        }

        /// <summary>
        /// 校验地址、项目 ID 和非编辑器构建平台是否有效。
        /// </summary>
        /// <param name="errorMessage">校验失败时返回不含敏感数据的说明。</param>
        /// <returns>配置可用于请求时返回 <see langword="true"/>。</returns>
        public bool TryValidate(out string errorMessage)
        {
            Uri apiUri;
            if (!Uri.TryCreate(NormalizedApiBaseUrl, UriKind.Absolute, out apiUri)
                || !string.Equals(apiUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                errorMessage = "JCZW API base URL must be an absolute HTTPS URL.";
                return false;
            }

            if (projectId <= 0)
            {
                errorMessage = "JCZW project ID must be greater than zero.";
                return false;
            }

            if (clientVersionCode < 0)
            {
                errorMessage = "JCZW client version code must not be negative.";
                return false;
            }

#if !UNITY_EDITOR
            JczwPlatform buildPlatform;
            if (!JczwBuildPlatform.TryGetPlatform(out buildPlatform))
            {
                errorMessage = "JCZW runtime requires Ade_TT or Ade_WX.";
                return false;
            }

            if (platform != buildPlatform)
            {
                errorMessage = "JCZW config platform does not match the active build macro.";
                return false;
            }
#endif

            errorMessage = string.Empty;
            return true;
        }
    }

    /// <summary>
    /// 提供当前编译宏对应的平台信息。
    /// </summary>
    public static class JczwBuildPlatform
    {
        /// <summary>
        /// 尝试读取当前构建宏对应的平台。
        /// </summary>
        /// <param name="platform">存在受支持平台宏时返回对应平台。</param>
        /// <returns>启用了 <c>Ade_TT</c> 或 <c>Ade_WX</c> 时返回 <see langword="true"/>。</returns>
        public static bool TryGetPlatform(out JczwPlatform platform)
        {
#if Ade_WX
            platform = JczwPlatform.Wechat;
            return true;
#elif Ade_TT
            platform = JczwPlatform.Douyin;
            return true;
#else
            platform = JczwPlatform.Douyin;
            return false;
#endif
        }

        /// <summary>
        /// 判断指定平台是否与当前构建宏一致。
        /// </summary>
        /// <param name="platform">需要检查的平台。</param>
        /// <returns>当前构建宏存在且平台一致时返回 <see langword="true"/>。</returns>
        public static bool Matches(JczwPlatform platform)
        {
            JczwPlatform buildPlatform;
            return TryGetPlatform(out buildPlatform) && buildPlatform == platform;
        }
    }
}
