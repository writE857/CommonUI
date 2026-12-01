using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
/// <summary>
/// 把 UI 实体烘焙进场景。
/// 原来场景里只有 GameRoot，UI 全靠 GameBootstrap 在运行时实例化，打开场景什么都看不到。
/// 这里把 CommonCanvas 预制体实例 + 各页面 / 弹窗 / 浮层的 prefab 实例直接挂进场景并绑好引用，
/// 打开场景就能在 Hierarchy / Scene 视图里看到、直接调；运行时 EnsureAssembled 发现已绑定就跳过装配。
/// </summary>
public static class UISceneBaker
{
    private const string CanvasPrefabPath = "Assets/Prefabs/UI/CommonCanvas.prefab";
    private const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";
    private const string GameplayScenePath = "Assets/Scenes/Gameplay.unity";

    /// <summary>一次性任务入口：两个场景都烘焙一遍。</summary>
    [MenuItem("Tools/Common UI Template/Bake UI Into Scenes")]
    public static void BakeBoth()
    {
        Bake(MainMenuScenePath, PageId.Main);
        Bake(GameplayScenePath, PageId.Gameplay);
        EditorSceneManager.OpenScene(MainMenuScenePath);
        Debug.Log("[UISceneBaker] both scenes baked");
    }

    public static void BakeMainMenu()
    {
        Bake(MainMenuScenePath, PageId.Main);
    }

    public static void BakeGameplay()
    {
        Bake(GameplayScenePath, PageId.Gameplay);
    }

    /// <summary>把 UI 烘焙进单个场景。</summary>
    public static void Bake(string scenePath, PageId bootPage)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("请先退出 Play 模式再烘焙场景");

        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

        GameBootstrap bootstrap = UnityEngine.Object.FindObjectOfType<GameBootstrap>();
        if (bootstrap == null) throw new InvalidOperationException("GameBootstrap missing in " + scenePath);

