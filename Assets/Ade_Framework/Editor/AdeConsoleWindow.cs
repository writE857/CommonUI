using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Ade_Framework.Configuration;
using Ade_Framework.Jczw;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

public partial class AdeConsoleWindow : EditorWindow
{
    string AdeDataInfoPath => GetCurrentRewardAssetPath(true);
    string AdsDataPath => GetCurrentRewardAssetPath(false);
    string ContentAssetTypeName => TryGetConfigurationPlatform(out var platform) && platform == JczwPlatform.Douyin ? nameof(TTDataInfo) : nameof(AdeDataInfo);
    string AdsAssetTypeName => TryGetConfigurationPlatform(out var platform) && platform == JczwPlatform.Douyin ? nameof(TTAdsData) : nameof(AdsData);
    bool CanEditProjectSettings => !EditorApplication.isPlayingOrWillChangePlaymode
        && !EditorApplication.isCompiling && !EditorApplication.isUpdating;
    const string EntryScriptPath = AdeFrameworkEditorPaths.Root + "/Runtime/Core/Entry/Entry.cs";
    const string ADManagerScriptPath = AdeFrameworkEditorPaths.Root + "/Runtime/SDK/ADManager.cs";
    const string ResourceFolderPath = AdeFrameworkEditorPaths.ScriptableObjects;
    const string DebugSymbol = "Ade_Debug";

    static readonly string[] KnownPlatformSymbols =
    {
        "Ade_TT",
        "Ade_WX",
        "Ade_KS",
        "Ade_BiliBili",
        "Ade_Bilibili",
        "UNITY_EDITOR",
    };

    readonly PlatformPreset[] presets =
    {
        new PlatformPreset("编辑器/无平台宏", string.Empty, "清理平台宏，保留其他自定义宏"),
        new PlatformPreset("抖音", "Ade_TT", "启用抖音小游戏宏"),
        new PlatformPreset("微信", "Ade_WX", "启用微信小游戏宏"),
        new PlatformPreset("快手", "Ade_KS", "启用快手小游戏宏"),
        new PlatformPreset("哔哩哔哩", "Ade_BiliBili", "启用哔哩哔哩小游戏宏"),
    };

    Vector2 scrollPosition;
    BuildTargetGroup cachedCustomGroup = BuildTargetGroup.Unknown;
    string cachedDefineString = string.Empty;
    bool customSymbolsDirty;
    bool rewardConfigDirty;
    string rewardConfigContext;
    [SerializeField] int configurationPlatformMode;
    int clientVersionDraft;
    string feedRepeatContentDraft = string.Empty;
    string adPlatformIdDraft = string.Empty;
    readonly List<string> feedContentDrafts = new();
    string loadedContentSnapshot;
    string loadedAdsSnapshot;
    string rewardConfigNotice;
    readonly Dictionary<string, Texture2D> templateThumbnailCache = new();
    readonly List<Texture2D> ownedEditorTextures = new();
    int selectedPlatformPresetIndex;
    string rewardShareIdDraft = string.Empty;
    readonly AdItemDraft interstitialAdDraft = new();
    readonly AdItemDraft bannerAdDraft = new();
    readonly List<string> subscribeTemplateDrafts = new();
    readonly List<AdItemDraft> rewardAdDrafts = new();
    readonly List<GridAdDraft> gridAdDrafts = new();
    readonly List<string> editableCustomSymbols = new();
    ReorderableList customSymbolList;
    ReorderableList subscribeTemplateList;
    ReorderableList feedContentList;
    ReorderableList rewardAdList;
    ReorderableList gridAdList;
    GUIStyle sectionTitleStyle;
    GUIStyle sectionNoteStyle;
    GUIStyle summaryLabelStyle;
    GUIStyle summaryValueStyle;
    GUIStyle pathLabelStyle;
    GUIStyle templateCardStyle;
    GUIStyle templateCardSelectedStyle;
    GUIStyle templateButtonStyle;
    GUIStyle templateNameSelectedStyle;
    GUIStyle templateNameStyle;

    [MenuItem("Ade_Tools/Ade 控制台")]
    public static void OpenWindow()
    {
        GetWindow<AdeConsoleWindow>("Ade 控制台");
    }

    void OnEnable()
    {
        minSize = new Vector2(600f, 520f);
        Undo.undoRedoPerformed += OnConsoleUndoRedo;
        EditorApplication.projectChanged += Repaint;
        EnsureEditorStateInitialized();
    }

    void OnDisable()
    {
        Undo.undoRedoPerformed -= OnConsoleUndoRedo;
        EditorApplication.projectChanged -= Repaint;
        foreach (var texture in ownedEditorTextures)
            if (texture != null) DestroyImmediate(texture);
        ownedEditorTextures.Clear();
        templateThumbnailCache.Clear();
    }

    void OnConsoleUndoRedo()
    {
        ClearGameConfigFeedback();
        if (!rewardConfigDirty) LoadRewardConfigDrafts();
        Repaint();
    }

    void EnsureEditorStateInitialized()
    {
        if (customSymbolList != null && subscribeTemplateList != null && feedContentList != null && rewardAdList != null && gridAdList != null)
        {
            return;
        }

        customSymbolList = new ReorderableList(editableCustomSymbols, typeof(string), true, true, true, true);
        customSymbolList.drawHeaderCallback = rect =>
        {
            EditorGUI.LabelField(rect, "Scripting Define Symbols");
        };
        customSymbolList.drawElementCallback = (rect, index, isActive, isFocused) =>
        {
            rect.y += 1;
            rect.height = EditorGUIUtility.singleLineHeight;

            if (index < 0 || index >= editableCustomSymbols.Count)
            {
                return;
            }

            rect.x += 6f;
            rect.width -= 6f;
            string updatedSymbol = EditorGUI.TextField(rect, editableCustomSymbols[index]);
            if (updatedSymbol != editableCustomSymbols[index])
            {
                editableCustomSymbols[index] = updatedSymbol;
                customSymbolsDirty = true;
            }
        };
        customSymbolList.onAddCallback = _ =>
        {
            editableCustomSymbols.Add(string.Empty);
            customSymbolsDirty = true;
        };
        customSymbolList.onRemoveCallback = list =>
        {
            if (list.index < 0 || list.index >= editableCustomSymbols.Count)
            {
                return;
            }

            editableCustomSymbols.RemoveAt(list.index);
            customSymbolsDirty = true;

            if (editableCustomSymbols.Count == 0)
            {
                list.index = -1;
            }
            else
            {
                list.index = Mathf.Clamp(list.index - 1, 0, editableCustomSymbols.Count - 1);
            }
        };
        customSymbolList.footerHeight = 22f;
        customSymbolList.elementHeight = EditorGUIUtility.singleLineHeight + 6f;

        subscribeTemplateList = CreateStringListEditor(subscribeTemplateDrafts, "订阅模板");
        feedContentList = CreateStringListEditor(feedContentDrafts, "推荐流内容 ID");
        rewardAdList = CreateAdItemListEditor(rewardAdDrafts, "激励参数");
        gridAdList = CreateGridAdListEditor(gridAdDrafts, "格子广告参数");
        LoadRewardConfigDrafts();
    }

