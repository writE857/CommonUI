using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class MainMenuBuilder
{
    private const string ArtFolder = "Assets/Art/UI/MainMenu";
    private const string ThemePath = "Assets/Settings/UI/UITheme.asset";
    private const string MainPagePath = "Assets/Prefabs/UI/Parts/MainPage.prefab";
    private const string TaskFloatPath = "Assets/Prefabs/UI/Parts/TaskFloat.prefab";
    private const string MainScenePath = "Assets/Scenes/MainMenu.unity";

    public static void LoadArt(UITheme theme)
    {
        if (!AssetDatabase.IsValidFolder(ArtFolder)) return;
        UIArtLibrary.ImportAll(ArtFolder);
        theme.mainMenu = new MainMenuArt
        {
            grass = Sprite("grass"), pond = Sprite("pond"), logo = Sprite("logo"),
            modeButton = Sprite("mode_button"), taskBanner = Sprite("task_banner"),
            taskBannerExpanded = Sprite("task_banner_expanded"),
            share = Sprite("share"), shop = Sprite("shop"), subscribe = Sprite("subscribe"), gift = Sprite("gift"),
            rank = Sprite("rank"), task = Sprite("task"), gallery = Sprite("gallery"),
            shareLabel = Sprite("label_share"), shopLabel = Sprite("label_shop"), subscribeLabel = Sprite("label_subscribe"),
            giftLabel = Sprite("label_gift"), rankLabel = Sprite("label_rank"), taskLabel = Sprite("label_task"),
            galleryLabel = Sprite("label_gallery"), classicLabel = Sprite("label_classic"), dailyLabel = Sprite("label_daily"),
            currencyFrame = Sprite("currency_frame"), ticket = Sprite("ticket"), coin = Sprite("coin"),
            energy = Sprite("energy"), settings = Sprite("settings")
        };
        EditorUtility.SetDirty(theme);
    }

    private static Sprite Sprite(string name)
    {
        string path = ArtFolder + "/" + name + ".png";
        return AssetDatabase.LoadAssetAtPath<Sprite>(path) ?? throw new InvalidOperationException("Missing main menu sprite: " + path);
    }

    [MenuItem("Tools/Common UI Template/Apply Main Menu Artwork")]
    public static void Apply()
    {
        UITheme theme = AssetDatabase.LoadAssetAtPath<UITheme>(ThemePath);
        if (theme == null) throw new InvalidOperationException("UITheme is missing.");
        LoadArt(theme);

        GameObject menu = PrefabUtility.LoadPrefabContents(MainPagePath);
        try
        {
            for (int i = menu.transform.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(menu.transform.GetChild(i).gameObject);
            MainMenuLayout.Build(menu.GetComponent<MainPageView>(), theme);
            SavePrefab(menu, MainPagePath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(menu);
        }

        GameObject task = PrefabUtility.LoadPrefabContents(TaskFloatPath);
        try
        {
            TaskFloatView banner = task.GetComponent<TaskFloatView>();
            MainMenuLayout.StyleTaskBanner(banner, theme.mainMenu);
            TaskConfig config = AssetDatabase.LoadAssetAtPath<TaskConfig>("Assets/Settings/UI/TaskConfig.asset");
            if (config != null && config.tasks != null && config.tasks.Length > 0 && config.tasks[0] != null)
            {
                TaskDef first = config.tasks[0];
                banner.title.text = first.title;
                banner.SetTaskDetails($"<color=#6B6B6B>0/{first.target}</color>", first.rewardCoins, first.rewardTickets);
            }
            SavePrefab(task, TaskFloatPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(task);
        }

        AssetDatabase.SaveAssets();
        var scene = EditorSceneManager.OpenScene(MainScenePath);
        GameBootstrap bootstrap = Object.FindObjectOfType<GameBootstrap>();
        CommonUIRoot root = bootstrap.GetComponentInChildren<CommonUIRoot>(true);
        SerializedObject rootSettings = new SerializedObject(root);
        HudView hud = (HudView)rootSettings.FindProperty("hud").objectReferenceValue;
        TaskFloatView taskFloat = (TaskFloatView)rootSettings.FindProperty("taskFloat").objectReferenceValue;
        hud.gameObject.SetActive(false);
        PrefabUtility.RecordPrefabInstancePropertyModifications(hud.gameObject);
        var taskTransform = new SerializedObject(taskFloat.root);
        foreach (string propertyName in new[] { "m_AnchoredPosition", "m_SizeDelta" })
        {
            SerializedProperty property = taskTransform.FindProperty(propertyName);
            if (property.prefabOverride)
                PrefabUtility.RevertPropertyOverride(property, InteractionMode.AutomatedAction);
        }
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save MainMenu scene.");
        Debug.Log("[MainMenuBuilder] Updated main page, task banner and startup scene.");
    }

    public static void ApplyAndCapture()
    {
        Apply();
        MainMenuCapture.Capture();
        CommonUITemplateBuilder.SmokeInstantiate();
        CommonUITemplateBuilder.Validate();
    }

    private static void SavePrefab(GameObject root, string path)
    {
        PrefabUtility.SaveAsPrefabAsset(root, path, out bool saved);
        if (!saved) throw new InvalidOperationException("Could not save " + path);
    }
}
