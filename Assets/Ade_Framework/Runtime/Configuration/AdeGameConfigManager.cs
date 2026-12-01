using System;
using System.Globalization;
using Ade_Framework.Jczw;
using UnityEngine;

namespace Ade_Framework.Configuration
{
    /// <summary>Resolves the selected profile before SDK initialization. Change profiles between runs.</summary>
    public static class AdeGameConfigManager
    {
        public const string SettingsResourcePath = "ScriptableObject/AdeGameConfigSettings";
        private static AdeGameConfigSettings settings;

        public static AdeGameConfigSettings Settings
        {
            get
            {
                if (settings == null) settings = Resources.Load<AdeGameConfigSettings>(SettingsResourcePath);
                if (settings == null)
                    throw new InvalidOperationException("缺少 AdeGameConfigSettings，请通过 Ade_Tools/新游戏配置 创建并启用游戏配置。");
                return settings;
            }
        }

        public static AdeGameConfig Current
        {
            get
            {
                if (Settings.activeGame == null)
                    throw new InvalidOperationException("尚未选择当前游戏配置，请在 Ade_Tools/新游戏配置 中设置。");
                return Settings.activeGame;
            }
        }

        public static bool TryGetCurrent(out AdeGameConfig config)
        {
            if (settings == null) settings = Resources.Load<AdeGameConfigSettings>(SettingsResourcePath);
            config = settings == null ? null : settings.activeGame;
            return config != null;
        }

        public static string StorageScope
        {
            get
            {
                AdeGameConfig config = Current;
                if (config.backend == null || string.IsNullOrWhiteSpace(config.gameKey))
                    throw new InvalidOperationException("请填写当前游戏的稳定游戏标识和后端连接配置。");
                string baseUrl = (config.backend.apiBaseUrl ?? string.Empty).Trim().TrimEnd('/');
                Uri uri;
                if (Uri.TryCreate(baseUrl, UriKind.Absolute, out uri)) baseUrl = uri.AbsoluteUri.TrimEnd('/');
                string identity = config.gameKey.Trim() + "\n" + baseUrl + "\n"
                    + config.backend.projectId.ToString(CultureInfo.InvariantCulture);
                if (string.Equals(identity, config.legacyStorageIdentity, StringComparison.Ordinal)) return string.Empty;
                return "ADE_CFG_" + Hash128.Compute(identity).ToString() + "_";
            }
        }

        public static string GetStorageKey(string key) => StorageScope + key;

        public static JczwPlatform CurrentBuildPlatform
        {
            get
            {
                JczwPlatform platform;
                JczwBuildPlatform.TryGetPlatform(out platform);
                return platform;
            }
        }

        public static AdeGamePlatformConfig CurrentPlatform
        {
            get
            {
                AdeGamePlatformConfig platform = Current.GetPlatform(CurrentBuildPlatform);
                if (platform == null) throw new InvalidOperationException("当前游戏未配置对应平台的参数。");
                return platform;
            }
        }

        public static AdeDataInfo Content
        {
            get
            {
                if (CurrentPlatform.content == null)
                    throw new InvalidOperationException("当前平台未关联内容配置（抖音使用 TTDataInfo），请在新游戏配置中设置版本及分享参数。");
                return CurrentPlatform.content;
            }
        }

        public static AdsData Ads => CurrentPlatform.ads;

        public static int RequestTimeoutSeconds
        {
            get
            {
                if (Current.backend == null || Current.backend.requestTimeoutSeconds <= 0)
                    throw new InvalidOperationException("当前游戏的后端请求超时必须大于 0 秒。");
                return Current.backend.requestTimeoutSeconds;
            }
        }

        public static JczwClientConfig CreateJczwClientConfig()
        {
            if (Current.backend == null) throw new InvalidOperationException("当前游戏缺少后端连接配置。");
            return new JczwClientConfig
            {
                apiBaseUrl = (Current.backend.apiBaseUrl ?? string.Empty).Trim(),
                projectId = Current.backend.projectId,
                clientVersionCode = Content.ClientVersionCode,
                platform = CurrentBuildPlatform
            };
        }

        public static DouyinLeaderboardLocalConfig CreateDouyinLeaderboardConfig()
        {
            DouyinLeaderboardLocalConfig source = Current.douyinLeaderboard;
            if (source == null) return new DouyinLeaderboardLocalConfig { rankTitle = "排行榜", suffix = "分" };
            return new DouyinLeaderboardLocalConfig
            {
                rankType = source.rankType, dataType = source.dataType, relationType = source.relationType,
                suffix = source.suffix, zoneId = source.zoneId, rankTitle = source.rankTitle,
                backendBoardCode = source.backendBoardCode
            };
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache()
        {
            settings = null;
        }
    }
}
