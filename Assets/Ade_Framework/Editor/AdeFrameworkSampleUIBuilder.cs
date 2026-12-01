using System;
using System.Collections.Generic;
using Ade_Framework.Integration;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Builds the editable UGUI sample prefab and connects it to the framework sample scene.</summary>
public static class AdeFrameworkSampleUIBuilder
{
    public const string PrefabPath = AdeFrameworkEditorPaths.SampleResources + "/AdeFrameworkSampleUI.prefab";
    public const string ScenePath = AdeFrameworkEditorPaths.Samples + "/AdeFrameworkSample.unity";
    const string FontPath = AdeFrameworkEditorPaths.Root + "/Art/Fonts/simhei.ttf";

    static readonly Color BackgroundColor = new Color32(9, 17, 31, 255);
    static readonly Color CardColor = new Color32(18, 32, 52, 255);
    static readonly Color PrimaryColor = new Color32(20, 105, 130, 255);
    static readonly Color SecondaryColor = new Color32(33, 53, 76, 255);
    static readonly Color TextColor = new Color32(232, 242, 251, 255);
    static readonly Color MutedColor = new Color32(159, 184, 207, 255);
    static readonly Color AccentColor = new Color32(67, 218, 226, 255);

    [MenuItem("Ade_Tools/框架维护/重建UGUI测试界面")]
    public static void Rebuild()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            throw new InvalidOperationException("请退出 Play 模式，并等待编译和资源导入完成后重建测试界面。");
        Font font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        if (font == null) throw new InvalidOperationException("未找到测试界面字体：" + FontPath);
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
            throw new InvalidOperationException("未找到框架测试场景：" + ScenePath);

