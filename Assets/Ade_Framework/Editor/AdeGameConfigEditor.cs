using System;
using System.Collections.Generic;
using System.IO;
using Ade_Framework.Configuration;
using Ade_Framework.Jczw;
using UnityEditor;
using UnityEngine;

public static class AdeGameConfigEditorUtility
{
    public const string SettingsAssetPath = AdeGameConfigSettings.AssetPath;

    public static AdeGameConfigSettings LoadSettings()
    {
        return AssetDatabase.LoadAssetAtPath<AdeGameConfigSettings>(SettingsAssetPath);
    }

    public static AdeGameConfig ActiveGame
    {
        get { var settings = LoadSettings(); return settings == null ? null : settings.activeGame; }
    }

    public static JczwPlatform GetEditorPlatform()
    {
        BuildTargetGroup group = EditorUserBuildSettings.selectedBuildTargetGroup;
        if (group == BuildTargetGroup.Unknown)
            group = BuildPipeline.GetBuildTargetGroup(EditorUserBuildSettings.activeBuildTarget);
        string symbols = PlayerSettings.GetScriptingDefineSymbolsForGroup(group);
        return Array.IndexOf(symbols.Split(';'), "Ade_WX") >= 0 ? JczwPlatform.Wechat : JczwPlatform.Douyin;
    }

    public static void SetActiveGame(AdeGameConfig game)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("请退出 Play 模式后切换游戏配置。");
        var settings = LoadSettings();
        if (settings == null)
        {
            EnsureFolder(AdeFrameworkEditorPaths.ScriptableObjects);
            settings = ScriptableObject.CreateInstance<AdeGameConfigSettings>();
            AssetDatabase.CreateAsset(settings, SettingsAssetPath);
        }
        Undo.RecordObject(settings, "切换当前游戏配置");
        settings.activeGame = game;
        EditorUtility.SetDirty(settings);
        AssetDatabase.SaveAssets();
    }

    private static void EnsureFolder(string path)
    {
        AdeFrameworkEditorPaths.EnsureFolder(path);
    }

    public static AdeGameConfig CreateBlankGame()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return null;
        EnsureFolder(AdeFrameworkEditorPaths.Config);
        string path = EditorUtility.SaveFilePanelInProject("创建并启用空白新游戏", "NewGameConfig", "asset", "为新游戏选择独立的配置目录。", AdeFrameworkEditorPaths.Config);
        if (string.IsNullOrEmpty(path)) return null;
        if (AssetDatabase.LoadMainAssetAtPath(path) != null)
        {
            EditorUtility.DisplayDialog("路径已存在", "请选择新的文件名，已有游戏配置不会被覆盖。", "确定");
            return null;
        }
        return CreateBlankGameAtPath(path);
    }

    public static AdeGameConfig CreateBlankGameAtPath(string path)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("请退出 Play 模式后创建游戏配置。");
        path = path == null ? string.Empty : path.Replace('\\', '/');
        if (!path.StartsWith("Assets/", StringComparison.Ordinal) || path.Contains("..") || !path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("新游戏配置必须创建在 Assets 目录内的 .asset 路径。", nameof(path));
        if (AssetDatabase.LoadMainAssetAtPath(path) != null)
            throw new InvalidOperationException("所选配置文件已经存在，不会覆盖已有游戏。");
        string directory = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(directory);
        string stem = Path.GetFileNameWithoutExtension(path);
        var game = ScriptableObject.CreateInstance<AdeGameConfig>();
        game.gameName = stem;
        game.gameKey = stem;
        game.backend.projectId = 0;
        game.backend.apiBaseUrl = JczwApiConstants.DefaultApiBaseUrl;
        game.backend.requestTimeoutSeconds = JczwApiConstants.DefaultRequestTimeoutSeconds;
        game.douyin.appId = string.Empty;
        game.wechat.appId = string.Empty;
        game.douyin.miniProgram.appId = string.Empty;
        game.douyin.miniProgram.path = string.Empty;
        game.wechat.miniProgram.appId = string.Empty;
        game.wechat.miniProgram.path = string.Empty;
        game.douyinLeaderboard.rankTitle = "排行榜";
        game.douyinLeaderboard.suffix = string.Empty;
        game.douyinLeaderboard.backendBoardCode = string.Empty;
        game.douyin.content = CreateContent(directory, "TT_" + stem + "_Content", true);
        game.douyin.ads = CreateAds(directory, "TT_" + stem + "_Ads", true);
        game.wechat.content = CreateContent(directory, stem + "_Wechat_Content", false);
        game.wechat.ads = CreateAds(directory, stem + "_Wechat_Ads", false);
        AssetDatabase.CreateAsset(game, path);
        SetActiveGame(game);
        Selection.activeObject = game;
        EditorGUIUtility.PingObject(game);
        return game;
    }

    private static AdeDataInfo CreateContent(string directory, string name, bool douyin)
    {
        AdeDataInfo content = douyin ? ScriptableObject.CreateInstance<TTDataInfo>() : ScriptableObject.CreateInstance<AdeDataInfo>();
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
        AdsData ads = douyin ? ScriptableObject.CreateInstance<TTAdsData>() : ScriptableObject.CreateInstance<AdsData>();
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

    public static bool SyncDouyinAppId(AdeGameConfig game, out string message)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        { message = "请退出 Play 模式后同步。"; return false; }
        if (game == null || game.douyin == null || string.IsNullOrWhiteSpace(game.douyin.appId))
        { message = "请先填写当前游戏的抖音小游戏 AppID。"; return false; }
        var setting = AssetDatabase.LoadMainAssetAtPath("Assets/Editor/StarkBuilderSetting.asset");
        if (setting == null)
        { message = "未找到 ByteGame 构建配置，请先用抖音 SDK 的构建工具初始化项目配置。"; return false; }
        var serialized = new SerializedObject(setting);
        var appId = serialized.FindProperty("_appId");
        if (appId == null)
        { message = "当前 ByteGame SDK 没有 _appId 配置字段，请在 SDK 构建工具中手动设置。"; return false; }
        Undo.RecordObject(setting, "同步抖音 AppID");
        appId.stringValue = game.douyin.appId.Trim();
        serialized.ApplyModifiedProperties();
        EditorUtility.SetDirty(setting);
        AssetDatabase.SaveAssets();
        message = "已同步抖音 AppID；其他发布参数请在平台 SDK 构建工具中配置。";
        return true;
    }
}

