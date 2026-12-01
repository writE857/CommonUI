using System;
using System.IO;
using System.Reflection;
using TMPro;
using TMPro.EditorUtilities;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
/// <summary>一键生成 TMP 字体资产、占位精灵、配置资产、UI 预制体和最小场景。</summary>
public static class CommonUITemplateBuilder
{
    private const string SettingsFolder = "Assets/Settings";
    private const string UiSettingsFolder = "Assets/Settings/UI";
    private const string PrefabFolder = "Assets/Prefabs/UI";
    private const string PartsFolder = "Assets/Prefabs/UI/Parts";
    private const string ArtFolder = "Assets/Art/UI";
    private const string ScenesFolder = "Assets/Scenes";
    private const string MainMenuScenePath = ScenesFolder + "/MainMenu.unity";
    private const string GameplayScenePath = ScenesFolder + "/Gameplay.unity";
    /// <summary>旧版单场景（主界面 + 游戏界面混在一起），拆成两个场景后废弃。</summary>
    private const string LegacyScenePath = ScenesFolder + "/CommonUI.unity";

    [MenuItem("Tools/Common UI Template/Build All")]
    public static void BuildAll()
    {
        EnsureFolder("Assets/Settings");
        EnsureFolder(UiSettingsFolder);
        EnsureFolder("Assets/Prefabs");
        EnsureFolder(PrefabFolder);
        EnsureFolder(PartsFolder);
        EnsureFolder("Assets/Art");
        EnsureFolder("Assets/Audio");
        EnsureFolder(ArtFolder);
        EnsureFolder("Assets/Scenes");
        EnsureTmpEssentials();

        // 卡通海洋皮肤：先把原画 PNG 统一成精灵规格，再生成九宫格胶囊 / 卡片 / 按钮贴图。
        UIArtLibrary.ImportAll();
        UIArtLibrary.ImportAll("Assets/Art/UI/CatchPond");
        UIArtLibrary.ImportAll("Assets/Art/UI/Popups");
        UIArtLibrary.BuildGenerated();

        TMP_FontAsset font = BuildFontAsset();
        AssignDefaultFont(font);
        Sprite rounded = BuildSpriteAsset(ArtFolder + "/ui_rounded.asset", true);
        Sprite circle = BuildSpriteAsset(ArtFolder + "/ui_circle.asset", false);
        GameConfig config = BuildConfig();
        TaskConfig tasks = BuildTasks();
        UITheme theme = BuildTheme(font, rounded, circle);

        BuildCanvasPrefab(theme, config);
        OrderPrefabBuilder.Rebuild();
        BuildScenes(config, theme, tasks);
        UISceneBaker.BakeBoth();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[CommonUITemplateBuilder] all assets, prefab and scene built");
    }

    [MenuItem("Tools/Common UI Template/Validate References")]
    public static void ValidateBatch()
    {
        try
        {
            Validate();
            EditorApplication.Exit(0);
        }
        catch (Exception e)
        {
            Debug.LogError("[CommonUITemplateBuilder] validation failed: " + e);
            EditorApplication.Exit(1);
        }
    }