        EnsureFolder(AdeFrameworkEditorPaths.SampleResources);
        Scene preview = EditorSceneManager.NewPreviewScene();
        GameObject prefab;
        try
        {
            GameObject root = BuildPrefabRoot(font, preview);
            prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool success);
            if (!success || prefab == null) throw new InvalidOperationException("保存 UGUI 测试界面预制体失败。");
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(preview);
        }

        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        if (!scene.IsValid() || !scene.isLoaded)
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        var bootstraps = FindInScene<AdeFrameworkSampleBootstrap>(scene);
        if (bootstraps.Count != 1)
            throw new InvalidOperationException("测试场景必须且只能保留一个 AdeFrameworkSampleBootstrap；当前数量：" + bootstraps.Count);

        foreach (AdeFrameworkSampleView previous in FindInScene<AdeFrameworkSampleView>(scene))
        {
            if (previous == null) continue;
            // Preserve the bootstrap and any unrelated scene roots if an old view was attached there manually.
            if (previous.GetComponent<AdeFrameworkSampleBootstrap>() != null)
                UnityEngine.Object.DestroyImmediate(previous);
            else
                UnityEngine.Object.DestroyImmediate(previous.gameObject);
        }

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        instance.name = "AdeFrameworkSampleUI";
        var bootstrap = bootstraps[0];
        using (var serialized = new SerializedObject(bootstrap))
        {
            serialized.Update();
            AssignReference(serialized, "sampleView", instance.GetComponent<AdeFrameworkSampleView>());
            var originalEntries = serialized.FindProperty("showOriginalEntryPrefab");
            if (originalEntries == null) throw new InvalidOperationException("样例入口缺少 showOriginalEntryPrefab 字段。");
            originalEntries.boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
        if (PrefabUtility.IsPartOfPrefabInstance(bootstrap))
            PrefabUtility.RecordPrefabInstancePropertyModifications(bootstrap);

        if (FindInScene<EventSystem>(scene).Count == 0)
        {
            var eventSystem = new GameObject("AdeSampleEventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            SceneManager.MoveGameObjectToScene(eventSystem, scene);
        }
        EditorUtility.SetDirty(bootstrap);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException("保存框架测试场景失败。");
        SceneManager.SetActiveScene(scene);
        Selection.activeGameObject = instance;
        Debug.Log("已重建 UGUI 测试界面并更新样例场景：" + PrefabPath);
    }

    static GameObject BuildPrefabRoot(Font font, Scene scene)
    {
        RectTransform root = CreateRect("AdeFrameworkSampleUI", null);
        SceneManager.MoveGameObjectToScene(root.gameObject, scene);
        root.sizeDelta = new Vector2(1080f, 1920f);
        var canvas = root.gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20000;
        var scaler = root.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        root.gameObject.AddComponent<GraphicRaycaster>();
        var view = root.gameObject.AddComponent<AdeFrameworkSampleView>();

        RectTransform backdrop = CreateImage("Backdrop", root, BackgroundColor);
        Stretch(backdrop);
        RectTransform safeArea = CreateRect("SafeArea", root);
        Stretch(safeArea);
        RectTransform expanded = CreateRect("ExpandedRoot", safeArea);
        Stretch(expanded);
        VerticalLayoutGroup expandedLayout = AddVerticalLayout(expanded, 20f, 32);
        expandedLayout.childAlignment = TextAnchor.UpperCenter;

        RectTransform header = CreateRect("Header", expanded);
        SetLayout(header, 128f);
        var headerLayout = header.gameObject.AddComponent<HorizontalLayoutGroup>();
        headerLayout.spacing = 24f;
        headerLayout.childAlignment = TextAnchor.MiddleCenter;
        headerLayout.childControlWidth = true;
        headerLayout.childControlHeight = true;
        headerLayout.childForceExpandWidth = false;
        headerLayout.childForceExpandHeight = false;
        RectTransform heading = CreateRect("Heading", header);
        var headingSize = SetLayout(heading, 112f);
        headingSize.flexibleWidth = 1f;
        AddVerticalLayout(heading, 8f, 0);
        CreateText("Brand", heading, font, "ADE FRAMEWORK", 32, AccentColor, 38f, FontStyle.Bold);
        CreateText("Title", heading, font, "框架功能测试", 48, TextColor, 62f, FontStyle.Bold);
        Button collapseButton = CreateButton("CollapseButton", header, font, "收起", SecondaryColor, 36, 96f);
        collapseButton.GetComponent<LayoutElement>().preferredWidth = 168f;

        RectTransform statusCard = CreateImage("StatusCard", expanded, CardColor);
        SetLayout(statusCard, 340f);
        AddVerticalLayout(statusCard, 10f, 24);
        CreateText("CardTitle", statusCard, font, "当前配置与状态", 32, AccentColor, 40f, FontStyle.Bold);
        Text gameText = CreateText("GameText", statusCard, font, "当前游戏 · 等待配置", 32, TextColor, 64f, FontStyle.Bold);
        Text statusText = CreateText("StatusText", statusCard, font, "尚未初始化", 28, TextColor, 68f);
        Text loginText = CreateText("LoginText", statusCard, font, "登录状态 · 未开始", 28, MutedColor, 68f);

        RectTransform scrollRoot = CreateImage("ActionsScroll", expanded, CardColor);
        var scrollSize = SetLayout(scrollRoot, 200f);
        scrollSize.minHeight = 160f;
        scrollSize.flexibleHeight = 1f;
        var scroll = scrollRoot.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 48f;
        scroll.inertia = true;

        RectTransform viewport = CreateImage("Viewport", scrollRoot, Color.clear);
        Stretch(viewport);
        viewport.offsetMax = new Vector2(-22f, 0f);
        viewport.gameObject.AddComponent<RectMask2D>();
        RectTransform content = CreateRect("Content", viewport);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.sizeDelta = Vector2.zero;
        content.anchoredPosition = Vector2.zero;
        AddVerticalLayout(content, 18f, 20);
        var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.verticalScrollbar = CreateScrollbar(scrollRoot);
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

        Button initializeButton = CreateButton("InitializeButton", content, font, "初始化框架", PrimaryColor);
        CreateText("CouponsTitle", content, font, "票与任务奖励", 32, AccentColor, 46f, FontStyle.Bold);
        Text couponText = CreateText("CouponText", content, font, "当前票：尚未获取", 30, TextColor, 96f);
        Button refreshCouponsButton = CreateButton("RefreshCouponsButton", content, font, "刷新票", PrimaryColor);
        Button currentCouponsButton = CreateButton("CurrentCouponsButton", content, font, "获取当前票", SecondaryColor);
        InputField claimTaskIdInput = CreateInput("ClaimTaskIdInput", content, font, "输入已完成任务 TaskID");
        Button claimCouponsButton = CreateButton("ClaimCouponsButton", content, font, "领取票", PrimaryColor);
        Text operationText = CreateText("OperationText", content, font, "输入已完成任务的 TaskID 后领取，奖励以服务端结果为准。", 28, MutedColor, 140f);
        CreateText("CloudDocumentTitle", content, font, "当前云文档", 32, AccentColor, 46f, FontStyle.Bold);
        Button cloudDocumentButton = CreateButton("CloudDocumentButton", content, font, "获取当前云文档", PrimaryColor);
        Text cloudDocumentText = CreateText("CloudDocumentText", content, font, "尚未获取云文档。", 26, TextColor, 140f);
        RectTransform cloudPages = CreateRect("CloudDocumentPages", content);
        SetLayout(cloudPages, 112f);
        var pageLayout = cloudPages.gameObject.AddComponent<HorizontalLayoutGroup>();
        pageLayout.spacing = 18f;
        pageLayout.childControlWidth = pageLayout.childControlHeight = true;
        pageLayout.childForceExpandWidth = true;
        pageLayout.childForceExpandHeight = false;
        Button previousCloudPageButton = CreateButton("PreviousCloudPageButton", cloudPages, font, "上一页", SecondaryColor, 32, 112f);
        Button nextCloudPageButton = CreateButton("NextCloudPageButton", cloudPages, font, "下一页", SecondaryColor, 32, 112f);
        CreateText("LotteryConfigTitle", content, font, "抽奖配置", 32, AccentColor, 46f, FontStyle.Bold);
        Button lotteryConfigButton = CreateButton("LotteryConfigButton", content, font, "获取抽奖配置", PrimaryColor);
        Text lotteryConfigText = CreateText("LotteryConfigText", content, font, "尚未获取抽奖配置。", 26, TextColor, 140f);
        RectTransform lotteryPages = CreateRect("LotteryConfigPages", content);
        SetLayout(lotteryPages, 112f);
        var lotteryPageLayout = lotteryPages.gameObject.AddComponent<HorizontalLayoutGroup>();
        lotteryPageLayout.spacing = 18f;
        lotteryPageLayout.childControlWidth = lotteryPageLayout.childControlHeight = true;
        lotteryPageLayout.childForceExpandWidth = true;
        lotteryPageLayout.childForceExpandHeight = false;
        Button previousLotteryPageButton = CreateButton("PreviousLotteryPageButton", lotteryPages, font, "上一页", SecondaryColor, 32, 112f);
        Button nextLotteryPageButton = CreateButton("NextLotteryPageButton", lotteryPages, font, "下一页", SecondaryColor, 32, 112f);
        CreateText("FeaturesTitle", content, font, "运营功能", 32, AccentColor, 46f, FontStyle.Bold);
        Button taskButton = CreateButton("TaskButton", content, font, "每日/每周任务", PrimaryColor);
        Button achievementButton = CreateButton("AchievementButton", content, font, "运营成就", PrimaryColor);
        Button signinButton = CreateButton("SigninButton", content, font, "七日签到", PrimaryColor);
        Button shareButton = CreateButton("ShareButton", content, font, "分享与邀请", PrimaryColor);
        Button rankButton = CreateButton("RankButton", content, font, "排行榜与奖励", PrimaryColor);
        Button shopButton = CreateButton("ShopButton", content, font, "积分兑换商城", PrimaryColor);
        Button originalEntriesButton = CreateButton("OriginalEntriesButton", content, font, "显示原运营入口", SecondaryColor);
        Button retryTasksButton = CreateButton("RetryTasksButton", content, font, "刷新任务列表", SecondaryColor);
        Button retryRewardsButton = CreateButton("RetryRewardsButton", content, font, "重试未完成奖励", SecondaryColor);

        Text footer = CreateText("Footer", expanded, font, "向上滑动查看更多功能", 28, MutedColor, 48f);
        footer.alignment = TextAnchor.MiddleCenter;

        RectTransform collapsed = CreateRect("CollapsedRoot", safeArea);
        collapsed.anchorMin = collapsed.anchorMax = Vector2.zero;
        collapsed.pivot = Vector2.zero;
        collapsed.anchoredPosition = new Vector2(32f, 32f);
        collapsed.sizeDelta = new Vector2(300f, 96f);
        Button expandButton = CreateButton("ExpandButton", collapsed, font, "展开测试菜单", PrimaryColor, 32, 96f);
        Stretch((RectTransform)expandButton.transform);
        collapsed.gameObject.SetActive(false);

        using (var serialized = new SerializedObject(view))
        {
            serialized.Update();
            AssignReference(serialized, "safeArea", safeArea);
            AssignReference(serialized, "backdrop", backdrop.gameObject);
            AssignReference(serialized, "expandedRoot", expanded.gameObject);
            AssignReference(serialized, "collapsedRoot", collapsed.gameObject);
            AssignReference(serialized, "gameText", gameText);
            AssignReference(serialized, "statusText", statusText);
            AssignReference(serialized, "loginText", loginText);
            AssignReference(serialized, "couponText", couponText);
            AssignReference(serialized, "operationText", operationText);
            AssignReference(serialized, "cloudDocumentText", cloudDocumentText);
            AssignReference(serialized, "lotteryConfigText", lotteryConfigText);
            AssignReference(serialized, "claimTaskIdInput", claimTaskIdInput);
            AssignReference(serialized, "initializeButton", initializeButton);
            AssignReference(serialized, "refreshCouponsButton", refreshCouponsButton);
            AssignReference(serialized, "currentCouponsButton", currentCouponsButton);
            AssignReference(serialized, "claimCouponsButton", claimCouponsButton);
            AssignReference(serialized, "cloudDocumentButton", cloudDocumentButton);
            AssignReference(serialized, "previousCloudPageButton", previousCloudPageButton);
            AssignReference(serialized, "nextCloudPageButton", nextCloudPageButton);
            AssignReference(serialized, "lotteryConfigButton", lotteryConfigButton);
            AssignReference(serialized, "previousLotteryPageButton", previousLotteryPageButton);
            AssignReference(serialized, "nextLotteryPageButton", nextLotteryPageButton);
            AssignReference(serialized, "collapseButton", collapseButton);
            AssignReference(serialized, "expandButton", expandButton);
            AssignReference(serialized, "originalEntriesButton", originalEntriesButton);
            AssignReference(serialized, "taskButton", taskButton);
            AssignReference(serialized, "achievementButton", achievementButton);
            AssignReference(serialized, "signinButton", signinButton);
            AssignReference(serialized, "shareButton", shareButton);
            AssignReference(serialized, "rankButton", rankButton);
            AssignReference(serialized, "shopButton", shopButton);
            AssignReference(serialized, "retryTasksButton", retryTasksButton);
            AssignReference(serialized, "retryRewardsButton", retryRewardsButton);
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
        LayoutRebuilder.ForceRebuildLayoutImmediate(expanded);
        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        return root.gameObject;
    }

    static RectTransform CreateRect(string name, Transform parent)
    {
        var gameObject = new GameObject(name, typeof(RectTransform));
        gameObject.layer = 5;
        var rect = (RectTransform)gameObject.transform;
        if (parent != null) rect.SetParent(parent, false);
        rect.localScale = Vector3.one;
        return rect;
    }

    static RectTransform CreateImage(string name, Transform parent, Color color)
    {
        RectTransform rect = CreateRect(name, parent);
        rect.gameObject.AddComponent<Image>().color = color;
        return rect;
    }

    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    static VerticalLayoutGroup AddVerticalLayout(RectTransform rect, float spacing, int padding)
    {
        var layout = rect.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(padding, padding, padding, padding);
        layout.spacing = spacing;
        layout.childAlignment = TextAnchor.UpperLeft;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        return layout;
    }

    static LayoutElement SetLayout(RectTransform rect, float height)
    {
        var layout = rect.gameObject.AddComponent<LayoutElement>();
        layout.minHeight = height;
        layout.preferredHeight = height;
        layout.flexibleHeight = 0f;
        return layout;
    }

    static Text CreateText(string name, Transform parent, Font font, string value, int size, Color color, float height, FontStyle style = FontStyle.Normal)
    {
        RectTransform rect = CreateRect(name, parent);
        var text = rect.gameObject.AddComponent<Text>();
        text.font = font;
        text.material = null;
        text.text = value;
        text.fontSize = size;
        text.fontStyle = style;
        text.color = color;
        text.alignment = TextAnchor.UpperLeft;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.raycastTarget = false;
        text.supportRichText = false;
        text.lineSpacing = 1.05f;
        SetLayout(rect, height);
        return text;
    }

    static InputField CreateInput(string name, Transform parent, Font font, string placeholder)
    {
        const float height = 112f;
        RectTransform rect = CreateImage(name, parent, BackgroundColor);
        SetLayout(rect, height);
        var input = rect.gameObject.AddComponent<InputField>();
        input.targetGraphic = rect.GetComponent<Image>();
        input.contentType = InputField.ContentType.IntegerNumber;
        input.characterValidation = InputField.CharacterValidation.Integer;
        input.keyboardType = TouchScreenKeyboardType.NumberPad;
        input.lineType = InputField.LineType.SingleLine;
        input.characterLimit = 10;
        input.caretColor = AccentColor;
        input.customCaretColor = true;
        input.selectionColor = new Color(AccentColor.r, AccentColor.g, AccentColor.b, 0.3f);
        Text text = CreateText("Text", rect, font, string.Empty, 34, TextColor, height);
        Stretch((RectTransform)text.transform);
        ((RectTransform)text.transform).offsetMin = new Vector2(24f, 12f);
        ((RectTransform)text.transform).offsetMax = new Vector2(-24f, -12f);
        text.alignment = TextAnchor.MiddleLeft;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        Text hint = CreateText("Placeholder", rect, font, placeholder, 30, MutedColor, height);
        Stretch((RectTransform)hint.transform);
        ((RectTransform)hint.transform).offsetMin = new Vector2(24f, 12f);
        ((RectTransform)hint.transform).offsetMax = new Vector2(-24f, -12f);
        hint.alignment = TextAnchor.MiddleLeft;
        input.textComponent = text;
        input.placeholder = hint;
        input.text = string.Empty;
        return input;
    }

    static Button CreateButton(string name, Transform parent, Font font, string label, Color color, int fontSize = 42, float height = 126f)
    {
        RectTransform rect = CreateImage(name, parent, Color.white);
        SetLayout(rect, height);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = rect.GetComponent<Image>();
        var colors = button.colors;
        colors.normalColor = color;
        colors.highlightedColor = Color.Lerp(color, Color.white, 0.12f);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = Color.Lerp(color, Color.black, 0.2f);
        colors.disabledColor = Color.Lerp(color, BackgroundColor, 0.65f);
        colors.fadeDuration = 0.12f;
        button.colors = colors;
        var navigation = button.navigation;
        navigation.mode = Navigation.Mode.None;
        button.navigation = navigation;
        Text text = CreateText("Label", rect, font, label, fontSize, TextColor, height, FontStyle.Bold);
        Stretch((RectTransform)text.transform);
        ((RectTransform)text.transform).offsetMin = new Vector2(20f, 8f);
        ((RectTransform)text.transform).offsetMax = new Vector2(-20f, -8f);
        text.alignment = TextAnchor.MiddleCenter;
        return button;
    }

    static Scrollbar CreateScrollbar(RectTransform parent)
    {
        RectTransform track = CreateImage("Scrollbar", parent, BackgroundColor);
        track.anchorMin = new Vector2(1f, 0f);
        track.anchorMax = Vector2.one;
        track.pivot = new Vector2(1f, 0.5f);
        track.offsetMin = new Vector2(-14f, 20f);
        track.offsetMax = new Vector2(-6f, -20f);
        RectTransform handle = CreateImage("Handle", track, AccentColor);
        Stretch(handle);
        var scrollbar = track.gameObject.AddComponent<Scrollbar>();
        scrollbar.handleRect = handle;
        scrollbar.targetGraphic = handle.GetComponent<Image>();
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        return scrollbar;
    }

    static void AssignReference(SerializedObject serialized, string field, UnityEngine.Object value)
    {
        SerializedProperty property = serialized.FindProperty(field);
        if (property == null) throw new InvalidOperationException(serialized.targetObject.GetType().Name + " 缺少序列化字段：" + field);
        property.objectReferenceValue = value;
    }

    static List<T> FindInScene<T>(Scene scene) where T : Component
    {
        var result = new List<T>();
        foreach (GameObject root in scene.GetRootGameObjects()) result.AddRange(root.GetComponentsInChildren<T>(true));
        return result;
    }

    static void EnsureFolder(string path)
    {
        string[] parts = path.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }
}