public sealed class AdeGameConfigWindow : EditorWindow
{
    private Vector2 scroll;
    private UnityEditor.Editor profileEditor;
    private readonly List<string> errors = new List<string>();
    private readonly List<string> warnings = new List<string>();
    private JczwPlatform validationPlatform;
    private string notice;
    private bool noticeIsError;

    [MenuItem("Ade_Tools/新游戏配置")]
    public static void OpenWindow()
    {
        GetWindow<AdeGameConfigWindow>("新游戏配置").Show();
    }

    private void OnEnable()
    {
        minSize = new Vector2(540f, 420f);
        validationPlatform = AdeGameConfigEditorUtility.GetEditorPlatform();
    }

    private void OnDisable()
    {
        if (profileEditor != null) DestroyImmediate(profileEditor);
    }

    private void OnGUI()
    {
        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
        {
            EditorGUILayout.HelpBox("选定当前游戏配置后，SDK 自动加载后端和当前平台参数。切换游戏或环境后重新运行；发布平台仍由编译宏和 SDK 构建设置决定。", MessageType.Info);
            var active = AdeGameConfigEditorUtility.ActiveGame;
            var next = (AdeGameConfig)EditorGUILayout.ObjectField("当前游戏配置", active, typeof(AdeGameConfig), false);
            if (next != active)
            {
                AdeGameConfigEditorUtility.SetActiveGame(next);
                errors.Clear(); warnings.Clear(); notice = null;
                active = next;
            }
            if (GUILayout.Button("创建并启用空白新游戏配置", GUILayout.Height(28f)))
            {
                var created = AdeGameConfigEditorUtility.CreateBlankGame();
                if (created != null) { errors.Clear(); warnings.Clear(); active = created; }
            }
            if (active == null) return;
            scroll = EditorGUILayout.BeginScrollView(scroll);
            try
            {
                UnityEditor.Editor.CreateCachedEditor(active, null, ref profileEditor);
                EditorGUI.BeginChangeCheck();
                profileEditor.OnInspectorGUI();
                if (EditorGUI.EndChangeCheck()) { errors.Clear(); warnings.Clear(); notice = null; }
                EditorGUILayout.Space(10f);
                validationPlatform = (JczwPlatform)EditorGUILayout.EnumPopup("检查平台", validationPlatform);
                if (GUILayout.Button("检查新游戏配置"))
                {
                    errors.Clear(); warnings.Clear();
                    active.CollectValidationMessages(errors, warnings, validationPlatform);
                    notice = errors.Count == 0 ? "必填配置检查通过。请继续完成平台后台和后端配置。" : "请补齐下面的必填项。";
                    noticeIsError = errors.Count > 0;
                }
                if (GUILayout.Button("将抖音 AppID 同步到构建设置"))
                    noticeIsError = !AdeGameConfigEditorUtility.SyncDouyinAppId(active, out notice);
                EditorGUILayout.HelpBox("微信 AppID 需在已安装的微信 SDK 构建工具中设置。SO 登记的 AppID 不会在运行时切换平台应用。", MessageType.None);
                if (!string.IsNullOrEmpty(notice)) EditorGUILayout.HelpBox(notice, noticeIsError ? MessageType.Warning : MessageType.Info);
                foreach (string error in errors) EditorGUILayout.HelpBox(error, MessageType.Error);
                foreach (string warning in warnings) EditorGUILayout.HelpBox(warning, MessageType.Warning);
                if (GUILayout.Button("查看前后端新游戏配置指南"))
                {
                    var guide = AssetDatabase.LoadMainAssetAtPath(AdeFrameworkEditorPaths.Documentation + "/新游戏配置指南.md");
                    if (guide != null) AssetDatabase.OpenAsset(guide);
                }
            }
            finally { EditorGUILayout.EndScrollView(); }
        }
    }
}