    void OnGUI()
    {
        EnsureEditorStateInitialized();
        BuildStyles();
        BuildTargetGroup group = GetConsoleBuildTargetGroup();
        List<string> symbols = GetSymbols(group);
        EnsureRewardConfigContext();
        bool beganScrollView = false;
        float previousLabelWidth = EditorGUIUtility.labelWidth;
        EditorGUIUtility.labelWidth = 175f;

        try
        {
            scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);
            beganScrollView = true;

            DrawHeader(group, symbols);
            EditorGUILayout.Space(12);

            DrawQuadrantLayout(group, symbols);
        }
        catch (ExitGUIException)
        {
            throw;
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
        }
        finally
        {
            EditorGUIUtility.labelWidth = previousLabelWidth;
            if (beganScrollView)
            {
                EditorGUILayout.EndScrollView();
            }
        }
    }

    void DrawHeader(BuildTargetGroup group, List<string> symbols)
    {
        BeginSectionCard("Ade 控制台", string.Empty);
        DrawSummaryRow("当前平台组", group.ToString());
        DrawSummaryRow("已应用平台宏", GetCurrentPlatformSymbol(symbols));
        int nextMode = EditorGUILayout.Popup("编辑配置平台", configurationPlatformMode,
            new[] { "跟随已应用平台宏", "抖音 TT", "微信 WX" });
        if (nextMode != configurationPlatformMode)
        {
            configurationPlatformMode = nextMode;
            EnsureRewardConfigContext();
        }
        DrawSummaryRow("当前配置平台", TryGetConfigurationPlatform(out var platform)
            ? platform == JczwPlatform.Douyin ? "抖音 TT" : "微信 WX"
            : "此构建平台暂未接入游戏 SO，请选择抖音或微信配置");
        EditorGUILayout.LabelField("编辑配置平台只决定本窗口显示的 SO；发布平台请在下方应用宏预设。", sectionNoteStyle);
        if (rewardConfigDirty)
            EditorGUILayout.HelpBox("内容与广告有未应用的修改，请在下方应用或还原参数。", MessageType.Info);
        if (!string.IsNullOrEmpty(rewardConfigNotice))
            EditorGUILayout.HelpBox(rewardConfigNotice, MessageType.Info);
        if (!CanEditProjectSettings)
            EditorGUILayout.HelpBox("运行、编译或导入期间配置只读；完成后可继续编辑。", MessageType.Info);
        EndSectionCard();
    }

    BuildTargetGroup GetConsoleBuildTargetGroup()
    {
        var group = EditorUserBuildSettings.selectedBuildTargetGroup;
        return group == BuildTargetGroup.Unknown
            ? BuildPipeline.GetBuildTargetGroup(EditorUserBuildSettings.activeBuildTarget) : group;
    }

    bool TryGetConfigurationPlatform(out JczwPlatform platform)
    {
        platform = JczwPlatform.Douyin;
        if (configurationPlatformMode == 1) return true;
        if (configurationPlatformMode == 2) { platform = JczwPlatform.Wechat; return true; }
        return TryResolveBuildConfigurationPlatform(GetSymbols(GetConsoleBuildTargetGroup()), out platform);
    }

    static bool TryResolveBuildConfigurationPlatform(IEnumerable<string> symbols, out JczwPlatform platform)
    {
        platform = JczwPlatform.Douyin;
        var platforms = symbols.Where(item => KnownPlatformSymbols.Contains(item) && item != "UNITY_EDITOR").ToList();
        if (platforms.Count == 0) return true; // Local editor preview follows the runtime's Douyin default.
        if (platforms.Count != 1) return false;
        if (platforms[0] == "Ade_WX") { platform = JczwPlatform.Wechat; return true; }
        return platforms[0] == "Ade_TT";
    }

    void DrawQuadrantLayout(BuildTargetGroup group, List<string> symbols)
    {
        DrawGameConfigSection();
        GUILayout.Space(10f);
        using (new EditorGUI.DisabledScope(!CanEditProjectSettings)) DrawDefineSection(group, symbols);

        if (symbols.Contains("Ade_TT"))
        {
            GUILayout.Space(10f);
            DrawFeedSceneTestSection();
        }

        GUILayout.Space(10f);

        if (position.width < 1100f)
        {
            DrawRewardConfigSection(group, symbols);
            GUILayout.Space(10f);
            using (new EditorGUI.DisabledScope(!CanEditProjectSettings)) DrawWebGLTemplateSection();
        }
        else using (new EditorGUILayout.HorizontalScope())
        {
            DrawQuadrantColumn(() => DrawRewardConfigSection(group, symbols));
            GUILayout.Space(10f);
            DrawQuadrantColumn(() =>
            {
                using (new EditorGUI.DisabledScope(!CanEditProjectSettings)) DrawWebGLTemplateSection();
            });
        }
    }

    void DrawQuadrantColumn(Action drawContent)
    {
        using (new EditorGUILayout.VerticalScope(GUILayout.Width(position.width * 0.5f - 18f)))
        {
            drawContent?.Invoke();
        }
    }

    void DrawDefineSection(BuildTargetGroup group, List<string> symbols)
    {
        SyncCustomSymbols(group, symbols);

        BeginSectionCard("宏定义", "平台预设、宏列表");
        EditorGUILayout.LabelField("先选预设，再补充自定义宏。", sectionNoteStyle);

        string[] presetLabels = GetPlatformPresetLabels();
        selectedPlatformPresetIndex = GetCurrentPresetIndex(editableCustomSymbols);
        using (new EditorGUILayout.HorizontalScope())
        {
            GUILayout.Label("平台预设", summaryLabelStyle, GUILayout.Width(90f));
            int nextPresetIndex = EditorGUILayout.Popup(selectedPlatformPresetIndex, presetLabels);
            if (nextPresetIndex != selectedPlatformPresetIndex)
            {
                selectedPlatformPresetIndex = nextPresetIndex;
                if (selectedPlatformPresetIndex < presets.Length)
                {
                    ApplyPlatformPresetToEditor(editableCustomSymbols, presets[selectedPlatformPresetIndex].Symbol);
                }
            }
        }
        string presetDescription = selectedPlatformPresetIndex < presets.Length
            ? presets[selectedPlatformPresetIndex].Description
            : "当前宏不是内置平台预设，可直接在下方列表继续编辑。";
        EditorGUILayout.LabelField(presetDescription, sectionNoteStyle);

        bool hasDebugSymbol = editableCustomSymbols.Contains(DebugSymbol);
        bool nextHasDebugSymbol = EditorGUILayout.ToggleLeft("启用 Ade_Debug", hasDebugSymbol);
        if (nextHasDebugSymbol != hasDebugSymbol)
        {
            SetManagedSymbol(DebugSymbol, nextHasDebugSymbol);
        }

        EditorGUILayout.Space(4f);
        customSymbolList.DoLayoutList();

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("复制宏", GUILayout.Height(24)))
            {
                EditorGUIUtility.systemCopyBuffer = BuildDefineString(GetSanitizedCustomSymbols(false));
                Debug.Log("AdeConsole: 已复制当前宏定义。");
            }

            if (GUILayout.Button("还原", GUILayout.Height(24)))
            {
                LoadCustomSymbols(group, symbols);
            }

            using (new EditorGUI.DisabledScope(!CanEditProjectSettings || !customSymbolsDirty))
            {
                if (GUILayout.Button("应用宏", GUILayout.Height(24))) SaveCustomSymbols(group);
            }
        }

        DrawSummaryRow("预览结果", BuildDefineString(GetSanitizedCustomSymbols(false)));
        EndSectionCard();
    }

    void DrawFeedSceneTestSection()
    {
        BeginSectionCard("推荐流测试", "仅 UNITY_EDITOR 生效");
        EditorGUILayout.LabelField("测试复访与测试直玩互斥，勾选后进入 Play 会按对应推荐流场景处理。", sectionNoteStyle);

        object currentMode = InvokeStaticMethodWithResult<object>("Ade_Framework.AdeSDK", "GetEditorFeedTestMode", null);
        string currentModeName = currentMode?.ToString() ?? "None";
        bool directPlayTestEnabled = currentModeName == "DirectPlay";
        bool acquisitionTestEnabled = currentModeName == "Acquisition";

        bool nextDirectPlayTestEnabled = EditorGUILayout.ToggleLeft("测试复访", directPlayTestEnabled);
        if (nextDirectPlayTestEnabled != directPlayTestEnabled)
        {
            string nextModeName = nextDirectPlayTestEnabled ? "DirectPlay" : "None";
            InvokeStaticMethod("Ade_Framework.AdeSDK", "SetEditorFeedTestMode", ParseEnumArgument("Ade_Framework.AdeSDK+EditorFeedTestMode", nextModeName));
            currentModeName = nextModeName;
            acquisitionTestEnabled = false;
        }

        acquisitionTestEnabled = currentModeName == "Acquisition";
        bool nextAcquisitionTestEnabled = EditorGUILayout.ToggleLeft("测试直玩", acquisitionTestEnabled);
        if (nextAcquisitionTestEnabled != acquisitionTestEnabled)
        {
            string nextModeName = nextAcquisitionTestEnabled ? "Acquisition" : "None";
            InvokeStaticMethod("Ade_Framework.AdeSDK", "SetEditorFeedTestMode", ParseEnumArgument("Ade_Framework.AdeSDK+EditorFeedTestMode", nextModeName));
        }

        EditorGUILayout.Space(4f);
        if (GUILayout.Button("清空推荐流测试", GUILayout.Height(24)))
        {
            InvokeStaticMethod("Ade_Framework.AdeSDK", "SetEditorFeedTestMode", ParseEnumArgument("Ade_Framework.AdeSDK+EditorFeedTestMode", "None"));
        }

        EndSectionCard();
    }

    void DrawAssetBlock(string label, string expectedPath, UnityEngine.Object fixedPathAsset, string otherAssetPath, Action createAction)
    {
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.LabelField(label, EditorStyles.miniBoldLabel);
            if (string.IsNullOrEmpty(expectedPath))
            {
                EditorGUILayout.HelpBox("当前游戏没有关联此配置，请在新游戏配置中指定对应平台的 SO。", MessageType.Warning);
                if (GUILayout.Button("打开新游戏配置")) AdeGameConfigWindow.OpenWindow();
                return;
            }
            EditorGUILayout.LabelField(expectedPath, pathLabelStyle);

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(true))
                {
                    EditorGUILayout.ObjectField(fixedPathAsset, typeof(UnityEngine.Object), false);
                }

                if (fixedPathAsset == null && GUILayout.Button("创建", GUILayout.Width(72f)))
                {
                    createAction?.Invoke();
                }
            }

            if (fixedPathAsset == null && !string.IsNullOrEmpty(otherAssetPath))
            {
                EditorGUILayout.HelpBox($"已找到同类型资源，但不在固定路径下:\n{otherAssetPath}", MessageType.Warning);
            }
            else if (fixedPathAsset == null)
            {
                EditorGUILayout.HelpBox("固定路径下未找到资源。", MessageType.Warning);
            }
        }
    }

    void DrawScriptPingButton(string label, string assetPath)
    {
        MonoScript script = AssetDatabase.LoadAssetAtPath<MonoScript>(assetPath);
        if (GUILayout.Button($"定位 {label}", GUILayout.Height(24)))
        {
            if (script == null)
            {
                Debug.LogWarning($"AdeConsole: 未找到脚本 {assetPath}");
                return;
            }

            EditorGUIUtility.PingObject(script);
            Selection.activeObject = script;
        }
    }

    void DrawRewardConfigSection(BuildTargetGroup group, List<string> symbols)
    {
        EnsureRewardConfigContext();
        BeginSectionCard("内容与广告参数", "修改后点击“应用参数”写入当前平台 SO");
        var game = AdeGameConfigEditorUtility.ActiveGame;
        if (!TryGetConfigurationPlatform(out var platform) || game == null)
        {
            EditorGUILayout.HelpBox(game == null ? "先选择或创建当前游戏配置。"
                : "当前构建平台未接入此配置，请在顶部选择抖音 TT 或微信 WX。", MessageType.Info);
            EndSectionCard();
            return;
        }
        var platformConfig = game.GetPlatform(platform);
        if (platformConfig == null || platformConfig.content == null || platformConfig.ads == null)
        {
            using (new EditorGUI.DisabledScope(!CanEditProjectSettings || rewardConfigDirty))
            {
                if (GUILayout.Button("创建并关联此平台缺失的内容 / 广告 SO", GUILayout.Height(28f)))
                {
                    AdeConsoleConfigAssets.CreateMissing(game, platform);
                    ClearGameConfigFeedback();
                    LoadRewardConfigDrafts();
                }
            }
        }

        using (new EditorGUI.DisabledScope(!CanEditProjectSettings))
        {

        UnityEngine.Object adeDataInfo = LoadRewardAsset(AdeDataInfoPath);
        DrawAssetBlock(
            ContentAssetTypeName,
            AdeDataInfoPath,
            adeDataInfo,
            null,
            CreateAdeDataInfoAsset);

        if (adeDataInfo != null)
        {
            DrawRewardAdeDataInfoEditor();
        }

        EditorGUILayout.Space(4f);

        UnityEngine.Object adsData = LoadRewardAsset(AdsDataPath);
        DrawAssetBlock(
            AdsAssetTypeName,
            AdsDataPath,
            adsData,
            null,
            CreateAdsDataAsset);

        if (adsData != null)
        {
            DrawRewardOnlyEditor();
        }

        EditorGUILayout.Space(6f);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("还原参数", GUILayout.Height(24)))
            {
                LoadRewardConfigDrafts();
            }

            using (new EditorGUI.DisabledScope(!rewardConfigDirty))
            {
                if (GUILayout.Button("应用参数", GUILayout.Height(24))) SaveRewardConfigDrafts();
            }
        }
        }

        EndSectionCard();
    }

    void DrawRewardAdeDataInfoEditor()
    {
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.LabelField("内容参数", EditorStyles.miniBoldLabel);
            int nextVersion = EditorGUILayout.IntField("客户端整数版本", clientVersionDraft);
            if (nextVersion != clientVersionDraft) { clientVersionDraft = nextVersion; rewardConfigDirty = true; }
            string newShareId = EditorGUILayout.TextField("分享ID", rewardShareIdDraft);
            if (newShareId != rewardShareIdDraft)
            {
                rewardShareIdDraft = newShareId;
                rewardConfigDirty = true;
            }

            subscribeTemplateList.DoLayoutList();
            if (TryGetConfigurationPlatform(out var platform) && platform == JczwPlatform.Douyin)
            {
                feedContentList.DoLayoutList();
                string nextRepeat = EditorGUILayout.TextField("推荐流复访 ID", feedRepeatContentDraft);
                if (nextRepeat != feedRepeatContentDraft) { feedRepeatContentDraft = nextRepeat; rewardConfigDirty = true; }
            }
        }
    }

    void DrawWebGLTemplateSection()
    {
        BeginSectionCard("WebGL Template", "模板切换");

        string currentTemplate = GetCurrentWebGLTemplate();
        List<WebGLTemplateDraft> templates = GetAvailableWebGLTemplates(currentTemplate);
        DrawUnityStyleTemplateSelector(templates, currentTemplate);
        EndSectionCard();
    }

    void DrawUnityStyleTemplateSelector(List<WebGLTemplateDraft> templates, string currentTemplate)
    {
        EditorGUILayout.LabelField("WebGL Template", EditorStyles.boldLabel);
        EditorGUILayout.Space(4f);

        float availableWidth = position.width < 1100f ? position.width - 50f : position.width * 0.5f - 40f;
        int columns = Mathf.Max(1, Mathf.FloorToInt(availableWidth / 110f));
        for (int i = 0; i < templates.Count; i += columns)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                for (int col = 0; col < columns && i + col < templates.Count; col++)
                {
                    DrawUnityTemplateCard(templates[i + col], currentTemplate);
                    if (col < columns - 1)
                    {
                        GUILayout.Space(10f);
                    }
                }
            }

            if (i + columns < templates.Count)
            {
                GUILayout.Space(4f);
            }
        }
    }

    void DrawUnityTemplateCard(WebGLTemplateDraft template, string currentTemplate)
    {
        bool isSelected = string.Equals(template.Value, currentTemplate, StringComparison.Ordinal);
        GUIStyle cardStyle = isSelected ? templateCardSelectedStyle : templateCardStyle;

        using (new EditorGUILayout.VerticalScope(GUILayout.Width(100f)))
        {
            Rect cardRect = GUILayoutUtility.GetRect(100f, 84f, GUILayout.Width(100f), GUILayout.Height(84f));
            GUI.Box(cardRect, GUIContent.none, cardStyle);

            Rect previewRect = new Rect(cardRect.x + 8f, cardRect.y + 8f, cardRect.width - 16f, 54f);
            Texture thumbnail = template.Thumbnail ?? EditorGUIUtility.IconContent("BuildSettings.Web.Small")?.image;
            if (thumbnail != null)
            {
                GUI.DrawTexture(previewRect, thumbnail, ScaleMode.ScaleToFit);
            }
            else
            {
                EditorGUI.DrawRect(previewRect, new Color(0.18f, 0.18f, 0.18f));
            }

            if (GUI.Button(cardRect, GUIContent.none, GUIStyle.none) && !isSelected)
            {
                SetCurrentWebGLTemplate(template.Value);
            }

            Rect labelRect = new Rect(cardRect.x + 4f, cardRect.y + 64f, cardRect.width - 8f, 16f);
            GUI.Label(labelRect, template.DisplayName, isSelected ? templateNameSelectedStyle : templateNameStyle);
        }
    }

    List<WebGLTemplateDraft> GetAvailableWebGLTemplates(string currentTemplate)
    {
        List<WebGLTemplateDraft> templates = new List<WebGLTemplateDraft>
        {
            new WebGLTemplateDraft("APPLICATION:Default", "Default", LoadTemplateThumbnail("APPLICATION:Default")),
            new WebGLTemplateDraft("APPLICATION:Minimal", "Minimal", LoadTemplateThumbnail("APPLICATION:Minimal")),
        };

        if (!string.IsNullOrWhiteSpace(currentTemplate) && templates.All(item => item.Value != currentTemplate))
        {
            templates.Insert(0, new WebGLTemplateDraft(currentTemplate, GetTemplateDisplayName(currentTemplate), LoadTemplateThumbnail(currentTemplate)));
        }

        string projectTemplateRoot = System.IO.Path.Combine(Application.dataPath, "WebGLTemplates");
        if (System.IO.Directory.Exists(projectTemplateRoot))
        {
            foreach (string directory in System.IO.Directory.GetDirectories(projectTemplateRoot))
            {
                string folderName = System.IO.Path.GetFileName(directory);
                string templateValue = $"PROJECT:{folderName}";
                if (templates.Any(item => item.Value == templateValue))
                {
                    continue;
                }

                templates.Add(new WebGLTemplateDraft(templateValue, folderName, LoadTemplateThumbnail(templateValue)));
            }
        }

        return templates;
    }

    void DrawAdeDataInfoEditor(UnityEngine.Object adeDataInfo)
    {
        EnsureListField(adeDataInfo, "SubscribeTmplIds");

        SerializedObject serializedObject = new SerializedObject(adeDataInfo);
        serializedObject.Update();

        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.LabelField("内容配置", EditorStyles.miniBoldLabel);
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(serializedObject.FindProperty("ShareId"), new GUIContent("ShareId"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("SubscribeTmplIds"), new GUIContent("订阅模板"), true);
            if (EditorGUI.EndChangeCheck())
            {
                SaveSerializedChanges(serializedObject, adeDataInfo);
            }
        }
    }

    void DrawAdsDataEditor(UnityEngine.Object adsData)
    {
        EnsureAdsDataStructure(adsData);

        SerializedObject serializedObject = new SerializedObject(adsData);
        serializedObject.Update();
        SerializedProperty adDataProperty = serializedObject.FindProperty("AdData");

        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.LabelField("广告配置", EditorStyles.miniBoldLabel);
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(adDataProperty.FindPropertyRelative("InterstitialID"), new GUIContent("插屏广告"), true);
            EditorGUILayout.PropertyField(adDataProperty.FindPropertyRelative("BannerID"), new GUIContent("Banner 广告"), true);
            EditorGUILayout.PropertyField(adDataProperty.FindPropertyRelative("RewardID"), new GUIContent("激励广告"), true);
            EditorGUILayout.PropertyField(adDataProperty.FindPropertyRelative("GridAdList"), new GUIContent("格子广告"), true);
            if (EditorGUI.EndChangeCheck())
            {
                SaveSerializedChanges(serializedObject, adsData);
            }
        }
    }

    void DrawRewardOnlyEditor()
    {
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.LabelField("广告参数", EditorStyles.miniBoldLabel);
            string nextPlatformId = EditorGUILayout.TextField("广告平台 ID（可选）", adPlatformIdDraft);
            if (nextPlatformId != adPlatformIdDraft) { adPlatformIdDraft = nextPlatformId; rewardConfigDirty = true; }
            DrawAdItemDraftFields("插屏参数", interstitialAdDraft);
            DrawAdItemDraftFields("Banner 参数", bannerAdDraft);
            rewardAdList.DoLayoutList();
            gridAdList.DoLayoutList();
        }
    }

    void DrawAdItemDraftFields(string title, AdItemDraft draft)
    {
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.LabelField(title, EditorStyles.miniBoldLabel);
            string newName = EditorGUILayout.TextField("名称", draft.Name);
            if (newName != draft.Name)
            {
                draft.Name = newName;
                rewardConfigDirty = true;
            }

            string newId = EditorGUILayout.TextField("ID", draft.Id);
            if (newId != draft.Id)
            {
                draft.Id = newId;
                rewardConfigDirty = true;
            }
        }
    }

    void BuildStyles()
    {
        if (sectionTitleStyle != null)
        {
            return;
        }

        sectionTitleStyle = new GUIStyle(EditorStyles.boldLabel)
        {
            fontSize = 12,
        };

        sectionNoteStyle = new GUIStyle(EditorStyles.miniLabel)
        {
            wordWrap = true,
        };

        summaryLabelStyle = new GUIStyle(EditorStyles.miniBoldLabel)
        {
            alignment = TextAnchor.MiddleLeft,
        };

        summaryValueStyle = new GUIStyle(EditorStyles.label)
        {
            wordWrap = true,
        };

        pathLabelStyle = new GUIStyle(EditorStyles.miniLabel)
        {
            wordWrap = true,
            richText = false,
        };

        templateCardStyle = new GUIStyle(EditorStyles.helpBox)
        {
            padding = new RectOffset(8, 8, 8, 8),
            margin = new RectOffset(0, 0, 0, 0),
        };

        templateCardSelectedStyle = new GUIStyle(templateCardStyle);
        templateCardSelectedStyle.normal.background = MakeSolidTexture(new Color(0.16f, 0.39f, 0.87f, 0.85f));

        templateButtonStyle = new GUIStyle(EditorStyles.miniButton)
        {
            alignment = TextAnchor.MiddleCenter,
        };

        templateNameStyle = new GUIStyle(EditorStyles.miniLabel)
        {
            alignment = TextAnchor.MiddleCenter,
        };

        templateNameSelectedStyle = new GUIStyle(EditorStyles.whiteMiniLabel)
        {
            alignment = TextAnchor.MiddleCenter,
            fontStyle = FontStyle.Bold,
        };
    }

    void BeginSectionCard(string title, string subtitle)
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField(title, sectionTitleStyle);
        if (!string.IsNullOrEmpty(subtitle))
        {
            EditorGUILayout.LabelField(subtitle, sectionNoteStyle);
        }
        EditorGUILayout.Space(2f);
    }

    void EndSectionCard()
    {
        EditorGUILayout.EndVertical();
    }

    void DrawSummaryRow(string label, string value)
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            GUILayout.Label(label, summaryLabelStyle, GUILayout.Width(90f));
            EditorGUILayout.LabelField(string.IsNullOrEmpty(value) ? "无" : value, summaryValueStyle);
        }
    }

    bool DrawInnerFoldout(bool expanded, string label)
    {
        Rect rect = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight + 2f);
        expanded = EditorGUI.Foldout(rect, expanded, label, true, EditorStyles.foldoutHeader);
        return expanded;
    }

    void SaveSerializedChanges(SerializedObject serializedObject, UnityEngine.Object asset)
    {
        if (!serializedObject.ApplyModifiedProperties())
        {
            return;
        }

        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(AssetDatabase.GetAssetPath(asset));
        serializedObject.UpdateIfRequiredOrScript();
    }

    Texture2D MakeSolidTexture(Color color)
    {
        Texture2D texture = new Texture2D(1, 1);
        texture.hideFlags = HideFlags.HideAndDontSave;
        texture.SetPixel(0, 0, color);
        texture.Apply();
        ownedEditorTextures.Add(texture);
        return texture;
    }

    ReorderableList CreateStringListEditor(List<string> list, string header)
    {
        var reorderableList = new ReorderableList(list, typeof(string), true, true, true, true);
        reorderableList.drawHeaderCallback = rect => EditorGUI.LabelField(rect, header);
        reorderableList.drawElementCallback = (rect, index, isActive, isFocused) =>
        {
            rect.y += 1f;
            rect.height = EditorGUIUtility.singleLineHeight;
            string updatedValue = EditorGUI.TextField(rect, list[index] ?? string.Empty);
            if (updatedValue != list[index])
            {
                list[index] = updatedValue;
                rewardConfigDirty = true;
            }
        };
        reorderableList.onAddCallback = _ =>
        {
            list.Add(string.Empty);
            rewardConfigDirty = true;
        };
        reorderableList.onRemoveCallback = reorderable =>
        {
            if (reorderable.index < 0 || reorderable.index >= list.Count)
            {
                return;
            }

            list.RemoveAt(reorderable.index);
            rewardConfigDirty = true;
        };
        reorderableList.elementHeight = EditorGUIUtility.singleLineHeight + 4f;
        reorderableList.footerHeight = 22f;
        reorderableList.onReorderCallback = _ => rewardConfigDirty = true;
        return reorderableList;
    }

    ReorderableList CreateAdItemListEditor(List<AdItemDraft> list, string header)
    {
        var reorderableList = new ReorderableList(list, typeof(AdItemDraft), true, true, true, true);
        reorderableList.drawHeaderCallback = rect => EditorGUI.LabelField(rect, header);
        reorderableList.drawElementCallback = (rect, index, isActive, isFocused) =>
        {
            if (index < 0 || index >= list.Count)
            {
                return;
            }

            AdItemDraft item = list[index];
            Rect nameRect = new Rect(rect.x, rect.y + 2f, rect.width, EditorGUIUtility.singleLineHeight);
            Rect idRect = new Rect(rect.x, rect.y + EditorGUIUtility.singleLineHeight + 6f, rect.width, EditorGUIUtility.singleLineHeight);

            string newName = EditorGUI.TextField(nameRect, "名称", item.Name);
            if (newName != item.Name)
            {
                item.Name = newName;
                rewardConfigDirty = true;
            }

            string newId = EditorGUI.TextField(idRect, "ID", item.Id);
            if (newId != item.Id)
            {
                item.Id = newId;
                rewardConfigDirty = true;
            }
        };
        reorderableList.onAddCallback = _ =>
        {
            list.Add(new AdItemDraft { Name = "激励", Id = string.Empty });
            rewardConfigDirty = true;
        };
        reorderableList.onRemoveCallback = reorderable =>
        {
            if (reorderable.index < 0 || reorderable.index >= list.Count)
            {
                return;
            }

            list.RemoveAt(reorderable.index);
            rewardConfigDirty = true;
        };
        reorderableList.elementHeight = EditorGUIUtility.singleLineHeight * 2f + 10f;
        reorderableList.footerHeight = 22f;
        reorderableList.onReorderCallback = _ => rewardConfigDirty = true;
        return reorderableList;
    }

    ReorderableList CreateGridAdListEditor(List<GridAdDraft> list, string header)
    {
        var reorderableList = new ReorderableList(list, typeof(GridAdDraft), true, true, true, true);
        reorderableList.drawHeaderCallback = rect => EditorGUI.LabelField(rect, header);
        reorderableList.drawElementCallback = (rect, index, isActive, isFocused) =>
        {
            if (index < 0 || index >= list.Count)
            {
                return;
            }

            GridAdDraft item = list[index];
            float lineHeight = EditorGUIUtility.singleLineHeight;
            float lineSpacing = 4f;
            Rect nameIdRect = new Rect(rect.x, rect.y + 2f, rect.width, lineHeight);
            Rect typeRect = new Rect(rect.x, nameIdRect.yMax + lineSpacing, rect.width, lineHeight);
            Rect idRect = new Rect(rect.x, typeRect.yMax + lineSpacing, rect.width, lineHeight);
            Rect anchorRect = new Rect(rect.x, idRect.yMax + lineSpacing, rect.width, lineHeight);
            Rect positionRect = new Rect(rect.x, anchorRect.yMax + lineSpacing, rect.width, lineHeight);

            string newNameId = EditorGUI.TextField(nameIdRect, "名称ID", item.NameId);
            if (newNameId != item.NameId)
            {
                item.NameId = newNameId;
                rewardConfigDirty = true;
            }

            GridAdType newType = (GridAdType)EditorGUI.EnumPopup(typeRect, "格子类型", item.Type);
            if (newType != item.Type)
            {
                item.Type = newType;
                rewardConfigDirty = true;
            }

            string newId = EditorGUI.TextField(idRect, "格子广告ID", item.AdUnitId);
            if (newId != item.AdUnitId)
            {
                item.AdUnitId = newId;
                rewardConfigDirty = true;
            }

            GridAnchorType newAnchor = (GridAnchorType)EditorGUI.EnumPopup(anchorRect, "格子锚点", item.Anchor);
            if (newAnchor != item.Anchor)
            {
                item.Anchor = newAnchor;
                rewardConfigDirty = true;
            }

            Vector2 newPosition = EditorGUI.Vector2Field(positionRect, "相对位置", item.Position);
            if (newPosition != item.Position)
            {
                item.Position = newPosition;
                rewardConfigDirty = true;
            }
        };
        reorderableList.onAddCallback = _ =>
        {
            list.Add(new GridAdDraft
            {
                NameId = string.Empty,
                Type = GridAdType.Horizontal,
                Anchor = GridAnchorType.Bottom,
                Position = Vector2.zero,
                AdUnitId = string.Empty
            });
            rewardConfigDirty = true;
        };
        reorderableList.onRemoveCallback = reorderable =>
        {
            if (reorderable.index < 0 || reorderable.index >= list.Count)
            {
                return;
            }

            list.RemoveAt(reorderable.index);
            rewardConfigDirty = true;
        };
        reorderableList.elementHeight = EditorGUIUtility.singleLineHeight * 5f + 22f;
        reorderableList.footerHeight = 22f;
        reorderableList.onReorderCallback = _ => rewardConfigDirty = true;
        return reorderableList;
    }

    void SaveReflectedAssetChanges(UnityEngine.Object asset)
    {
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(asset);
    }

    void NormalizeAssetLists(UnityEngine.Object asset)
    {
        if (asset == null)
        {
            return;
        }

        if (asset is AdeDataInfo)
        {
            NormalizeStringListField(asset, "SubscribeTmplIds");
            return;
        }

        if (asset is AdsData)
        {
            NormalizeRewardArray(asset);
        }
    }

    void NormalizeStringListField(UnityEngine.Object asset, string fieldName)
    {
        var field = asset.GetType().GetField(fieldName);
        if (field == null)
        {
            return;
        }

        if (!(field.GetValue(asset) is List<string> values))
        {
            return;
        }

        if (EditorGUIUtility.editingTextField)
        {
            return;
        }

        List<string> normalized = values
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .Select(item => item.Trim())
            .Distinct()
            .ToList();

        if (normalized.Count == values.Count && normalized.SequenceEqual(values))
        {
            return;
        }

        field.SetValue(asset, normalized);
        EditorUtility.SetDirty(asset);
    }

    void NormalizeRewardArray(UnityEngine.Object adsData)
    {
        var adDataField = adsData.GetType().GetField("AdData");
        if (adDataField == null)
        {
            return;
        }

        object adDataValue = adDataField.GetValue(adsData);
        if (adDataValue == null)
        {
            return;
        }

        var rewardField = adDataValue.GetType().GetField("RewardID");
        if (rewardField == null)
        {
            return;
        }

        if (!(rewardField.GetValue(adDataValue) is Array rewardArray))
        {
            return;
        }

        if (EditorGUIUtility.editingTextField)
        {
            return;
        }

        Type adItemType = FindType("AdItemData");
        if (adItemType == null)
        {
            return;
        }

        var nameField = adItemType.GetField("name");
        var idField = adItemType.GetField("ID");
        if (nameField == null || idField == null)
        {
            return;
        }

        List<object> validItems = new List<object>();
        foreach (object item in rewardArray)
        {
            if (item == null)
            {
                continue;
            }

            string nameValue = (nameField.GetValue(item) as string)?.Trim();
            string idValue = (idField.GetValue(item) as string)?.Trim();

            if (string.IsNullOrWhiteSpace(nameValue) && string.IsNullOrWhiteSpace(idValue))
            {
                continue;
            }

            nameField.SetValue(item, nameValue ?? string.Empty);
            idField.SetValue(item, idValue ?? string.Empty);
            validItems.Add(item);
        }

        if (validItems.Count == rewardArray.Length)
        {
            return;
        }

        Array normalizedArray = Array.CreateInstance(adItemType, validItems.Count);
        for (int i = 0; i < validItems.Count; i++)
        {
            normalizedArray.SetValue(validItems[i], i);
        }

        rewardField.SetValue(adDataValue, normalizedArray);
        EditorUtility.SetDirty(adsData);
    }

    string GetStringFieldValue(object target, string fieldName)
    {
        return GetFieldValue(target, fieldName) as string ?? string.Empty;
    }

    object GetFieldValue(object target, string fieldName)
    {
        if (target == null)
        {
            return null;
        }

        var field = target.GetType().GetField(fieldName);
        return field?.GetValue(target);
    }

    void SetFieldValue(object target, string fieldName, object value)
    {
        if (target == null)
        {
            return;
        }

        var field = target.GetType().GetField(fieldName);
        field?.SetValue(target, value);
    }

    List<string> GetOrCreateStringListField(UnityEngine.Object asset, string fieldName)
    {
        var field = asset.GetType().GetField(fieldName);
        if (field == null)
        {
            return new List<string>();
        }

        if (field.GetValue(asset) is List<string> values)
        {
            return values;
        }

        values = new List<string>();
        field.SetValue(asset, values);
        return values;
    }

    List<object> GetRewardItems(object adDataValue)
    {
        List<object> items = new List<object>();
        if (adDataValue == null)
        {
            return items;
        }

        var rewardField = adDataValue.GetType().GetField("RewardID");
        if (rewardField == null)
        {
            return items;
        }

        if (!(rewardField.GetValue(adDataValue) is Array rewardArray))
        {
            return items;
        }

        foreach (object item in rewardArray)
        {
            items.Add(item);
        }

        return items;
    }

    List<object> GetGridAdItems(object adDataValue)
    {
        List<object> items = new List<object>();
        if (adDataValue == null)
        {
            return items;
        }

        var gridField = adDataValue.GetType().GetField("GridAdList");
        if (gridField == null)
        {
            return items;
        }

        if (!(gridField.GetValue(adDataValue) is IEnumerable gridItems))
        {
            return items;
        }

        foreach (object item in gridItems)
        {
            items.Add(item);
        }

        return items;
    }

    void SetRewardItems(object adDataValue, List<object> rewardItems)
    {
        if (adDataValue == null)
        {
            return;
        }

        var rewardField = adDataValue.GetType().GetField("RewardID");
        if (rewardField == null)
        {
            return;
        }

        Type adItemType = FindType("AdItemData");
        if (adItemType == null)
        {
            return;
        }

        Array rewardArray = Array.CreateInstance(adItemType, rewardItems.Count);
        for (int i = 0; i < rewardItems.Count; i++)
        {
            rewardArray.SetValue(rewardItems[i], i);
        }

        rewardField.SetValue(adDataValue, rewardArray);
    }

    object CreateAdItemData(string nameValue, string idValue)
    {
        Type adItemType = FindType("AdItemData");
        if (adItemType == null)
        {
            return null;
        }

        object instance = Activator.CreateInstance(adItemType);
        SetFieldValue(instance, "name", string.IsNullOrWhiteSpace(nameValue) ? string.Empty : nameValue.Trim());
        SetFieldValue(instance, "ID", string.IsNullOrWhiteSpace(idValue) ? string.Empty : idValue.Trim());
        return instance;
    }

    void ApplyPlatformPresetToEditor(List<string> symbols, string symbol)
    {
        List<string> newSymbols = symbols
            .Where(item => !KnownPlatformSymbols.Contains(item))
            .ToList();

        if (!string.IsNullOrEmpty(symbol))
        {
            newSymbols.Add(symbol);
        }

        editableCustomSymbols.Clear();
        editableCustomSymbols.AddRange(newSymbols.Distinct().OrderBy(item => item));
        customSymbolsDirty = true;
    }

    void SetManagedSymbol(string symbol, bool isEnabled)
    {
        if (isEnabled)
        {
            if (!editableCustomSymbols.Contains(symbol))
            {
                editableCustomSymbols.Add(symbol);
            }
        }
        else
        {
            editableCustomSymbols.RemoveAll(item => item == symbol);
        }

        editableCustomSymbols.Sort(StringComparer.Ordinal);
        customSymbolsDirty = true;
    }

    List<string> GetSymbols(BuildTargetGroup group)
    {
        string defineString = PlayerSettings.GetScriptingDefineSymbolsForGroup(group);
        return defineString
            .Split(';')
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .Distinct()
            .ToList();
    }

    string GetCurrentPlatformSymbol(List<string> symbols)
    {
        foreach (PlatformPreset preset in presets)
        {
            if (IsCurrentPreset(symbols, preset.Symbol))
            {
                return string.IsNullOrEmpty(preset.Symbol) ? preset.Label : preset.Symbol;
            }
        }

        string customSymbol = symbols.FirstOrDefault(item => item.StartsWith("Ade_") && item != DebugSymbol);
        return string.IsNullOrEmpty(customSymbol) ? "未识别" : customSymbol;
    }

    bool IsCurrentPreset(List<string> symbols, string symbol)
    {
        var platforms = symbols.Where(item => KnownPlatformSymbols.Contains(item) && item != "UNITY_EDITOR").ToList();
        if (platforms.Count > 1) return false;
        string currentSymbol = platforms.FirstOrDefault();

        if (string.IsNullOrEmpty(symbol))
        {
            return string.IsNullOrEmpty(currentSymbol);
        }

        return currentSymbol == symbol;
    }

    void SyncCustomSymbols(BuildTargetGroup group, List<string> symbols)
    {
        string defineString = BuildDefineString(symbols);
        if (cachedCustomGroup != group)
        {
            LoadCustomSymbols(group, symbols);
            return;
        }

        if (!customSymbolsDirty && cachedDefineString != defineString)
        {
            LoadCustomSymbols(group, symbols);
        }
    }

    void LoadCustomSymbols(BuildTargetGroup group, List<string> symbols)
    {
        cachedCustomGroup = group;
        cachedDefineString = BuildDefineString(symbols);
        editableCustomSymbols.Clear();
        editableCustomSymbols.AddRange(symbols.OrderBy(item => item));
        customSymbolsDirty = false;
    }

    void SaveCustomSymbols(BuildTargetGroup group)
    {
        if (!CanEditProjectSettings || !customSymbolsDirty)
        {
            return;
        }

        List<string> result = GetSanitizedCustomSymbols(true);
        if (result.Count(item => KnownPlatformSymbols.Contains(item) && item != "UNITY_EDITOR") > 1)
        {
            rewardConfigNotice = "只能启用一个平台宏，请先整理宏列表。";
            return;
        }
        if (rewardConfigDirty)
        {
            rewardConfigNotice = "内容与广告还有未应用的修改，请先应用或还原参数，再应用宏。";
            return;
        }

        string defineString = BuildDefineString(result);
        PlayerSettings.SetScriptingDefineSymbolsForGroup(group, defineString);
        LoadCustomSymbols(group, result);
        Debug.Log($"AdeConsole: 宏定义已保存，当前宏为 {defineString}");
        Repaint();
    }

    string GetCurrentWebGLTemplate()
    {
        return PlayerSettings.WebGL.template;
    }

    void SetCurrentWebGLTemplate(string templateValue)
    {
        if (!CanEditProjectSettings || string.IsNullOrWhiteSpace(templateValue)) return;
        PlayerSettings.WebGL.template = templateValue;
        Debug.Log($"AdeConsole: WebGL Template 已切换为 {GetTemplateDisplayName(templateValue)}");
    }

    string GetTemplateDisplayName(string templateValue)
    {
        int separatorIndex = templateValue.IndexOf(':');
        return separatorIndex >= 0 && separatorIndex < templateValue.Length - 1
            ? templateValue.Substring(separatorIndex + 1)
            : templateValue;
    }

    Texture2D LoadTemplateThumbnail(string templateValue)
    {
        if (templateThumbnailCache.TryGetValue(templateValue, out var cached)) return cached;
        string thumbnailPath = GetTemplateThumbnailPath(templateValue);
        if (string.IsNullOrWhiteSpace(thumbnailPath) || !System.IO.File.Exists(thumbnailPath))
        {
            templateThumbnailCache[templateValue] = null;
            return null;
        }

        byte[] bytes = System.IO.File.ReadAllBytes(thumbnailPath);
        Texture2D texture = new Texture2D(2, 2);
        texture.hideFlags = HideFlags.HideAndDontSave;
        texture.LoadImage(bytes);
        templateThumbnailCache[templateValue] = texture;
        ownedEditorTextures.Add(texture);
        return texture;
    }

    string GetTemplateThumbnailPath(string templateValue)
    {
        if (templateValue.StartsWith("APPLICATION:", StringComparison.Ordinal))
        {
            string templateName = GetTemplateDisplayName(templateValue);
            return System.IO.Path.Combine(EditorApplication.applicationContentsPath,
                "PlaybackEngines/WebGLSupport/BuildTools/WebGLTemplates", templateName, "thumbnail.png");
        }

        if (templateValue.StartsWith("PROJECT:", StringComparison.Ordinal))
        {
            string templateName = GetTemplateDisplayName(templateValue);
            return System.IO.Path.Combine(Application.dataPath, "WebGLTemplates", templateName, "thumbnail.png");
        }

        return null;
    }

    string GetCurrentRewardAssetPath(bool content)
    {
        var game = AdeGameConfigEditorUtility.ActiveGame;
        if (game == null || !TryGetConfigurationPlatform(out var editorPlatform)) return null;
        var platform = game.GetPlatform(editorPlatform);
        UnityEngine.Object asset = platform == null ? null : content ? platform.content : (UnityEngine.Object)platform.ads;
        return asset == null ? string.Empty : AssetDatabase.GetAssetPath(asset);
    }

    UnityEngine.Object LoadRewardAsset(string path)
    {
        return string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(path);
    }

    string GetRewardConfigContext()
    {
        var game = AdeGameConfigEditorUtility.ActiveGame;
        return (game == null ? 0 : game.GetInstanceID()) + "|"
            + (TryGetConfigurationPlatform(out var platform) ? platform.ToString() : "Unsupported")
            + "|" + AdeDataInfoPath + "|" + AdsDataPath;
    }

    void EnsureRewardConfigContext()
    {
        if (rewardConfigContext != GetRewardConfigContext())
        {
            bool discardedDraft = rewardConfigDirty;
            LoadRewardConfigDrafts();
            if (discardedDraft) rewardConfigNotice = "已切换游戏或配置平台，上一份未应用的参数草稿已清空。";
        }
        else if (!rewardConfigDirty && HaveRewardAssetsChanged()) LoadRewardConfigDrafts();
    }

    string GetRewardAssetSnapshot(string path)
    {
        var asset = LoadRewardAsset(path);
        return asset == null ? string.Empty : EditorJsonUtility.ToJson(asset);
    }

    bool HaveRewardAssetsChanged() => loadedContentSnapshot != GetRewardAssetSnapshot(AdeDataInfoPath)
        || loadedAdsSnapshot != GetRewardAssetSnapshot(AdsDataPath);

    void LoadRewardConfigDrafts()
    {
        rewardConfigContext = GetRewardConfigContext();
        rewardConfigNotice = null;
        clientVersionDraft = 1;
        feedRepeatContentDraft = string.Empty;
        adPlatformIdDraft = string.Empty;
        feedContentDrafts.Clear();
        rewardShareIdDraft = string.Empty;
        subscribeTemplateDrafts.Clear();
        rewardAdDrafts.Clear();
        gridAdDrafts.Clear();
        interstitialAdDraft.Name = interstitialAdDraft.Id = string.Empty;
        bannerAdDraft.Name = bannerAdDraft.Id = string.Empty;
        var adeDataInfo = LoadRewardAsset(AdeDataInfoPath) as AdeDataInfo;
        if (adeDataInfo != null)
        {
            clientVersionDraft = adeDataInfo.ClientVersionCode;
            rewardShareIdDraft = adeDataInfo.ShareId ?? string.Empty;
            feedRepeatContentDraft = adeDataInfo.FeedRepeatContentID ?? string.Empty;
            if (adeDataInfo.SubscribeTmplIds != null) subscribeTemplateDrafts.AddRange(adeDataInfo.SubscribeTmplIds);
            if (adeDataInfo.FeedContentIDs != null) feedContentDrafts.AddRange(adeDataInfo.FeedContentIDs);
        }

        var adsData = LoadRewardAsset(AdsDataPath) as AdsData;
        if (adsData != null && adsData.AdData != null)
        {
            object adDataValue = adsData.AdData;
            adPlatformIdDraft = adsData.AdData.ID ?? string.Empty;
            LoadAdItemDraft(interstitialAdDraft, GetFieldValue(adDataValue, "InterstitialID"));
            LoadAdItemDraft(bannerAdDraft, GetFieldValue(adDataValue, "BannerID"));

            rewardAdDrafts.Clear();
            foreach (object rewardItem in GetRewardItems(adDataValue))
            {
                AdItemDraft draft = new AdItemDraft();
                LoadAdItemDraft(draft, rewardItem);
                rewardAdDrafts.Add(draft);
            }

            gridAdDrafts.Clear();
            foreach (object gridItem in GetGridAdItems(adDataValue))
            {
                GridAdDraft draft = new GridAdDraft();
                LoadGridAdDraft(draft, gridItem);
                gridAdDrafts.Add(draft);
            }
        }

        rewardConfigDirty = false;
        loadedContentSnapshot = GetRewardAssetSnapshot(AdeDataInfoPath);
        loadedAdsSnapshot = GetRewardAssetSnapshot(AdsDataPath);
    }

    void SaveRewardConfigDrafts()
    {
        if (!CanEditProjectSettings || !rewardConfigDirty) return;
        if (rewardConfigContext != GetRewardConfigContext())
        {
            LoadRewardConfigDrafts();
            rewardConfigNotice = "当前游戏或配置平台已切换，请重新编辑后应用。";
            return;
        }
        if (!TryGetConfigurationPlatform(out var platform) || AdeGameConfigEditorUtility.ActiveGame == null) return;
        if (HaveRewardAssetsChanged())
        {
            rewardConfigNotice = "SO 已在其他窗口修改，当前草稿尚未保存。请点击“还原参数”加载最新值后再编辑。";
            return;
        }
        var subscriptions = NormalizeDraftStrings(subscribeTemplateDrafts);
        if (clientVersionDraft < 0 || subscriptions.Count > 3)
        {
            rewardConfigNotice = clientVersionDraft < 0 ? "客户端整数版本不能小于 0。" : "订阅模板最多填写 3 个，请减少后再应用。";
            return;
        }
        var adeDataInfo = LoadRewardAsset(AdeDataInfoPath) as AdeDataInfo;
        var adsData = LoadRewardAsset(AdsDataPath) as AdsData;
        var targets = new List<UnityEngine.Object>();
        if (adeDataInfo != null) targets.Add(adeDataInfo);
        if (adsData != null) targets.Add(adsData);
        if (targets.Count == 0) return;
        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("应用当前平台内容与广告参数");
        Undo.RecordObjects(targets.ToArray(), "应用当前平台内容与广告参数");
        if (adeDataInfo != null)
        {
            adeDataInfo.ClientVersionCode = clientVersionDraft;
            adeDataInfo.ShareId = (rewardShareIdDraft ?? string.Empty).Trim();
            adeDataInfo.SubscribeTmplIds = subscriptions;
            if (platform == JczwPlatform.Douyin)
            {
                adeDataInfo.FeedContentIDs = NormalizeDraftStrings(feedContentDrafts);
                adeDataInfo.FeedRepeatContentID = (feedRepeatContentDraft ?? string.Empty).Trim();
            }
            SaveReflectedAssetChanges(adeDataInfo);
        }

        if (adsData != null)
        {
            EnsureAdsDataStructure(adsData);
            adsData.AdData.ID = (adPlatformIdDraft ?? string.Empty).Trim();
            object adDataValue = GetFieldValue(adsData, "AdData");
            SaveAdItemDraft(interstitialAdDraft, GetFieldValue(adDataValue, "InterstitialID"));
            SaveAdItemDraft(bannerAdDraft, GetFieldValue(adDataValue, "BannerID"));
            SetRewardItemsFromDrafts(adDataValue, rewardAdDrafts);
            SetGridAdItemsFromDrafts(adDataValue, gridAdDrafts);
            SaveReflectedAssetChanges(adsData);
        }

        Undo.FlushUndoRecordObjects();
        Undo.CollapseUndoOperations(undoGroup);
        LoadRewardConfigDrafts();
        ClearGameConfigFeedback();
        rewardConfigNotice = "当前平台的内容与广告参数已保存。";
    }

    List<string> NormalizeDraftStrings(IEnumerable<string> values) => values
        .Where(item => !string.IsNullOrWhiteSpace(item)).Select(item => item.Trim()).Distinct().ToList();

    void LoadAdItemDraft(AdItemDraft draft, object item)
    {
        draft.Name = GetStringFieldValue(item, "name");
        draft.Id = GetStringFieldValue(item, "ID");
    }

    void SaveAdItemDraft(AdItemDraft draft, object item)
    {
        if (item == null)
        {
            return;
        }

        SetFieldValue(item, "name", (draft.Name ?? string.Empty).Trim());
        SetFieldValue(item, "ID", (draft.Id ?? string.Empty).Trim());
    }

    void LoadGridAdDraft(GridAdDraft draft, object item)
    {
        if (draft == null)
        {
            return;
        }

        if (item == null)
        {
            draft.NameId = string.Empty;
            draft.Type = GridAdType.Horizontal;
            draft.Anchor = GridAnchorType.Bottom;
            draft.Position = Vector2.zero;
            draft.AdUnitId = string.Empty;
            return;
        }

        draft.NameId = GetStringFieldValue(item, "NameId");

        object typeValue = GetFieldValue(item, "Type");
        draft.Type = typeValue is GridAdType type ? type : GridAdType.Horizontal;

        draft.AdUnitId = GetStringFieldValue(item, "AdUnitId");

        object anchorValue = GetFieldValue(item, "Anchor");
        draft.Anchor = anchorValue is GridAnchorType anchor ? anchor : GridAnchorType.Bottom;

        object positionValue = GetFieldValue(item, "Position");
        draft.Position = positionValue is Vector2 position ? position : Vector2.zero;
    }

    void SetRewardItemsFromDrafts(object adDataValue, List<AdItemDraft> drafts)
    {
        if (adDataValue == null)
        {
            return;
        }

        Type adItemType = FindType("AdItemData");
        if (adItemType == null)
        {
            return;
        }

        Array rewardArray = Array.CreateInstance(adItemType, drafts.Count);
        for (int i = 0; i < drafts.Count; i++)
        {
            object rewardItem = Activator.CreateInstance(adItemType);
            SetFieldValue(rewardItem, "name", (drafts[i].Name ?? string.Empty).Trim());
            SetFieldValue(rewardItem, "ID", (drafts[i].Id ?? string.Empty).Trim());
            rewardArray.SetValue(rewardItem, i);
        }

        var rewardField = adDataValue.GetType().GetField("RewardID");
        rewardField?.SetValue(adDataValue, rewardArray);
    }

    void SetGridAdItemsFromDrafts(object adDataValue, List<GridAdDraft> drafts)
    {
        if (adDataValue == null)
        {
            return;
        }

        var gridField = adDataValue.GetType().GetField("GridAdList");
        if (gridField == null)
        {
            return;
        }

        Type gridAdType = FindType("GridAdData");
        if (gridAdType == null)
        {
            return;
        }

        Type listType = typeof(List<>).MakeGenericType(gridAdType);
        IList gridList = Activator.CreateInstance(listType) as IList;
        if (gridList == null)
        {
            return;
        }

        foreach (GridAdDraft draft in drafts)
        {
            object gridItem = Activator.CreateInstance(gridAdType);
            SetFieldValue(gridItem, "NameId", draft.NameId ?? string.Empty);
            SetFieldValue(gridItem, "Type", draft.Type);
            SetFieldValue(gridItem, "AdUnitId", draft.AdUnitId ?? string.Empty);
            SetFieldValue(gridItem, "Anchor", draft.Anchor);
            SetFieldValue(gridItem, "Position", draft.Position);
            gridList.Add(gridItem);
        }

        gridField.SetValue(adDataValue, gridList);
    }

    int GetCurrentPresetIndex(List<string> symbols)
    {
        for (int i = 0; i < presets.Length; i++)
        {
            if (IsCurrentPreset(symbols, presets[i].Symbol))
            {
                return i;
            }
        }

        return presets.Length;
    }

    string[] GetPlatformPresetLabels()
    {
        List<string> labels = presets.Select(item => item.Label).ToList();
        labels.Add("自定义");
        return labels.ToArray();
    }

    List<string> GetSanitizedCustomSymbols(bool logWarnings)
    {
        List<string> sanitizedSymbols = editableCustomSymbols
            .Select(SanitizeSymbol)
            .Where(item => !string.IsNullOrEmpty(item))
            .Distinct()
            .OrderBy(item => item)
            .ToList();

        if (logWarnings && sanitizedSymbols.Count != editableCustomSymbols.Count(item => !string.IsNullOrWhiteSpace(item)))
        {
            Debug.LogWarning("AdeConsole: 已自动忽略空白或重复条目。");
        }

        return sanitizedSymbols;
    }

    string SanitizeSymbol(string symbol)
    {
        if (string.IsNullOrWhiteSpace(symbol))
        {
            return null;
        }

        string sanitized = symbol.Trim();
        if (sanitized.Contains(";"))
        {
            Debug.LogWarning($"AdeConsole: 宏 {sanitized} 包含非法字符 ';'，已忽略。");
            return null;
        }

        return sanitized;
    }

    string BuildDefineString(List<string> symbols)
    {
        return string.Join(";", symbols
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .Distinct()
            .OrderBy(item => item));
    }

    string FindOtherAssetPath(string typeName, string expectedPath)
    {
        if (string.IsNullOrEmpty(expectedPath)) return null;
        foreach (string guid in AssetDatabase.FindAssets($"t:{typeName}"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path != expectedPath)
            {
                return path;
            }
        }

        return null;
    }

    void CreateAdeDataInfoAsset()
    {
        if (string.IsNullOrEmpty(AdeDataInfoPath)) { AdeGameConfigWindow.OpenWindow(); return; }
        CreateScriptableAsset(ContentAssetTypeName, AdeDataInfoPath, asset =>
        {
            EnsureListField(asset, "SubscribeTmplIds");
        });
    }

    void CreateAdsDataAsset()
    {
        if (string.IsNullOrEmpty(AdsDataPath)) { AdeGameConfigWindow.OpenWindow(); return; }
        CreateScriptableAsset(AdsAssetTypeName, AdsDataPath, EnsureAdsDataStructure);
    }

    void EnsureResourceFolder()
    {
        AdeFrameworkEditorPaths.EnsureFolder(ResourceFolderPath);
    }

    void TriggerShareFromConsole()
    {
        if (InvokeSingletonMethod("Ade_Framework.AdeSDK", "OnShare", (Action)(() => Debug.Log("AdeConsole: 分享成功"))))
        {
            Debug.Log("AdeConsole: 已调用分享接口");
        }
        else
        {
            Debug.LogWarning("AdeConsole: 当前环境不可用分享接口");
        }
    }

    void TriggerSubscribeFromConsole()
    {
        if (InvokeSingletonMethod("Ade_Framework.AdeSDK", "OnRequestSubscribeMessage", (Action)(() => Debug.Log("AdeConsole: 订阅成功"))))
        {
            Debug.Log("AdeConsole: 已调用订阅接口");
        }
        else
        {
            Debug.LogWarning("AdeConsole: 当前环境不可用订阅接口");
        }
    }

    void TriggerRankListFromConsole()
    {
        if (!InvokeSingletonMethod("Ade_Framework.AdeSDK", "RefreshLeaderboard"))
        {
            Debug.LogWarning("AdeConsole: 当前环境不可用排行榜接口");
        }
    }

    bool InvokeSingletonMethod(string typeName, string methodName, params object[] args)
    {
        try
        {
            Type targetType = FindType(typeName);
            if (targetType == null)
            {
                Debug.LogWarning($"AdeConsole: 未找到类型 {typeName}");
                return false;
            }

            object instance = targetType.GetProperty("Instance")?.GetValue(null);
            if (instance == null)
            {
                Debug.LogWarning($"AdeConsole: 未获取到 {typeName}.Instance");
                return false;
            }

            object[] actualArgs = args ?? Array.Empty<object>();
            MethodInfo method = FindMatchingMethod(targetType.GetMethods(), methodName, actualArgs.Length);

            if (method == null)
            {
                Debug.LogWarning($"AdeConsole: 未找到方法 {typeName}.{methodName}");
                return false;
            }

            method.Invoke(instance, actualArgs);
            return true;
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"AdeConsole: 调用 {typeName}.{methodName} 失败\n{exception.Message}");
            return false;
        }
    }

    bool InvokeStaticMethod(string typeName, string methodName, params object[] args)
    {
        try
        {
            Type targetType = FindType(typeName);
            if (targetType == null)
            {
                Debug.LogWarning($"AdeConsole: 未找到类型 {typeName}");
                return false;
            }

            object[] actualArgs = args ?? Array.Empty<object>();
            MethodInfo method = FindMatchingMethod(
                targetType.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static),
                methodName,
                actualArgs.Length);

            if (method == null)
            {
                Debug.LogWarning($"AdeConsole: 未找到静态方法 {typeName}.{methodName}");
                return false;
            }

            method.Invoke(null, actualArgs);
            return true;
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"AdeConsole: 调用静态方法 {typeName}.{methodName} 失败\n{exception.Message}");
            return false;
        }
    }

    T InvokeStaticMethodWithResult<T>(string typeName, string methodName, T defaultValue, params object[] args)
    {
        try
        {
            Type targetType = FindType(typeName);
            if (targetType == null)
            {
                return defaultValue;
            }

            object[] actualArgs = args ?? Array.Empty<object>();
            MethodInfo method = FindMatchingMethod(
                targetType.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static),
                methodName,
                actualArgs.Length);

            if (method == null)
            {
                return defaultValue;
            }

            object result = method.Invoke(null, actualArgs);
            if (result is T typedResult)
            {
                return typedResult;
            }

            return defaultValue;
        }
        catch
        {
            return defaultValue;
        }
    }

    MethodInfo FindMatchingMethod(IEnumerable<MethodInfo> methods, string methodName, int argCount)
    {
        return methods.FirstOrDefault(candidate =>
            candidate.Name == methodName &&
            candidate.GetParameters().Length == argCount);
    }

    object ParseEnumArgument(string typeName, string enumName)
    {
        Type enumType = FindType(typeName);
        if (enumType == null || !enumType.IsEnum)
        {
            return null;
        }

        return Enum.Parse(enumType, enumName);
    }

    Type FindType(string typeName)
    {
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type type = assembly.GetType(typeName, false);
            if (type != null)
            {
                return type;
            }
        }

        return null;
    }

    void CreateScriptableAsset(string typeName, string assetPath, Action<UnityEngine.Object> initializeAction = null)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || string.IsNullOrEmpty(assetPath)) return;
        EnsureResourceFolder();

        Type assetType = FindType(typeName);
        if (assetType == null || !typeof(ScriptableObject).IsAssignableFrom(assetType))
        {
            Debug.LogWarning($"AdeConsole: 无法创建资源，未找到类型 {typeName}");
            return;
        }

        var asset = ScriptableObject.CreateInstance(assetType);
        initializeAction?.Invoke(asset);
        AssetDatabase.CreateAsset(asset, assetPath);
        AssetDatabase.SaveAssets();
        Selection.activeObject = asset;
        EditorGUIUtility.PingObject(asset);
    }

    void EnsureListField(UnityEngine.Object target, string fieldName)
    {
        var field = target.GetType().GetField(fieldName);
        if (field == null || field.GetValue(target) != null)
        {
            return;
        }

        field.SetValue(target, new List<string>());
        EditorUtility.SetDirty(target);
    }

    void EnsureAdsDataStructure(UnityEngine.Object adsData)
    {
        Type adsDataType = adsData.GetType();
        var adDataField = adsDataType.GetField("AdData");
        if (adDataField == null)
        {
            return;
        }

        Type adsPlatformDataType = FindType("AdsPlatformData");
        Type adItemDataType = FindType("AdItemData");
        Type gridAdDataType = FindType("GridAdData");
        if (adsPlatformDataType == null || adItemDataType == null)
        {
            return;
        }

        object adDataValue = adDataField.GetValue(adsData);
        if (adDataValue == null)
        {
            adDataValue = Activator.CreateInstance(adsPlatformDataType);
            adDataField.SetValue(adsData, adDataValue);
            EditorUtility.SetDirty(adsData);
        }

        EnsureNestedObjectField(adDataValue, "InterstitialID", adItemDataType, adsData);
        EnsureNestedObjectField(adDataValue, "BannerID", adItemDataType, adsData);

        var rewardField = adsPlatformDataType.GetField("RewardID");
        if (rewardField != null && rewardField.GetValue(adDataValue) == null)
        {
            rewardField.SetValue(adDataValue, Array.CreateInstance(adItemDataType, 0));
            EditorUtility.SetDirty(adsData);
        }

        var gridField = adsPlatformDataType.GetField("GridAdList");
        if (gridField != null && gridField.GetValue(adDataValue) == null && gridAdDataType != null)
        {
            Type listType = typeof(List<>).MakeGenericType(gridAdDataType);
            gridField.SetValue(adDataValue, Activator.CreateInstance(listType));
            EditorUtility.SetDirty(adsData);
        }
    }

    void EnsureNestedObjectField(object target, string fieldName, Type fieldType, UnityEngine.Object dirtyAsset)
    {
        var field = target.GetType().GetField(fieldName);
        if (field == null || field.GetValue(target) != null)
        {
            return;
        }

        field.SetValue(target, Activator.CreateInstance(fieldType));
        EditorUtility.SetDirty(dirtyAsset);
    }

    struct PlatformPreset
    {
        public string Label;
        public string Symbol;
        public string Description;

        public PlatformPreset(string label, string symbol, string description)
        {
            Label = label;
            Symbol = symbol;
            Description = description;
        }
    }

    class AdItemDraft
    {
        public string Name = string.Empty;
        public string Id = string.Empty;
    }

    class GridAdDraft
    {
        public string NameId = string.Empty;
        public GridAdType Type = GridAdType.Horizontal;
        public string AdUnitId = string.Empty;
        public GridAnchorType Anchor = GridAnchorType.Bottom;
        public Vector2 Position = Vector2.zero;
    }

    class WebGLTemplateDraft
    {
        public string Value;
        public string DisplayName;
        public Texture2D Thumbnail;

        public WebGLTemplateDraft(string value, string displayName, Texture2D thumbnail)
        {
            Value = value;
            DisplayName = displayName;
            Thumbnail = thumbnail;
        }
    }
}
