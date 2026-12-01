using System.Collections.Generic;
using Ade_Framework.Configuration;
using Ade_Framework.Jczw;
using UnityEditor;
using UnityEngine;

public partial class AdeConsoleWindow
{
    const string GameConfigGuidePath = AdeFrameworkEditorPaths.Documentation + "/新游戏配置指南.md";
    bool gameConfigBackendExpanded = true;
    bool gameConfigPlatformExpanded = true;
    bool gameConfigValidationRan;
    string gameConfigFeedbackContext;
    string gameConfigNotice;
    MessageType gameConfigNoticeType;
    readonly List<string> gameConfigErrors = new List<string>();
    readonly List<string> gameConfigWarnings = new List<string>();

    void DrawGameConfigSection()
    {
        BeginSectionCard("游戏配置", "本区修改直接保存到游戏 SO；内容与广告在下方应用参数");
        try
        {
            var active = AdeGameConfigEditorUtility.ActiveGame;
            using (new EditorGUI.DisabledScope(!CanEditProjectSettings))
            {
                var next = (AdeGameConfig)EditorGUILayout.ObjectField("当前游戏配置", active, typeof(AdeGameConfig), false);
                if (next != active && CanEditProjectSettings)
                {
                    AdeGameConfigEditorUtility.SetActiveGame(next);
                    active = next;
                    ClearGameConfigFeedback();
                    EnsureRewardConfigContext();
                }
                if (GUILayout.Button("创建并启用空白新游戏配置", GUILayout.Height(26f)) && CanEditProjectSettings)
                {
                    var created = AdeGameConfigEditorUtility.CreateBlankGame();
                    if (created != null)
                    {
                        active = created;
                        ClearGameConfigFeedback();
                        EnsureRewardConfigContext();
                    }
                }
            }

            if (!CanEditProjectSettings)
                EditorGUILayout.HelpBox("运行、编译或导入资源期间只可查看配置。", MessageType.Info);

            if (active == null)
            {
                if (gameConfigFeedbackContext != "None")
                {
                    ClearGameConfigFeedback();
                    gameConfigFeedbackContext = "None";
                }
                EditorGUILayout.HelpBox("请关联已有游戏配置，或创建一份空白配置。", MessageType.Info);
                DrawGameConfigGuideButton();
                DrawGameConfigFeedback();
                return;
            }

            JczwPlatform platform;
            bool hasPlatform = TryGetConfigurationPlatform(out platform);
            string context = active.GetInstanceID() + "|" + (hasPlatform ? platform.ToString() : "Unsupported");
            if (gameConfigFeedbackContext != context)
            {
                ClearGameConfigFeedback();
                gameConfigFeedbackContext = context;
            }

            using (new EditorGUI.DisabledScope(!CanEditProjectSettings))
            using (var serialized = new SerializedObject(active))
            {
                serialized.Update();
                EditorGUILayout.PropertyField(serialized.FindProperty("gameName"));
                EditorGUILayout.PropertyField(serialized.FindProperty("gameKey"));

                gameConfigBackendExpanded = EditorGUILayout.Foldout(gameConfigBackendExpanded, "公共后端配置", true);
                if (gameConfigBackendExpanded)
                {
                    using (new EditorGUI.IndentLevelScope())
                    {
                        var backend = serialized.FindProperty("backend");
                        EditorGUILayout.PropertyField(backend.FindPropertyRelative("environmentName"));
                        EditorGUILayout.PropertyField(backend.FindPropertyRelative("apiBaseUrl"));
                        EditorGUILayout.PropertyField(backend.FindPropertyRelative("projectId"));
                        EditorGUILayout.PropertyField(backend.FindPropertyRelative("requestTimeoutSeconds"));
                    }
                }

                if (hasPlatform)
                {
                    bool douyin = platform == JczwPlatform.Douyin;
                    gameConfigPlatformExpanded = EditorGUILayout.Foldout(gameConfigPlatformExpanded, douyin ? "抖音（TT）配置" : "微信（WX）配置", true);
                    if (gameConfigPlatformExpanded)
                    {
                        using (new EditorGUI.IndentLevelScope())
                        {
                            var current = serialized.FindProperty(douyin ? "douyin" : "wechat");
                            EditorGUILayout.PropertyField(current.FindPropertyRelative("appId"));
                            var content = current.FindPropertyRelative("content");
                            var ads = current.FindPropertyRelative("ads");
                            EditorGUILayout.PropertyField(content, new GUIContent(douyin ? "内容配置（TTDataInfo）" : "内容配置（AdeDataInfo）"));
                            EditorGUILayout.PropertyField(ads, new GUIContent(douyin ? "广告配置（TTAdsData）" : "广告配置（AdsData）"));
                            if (content.objectReferenceValue == null || ads.objectReferenceValue == null)
                                EditorGUILayout.HelpBox("可拖入已有平台 SO；版本、分享、订阅和广告位在下方配置区编辑。", MessageType.Info);
                            EditorGUILayout.PropertyField(current.FindPropertyRelative("miniProgram"), new GUIContent("兑换小程序跳转"), true);
                            if (douyin)
                                EditorGUILayout.PropertyField(serialized.FindProperty("douyinLeaderboard"), new GUIContent("排行榜显示与上报"), true);
                        }
                    }
                }

                if (CanEditProjectSettings && serialized.ApplyModifiedProperties())
                {
                    EditorUtility.SetDirty(active);
                    AssetDatabase.SaveAssetIfDirty(active);
                    ClearGameConfigFeedback();
                    EnsureRewardConfigContext();
                }
            }

            if (!hasPlatform)
                EditorGUILayout.HelpBox("当前构建平台未对应 TT / WX，请先选择配置平台；目前仅显示公共后端配置。", MessageType.Info);
            else if (platform == JczwPlatform.Wechat)
                EditorGUILayout.HelpBox("微信 AppID 还需在微信 SDK 构建工具中设置。", MessageType.None);

            using (new EditorGUI.DisabledScope(!CanEditProjectSettings || !hasPlatform))
            {
                if (GUILayout.Button("检查当前平台配置") && CanEditProjectSettings && hasPlatform)
                {
                    ClearGameConfigFeedback();
                    active.CollectValidationMessages(gameConfigErrors, gameConfigWarnings, platform);
                    gameConfigValidationRan = true;
                }
                if (hasPlatform && platform == JczwPlatform.Douyin
                    && GUILayout.Button("同步抖音 AppID 到 SDK 构建设置") && CanEditProjectSettings)
                {
                    string message;
                    bool succeeded = AdeGameConfigEditorUtility.SyncDouyinAppId(active, out message);
                    gameConfigNotice = message;
                    gameConfigNoticeType = succeeded ? MessageType.Info : MessageType.Warning;
                }
            }

            DrawGameConfigGuideButton();
            DrawGameConfigFeedback();
        }
        finally
        {
            EndSectionCard();
        }
    }