    /// <summary>
    /// 校验主体（不退出编辑器）。工程正被编辑器占用、跑不了 -batchmode 时，
    /// 可以在编辑器里直接调用这个方法，失败时抛异常。
    /// </summary>
    public static void Validate()
    {
        try
        {
            // 静态校验 1：字体资产自包含图集纹理与材质，避免运行时 UnassignedReferenceException。
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            if (!IsFontAssetComplete(font))
                throw new InvalidOperationException("font asset incomplete: " + FontAssetPath);

            // 静态校验 2：所有预制体（骨架 + 独立部件）禁止 fileID:0 / 悬空脚本引用。
            string prefabText = File.ReadAllText(PrefabFolder + "/CommonCanvas.prefab");
            if (prefabText.Contains("m_Script: {fileID: 0}"))
                throw new InvalidOperationException("prefab contains missing script components (m_Script fileID:0)");
            foreach (string pp in Directory.GetFiles(Path.GetFullPath(PartsFolder), "*.prefab", SearchOption.TopDirectoryOnly))
                if (File.ReadAllText(pp).Contains("m_Script: {fileID: 0}"))
                    throw new InvalidOperationException("part prefab has missing script: " + pp);

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFolder + "/CommonCanvas.prefab");
            if (prefab == null) throw new InvalidOperationException("CommonCanvas.prefab missing");

            // 独立 prefab 模式：骨架只持有引用，逐个子 prefab 校验脚本引用完整性。
            string[] partPaths = Directory.GetFiles(
                Path.GetFullPath(PartsFolder), "*.prefab", SearchOption.TopDirectoryOnly);
            foreach (string pp in partPaths)
            {
                string assetPath = PartsFolder + "/" + Path.GetFileName(pp);
                GameObject part = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                if (part == null) throw new InvalidOperationException("part prefab missing: " + assetPath);
                foreach (Transform child in part.GetComponentsInChildren<Transform>(true))
                    foreach (var behaviour in child.GetComponents<MonoBehaviour>())
                        if (behaviour == null)
                            throw new InvalidOperationException("missing MonoBehaviour on " + child.name + " in " + assetPath);
            }

            var root = prefab.GetComponent<CommonUIRoot>();
            if (root == null) throw new InvalidOperationException("CommonUIRoot missing on shell");
            UIAssembly asm = prefab.GetComponent<UIAssembly>();
            if (asm == null) throw new InvalidOperationException("UIAssembly missing on shell");
            if (asm.hudPrefab == null || asm.pagePrefabs == null || asm.pagePrefabs.Length != 7 ||
                asm.modalPrefabs == null || asm.modalPrefabs.Length != 3 ||
                asm.taskFloatPrefab == null || asm.toastPrefab == null ||
                asm.ticketDropPrefab == null || asm.rewardFxPrefab == null)
                throw new InvalidOperationException("UIAssembly part references incomplete");

            int pageCount = asm.pagePrefabs.Length;
            int modalCount = asm.modalPrefabs.Length;

            // 布局校验 1：任务条必须完整落在屏幕内，且左按钮 / 中间信息区 / 右领取三个部件齐全。
            TaskFloatView floatView = asm.taskFloatPrefab.GetComponentInChildren<TaskFloatView>(true);
            if (floatView == null || floatView.root == null)
                throw new InvalidOperationException("TaskFloatView/root missing");
            if (Mathf.Abs(floatView.root.anchorMin.x - 1f) > 0.01f || Mathf.Abs(floatView.root.pivot.x - 1f) > 0.01f)
                throw new InvalidOperationException("TaskFloat anchors/pivot changed: expected anchor.x=1, pivot.x=1 (top-right card)");
            if (floatView.openButton == null || floatView.bodyButton == null || floatView.drawerToggle == null || floatView.title == null)
                throw new InvalidOperationException("TaskFloat refs incomplete (open/body/title)");
            // 右上角卡片：pivot.x=1 时 anchoredPosition.x 就是「右边缘距屏幕右缘」的负值，必须 <= 0。
            if (floatView.root.anchoredPosition.x > 0f)
                throw new InvalidOperationException($"TaskFloat overflows screen by {-floatView.root.anchoredPosition.x:0.0}px");

            // 布局校验 2：主页面左右两列 icon 入口 + 底部两个按钮必须齐全。
            MainPageView mainView = asm.pagePrefabs[(int)PageId.Main] != null
                ? asm.pagePrefabs[(int)PageId.Main].GetComponentInChildren<MainPageView>(true) : null;
            if (mainView == null || mainView.startButton == null || mainView.dailyButton == null ||
                mainView.shareFriendButton == null ||
                mainView.shopButton == null || mainView.subscribeButton == null || mainView.entryRewardButton == null ||
                mainView.rankButton == null || mainView.taskButton == null || mainView.galleryButton == null)
                throw new InvalidOperationException("MainPage icon buttons incomplete");

            // 将任务卡底边和排行榜入口顶边都换算为参考分辨率下距屏幕顶的距离。
            RectTransform rankRt = mainView != null ? mainView.rankButton.GetComponent<RectTransform>() : null;
            if (rankRt != null && rankRt.anchorMin.x > 0.9f)
            {
                float floatBottom = -floatView.root.anchoredPosition.y + floatView.root.sizeDelta.y;
                float pageTop = mainView.menuHud != null ? 0f : UILayoutFactory.HudHeight;
                float pageHeight = prefab.GetComponent<CanvasScaler>().referenceResolution.y - pageTop;
                float rankTop = pageTop + (1f - rankRt.anchorMax.y) * pageHeight - rankRt.offsetMax.y;
                if (floatBottom > rankTop)
                    throw new InvalidOperationException($"TaskFloat overlaps right-side icons: floatBottom={floatBottom:0} rankTop={rankTop:0}");
            }

            // 布局校验 3：顶栏四框紧凑靠左成一排，右上角留给小程序胶囊；金币不得锚右。
            HudView hudView = asm.hudPrefab.GetComponentInChildren<HudView>(true);
            if (hudView == null || hudView.staminaAnchor == null || hudView.ticketAnchor == null || hudView.coinAnchor == null)
                throw new InvalidOperationException("HudView stat anchors missing");
            // 体力/兑换票/金币必须是左锚点（anchorMin.x≈0），不能像旧版金币那样锚在右侧。
            if (Mathf.Abs(hudView.staminaAnchor.anchorMin.x) > 0.01f ||
                Mathf.Abs(hudView.ticketAnchor.anchorMin.x) > 0.01f ||
                Mathf.Abs(hudView.coinAnchor.anchorMin.x) > 0.01f)
                throw new InvalidOperationException("HUD stat boxes must be left-anchored (right corner reserved for mini-program capsule)");
            // 三框从左到右依次递增、彼此不重叠。
            if (!(hudView.staminaAnchor.anchoredPosition.x < hudView.ticketAnchor.anchoredPosition.x &&
                  hudView.ticketAnchor.anchoredPosition.x < hudView.coinAnchor.anchoredPosition.x))
                throw new InvalidOperationException("HUD stat boxes out of order or overlapping");
            // 三个框右边缘不得越过屏幕中部（1080 宽参考下金币右缘约 798），确保右上角留白。
            float coinRight = hudView.coinAnchor.anchoredPosition.x + hudView.coinAnchor.sizeDelta.x / 2f;
            if (coinRight > 860f)
                throw new InvalidOperationException($"HUD coin box intrudes into top-right capsule area: right={coinRight:0}");

            // 布局校验 4：页面标题必须在 HUD 栏下方，不得压在顶栏那一行。
            // 标题锚在页面顶部（页面层已整体下移 HudHeight），换算成「距屏幕顶」再判断。
            RectTransform titleRt = null;
            foreach (Transform t in asm.pagePrefabs[(int)PageId.Main].GetComponentsInChildren<Transform>(true))
                if (t.name == "Title") { titleRt = t as RectTransform; break; }
            if (titleRt == null)
                throw new InvalidOperationException("MainPage Title node missing");
            float titleTop = UILayoutFactory.HudHeight - titleRt.anchoredPosition.y;
            if (titleTop < UILayoutFactory.HudHeight)
                throw new InvalidOperationException($"page title overlaps HUD bar: canvasY={titleTop:0}");

            // 布局校验 5：排行榜 / 任务 / 图鉴三个列表弹窗必须齐全，且内部引用完整。
            if (asm.listModalPrefabs == null || asm.listModalPrefabs.Length != 3)
                throw new InvalidOperationException("UIAssembly listModalPrefabs incomplete");
            string[] listModalNames = { "ListRankModal", "ListTaskModal", "ListGalleryModal" };
            for (int i = 0; i < asm.listModalPrefabs.Length; i++)
            {
                GameObject lp = asm.listModalPrefabs[i];
                if (lp == null) throw new InvalidOperationException("list modal prefab missing at " + i);
                ListModalView lv = lp.GetComponentInChildren<ListModalView>(true);
                if (lv == null) throw new InvalidOperationException("ListModalView missing in " + listModalNames[i]);
                if (lv.card == null || lv.title == null || lv.close == null || lv.backdrop == null ||
                    lv.scroll == null || lv.content == null || lv.rowTemplate == null)
                    throw new InvalidOperationException("ListModalView refs incomplete in " + listModalNames[i]);
                // 面板宽度必须明显小于 1080 参考分辨率，否则窄视口下关闭按钮会被裁掉。
                if (lv.card.sizeDelta.x > 1000f || lv.card.sizeDelta.x <= 0f)
                    throw new InvalidOperationException($"ListModalView card width invalid in {listModalNames[i]}: {lv.card.sizeDelta.x}");
                if (lv.card.sizeDelta.y > 1600f || lv.card.sizeDelta.y <= 0f)
                    throw new InvalidOperationException($"ListModalView card height invalid in {listModalNames[i]}: {lv.card.sizeDelta.y}");
                // 行模板引用必须完整，否则运行时列表行会缺文字。
                ListRowView row = lv.rowTemplate;
                if (row.title == null || row.rankNode == null || row.iconNode == null ||
                    row.progressNode == null || row.value == null || row.reward == null)
                    throw new InvalidOperationException("ListRowView refs incomplete in " + listModalNames[i]);
                // 列表内容区必须挂 VerticalLayoutGroup，行才会纵向排列而不是全部叠在一起。
                if (lv.content.GetComponent<VerticalLayoutGroup>() == null)
                    throw new InvalidOperationException("ListModalView content missing VerticalLayoutGroup in " + listModalNames[i]);
            }

            // 布局校验 6：三个列表弹窗的行样式必须符合各自的预期（Rank/Task/Gallery 各不相同），
            // 并且运行时填数据后能正确生成行数。
            for (int i = 0; i < asm.listModalPrefabs.Length; i++)
            {
                GameObject lp = asm.listModalPrefabs[i];
                ListModalView template = lp.GetComponentInChildren<ListModalView>(true);
                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(lp);
                try
                {
                    ListModalView view = inst.GetComponentInChildren<ListModalView>(true);
                    ListRowView row = view.rowTemplate;
                    if (row == null) throw new InvalidOperationException("row template missing in " + listModalNames[i]);
                    row.ApplyStyle(view.style);

                    bool rankOn = row.rankNode != null && row.rankNode.activeSelf;
                    bool valueOn = row.value != null && row.value.gameObject.activeSelf;
                    // 奖励现在是「奖励方块 + 数量」整块显隐，看方块而不是看数字本身。
                    bool rewardOn = row.rewardBoxNode != null && row.rewardBoxNode.activeSelf;
                    bool progressOn = row.progressNode != null && row.progressNode.activeSelf;
                    bool actionOn = row.action != null && row.action.gameObject.activeSelf;

                    switch (view.style)
                    {
                        case ListRowStyle.Rank:
                            if (!rankOn || !valueOn || rewardOn || progressOn || actionOn)
                                throw new InvalidOperationException("rank row style wrong in " + listModalNames[i]);
                            break;
                        case ListRowStyle.Task:
                            if (rankOn || valueOn || !rewardOn || progressOn || !actionOn)
                                throw new InvalidOperationException("task row style wrong in " + listModalNames[i]);
                            // 任务卡片必须有奖励方块 / 奖励名，且行高够放（184）。
                            if (row.rewardBoxNode == null || !row.rewardBoxNode.activeSelf || row.rewardName == null)
                                throw new InvalidOperationException("task row reward box missing in " + listModalNames[i]);
                            float taskRowHeight = ((RectTransform)row.transform).sizeDelta.y;
                            if (taskRowHeight < 160f)
                                throw new InvalidOperationException($"task row too short in {listModalNames[i]}: {taskRowHeight:0}");
                            break;
                        default:
                            if (rankOn || valueOn || rewardOn || !progressOn || actionOn)
                                throw new InvalidOperationException("gallery row style wrong in " + listModalNames[i]);
                            break;
                    }

                    // 标题贴面板顶部、关闭按钮贴右上角，避免像旧版那样被裁掉。
                    RectTransform listCloseRt = view.close.GetComponent<RectTransform>();
                    if (listCloseRt.anchorMax.x < 0.9f || listCloseRt.anchorMax.y < 0.9f)
                        throw new InvalidOperationException("list modal close button not anchored top-right: " + listModalNames[i]);
                    RectTransform listTitleRt = view.title.rectTransform;
                    if (listTitleRt.anchorMax.y < 0.9f || listTitleRt.anchoredPosition.y > 0f)
                        throw new InvalidOperationException("list modal title not anchored top: " + listModalNames[i]);
                    // 列表视口必须有 RectMask2D，否则行会溢出面板（用 Mask 的 stencil 在离屏渲染下会失效）。
                    if (view.viewport.GetComponent<RectMask2D>() == null)
                        throw new InvalidOperationException("list modal viewport missing RectMask2D: " + listModalNames[i]);

                    // 运行时行为：填入 3 行数据后应生成 3 行实例，且空态隐藏。
                    var sample = new System.Collections.Generic.List<ListRowData>();
                    for (int r = 0; r < 3; r++)
                        sample.Add(new ListRowData
                        {
                            rank = r + 1,
                            title = "示例" + r,
                            subtitle = "说明",
                            value = "100",
                            progress = 0.5f,
                            progressText = "1/2",
                            icon = true
                        });
                    view.SetRows(sample);
                    int spawned = view.content.childCount - 1; // 减去行模板自身
                    if (spawned != 3)
                        throw new InvalidOperationException($"list modal row spawn wrong in {listModalNames[i]}: {spawned}");
                    if (view.emptyNode != null && view.emptyNode.activeSelf)
                        throw new InvalidOperationException("list modal empty state should hide when rows exist: " + listModalNames[i]);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(inst);
                }
            }

            // 布局校验 7：图鉴二级网格页，40 个静态鱼格按分类共用坐标。
            if (asm.galleryGridPrefab == null)
                throw new InvalidOperationException("UIAssembly galleryGridPrefab missing");
            ModalView gridView = asm.galleryGridPrefab.GetComponentInChildren<ModalView>(true);
            if (gridView == null || gridView.card == null || gridView.title == null || gridView.close == null ||
                gridView.backdrop == null || gridView.primary == null || gridView.secondary == null)
                throw new InvalidOperationException("GalleryGridModal refs incomplete");
            if (gridView.card.sizeDelta.x <= 0f || gridView.card.sizeDelta.x > 1000f ||
                gridView.card.sizeDelta.y <= 0f || gridView.card.sizeDelta.y > 1600f)
                throw new InvalidOperationException("GalleryGridModal card size invalid");

            Transform gridContent = null;
            Transform gridViewport = null;
            foreach (Transform t in asm.galleryGridPrefab.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Viewport") gridViewport = t;
                if (t.name == "Content" && t.parent != null && t.parent.name == "Viewport") gridContent = t;
            }
            if (gridContent == null || gridViewport == null)
                throw new InvalidOperationException("GalleryGridModal content/viewport missing");
            if (gridViewport.GetComponent<RectMask2D>() == null)
                throw new InvalidOperationException("GalleryGridModal viewport missing RectMask2D");

            var cells = new System.Collections.Generic.List<Transform>();
            foreach (Transform child in gridContent)
                if (child.name.StartsWith("Cell_")) cells.Add(child);
            if (cells.Count != UILayoutFactory.GalleryGridCellCount)
                throw new InvalidOperationException($"GalleryGridModal cell count wrong: {cells.Count}");

            var colX = new System.Collections.Generic.HashSet<float>();
            var rowY = new System.Collections.Generic.HashSet<float>();
            foreach (Transform cell in cells)
            {
                RectTransform rt = cell as RectTransform;
                if (rt == null) throw new InvalidOperationException("gallery cell is not a RectTransform: " + cell.name);
                colX.Add(Mathf.Round(rt.anchoredPosition.x));
                rowY.Add(Mathf.Round(rt.anchoredPosition.y));
                if (cell.GetComponent<Image>() == null)
                    throw new InvalidOperationException("gallery cell missing frame image: " + cell.name);
                GalleryCellView cellView = cell.GetComponent<GalleryCellView>();
                if (cellView == null || cellView.icon == null || cellView.label == null)
                    throw new InvalidOperationException("gallery cell missing GalleryCellView refs: " + cell.name);
                if (cellView.category < 0 || cellView.category >= GalleryCatalog.CategoryCount)
                    throw new InvalidOperationException("gallery cell category invalid: " + cell.name);
                if (cellView.icon.sprite == null)
                    throw new InvalidOperationException("gallery cell missing fish sprite: " + cell.name);
                if (string.IsNullOrEmpty(cellView.label.text))
                    throw new InvalidOperationException("gallery cell missing name: " + cell.name);
            }
            if (colX.Count != UILayoutFactory.GalleryGridColumns)
                throw new InvalidOperationException($"GalleryGridModal column count wrong: {colX.Count}");
            // 位置按分类内序号计算，只需容纳最大分类（鱼类 12 个 = 4 行）。
            int expectedRows = Mathf.CeilToInt(GalleryCatalog.MaxCategoryCount / (float)UILayoutFactory.GalleryGridColumns);
            if (rowY.Count != expectedRows)
                throw new InvalidOperationException($"GalleryGridModal row count wrong: {rowY.Count}");

            // 40 个分类格子必须一一覆盖 GalleryCatalog 的 atlasIndex。
            var seen = new System.Collections.Generic.HashSet<int>();
            foreach (Transform cell in cells)
            {
                GalleryCellView cellView = cell.GetComponent<GalleryCellView>();
                if (cellView == null || !seen.Add(cellView.atlasIndex))
                    throw new InvalidOperationException("gallery cell atlasIndex duplicate/missing: " + cell.name);
            }
            if (seen.Count != GalleryCatalog.SpeciesCount)
                throw new InvalidOperationException($"gallery atlasIndex count wrong: {seen.Count}");

            // 布局校验 8：图鉴一级目录的行必须整行可点（点进去才是二级网格页）。
            ListModalView galleryList = asm.listModalPrefabs[2].GetComponentInChildren<ListModalView>(true);
            if (galleryList == null || galleryList.rowTemplate == null || galleryList.rowTemplate.rowButton == null)
                throw new InvalidOperationException("gallery list row template missing rowButton");

            // 两个场景都要校验：主界面场景 bootPage=Main，游戏界面场景 bootPage=Gameplay。
            ValidateOneScene(MainMenuScenePath, PageId.Main);
            ValidateOneScene(GameplayScenePath, PageId.Gameplay);

            EditorBuildSettingsScene[] buildScenes = EditorBuildSettings.scenes;
            if (buildScenes == null || buildScenes.Length != 2)
                throw new InvalidOperationException("Build Settings should hold exactly 2 scenes, got " +
                                                    (buildScenes == null ? 0 : buildScenes.Length));
            if (buildScenes[0].path != MainMenuScenePath || buildScenes[1].path != GameplayScenePath)
                throw new InvalidOperationException("Build Settings scene order wrong: " +
                                                    buildScenes[0].path + ", " + buildScenes[1].path);
            if (!buildScenes[0].enabled || !buildScenes[1].enabled)
                throw new InvalidOperationException("both scenes must be enabled in Build Settings");

            Debug.Log($"[CommonUITemplateBuilder] validation ok: pages={pageCount}, modals={modalCount}, listModals={asm.listModalPrefabs.Length}, galleryCells={UILayoutFactory.GalleryGridCellCount}, scenes=2");
        }
        catch (Exception e)
        {
            Debug.LogError("[CommonUITemplateBuilder] validation failed: " + e);
            throw;
        }
    }

    /// <summary>校验单个场景：GameBootstrap 引用齐全，且 bootPage 与场景职责一致。</summary>
    private static void ValidateOneScene(string scenePath, PageId expectedPage)
    {
        if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(scenePath) == null)
            throw new InvalidOperationException("scene missing: " + scenePath + "（先执行 Rebuild Scenes）");

        // 已经打开的就是这个场景时不要重复打开，否则编辑器会弹「是否保存当前场景」阻塞。
        if (EditorSceneManager.GetActiveScene().path != scenePath)
            EditorSceneManager.OpenScene(scenePath);

        GameBootstrap bootstrap = UnityEngine.Object.FindObjectOfType<GameBootstrap>();
        if (bootstrap == null) throw new InvalidOperationException("GameBootstrap missing in " + scenePath);

        var bootSo = new SerializedObject(bootstrap);
        foreach (string name in new[] { "config", "theme", "tasks", "canvasPrefab", "platform" })
            if (bootSo.FindProperty(name).objectReferenceValue == null)
                throw new InvalidOperationException("GameBootstrap." + name + " is null in " + scenePath);

        PageId actual = (PageId)bootSo.FindProperty("bootPage").enumValueIndex;
        if (actual != expectedPage)
            throw new InvalidOperationException($"{scenePath} bootPage should be {expectedPage}, got {actual}");
    }

    /// <summary>运行时冒烟：实例化骨架和所有独立部件，模拟完整装配，捕获脚本/字体异常。</summary>
    public static void SmokeInstantiateBatch()
    {
        try
        {
            SmokeInstantiate();
            EditorApplication.Exit(0);
        }
        catch (Exception e)
        {
            Debug.LogError("[CommonUITemplateBuilder] smoke failed: " + e);
            EditorApplication.Exit(1);
        }
    }

    /// <summary>冒烟主体（不退出编辑器）：工程被编辑器占用时可在编辑器里直接调用。</summary>
    public static void SmokeInstantiate()
    {
        var instances = new System.Collections.Generic.List<GameObject>();
        try
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFolder + "/CommonCanvas.prefab");
            if (prefab == null) throw new InvalidOperationException("CommonCanvas.prefab missing");

            int behaviourCount = 0;
            string[] partPaths = Directory.GetFiles(Path.GetFullPath(PartsFolder), "*.prefab", SearchOption.TopDirectoryOnly);
            instances.Add((GameObject)PrefabUtility.InstantiatePrefab(prefab));
            foreach (string pp in partPaths)
            {
                string assetPath = PartsFolder + "/" + Path.GetFileName(pp);
                GameObject partPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                if (partPrefab == null) throw new InvalidOperationException("part prefab missing: " + assetPath);
                instances.Add((GameObject)PrefabUtility.InstantiatePrefab(partPrefab));
            }

            foreach (GameObject instance in instances)
            {
                foreach (Transform child in instance.GetComponentsInChildren<Transform>(true))
                {
                    foreach (var b in child.GetComponents<MonoBehaviour>())
                    {
                        if (b == null) throw new InvalidOperationException("missing script on " + child.name);
                        behaviourCount++;
                    }
                    foreach (var text in child.GetComponents<TMPro.TMP_Text>())
                    {
                        if (text.font == null) throw new InvalidOperationException("TMP_Text without font on " + child.name);
                        if (!IsFontAssetComplete(text.font))
                            throw new InvalidOperationException("TMP_Text font atlas incomplete on " + child.name);
                    }
                }
            }
            if (instances[0].GetComponent<CommonUIRoot>() == null)
                throw new InvalidOperationException("CommonUIRoot missing after instantiate");
            Debug.Log($"[CommonUITemplateBuilder] smoke ok: behaviours={behaviourCount}, parts={partPaths.Length}");
        }
        catch (Exception e)
        {
            Debug.LogError("[CommonUITemplateBuilder] smoke failed: " + e);
            throw;
        }
        finally
        {
            foreach (GameObject go in instances)
                if (go != null) UnityEngine.Object.DestroyImmediate(go);
        }
    }

    /// <summary>
    /// 只强制重建三个通用弹窗 prefab（Modal0/1/2），其余 part 保持用户修改不动。
    /// 用于弹窗内部结构（开关行、标签等）在代码里改过之后，同步到已存在的 prefab。
    /// </summary>
    public static void RebuildModalsBatch()
    {
        try
        {
            RebuildModalsOnly();
            Debug.Log("[CommonUITemplateBuilder] modals rebuilt succeeded");
            EditorApplication.Exit(0);
        }
        catch (Exception e)
        {
            Debug.LogError("[CommonUITemplateBuilder] modals rebuild failed: " + e);
            EditorApplication.Exit(1);
        }
    }

    /// <summary>
    /// 重建三个通用弹窗 prefab 的实现（不退出编辑器、不重建场景），
    /// 可在批处理或运行中的编辑器里调用。
    /// </summary>
    public static void RebuildModalsOnly()
    {
        TMP_FontAsset font = BuildFontAsset();
        Sprite rounded = BuildSpriteAsset(ArtFolder + "/ui_rounded.asset", true);
        Sprite circle = BuildSpriteAsset(ArtFolder + "/ui_circle.asset", false);
        GameConfig config = BuildConfig();
        UITheme theme = BuildTheme(font, rounded, circle);

        for (int i = 0; i < 3; i++)
        {
            string path = PartsFolder + "/Modal" + i + ".prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null)
            {
                if (!AssetDatabase.DeleteAsset(path))
                    throw new InvalidOperationException("failed to delete modal part: " + path);
                Debug.Log("[CommonUITemplateBuilder] deleted for rebuild: " + path);
            }
        }

        // 只重建弹窗：其它 part 与场景都不动。
        string[] modalPaths = BuildModalParts(theme, font, rounded, config);
        RefreshShellModalRefs(modalPaths);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    /// <summary>骨架已存在时，把最新的弹窗 prefab 引用同步回 UIAssembly（prefab 重建后 GUID 会变）。</summary>
    private static void RefreshShellModalRefs(string[] modalPaths, string[] listModalPaths = null,
        string galleryGridPath = null)
    {
        const string shellPath = PrefabFolder + "/CommonCanvas.prefab";
        GameObject shell = AssetDatabase.LoadAssetAtPath<GameObject>(shellPath);
        if (shell == null) return;
        UIAssembly asm = shell.GetComponent<UIAssembly>();
        if (asm == null) return;
        // 传 null 表示「这一类没动」，保留骨架里已有的引用，避免被清空。
        if (modalPaths != null) asm.modalPrefabs = LoadAll(modalPaths);
        if (listModalPaths != null) asm.listModalPrefabs = LoadAll(listModalPaths);
        if (galleryGridPath != null) asm.galleryGridPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(galleryGridPath);
        EditorUtility.SetDirty(asm);
        Debug.Log("[CommonUITemplateBuilder] shell modal refs refreshed");
    }

    /// <summary>
    /// 只强制重建排行榜 / 任务 / 图鉴三个列表弹窗与行模板 prefab，
    /// 其余 part 保持用户修改不动。用于弹窗排版调整后同步代码改动。
    /// </summary>
    public static void RebuildListModalsBatch()
    {
        try
        {
            RebuildListModalsOnly();
            Debug.Log("[CommonUITemplateBuilder] list modals rebuilt succeeded");
            EditorApplication.Exit(0);
        }
        catch (Exception e)
        {
            Debug.LogError("[CommonUITemplateBuilder] list modals rebuild failed: " + e);
            EditorApplication.Exit(1);
        }
    }

    /// <summary>
    /// 图鉴接入 40 种海产后的完整重建：删掉五个旧 part（含二级网格），
    /// 再走 BuildAll 重建 CommonCanvas / 场景，保证 prefab GUID 变化后引用不断。
    /// </summary>
    public static void RebuildGalleryFull()
    {
        string[] names = { "ListRow", "ListRankModal", "ListTaskModal", "ListGalleryModal", "GalleryGridModal" };
        foreach (string name in names)
        {
            string path = PartsFolder + "/" + name + ".prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) continue;
            if (!AssetDatabase.DeleteAsset(path))
                throw new InvalidOperationException("failed to delete gallery part: " + path);
            Debug.Log("[CommonUITemplateBuilder] deleted for gallery rebuild: " + path);
        }

        BuildAll();
        Debug.Log("[CommonUITemplateBuilder] gallery rebuilt with 40 species");
    }

    /// <summary>重建列表弹窗与行模板 prefab 的实现（不退出编辑器、不重建场景）。</summary>
    public static void RebuildListModalsOnly()
    {
        TMP_FontAsset font = BuildFontAsset();
        Sprite rounded = BuildSpriteAsset(ArtFolder + "/ui_rounded.asset", true);
        Sprite circle = BuildSpriteAsset(ArtFolder + "/ui_circle.asset", false);
        UITheme theme = BuildTheme(font, rounded, circle);

        string[] names = { "ListRow", "ListRankModal", "ListTaskModal", "ListGalleryModal", "GalleryGridModal" };
        foreach (string name in names)
        {
            string path = PartsFolder + "/" + name + ".prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) continue;
            if (!AssetDatabase.DeleteAsset(path))
                throw new InvalidOperationException("failed to delete list modal part: " + path);
            Debug.Log("[CommonUITemplateBuilder] deleted for rebuild: " + path);
        }

        string[] listModalPaths = BuildListModalParts(theme, font, rounded, circle);
        // 图鉴二级网格页跟着一起重建：它和一级目录的行样式、格子排版是同一批改动。
        string galleryGridPath = SaveOrKeepPart("GalleryGridModal",
            p => UILayoutFactory.BuildGalleryGridModal(p, theme, font, rounded, circle));
        RefreshShellModalRefs(null, listModalPaths, galleryGridPath);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    /// <summary>
    /// 任务入口 + 任务弹窗合并后的一次性重建：删掉受影响的 part（任务条、主页面、行模板、三个列表弹窗），
    /// 再整体重建 prefab / 场景 / 烘焙，保证场景里的实例引用的是新结构。
    /// </summary>
    public static void RebuildTaskArea()
    {
        string[] names = { "TaskFloat", "MainPage", "ListRow", "ListRankModal", "ListTaskModal", "ListGalleryModal" };
        foreach (string name in names)
        {
            string path = PartsFolder + "/" + name + ".prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) continue;
            if (!AssetDatabase.DeleteAsset(path))
                throw new InvalidOperationException("failed to delete part: " + path);
            Debug.Log("[CommonUITemplateBuilder] deleted for rebuild: " + path);
        }

        BuildAll();
        Debug.Log("[CommonUITemplateBuilder] task area rebuilt (task bar + task modal)");
    }

    /// <summary>
    /// 只强制重建布局相关的 prefab（HudBar + 7 个页面 + TaskFloat），其余 part 保持用户修改不动。
    /// 用于排版调整后同步代码改动到 prefab，同时仍保护弹窗/Toast/特效层的手工编辑。
    /// </summary>
    public static void RebuildLayoutsBatch()
    {
        try
        {
            string[] layoutParts =
            {
                "HudBar", "MainPage", "GameplayPage", "ResultPage",
                "RankPage", "TaskPage", "GalleryPage", "ShopPage", "TaskFloat"
            };
            foreach (string name in layoutParts)
            {
                string path = PartsFolder + "/" + name + ".prefab";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null)
                {
                    if (!AssetDatabase.DeleteAsset(path))
                        throw new InvalidOperationException("failed to delete layout part: " + path);
                    Debug.Log("[CommonUITemplateBuilder] deleted for rebuild: " + path);
                }
            }
            BuildAll();
            Debug.Log("[CommonUITemplateBuilder] layouts rebuilt succeeded");
            EditorApplication.Exit(0);
        }
        catch (Exception e)
        {
            Debug.LogError("[CommonUITemplateBuilder] layouts rebuild failed: " + e);
            EditorApplication.Exit(1);
        }
    }

    public static void BuildAllBatch()
    {
        try
        {
            BuildAll();
            Debug.Log("[CommonUITemplateBuilder] batch build succeeded");
            EditorApplication.Exit(0);
        }
        catch (Exception e)
        {
            Debug.LogError("[CommonUITemplateBuilder] batch build failed: " + e);
            EditorApplication.Exit(1);
        }
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int slash = path.LastIndexOf('/');
        string parent = slash > 0 ? path.Substring(0, slash) : "Assets";
        string name = path.Substring(slash + 1);
        if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, name);
    }

    private static void EnsureTmpEssentials()
    {
        if (AssetDatabase.IsValidFolder("Assets/TextMesh Pro")) { AssetDatabase.Refresh(); return; }
        string package = TMP_EditorUtility.packageFullPath;
        string path = package + "/Package Resources/TMP Essential Resources.unitypackage";
        if (!File.Exists(path))
            throw new FileNotFoundException("TMP Essential Resources not found", path);
        AssetDatabase.ImportPackage(path, false);
        AssetDatabase.Refresh();
        Debug.Log("[CommonUITemplateBuilder] imported TMP essential resources");
    }

    private const string FontAssetPath = UiSettingsFolder + "/FZZZHONGJW_SDF.asset";
    private const string SourceFontPath = "Assets/Fonts/FZZZHONGJW.TTF";

    /// <summary>动态图集模式下无需预烘焙字符；保留常量仅为向后兼容，不再参与构建。</summary>
    private const string RequiredChars = "";

    private static TMP_FontAsset BuildFontAsset()
    {
        // 移除旧动态字体资产，避免继续被预制体/设置引用。
        const string legacyPath = UiSettingsFolder + "/NotoSansSC_SDF.asset";
        if (AssetDatabase.LoadMainAssetAtPath(legacyPath) != null) AssetDatabase.DeleteAsset(legacyPath);

        Font source = AssetDatabase.LoadAssetAtPath<Font>(SourceFontPath);
        if (source == null) throw new InvalidOperationException("missing " + SourceFontPath);

        // 动态图集：运行时按需补入任意字符，改文案不需要重新烘焙。
        // 若已存在完整的动态字体资产则直接复用（Build All 不覆盖手动修改）。
        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
        if (font != null && IsFontAssetComplete(font))
        {
            // 兼容旧工程：若历史资产被锁为 Static，改回 Dynamic 让文案可自由编辑。
            if (font.atlasPopulationMode != AtlasPopulationMode.Dynamic)
            {
                font.atlasPopulationMode = AtlasPopulationMode.Dynamic;
                EditorUtility.SetDirty(font);
                AssetDatabase.SaveAssets();
                Debug.Log("[CommonUITemplateBuilder] font switched to Dynamic: " + FontAssetPath);
            }
            return font;
        }
        if (font != null) AssetDatabase.DeleteAsset(FontAssetPath);

        font = TMP_FontAsset.CreateFontAsset(source, 48, 5,
            GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, false);
        if (font == null) throw new InvalidOperationException("CreateFontAsset failed for " + SourceFontPath);
        font.name = "FZZZHONGJW_SDF";
        font.atlasPopulationMode = AtlasPopulationMode.Dynamic;

        AssetDatabase.CreateAsset(font, FontAssetPath);

        // 图集纹理与材质必须显式存为子资产，否则序列化后引用变 {fileID: 0}。
        // 动态模式下图集会随补字扩容，子资产关系保持不变。
        Texture2D atlas = font.atlasTexture;
        if (atlas == null) throw new InvalidOperationException("font atlas texture missing");
        atlas.name = font.name + " Atlas";
        AssetDatabase.AddObjectToAsset(atlas, font);

        Material material = font.material;
        if (material == null) throw new InvalidOperationException("font material missing");
        material.name = font.name + " Material";
        AssetDatabase.AddObjectToAsset(material, font);

        EditorUtility.SetDirty(font);
        EditorUtility.SetDirty(atlas);
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(FontAssetPath);
        Debug.Log("[CommonUITemplateBuilder] TMP dynamic font asset created: " + FontAssetPath);
        return font;
    }

    private static bool IsFontAssetComplete(TMP_FontAsset font)
    {
        if (font == null || font.atlasTexture == null || font.material == null) return false;
        // 动态图集按需补字，不要求 characterTable 预先非空；只需图集与材质引用有效。
        if (font.atlasPopulationMode == AtlasPopulationMode.Static &&
            (font.characterTable == null || font.characterTable.Count == 0)) return false;
        return true;
    }

    private static void AssignDefaultFont(TMP_FontAsset font)
    {
        TMP_Settings settings = TMP_Settings.instance;
        if (settings == null || font == null) return;
        var so = new SerializedObject(settings);
        var prop = so.FindProperty("m_defaultFontAsset");
        if (prop == null) return;
        prop.objectReferenceValue = font;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(settings);
    }

    private static Sprite BuildSpriteAsset(string path, bool rounded)
    {
        Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (existing != null) return existing;

        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = rounded ? "ui_rounded" : "ui_circle",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color[size * size];
        float radius = rounded ? 12f : size * 0.5f;
        Vector2 center = new Vector2(size * 0.5f, size * 0.5f);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool inside;
                if (rounded)
                {
                    float dx = Mathf.Max(Mathf.Abs(x + 0.5f - center.x) - (center.x - radius), 0f);
                    float dy = Mathf.Max(Mathf.Abs(y + 0.5f - center.y) - (center.y - radius), 0f);
                    inside = dx * dx + dy * dy <= radius * radius;
                }
                else
                {
                    inside = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), center) <= radius;
                }
                pixels[y * size + x] = inside ? Color.white : Color.clear;
            }
        }
        texture.SetPixels(pixels);
        texture.Apply();
        AssetDatabase.CreateAsset(texture, path);

        Vector4 border = rounded ? new Vector4(16f, 16f, 16f, 16f) : Vector4.zero;
        Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f),
            100f, 0, SpriteMeshType.FullRect, border);
        sprite.name = texture.name;
        AssetDatabase.AddObjectToAsset(sprite, texture);
        AssetDatabase.ImportAsset(path);
        return sprite;
    }

    private static GameConfig BuildConfig()
    {
        const string path = UiSettingsFolder + "/GameConfig.asset";
        GameConfig config = AssetDatabase.LoadAssetAtPath<GameConfig>(path);
        if (config != null) return config;
        config = ScriptableObject.CreateInstance<GameConfig>();
        AssetDatabase.CreateAsset(config, path);
        return config;
    }

    private static TaskConfig BuildTasks()
    {
        const string path = UiSettingsFolder + "/TaskConfig.asset";
        TaskConfig config = AssetDatabase.LoadAssetAtPath<TaskConfig>(path);
        if (config != null) return config;
        config = ScriptableObject.CreateInstance<TaskConfig>();
        config.tasks = new[]
        {
            new TaskDef { id = "TASK-001", trigger = "game_start", title = "完成一局经典模式", target = 1, rewardCoins = 20 },
            new TaskDef { id = "TASK-002", trigger = "share_friend", title = "分享给好友", target = 1, rewardTickets = 1 },
            new TaskDef { id = "TASK-003", trigger = "game_fail", title = "挑战一次", target = 1, rewardCoins = 10 }
        };
        AssetDatabase.CreateAsset(config, path);
        return config;
    }

    private const string CatchPondFolder = "Assets/Art/UI/CatchPond";
    private const string PopupFolder = "Assets/Art/UI/Popups";

    private static Sprite LoadCatchPond(string name)
    {
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(CatchPondFolder + "/" + name + ".png");
        if (sprite == null) Debug.LogWarning("[CommonUITemplateBuilder] missing catch-pond sprite: " + name);
        return sprite;
    }

    private static Sprite LoadPopupArt(string name)
    {
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(PopupFolder + "/" + name + ".png");
        if (sprite == null) Debug.LogWarning("[CommonUITemplateBuilder] missing popup sprite: " + name);
        return sprite;
    }

    /// <summary>
    /// 用与局内相同的独立鱼图，文件编号与图鉴编号一致。
    /// </summary>
    private static Sprite[] LoadGalleryFishSprites()
    {
        var result = new Sprite[GalleryCatalog.SpeciesCount];
        for (int i = 0; i < result.Length; i++)
            result[i] = UIArtLibrary.Load("fish_kind" + i);
        return result;
    }

    private static UITheme BuildTheme(TMP_FontAsset font, Sprite rounded, Sprite circle)
    {
        const string path = UiSettingsFolder + "/UITheme.asset";
        UITheme theme = AssetDatabase.LoadAssetAtPath<UITheme>(path);
        if (theme == null)
        {
            theme = ScriptableObject.CreateInstance<UITheme>();
            AssetDatabase.CreateAsset(theme, path);
        }
        theme.font = font;
        theme.roundedSprite = rounded;
        theme.circleSprite = circle;

        // 卡通海洋主题：九宫格贴图 + 原画素材 + 暖色板。配色只在这一处集中设置。
        theme.pillSprite = LoadGenerated("ui_pill_brown");
        theme.cardSprite = LoadGenerated("ui_card_cream");
        theme.yellowButtonSprite = LoadGenerated("ui_btn_yellow");
        theme.greenButtonSprite = LoadGenerated("ui_btn_green");
        theme.gearSprite = LoadGenerated("ui_gear");

        // 玩法页：奶油底板 / 深棕条 / 道具卡 / 空篓格 / 绿色角标 / 鱼塘外框。
        theme.boardSprite = LoadGenerated("ui_board_cream");
        theme.barSprite = LoadGenerated("ui_bar_dark");
        theme.toolSprite = LoadGenerated("ui_tool_card");
        theme.slotSprite = LoadGenerated("ui_slot_light");
        theme.badgeSprite = LoadGenerated("ui_badge_green");
        theme.pondSprite = LoadGenerated("ui_pond");

        theme.mainBackground = UIArtLibrary.Load("bg_main");
        theme.iconEnergy = UIArtLibrary.Load("ico_energy");
        theme.iconTicket = UIArtLibrary.Load("ico_ticket");
        theme.iconCoin = UIArtLibrary.Load("ico_coin");
        theme.iconShare = UIArtLibrary.Load("ico_share");
        theme.iconShop = UIArtLibrary.Load("ico_shop");
        theme.iconBell = UIArtLibrary.Load("ico_bell");
        theme.iconGift = UIArtLibrary.Load("ico_gift");
        theme.iconRank = UIArtLibrary.Load("ico_rank");
        theme.iconTask = UIArtLibrary.Load("ico_task");
        theme.iconGallery = UIArtLibrary.Load("ico_gallery");
        theme.iconClose = UIArtLibrary.Load("ico_close");
        theme.iconBack = UIArtLibrary.Load("ico_back");
        MainMenuBuilder.LoadArt(theme);

        // 海产按原始文件编号选择。
        int[] seaKinds = { 0, 1, 2, 3, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 34 };
        theme.seaFishSprites = new Sprite[seaKinds.Length];
        for (int i = 0; i < seaKinds.Length; i++)
            theme.seaFishSprites[i] = UIArtLibrary.Load("fish_kind" + seaKinds[i]);

        // 图鉴和玩法共用原始单张贴图。
        theme.galleryFishSprites = LoadGalleryFishSprites();

        // 其余贴图是淡水鱼类及水生植物。
        int[] riverKinds = { 4, 5, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32, 33, 35, 36, 37, 38, 39 };
        theme.riverFishSprites = new Sprite[riverKinds.Length];
        for (int i = 0; i < riverKinds.Length; i++)
            theme.riverFishSprites[i] = UIArtLibrary.Load("fish_kind" + riverKinds[i]);
        theme.customerSprites = new Sprite[4];
        for (int i = 0; i < 4; i++) theme.customerSprites[i] = UIArtLibrary.Load("customer" + i);
        theme.toolSprites = new[]
        {
            UIArtLibrary.Load("tool_remove"),
            UIArtLibrary.Load("tool_basket"),
            UIArtLibrary.Load("tool_shuffle"),
            UIArtLibrary.Load("tool_quake")
        };

        // 两种场景的底图和装饰在对应 Prefab 中。鱼篓、顶栏和工具栏美术由主题提供。
        theme.sceneBasket       = LoadCatchPond("junei_06");
        theme.sceneToolSprites  = new[]
        {
            LoadCatchPond("junei_12"), // 移除
            LoadCatchPond("junei_11"), // 鱼篓
            LoadCatchPond("junei_10"), // 打乱
            LoadCatchPond("junei_09"), // 地震
        };
        theme.sceneStatFrame    = LoadCatchPond("junei_13");
        theme.sceneIconTicket   = LoadCatchPond("junei_14");
        theme.sceneIconCoin     = LoadCatchPond("junei_15");
        theme.sceneIconStamina  = LoadCatchPond("junei_16");
        theme.sceneIconGear     = LoadCatchPond("junei_17");

        // 弹窗：剪贴板主体 + 独立标题牌 + 项目木牌按钮。
        theme.popupBoardSprite  = LoadPopupArt("popup_board");
        theme.popupHeaderSprite = LoadPopupArt("popup_board_header");
        theme.popupCloseSprite  = LoadPopupArt("popup_close");
        theme.popupRowSprite    = LoadPopupArt("popup_row");
        theme.popupButtonSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/MainMenu/mode_button.png");

        theme.pageBackground = new Color(0.94f, 0.92f, 0.80f, 1f);
        theme.cardBackground = new Color(0.99f, 0.95f, 0.85f, 1f);
        theme.barBackground = new Color(0.54f, 0.33f, 0.21f, 1f);
        theme.buttonBackground = new Color(1f, 0.80f, 0.32f, 1f);
        theme.primary = new Color(0.43f, 0.27f, 0.15f, 1f);
        theme.success = new Color(0.50f, 0.78f, 0.25f, 1f);
        theme.warning = new Color(1f, 0.78f, 0.12f, 1f);
        theme.textPrimary = new Color(0.29f, 0.21f, 0.13f, 1f);
        theme.textSecondary = new Color(0.54f, 0.45f, 0.33f, 1f);
        theme.backdrop = new Color(0.16f, 0.10f, 0.04f, 0.62f);
        theme.placeholder = new Color(0.86f, 0.80f, 0.66f, 1f);
        theme.dotColor = new Color(0.91f, 0.29f, 0.24f, 1f);
        theme.captionText = new Color(1f, 0.98f, 0.92f, 1f);
        theme.pondWater = new Color(0.44f, 0.74f, 0.70f, 1f);

        EditorUtility.SetDirty(theme);
        return theme;
    }

    /// <summary>取程序化生成的九宫格贴图（UIArtLibrary.BuildGenerated 产出）。</summary>
    private static Sprite LoadGenerated(string name)
    {
        return AssetDatabase.LoadAssetAtPath<Sprite>(UIArtLibrary.GenFolder + "/" + name + ".asset");
    }

    /// <summary>
    /// 生成一套独立子 prefab（每个页面/弹窗/组件可单独在编辑器里修改），
    /// 再生成只持有引用的 CommonCanvas 骨架。已存在的子 prefab 不覆盖，保护手动修改。
    /// </summary>
    private static void BuildCanvasPrefab(UITheme theme, GameConfig config)
    {
        TMP_FontAsset font = theme.ResolvedFont;
        Sprite rounded = theme.roundedSprite;

        // 仅生成缺失的子 prefab；已存在则跳过，绝不覆盖用户在编辑器里的修改。
        string hudPath = SaveOrKeepPart("HudBar", p => UILayoutFactory.BuildHud(p, theme, font, rounded));
        string[] pagePaths = BuildPageParts(theme, font, rounded);
        string[] modalPaths = BuildModalParts(theme, font, rounded, config);
        string[] listModalPaths = BuildListModalParts(theme, font, rounded, theme.circleSprite);
        string galleryGridPath = SaveOrKeepPart("GalleryGridModal",
            p => UILayoutFactory.BuildGalleryGridModal(p, theme, font, rounded, theme.circleSprite));
        string taskFloatPath = SaveOrKeepPart("TaskFloat", p => UILayoutFactory.BuildTaskFloat(p, theme, font, rounded));
        string toastPath = SaveOrKeepPart("Toast", p => UILayoutFactory.BuildToast(p, theme, font, rounded));
        string ticketPath = SaveOrKeepPart("TicketDropLayer", p =>
        {
            TicketDropView drop = UILayoutFactory.BuildLayer<TicketDropView>("TicketDropLayer", p);
            Image art = drop.ticketTemplate != null ? drop.ticketTemplate.GetComponent<Image>() : null;
            if (art != null)
            {
                art.sprite = theme.circleSprite;
                art.color = theme.primary;
            }
        });
        EnsureTicketTemplate(ticketPath);
        string rewardPath = SaveOrKeepPart("RewardFxLayer", p => UILayoutFactory.BuildLayer<RewardFxView>("RewardFxLayer", p));

        BuildCanvasShell(hudPath, pagePaths, modalPaths, listModalPaths, galleryGridPath,
            taskFloatPath, toastPath, ticketPath, rewardPath, config);

        // Ade 运营按钮：Lyrics_Connect 同款静态挂载。幂等，只补挂缺失的脚本，
        // 不覆盖用户在 Inspector 里的其它修改；重建 MainPage.prefab 后也能自动恢复。
        EnsureAdeButtonsOnMainPage();
    }

    /// <summary>
    /// 把 Ade_Framework Features 里的按钮脚本静态挂到主界面功能节点上（与 Lyrics_Connect MenuUI.prefab 一致）。
    /// 幂等：节点上已有该脚本则跳过；只处理 BuildMainPage 生成的那批节点。
    /// </summary>
    private static void EnsureAdeButtonsOnMainPage()
    {
        var bindings = new (string node, System.Type script)[]
        {
            ("ShareFriend", typeof(ShareBut)),
            ("Shop",        typeof(IntegralGuideBut)),
            ("Subscribe",   typeof(FeedBut)),
            ("EntryReward", typeof(SidebarBut)),
            // 排行榜 / 任务 / 图鉴用工程自研弹窗（CommonUIRoot.Actions），不挂 Ade 按钮脚本。
        };

        string path = PartsFolder + "/MainPage.prefab";
        GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (root == null) return;

        bool dirty = false;
        foreach (var b in bindings)
        {
            Transform node = FindDeepChild(root.transform, b.node);
            if (node == null) continue;
            if (node.GetComponent(b.script) != null) continue;
            node.gameObject.AddComponent(b.script);
            dirty = true;
        }
        if (dirty)
        {
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Debug.Log("[CommonUITemplateBuilder] Ade buttons mounted on MainPage.prefab");
        }
    }

    private static Transform FindDeepChild(Transform root, string name)
    {
        if (root.name == name) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform hit = FindDeepChild(root.GetChild(i), name);
            if (hit != null) return hit;
        }
        return null;
    }

    /// <summary>
    /// 强制重建局内两个部件（GameplayPage / HudBar）。
    /// SaveOrKeepPart 对已存在的 prefab 一律保留，导致局内布局代码改了也不生效；
    /// 这里显式删掉旧 prefab 再走正常构建链。二者都在 git 里，可随时回退。
    /// </summary>
    [MenuItem("Tools/Common UI Template/Rebuild Gameplay Parts")]
    public static void RebuildGameplayParts()
    {
        AssetDatabase.DeleteAsset(PartsFolder + "/GameplayPage.prefab");
        AssetDatabase.DeleteAsset(PartsFolder + "/HudBar.prefab");
        BuildAll();
        Debug.Log("[CommonUITemplateBuilder] gameplay parts rebuilt");
    }

    /// <summary>
    /// 幂等补挂兑换票模板：旧 TicketDropLayer.prefab 里没有静态模板（票全靠代码生成），
    /// 重建时保留用户其它修改，只补上缺失的 FallingTicket 模板并写回引用。
    /// </summary>
    private static void EnsureTicketTemplate(string path)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) return;
        TicketDropView drop = prefab.GetComponent<TicketDropView>();
        if (drop == null) return;
        if (drop.ticketTemplate != null) return;

        RectTransform layer = drop.layer != null ? drop.layer : prefab.GetComponent<RectTransform>();
        if (layer == null) return;

        GameObject host = PrefabUtility.LoadPrefabContents(path);
        try
        {
            TicketDropView hostDrop = host.GetComponent<TicketDropView>();
            RectTransform hostLayer = hostDrop != null && hostDrop.layer != null
                ? hostDrop.layer : host.GetComponent<RectTransform>();
            if (hostLayer == null) return;
            RectTransform template = UILayoutFactory.BuildFallingTicketTemplate(hostLayer);
            if (hostDrop != null)
            {
                hostDrop.layer = hostLayer;
                hostDrop.ticketTemplate = template;
            }
            PrefabUtility.SaveAsPrefabAsset(host, path);
            Debug.Log("[CommonUITemplateBuilder] added FallingTicket template to " + path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(host);
        }
    }

    /// <summary>在临时全屏父节点下构建单个部件，保存为独立 prefab。若目标已存在则原样保留。</summary>
    private static string SaveOrKeepPart(string name, System.Action<RectTransform> build)
    {
        string path = PartsFolder + "/" + name + ".prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null)
        {
            Debug.Log("[CommonUITemplateBuilder] keep existing part (not overwritten): " + path);
            return path;
        }

        GameObject host = new GameObject("_TempHost", typeof(RectTransform));
        RectTransform hostRt = (RectTransform)host.transform;
        hostRt.anchorMin = Vector2.zero;
        hostRt.anchorMax = Vector2.one;
        hostRt.offsetMin = Vector2.zero;
        hostRt.offsetMax = Vector2.zero;
        try
        {
            build(hostRt);
            if (hostRt.childCount == 0) throw new InvalidOperationException("part builder produced no root: " + name);
            GameObject part = hostRt.GetChild(0).gameObject;
            PrefabUtility.SaveAsPrefabAsset(part, path);
            Debug.Log("[CommonUITemplateBuilder] part saved: " + path);
            return path;
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(host);
        }
    }

    private static string[] BuildPageParts(UITheme theme, TMP_FontAsset font, Sprite sprite)
    {
        string[] paths = new string[7];
        // 每个页面里 NewPage 的 pageId 决定它在 pages[] 中的位置；按 id 命名保存。
        PageId[] ids = { PageId.Main, PageId.Gameplay, PageId.Result, PageId.Rank, PageId.Task, PageId.Gallery, PageId.Shop };
        foreach (PageId id in ids)
        {
            string name = id + "Page";
            paths[(int)id] = SaveOrKeepPart(name, p =>
            {
                UIView[] pages = new UIView[7];
                switch (id)
                {
                    case PageId.Main: UILayoutFactory.BuildMainPage(p, theme, font, sprite, pages); break;
                    case PageId.Gameplay: UILayoutFactory.BuildGameplayPage(p, theme, font, sprite, pages); break;
                    case PageId.Result: UILayoutFactory.BuildResultPage(p, theme, font, sprite, pages); break;
                    default:
                        BuildOneGenericPage(p, id, theme, font, sprite);
                        break;
                }
            });
        }
        return paths;
    }

    /// <summary>单独构建一个通用页面（BuildGenericPages 的单项版本）。</summary>
    private static void BuildOneGenericPage(Transform parent, PageId id, UITheme theme, TMP_FontAsset font, Sprite sprite)
    {
        string[] titlesById = { "排行榜", "任务", "图鉴", "积分商城" };
        PageId[] genericIds = { PageId.Rank, PageId.Task, PageId.Gallery, PageId.Shop };
        int slot = System.Array.IndexOf(genericIds, id);
        string title = slot >= 0 && slot < titlesById.Length ? titlesById[slot] : id.ToString();

        // 复用工厂里的通用页构建，但只保留目标 id 那一个。
        UIView[] pages = new UIView[7];
        UILayoutFactory.BuildGenericPagesForIds(parent, theme, font, sprite, pages, new[] { id });
    }

    private static string[] BuildModalParts(UITheme theme, TMP_FontAsset font, Sprite sprite, GameConfig config)
    {
        string[] paths = new string[3];
        for (int i = 0; i < paths.Length; i++)
        {
            string name = "Modal" + i;
            paths[i] = SaveOrKeepPart(name, p => UILayoutFactory.BuildModal(p, name, theme, font, sprite));
        }
        return paths;
    }

    /// <summary>
    /// 排行榜 / 任务 / 图鉴三个列表弹窗。行模板抽成独立 prefab（ListRow），
    /// 三个弹窗以嵌套 prefab 的方式引用同一份，改一处行样式三处生效。
    /// </summary>
    private static string[] BuildListModalParts(UITheme theme, TMP_FontAsset font, Sprite sprite, Sprite circle)
    {
        string rowPath = SaveOrKeepPart("ListRow",
            p => UILayoutFactory.BuildListRow(p, theme, font, sprite, circle));
        GameObject rowPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(rowPath);

        string[] names = { "ListRankModal", "ListTaskModal", "ListGalleryModal" };
        ListRowStyle[] styles = { ListRowStyle.Rank, ListRowStyle.Task, ListRowStyle.Gallery };
        float[] spacing = { 18f, 20f, 14f };

        string[] paths = new string[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            int index = i;
            paths[i] = SaveOrKeepPart(names[index], p =>
            {
                ListModalView view = UILayoutFactory.BuildListModal(p, names[index], theme, font,
                    sprite, circle, styles[index], spacing[index]);
                if (rowPrefab == null) return;
                // 把内嵌生成的行替换为 ListRow prefab 的嵌套实例，保持三个弹窗共用一份行样式。
                RectTransform content = view.content;
                ListRowView embedded = view.rowTemplate;
                GameObject nested = (GameObject)PrefabUtility.InstantiatePrefab(rowPrefab, content);
                nested.name = "ListRow";
                nested.transform.SetParent(content, false);
                nested.transform.SetSiblingIndex(0);
                nested.SetActive(false);
                if (embedded != null) UnityEngine.Object.DestroyImmediate(embedded.gameObject);
                ListRowView nestedView = nested.GetComponent<ListRowView>();
                view.rowTemplate = nestedView;
                // 在编辑期就把该弹窗的行排版固化下来（嵌套 prefab 的局部覆盖，不污染 ListRow.prefab），
                // 这样在编辑器里就能直接看出排行 / 任务 / 图鉴三种不同的行样式。
                if (nestedView != null)
                {
                    nestedView.ApplyStyle(styles[index]);
                    EditorUtility.SetDirty(nestedView);
                }
            });
        }
        return paths;
    }

    private static void BuildCanvasShell(string hudPath, string[] pagePaths, string[] modalPaths,
        string[] listModalPaths, string galleryGridPath, string taskFloatPath, string toastPath,
        string ticketPath, string rewardPath, GameConfig config)
    {
        const string path = PrefabFolder + "/CommonCanvas.prefab";
        // 骨架已存在则不覆盖（但同步一次最新的子 prefab 引用，避免新增部件后引用为空）。
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing != null && existing.GetComponent<UIAssembly>() != null)
        {
            UIAssembly oldAsm = existing.GetComponent<UIAssembly>();
            oldAsm.hudPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(hudPath);
            oldAsm.pagePrefabs = LoadAll(pagePaths);
            oldAsm.modalPrefabs = LoadAll(modalPaths);
            oldAsm.listModalPrefabs = LoadAll(listModalPaths);
            oldAsm.galleryGridPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(galleryGridPath);
            oldAsm.taskFloatPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(taskFloatPath);
            oldAsm.toastPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(toastPath);
            oldAsm.ticketDropPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ticketPath);
            oldAsm.rewardFxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(rewardPath);
            EditorUtility.SetDirty(oldAsm);
            AssetDatabase.SaveAssets();
            Debug.Log("[CommonUITemplateBuilder] keep existing shell (references refreshed): " + path);
            return;
        }

        // 旧版整棵内嵌骨架没有 UIAssembly：一次性迁移，删除后按新结构重建。
        if (existing != null) AssetDatabase.DeleteAsset(path);

        GameObject go = new GameObject("CommonCanvas", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CommonUIRoot), typeof(UIAssembly),
            typeof(CanvasScreenCameraBinder));

        // Screen Space - Camera + sortingOrder 100：池塘物件层保持在 UI 之下。
        Canvas canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.planeDistance = 1f;
        canvas.sortingOrder = 100;
        CanvasScaler scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = config.referenceResolution;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        RectTransform safe = UIWidgets.Rect("SafeArea", go.GetComponent<RectTransform>(), Vector2.zero, Vector2.one,
            Vector2.zero, Vector2.zero);
        safe.gameObject.AddComponent<SafeAreaFitter>();
        Image background = UIWidgets.Image("Background", safe, themeColor(config), null);
        background.raycastTarget = false;

        RectTransform parts = UIWidgets.Rect("Parts", safe, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        UIAssembly asm = go.GetComponent<UIAssembly>();
        asm.hudPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(hudPath);
        asm.pagePrefabs = LoadAll(pagePaths);
        asm.modalPrefabs = LoadAll(modalPaths);
        asm.listModalPrefabs = LoadAll(listModalPaths);
        asm.galleryGridPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(galleryGridPath);
        asm.taskFloatPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(taskFloatPath);
        asm.toastPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(toastPath);
        asm.ticketDropPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ticketPath);
        asm.rewardFxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(rewardPath);
        asm.partsRoot = parts;

        PrefabUtility.SaveAsPrefabAsset(go, path);
        UnityEngine.Object.DestroyImmediate(go);
        Debug.Log("[CommonUITemplateBuilder] shell prefab saved (references independent parts): " + path);
    }

    private static GameObject[] LoadAll(string[] paths)
    {
        if (paths == null) return null;
        var result = new GameObject[paths.Length];
        for (int i = 0; i < paths.Length; i++)
            result[i] = paths[i] != null ? AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]) : null;
        return result;
    }

    private static Color themeColor(GameConfig config)
    {
        UITheme theme = AssetDatabase.LoadAssetAtPath<UITheme>(UiSettingsFolder + "/UITheme.asset");
        return theme != null ? theme.pageBackground : new Color(0.08f, 0.09f, 0.14f, 1f);
    }

    /// <summary>生成两个场景：主界面（MainMenu）与游戏界面（Gameplay），并写回 Build Settings。</summary>
    private static void BuildScenes(GameConfig config, UITheme theme, TaskConfig tasks)
    {
        BuildOneScene(MainMenuScenePath, PageId.Main, config, theme, tasks);
        BuildOneScene(GameplayScenePath, PageId.Gameplay, config, theme, tasks);
        ApplyBuildSettings();
        Debug.Log("[CommonUITemplateBuilder] two scenes built: " + MainMenuScenePath + ", " + GameplayScenePath);
    }

    /// <summary>
    /// 生成单个场景：相机 + EventSystem + GameRoot（GameBootstrap）。
    /// 两个场景共用同一份 CommonCanvas 预制体，靠 GameBootstrap.bootPage 决定进场显示哪一页。
    /// </summary>
    private static void BuildOneScene(string scenePath, PageId bootPage,
        GameConfig config, UITheme theme, TaskConfig tasks)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var cameraGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        cameraGo.tag = "MainCamera";
        Camera camera = cameraGo.GetComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = bootPage == PageId.Gameplay
            ? new Color(0.05f, 0.03f, 0.06f, 1f)
            : new Color(0.04f, 0.05f, 0.08f, 1f);
        camera.orthographic = true;
        // 物件层是 PPU=100 的 SpriteRenderer，可见高度必须是 参考高/PPU = 19.2 世界单位，
        // 正交 size 取其一半。默认 size=5 只能覆盖 1000px，画面会被放大到 1.92 倍。
        camera.orthographicSize = config.referenceResolution.y / (2f * UILayoutFactory.SpritePixelsPerUnit);
        cameraGo.transform.position = new Vector3(0f, 0f, -10f);
        CanvasScreenCameraBinder.EnsurePhysicsRaycaster(camera);

        var eventGo = new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem),
            typeof(UnityEngine.EventSystems.StandaloneInputModule));

        var rootGo = new GameObject("GameRoot");
        MockPlatformServices platform = rootGo.AddComponent<MockPlatformServices>();
        GameBootstrap bootstrap = rootGo.AddComponent<GameBootstrap>();
        var so = new SerializedObject(bootstrap);
        so.FindProperty("config").objectReferenceValue = config;
        so.FindProperty("theme").objectReferenceValue = theme;
        so.FindProperty("tasks").objectReferenceValue = tasks;
        so.FindProperty("canvasPrefab").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFolder + "/CommonCanvas.prefab");
        so.FindProperty("platform").objectReferenceValue = platform;
        so.FindProperty("bootPage").enumValueIndex = (int)bootPage;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(scene, scenePath);
        Debug.Log($"[CommonUITemplateBuilder] scene saved: {scenePath} (bootPage={bootPage})");
    }

    /// <summary>把两个场景写进 Build Settings（MainMenu 为 0 号，即启动场景）。</summary>
    private static void ApplyBuildSettings()
    {
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(MainMenuScenePath, true),
            new EditorBuildSettingsScene(GameplayScenePath, true),
        };
    }

    /// <summary>
    /// 只重建两个场景并刷新 Build Settings（不退出编辑器，供一次性任务调用）。
    /// 旧版单场景 CommonUI.unity 会被删除：此时它已不是当前打开的场景，不会被占用。
    /// </summary>
    public static void BuildScenesOnly()
    {
        // 新建场景在 Play 模式下是不允许的，提前给出明确提示而不是抛 Unity 内部异常。
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("请先退出 Play 模式再重建场景");

        GameConfig config = AssetDatabase.LoadAssetAtPath<GameConfig>(UiSettingsFolder + "/GameConfig.asset");
        UITheme theme = AssetDatabase.LoadAssetAtPath<UITheme>(UiSettingsFolder + "/UITheme.asset");
        TaskConfig tasks = AssetDatabase.LoadAssetAtPath<TaskConfig>(UiSettingsFolder + "/TaskConfig.asset");
        if (config == null || theme == null || tasks == null)
            throw new InvalidOperationException("config/theme/tasks asset missing, run Build All first");

        BuildScenes(config, theme, tasks);

        // 场景建完只有 GameRoot，打开看不到东西；顺手把 UI 实体烘焙进去。
        UISceneBaker.BakeBoth();

        if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(LegacyScenePath) != null)
        {
            AssetDatabase.DeleteAsset(LegacyScenePath);
            Debug.Log("[CommonUITemplateBuilder] legacy single scene removed: " + LegacyScenePath);
        }

        EditorSceneManager.OpenScene(MainMenuScenePath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    [MenuItem("Tools/Common UI Template/Rebuild Scenes")]
    public static void BuildScenesMenu()
    {
        BuildScenesOnly();
        Debug.Log("[CommonUITemplateBuilder] scenes rebuilt");
    }
}
