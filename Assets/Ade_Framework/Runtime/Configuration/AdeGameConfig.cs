using System;
using System.Collections.Generic;
using Ade_Framework.Jczw;
using UnityEngine;

namespace Ade_Framework.Configuration
{
    public enum AdeMiniProgramEnvironment
    {
        [InspectorName("正式版")] Release = 0,
        [InspectorName("体验版 / 抖音最新测试版")] Preview = 1,
        [InspectorName("开发版（微信）")] Development = 2,
        [InspectorName("跟随 Development Build")] FollowBuild = 3
    }

    [Serializable]
    public sealed class AdeBackendConfig
    {
        [InspectorName("环境名称")]
        public string environmentName = "正式环境";
        [InspectorName("API 根地址"), Tooltip("填写 HTTPS 根地址，不要填写具体登录接口。")]
        public string apiBaseUrl = JczwApiConstants.DefaultApiBaseUrl;
        [InspectorName("后端项目 ID"), Tooltip("由后端创建项目后提供。新游戏必须填写自己的项目 ID。")]
        public long projectId;
        [InspectorName("请求超时（秒）"), Min(1)]
        public int requestTimeoutSeconds = JczwApiConstants.DefaultRequestTimeoutSeconds;
    }

    [Serializable]
    public sealed class AdeMiniProgramConfig
    {
        [InspectorName("目标小程序 AppID")]
        public string appId = string.Empty;
        [InspectorName("目标页面路径")]
        public string path = string.Empty;
        [InspectorName("目标版本")]
        public AdeMiniProgramEnvironment environment = AdeMiniProgramEnvironment.Release;

        public bool UseDouyinLatestVersion => environment == AdeMiniProgramEnvironment.Preview
            || environment == AdeMiniProgramEnvironment.Development
            || (environment == AdeMiniProgramEnvironment.FollowBuild && Debug.isDebugBuild);

        public string WechatEnvironmentVersion
        {
            get
            {
                switch (environment)
                {
                    case AdeMiniProgramEnvironment.Preview: return "trial";
                    case AdeMiniProgramEnvironment.Development: return "develop";
                    case AdeMiniProgramEnvironment.FollowBuild: return Debug.isDebugBuild ? "trial" : "release";
                    default: return "release";
                }
            }
        }
    }

    [Serializable]
    public sealed class AdeGamePlatformConfig
    {
        [InspectorName("小游戏 AppID"), Tooltip("作为平台构建配置的登记/同步来源；运行时修改此值不会切换平台 SDK 的 AppID。")]
        public string appId = string.Empty;
        [InspectorName("版本 / 分享 / 订阅 / 推荐流")]
        public AdeDataInfo content;
        [InspectorName("广告位配置")]
        public AdsData ads;
        [InspectorName("兑换小程序跳转")]
        public AdeMiniProgramConfig miniProgram = new AdeMiniProgramConfig();
    }

    /// <summary>One game and environment. Contains public client configuration, never server secrets or reward rules.</summary>
    [CreateAssetMenu(fileName = "NewGameConfig", menuName = "Ade Framework/游戏配置")]
    public sealed class AdeGameConfig : ScriptableObject
    {
        [Header("游戏信息")]
        [InspectorName("游戏名称")]
        public string gameName = "新游戏";
        [InspectorName("游戏标识"), Tooltip("稳定且唯一，参与框架本地存储隔离；不替代后端项目 ID 或平台 AppID。发布后不要随意修改。")]
        public string gameKey = string.Empty;
        // Only the migrated original identity may read existing unprefixed saves.
        [HideInInspector]
        public string legacyStorageIdentity = string.Empty;
        [Header("后端连接")]
        public AdeBackendConfig backend = new AdeBackendConfig();
        [Header("抖音小游戏")]
        public AdeGamePlatformConfig douyin = new AdeGamePlatformConfig();
        [Header("微信小游戏")]
        public AdeGamePlatformConfig wechat = new AdeGamePlatformConfig();
        [Header("抖音排行榜显示 / 上报参数")]
        public DouyinLeaderboardLocalConfig douyinLeaderboard = new DouyinLeaderboardLocalConfig { rankTitle = "排行榜", suffix = "分" };

        public AdeGamePlatformConfig GetPlatform(JczwPlatform platform)
        {
            return platform == JczwPlatform.Wechat ? wechat : douyin;
        }

        public void CollectValidationMessages(List<string> errors, List<string> warnings, JczwPlatform platform)
        {
            if (string.IsNullOrWhiteSpace(gameKey)) errors.Add("请填写稳定的游戏标识，用于框架本地数据隔离。");
            if (backend == null)
            {
                errors.Add("缺少后端连接配置。");
            }
            else
            {
                Uri uri;
                if (!Uri.TryCreate((backend.apiBaseUrl ?? string.Empty).Trim(), UriKind.Absolute, out uri)
                    || !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
                    errors.Add("后端 API 根地址必须是有效的 HTTPS 地址。");
                if (backend.projectId <= 0) errors.Add("请填写后端提供的项目 ID，必须大于 0。");
                if (backend.requestTimeoutSeconds <= 0) errors.Add("请求超时必须大于 0 秒。");
            }

            AdeGamePlatformConfig config = GetPlatform(platform);
            if (config == null)
            {
                errors.Add("缺少当前平台配置。");
                return;
            }
            if (string.IsNullOrWhiteSpace(config.appId)) errors.Add("请填写当前平台的小游戏 AppID，并同步到平台 SDK 构建设置。");
            else if (!config.appId.StartsWith(platform == JczwPlatform.Wechat ? "wx" : "tt", StringComparison.Ordinal))
                errors.Add("小游戏 AppID 与选择的平台不符。");
            if (config.content == null)
            {
                errors.Add(platform == JczwPlatform.Douyin
                    ? "请关联抖音 TTDataInfo（版本、分享、订阅及推荐流配置）。"
                    : "请关联微信 AdeDataInfo（版本、分享及订阅配置）。");
            }
            else
            {
                if (config.content.ClientVersionCode < 0) errors.Add("客户端版本号不能为负数。");
                if (string.IsNullOrWhiteSpace(config.content.ShareId)) warnings.Add("分享模板 ID 未配置；使用分享前需要填写。");
                if (config.content.SubscribeTmplIds != null && config.content.SubscribeTmplIds.Count > 3)
                    errors.Add("订阅模板最多配置 3 个。");
            }
            if (config.ads == null || config.ads.AdData == null)
                warnings.Add(platform == JczwPlatform.Douyin
                    ? "广告配置未关联；需要广告时关联 TTAdsData 并填写广告位。"
                    : "广告配置未关联；需要广告时关联 AdsData 并填写广告位。");
            if (config.miniProgram == null || string.IsNullOrWhiteSpace(config.miniProgram.appId))
                warnings.Add("兑换小程序 AppID 未配置；启用兑换入口前需要填写，并在平台后台允许跳转。");
            else if (!config.miniProgram.appId.StartsWith(platform == JczwPlatform.Wechat ? "wx" : "tt", StringComparison.Ordinal))
                errors.Add("目标小程序 AppID 与选择的平台不符。");
            if (platform == JczwPlatform.Douyin && douyinLeaderboard == null)
                warnings.Add("抖音排行榜参数未配置。");
        }
    }
}