    void ClearGameConfigFeedback()
    {
        gameConfigValidationRan = false;
        gameConfigErrors.Clear();
        gameConfigWarnings.Clear();
        gameConfigNotice = null;
    }

    void DrawGameConfigFeedback()
    {
        if (gameConfigValidationRan && gameConfigErrors.Count == 0)
            EditorGUILayout.HelpBox("必填配置检查通过，请继续完成平台后台和服务端配置。", MessageType.Info);
        foreach (string error in gameConfigErrors) EditorGUILayout.HelpBox(error, MessageType.Error);
        foreach (string warning in gameConfigWarnings) EditorGUILayout.HelpBox(warning, MessageType.Warning);
        if (!string.IsNullOrEmpty(gameConfigNotice)) EditorGUILayout.HelpBox(gameConfigNotice, gameConfigNoticeType);
    }

    void DrawGameConfigGuideButton()
    {
        if (!GUILayout.Button("查看前后端新游戏配置指南")) return;
        var guide = AssetDatabase.LoadMainAssetAtPath(GameConfigGuidePath);
        if (guide != null)
            AssetDatabase.OpenAsset(guide);
        else
        {
            gameConfigNotice = "未找到配置指南：" + GameConfigGuidePath;
            gameConfigNoticeType = MessageType.Warning;
        }
    }
}
