using System;
using System.Collections.Generic;
using System.IO;
using Ade_Framework.Configuration;
using Ade_Framework.Jczw;
using UnityEditor;
using UnityEngine;

/// <summary>Creates independent platform resources without replacing existing references.</summary>
public static class AdeConsoleConfigAssets
{
    public static void CreateMissing(AdeGameConfig game, JczwPlatform platform)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            throw new InvalidOperationException("请退出 Play 模式，并等待编译和资源导入完成后再补齐配置。");
        if (game == null) throw new ArgumentNullException(nameof(game));
        if (platform != JczwPlatform.Douyin && platform != JczwPlatform.Wechat)
            throw new ArgumentOutOfRangeException(nameof(platform), "仅支持抖音和微信配置。");

        string gamePath = AssetDatabase.GetAssetPath(game);
        if (!AssetDatabase.Contains(game) || string.IsNullOrEmpty(gamePath)
            || !gamePath.StartsWith("Assets/", StringComparison.Ordinal))
            throw new InvalidOperationException("请先将游戏配置保存为 Assets 目录内的资源。");

        AdeGamePlatformConfig config = game.GetPlatform(platform);
        if (config != null && config.content != null && config.ads != null) return;

        bool douyin = platform == JczwPlatform.Douyin;
        string directory = Path.GetDirectoryName(gamePath).Replace('\\', '/');
        string stem = (douyin ? "TT_" : "WX_") + Path.GetFileNameWithoutExtension(gamePath);
        AdeDataInfo content = config == null ? null : config.content;
        AdsData ads = config == null ? null : config.ads;
        if (content == null) content = CreateContent(directory, stem + "_Content", douyin);
        if (ads == null) ads = CreateAds(directory, stem + "_Ads", douyin);

        Undo.RecordObject(game, "补齐平台配置资源");
        if (config == null)
        {
            config = new AdeGamePlatformConfig();
            if (douyin) game.douyin = config;
            else game.wechat = config;
        }
        config.content = content;
        config.ads = ads;
        EditorUtility.SetDirty(game);
        AssetDatabase.SaveAssetIfDirty(game);
    }

    private static AdeDataInfo CreateContent(string directory, string name, bool douyin)
    {
        AdeDataInfo content = douyin
            ? ScriptableObject.CreateInstance<TTDataInfo>()
            : ScriptableObject.CreateInstance<AdeDataInfo>();
        content.ClientVersionCode = 1;
        content.ShareId = string.Empty;
        content.SubscribeTmplIds = new List<string>();
        content.FeedContentIDs = new List<string>();
        content.FeedRepeatContentID = string.Empty;
        AssetDatabase.CreateAsset(content, AssetDatabase.GenerateUniqueAssetPath(directory + "/" + name + ".asset"));
        return content;
    }

    private static AdsData CreateAds(string directory, string name, bool douyin)
    {
        AdsData ads = douyin
            ? ScriptableObject.CreateInstance<TTAdsData>()
            : ScriptableObject.CreateInstance<AdsData>();
        ads.AdData = new AdsPlatformData
        {
            ID = string.Empty,
            InterstitialID = new AdItemData { name = "插屏", ID = string.Empty },
            BannerID = new AdItemData { name = "Banner", ID = string.Empty },
            RewardID = new[] { new AdItemData { name = "激励", ID = string.Empty } },
            GridAdList = new List<GridAdData>()
        };
        AssetDatabase.CreateAsset(ads, AssetDatabase.GenerateUniqueAssetPath(directory + "/" + name + ".asset"));
        return ads;
    }
}