        GameObject canvasPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CanvasPrefabPath);
        if (canvasPrefab == null) throw new InvalidOperationException("CommonCanvas.prefab missing");

        Transform gameRoot = bootstrap.transform;

        // 可重入：先删掉上一次烘焙进去的 canvas（连同它下面的所有部件）。
        for (int i = gameRoot.childCount - 1; i >= 0; i--)
        {
            Transform child = gameRoot.GetChild(i);
            if (child.GetComponent<CommonUIRoot>() != null ||
                child.GetComponent<UIAssembly>() != null)
                UnityEngine.Object.DestroyImmediate(child.gameObject);
        }

        GameObject canvas = (GameObject)PrefabUtility.InstantiatePrefab(canvasPrefab, gameRoot);
        canvas.name = "CommonCanvas";

        UIAssembly asm = canvas.GetComponent<UIAssembly>();
        CommonUIRoot root = canvas.GetComponent<CommonUIRoot>();
        if (asm == null || root == null)
            throw new InvalidOperationException("CommonCanvas missing UIAssembly / CommonUIRoot");

        Transform parent = asm.partsRoot != null ? asm.partsRoot : canvas.transform;

        // 与 CommonUIRoot.EnsureAssembled 完全一致的顺序，保证层级顺序和运行时一样。
        HudView hud = Spawn<HudView>(asm.hudPrefab, parent);

        UIView[] pageViews = new UIView[7];
        if (asm.pagePrefabs != null)
            foreach (GameObject prefab in asm.pagePrefabs)
            {
                UIView view = Spawn<UIView>(prefab, parent);
                if (view == null) continue;
                int idx = (int)view.pageId;
                if (idx >= 0 && idx < pageViews.Length) pageViews[idx] = view;
            }
        MainPageView main = FindView<MainPageView>(pageViews);
        GameplayPageView gameplay = FindView<GameplayPageView>(pageViews);
        ResultPageView result = FindView<ResultPageView>(pageViews);

        ModalView[] modalViews = new ModalView[3];
        if (asm.modalPrefabs != null)
            for (int i = 0; i < modalViews.Length && i < asm.modalPrefabs.Length; i++)
                modalViews[i] = Spawn<ModalView>(asm.modalPrefabs[i], parent);

        ListModalView[] listModalViews = new ListModalView[3];
        if (asm.listModalPrefabs != null)
            for (int i = 0; i < listModalViews.Length && i < asm.listModalPrefabs.Length; i++)
                listModalViews[i] = Spawn<ListModalView>(asm.listModalPrefabs[i], parent);

        ModalView galleryGrid = Spawn<ModalView>(asm.galleryGridPrefab, parent);
        TaskFloatView taskFloat = Spawn<TaskFloatView>(asm.taskFloatPrefab, parent);
        TicketDropView drop = Spawn<TicketDropView>(asm.ticketDropPrefab, parent);
        ToastView toast = Spawn<ToastView>(asm.toastPrefab, parent);
        RewardFxView fx = Spawn<RewardFxView>(asm.rewardFxPrefab, parent);

        // 写回引用：运行时 EnsureAssembled 看到已绑定就直接跳过，不会重复实例化。
        root.Bind(hud, pageViews, modalViews, listModalViews, galleryGrid,
            main, gameplay, result, taskFloat, drop, toast, fx);
        EditorUtility.SetDirty(root);
        // 这些字段是写在 prefab 实例上的 override，需要显式记录才会随场景保存。
        PrefabUtility.RecordPrefabInstancePropertyModifications(root);

        ApplyEditModeVisibility(pageViews, modalViews, listModalViews, galleryGrid, toast, taskFloat, bootPage);
        if (main != null && main.menuHud != null && hud != null)
            hud.gameObject.SetActive(bootPage != PageId.Main);
        if (bootPage == PageId.Main && main != null && main.GetComponentInChildren<MainMenuScenery>() != null)
            ConfigureMainMenuPreview(canvas);

        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene, scenePath))
            throw new InvalidOperationException("failed to save scene: " + scenePath);

        Debug.Log($"[UISceneBaker] baked {scenePath}: hud={(hud != null)}, pages={Count(pageViews)}, " +
                  $"modals={Count(modalViews)}, listModals={Count(listModalViews)}, bootPage={bootPage}");
    }

    private static void ConfigureMainMenuPreview(GameObject canvasObject)
    {
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.worldCamera = Camera.main;
        PrefabUtility.RecordPrefabInstancePropertyModifications(canvas);

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.matchWidthOrHeight = 0f;
        PrefabUtility.RecordPrefabInstancePropertyModifications(scaler);

        Transform background = canvasObject.transform.Find("SafeArea/Background");
        if (background == null) return;
        background.gameObject.SetActive(false);
        PrefabUtility.RecordPrefabInstancePropertyModifications(background.gameObject);
    }

    /// <summary>编辑期显示状态：只显示本场景该显示的那一页，弹窗全部收起，避免 Scene 视图叠成一团。</summary>
    private static void ApplyEditModeVisibility(UIView[] pages, ModalView[] modals,
        ListModalView[] listModals, ModalView galleryGrid, ToastView toast, TaskFloatView taskFloat,
        PageId bootPage)
    {
        if (pages != null)
            foreach (UIView page in pages)
                if (page != null) page.gameObject.SetActive(page.pageId == bootPage);

        if (modals != null)
            foreach (ModalView modal in modals)
                if (modal != null) modal.gameObject.SetActive(false);

        if (listModals != null)
            foreach (ListModalView modal in listModals)
                if (modal != null) modal.gameObject.SetActive(false);

        if (galleryGrid != null) galleryGrid.gameObject.SetActive(false);
        if (toast != null) toast.gameObject.SetActive(false);
        if (taskFloat != null) taskFloat.gameObject.SetActive(true);
    }

    private static T Spawn<T>(GameObject prefab, Transform parent) where T : Component
    {
        if (prefab == null) return null;
        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        instance.name = prefab.name;
        T view = instance.GetComponent<T>();
        if (view == null)
            Debug.LogError($"[UISceneBaker] prefab {prefab.name} missing {typeof(T).Name}");
        return view;
    }

    private static T FindView<T>(UIView[] pages) where T : Component
    {
        if (pages == null) return null;
        foreach (UIView page in pages)
            if (page != null)
            {
                T view = page.GetComponent<T>();
                if (view != null) return view;
            }
        return null;
    }

    private static int Count<T>(T[] array)
    {
        if (array == null) return 0;
        int n = 0;
        foreach (T item in array) if (item != null) n++;
        return n;
    }
}