[CustomEditor(typeof(AdeGameConfig))]
public sealed class AdeGameConfigInspector : UnityEditor.Editor
{
    private bool showDouyinContent, showDouyinAds, showWechatContent, showWechatAds;
    private UnityEditor.Editor douyinContentEditor, douyinAdsEditor, wechatContentEditor, wechatAdsEditor;

    public override void OnInspectorGUI()
    {
        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
        {
            DrawDefaultInspector();
            var game = (AdeGameConfig)target;
            DrawRelated("抖音分享、订阅与版本", game.douyin == null ? null : game.douyin.content, ref showDouyinContent, ref douyinContentEditor);
            DrawRelated("抖音广告位", game.douyin == null ? null : game.douyin.ads, ref showDouyinAds, ref douyinAdsEditor);
            DrawRelated("微信分享、订阅与版本", game.wechat == null ? null : game.wechat.content, ref showWechatContent, ref wechatContentEditor);
            DrawRelated("微信广告位", game.wechat == null ? null : game.wechat.ads, ref showWechatAds, ref wechatAdsEditor);
        }
    }

    private static void DrawRelated(string label, UnityEngine.Object value, ref bool expanded, ref UnityEditor.Editor editor)
    {
        if (value == null) return;
        expanded = EditorGUILayout.Foldout(expanded, label, true);
        if (!expanded) return;
        UnityEditor.Editor.CreateCachedEditor(value, null, ref editor);
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox)) editor.OnInspectorGUI();
    }

    private void OnDisable()
    {
        foreach (var editor in new[] { douyinContentEditor, douyinAdsEditor, wechatContentEditor, wechatAdsEditor })
            if (editor != null) DestroyImmediate(editor);
    }
}

[CustomEditor(typeof(AdeGameConfigSettings))]
public sealed class AdeGameConfigSettingsInspector : UnityEditor.Editor
{
    public override void OnInspectorGUI()
    {
        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode)) DrawDefaultInspector();
        if (GUILayout.Button("打开新游戏配置管理")) AdeGameConfigWindow.OpenWindow();
    }
}
