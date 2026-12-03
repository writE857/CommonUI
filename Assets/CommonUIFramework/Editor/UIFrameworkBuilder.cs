using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using CommonUI;
using CommonUI.Samples;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CommonUIFramework.Editor
{
    /// <summary>
    /// 生成整套示例预制体、窗口清单和 Demo 场景。用 Unity 自己的序列化 API 生成资产，
    /// 避免手写 YAML / meta；所有排版参数集中在本文件，改完重新执行菜单即可。
    ///
    /// 排版对齐 Rent_Pool：顶栏「设置 + 体力 / 兑换票 / 金币」，主界面「标题 + 任务条 +
    /// 左侧社交入口 + 右侧排行 / 任务 / 图鉴 + 底部开始」，二级弹窗统一木框 + 橙标题条。
    /// </summary>
    public static class UIFrameworkBuilder
    {
        private const string Root = "Assets/CommonUIFramework";
        private const string PrefabDir = Root + "/Samples/Prefabs";
        private const string SceneDir = Root + "/Samples/Scenes";
        private const string GeneratedDir = Root + "/Generated";
        private const string SpritePath = GeneratedDir + "/rounded_panel.png";

        // catalog 放在 Resources 下：场景里不摆 UIManager，它自己启动时会 Resources.Load 到这份清单。
        private const string ResourcesDir = Root + "/Resources";
        private const string CatalogPath = ResourcesDir + "/UIWindowCatalog.asset";
        private const string ScenePath = SceneDir + "/FrameworkDemo.unity";

        // 直接复用工程里 Rent_Pool 那一套美术：图标、木框、字体都已经切好九宫格，
        // 换皮时只改这几个常量即可，不需要重新导入素材。
        private const string MenuArtDir = "Assets/Art/UI/MainMenu";
        private const string PopupArtDir = "Assets/Art/UI/Popups";
        private const string FontPath = "Assets/Fonts/FZZZHONGJW.TTF";

        /// <summary>工程里的 Resources 根目录（转盘美术、水车帧序列在这里）。</summary>
        private const string ResourcesArt = "Assets/Resources";

        private const int WheelSectorCount = 8;
        private const float WheelSectorAngle = 360f / WheelSectorCount;

        // 抖音小游戏的系统遮挡区（设计像素，1080 宽）。数值必须和 MiniGameNavBarGuide 的默认值一致，
        // 否则编辑器的辅助线和真实排版就会对不上。
        private const float NavStatusBarHeight = 127f;
        private const float NavCapsuleTop = 139f;
        private const float NavCapsuleHeight = 92f;

        /// <summary>胶囊按钮底边：顶栏内容必须落在它下面，否则真机上会被盖住。</summary>
        private const float NavCapsuleBottom = NavCapsuleTop + NavCapsuleHeight;

        /// <summary>参考分辨率，与 Rent_Pool 一致。</summary>
        private const float DesignWidth = 1080f;
        private const float DesignHeight = 1920f;

        // 取自素材本身的配色，保证文字和底图不打架
        private static readonly Color PanelColor = new Color32(250, 243, 205, 255);   // popup_board 内衬
        private static readonly Color BackgroundColor = new Color32(247, 241, 216, 255); // 主界面米白
        private static readonly Color HeaderColor = new Color32(210, 122, 58, 255);   // 标题条橙
        private static readonly Color TextDark = new Color32(74, 53, 36, 255);
        private static readonly Color TextMuted = new Color32(124, 101, 78, 255);
        private static readonly Color TextGreen = new Color32(63, 107, 68, 255);
        private static readonly Color ButtonGreen = new Color32(127, 179, 106, 255);
        private static readonly Color ButtonGreenHover = new Color32(146, 196, 124, 255);
        private static readonly Color ButtonWood = new Color32(196, 142, 88, 255);
        private static readonly Color ButtonWoodHover = new Color32(214, 162, 106, 255);
        private static readonly Color CardYellow = new Color32(252, 233, 176, 255);
        private static readonly Color RowWhite = new Color32(255, 252, 244, 255);
        private static readonly Color BackdropColor = new Color(0f, 0f, 0f, 0.55f);

        private sealed class WindowSpec
        {
            public string key;
            public UILayer layer;
            public bool exclusive;
        }

        private static readonly List<WindowSpec> Specs = new List<WindowSpec>
        {
            new WindowSpec { key = "HudWindow", layer = UILayer.Hud, exclusive = false },
            new WindowSpec { key = "MainMenuWindow", layer = UILayer.Page, exclusive = true },
            new WindowSpec { key = "ResourceDialogWindow", layer = UILayer.Dialog, exclusive = false },
            new WindowSpec { key = "SettingsWindow", layer = UILayer.Dialog, exclusive = false },
            new WindowSpec { key = "ConfirmDialogWindow", layer = UILayer.Dialog, exclusive = false },
            new WindowSpec { key = "ListDialogWindow", layer = UILayer.Dialog, exclusive = false },
            new WindowSpec { key = "TaskWindow", layer = UILayer.Dialog, exclusive = false },
            new WindowSpec { key = "RankWindow", layer = UILayer.Dialog, exclusive = false },
            new WindowSpec { key = "GalleryWindow", layer = UILayer.Dialog, exclusive = false },
            new WindowSpec { key = "LuckyWheelWindow", layer = UILayer.Dialog, exclusive = false },
            new WindowSpec { key = "ResultWindow", layer = UILayer.Dialog, exclusive = false },
            new WindowSpec { key = "ToastWindow", layer = UILayer.Toast, exclusive = false }
        };

        [MenuItem("Tools/Common UI/Rebuild Framework Assets")]
        public static void BuildAll()
        {
            EnsureFolder(PrefabDir);
            EnsureFolder(SceneDir);
            EnsureFolder(GeneratedDir);
            EnsureFolder(ResourcesDir);

            // 早期版本把窗口清单写在 Generated/ 下，和 Resources/ 那份撞了同一个 GUID，
            // Unity 每次导入都会给其中一份重新发 GUID（meta 一直抖）。清单现在只在 Resources/，
            // 这里顺手把历史遗留的那份删掉，避免重复 GUID。
            AssetDatabase.DeleteAsset(GeneratedDir + "/UIWindowCatalog.asset");

            Sprite rounded = EnsureRoundedSprite();
            var prefabs = new Dictionary<string, GameObject>();

            BuildCurrencyPills(rounded);
            BuildHud(rounded, prefabs);
            BuildMainMenu(rounded, prefabs);
            BuildResourceDialog(rounded, prefabs);
            BuildSettings(rounded, prefabs);
            BuildConfirm(rounded, prefabs);
            BuildListDialog(rounded, prefabs);
            BuildTask(rounded, prefabs);
            BuildRank(rounded, prefabs);
            BuildGallery(rounded, prefabs);
            BuildLuckyWheel(rounded, prefabs);
            BuildResult(rounded, prefabs);
            BuildToast(rounded, prefabs);

            // 非窗口：小游戏遮挡区辅助线，不进 catalog。
            BuildNavBarGuide(rounded, prefabs);

            BuildCatalog(prefabs);
            BuildScene(prefabs);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[CommonUI] framework assets rebuilt: " + prefabs.Count + " windows");
        }

        // ---------------------------------------------------------------- 顶栏

        private static void BuildHud(Sprite rounded, Dictionary<string, GameObject> prefabs)
        {
            GameObject root = CreateWindow("HudWindow", UILayer.Hud, false);
            GameObject safe = root.transform.Find("SafeArea").gameObject;
            HudWindow window = root.GetComponent<HudWindow>();

            // 顶栏整体让到抖音胶囊按钮下方：安全区顶部让出 231 设计像素。
            // 小游戏宿主下胶囊底边已经折算进宿主安全区，UISafeArea 会自动跳过这段，不会重复让位。
            SetFloatField(safe.GetComponent<UISafeArea>(), "editorTopReserve", NavCapsuleBottom);

            GameObject bar = RectNode("TopBar", safe.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, 180f), Vector2.zero);

            // 设置齿轮：贴左上，和 Rent_Pool 一致
            GameObject settings = RectNode("Settings", bar.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0.5f, 0.5f), new Vector2(84f, 84f), new Vector2(96f, -92f));
            Image settingsImage = AddIcon(settings, Art("MainMenu", "settings"));
            MakeButton(settings, settingsImage, Color.white, new Color(0.92f, 0.92f, 0.92f, 1f));
            BindClick(settings, window, "OpenSettings");

            // 三个资源格子：各是一份独立预制体的嵌套实例，右对齐、从右往左 金币 / 兑换票 / 体力。
            // 这里只摆位置，尺寸 / 图标 / 文字 / 点开哪个弹窗都在各自的预制体里。
            SetObjectField(window, "staminaPill", PlacePill("CurrencyStamina", bar, new Vector2(-687f, -92f)));
            SetObjectField(window, "ticketPill", PlacePill("CurrencyTicket", bar, new Vector2(-421f, -92f)));
            SetObjectField(window, "coinPill", PlacePill("CurrencyCoin", bar, new Vector2(-155f, -92f)));

            prefabs[root.name] = SavePrefab(root, PrefabDir + "/HudWindow.prefab");
        }

        /// <summary>一个资源格子：木框底板 + 左侧图标 + 数字 + 右侧加号，整块可点。</summary>
        // ---------------------------------------------------------------- 顶栏资源格子（三个独立预制体）
        // 体力 / 兑换票 / 金币各存一份预制体：图、字号、配色、点开哪个弹窗都在各自预制体里改；
        // HudWindow 只持有三个 UICurrencyPill 引用，不参与排版，也不写死任何一个格子的样子。

        private static void BuildCurrencyPills(Sprite rounded)
        {
            BuildCurrencyPillPrefab(rounded, "CurrencyStamina", "energy", "stamina", "0/0", 34);
            BuildCurrencyPillPrefab(rounded, "CurrencyTicket", "ticket", "ticket", "0", 40);
            BuildCurrencyPillPrefab(rounded, "CurrencyCoin", "coin", "coin", "0", 40);
        }

        private static void BuildCurrencyPillPrefab(Sprite rounded, string prefabName, string iconName,
            string dialogPayload, string initialText, int fontSize)
        {
            // 锚点右上，尺寸写在预制体里；HudWindow 里只覆盖 anchoredPosition。
            GameObject pill = RectNode(prefabName, null, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(0.5f, 0.5f), new Vector2(250f, 100f), Vector2.zero);
            Image frame = AddImage(pill, Color.white, Art("MainMenu", "currency_frame"), Image.Type.Sliced);
            MakeButton(pill, frame, Color.white, new Color(0.94f, 0.94f, 0.94f, 1f));

            GameObject icon = RectNode("Icon", pill.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f), new Vector2(58f, 74f), new Vector2(20f, 0f));
            Image iconImage = AddIcon(icon, Art("MainMenu", iconName));

            // 数字框收窄、右移一点，给右边的「+」留出位置（体力是 30/60，字比方块里的纯数字多）
            GameObject valueNode = RectNode("Value", pill.transform, new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(118f, 64f), new Vector2(6f, 0f));
            Text valueText = AddText(valueNode, initialText, fontSize, TextDark, TextAnchor.MiddleCenter,
                FontStyle.Bold, true);

            GameObject plus = RectNode("Plus", pill.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f), new Vector2(44f, 64f), new Vector2(-18f, 0f));
            AddText(plus, "+", 46, TextGreen, TextAnchor.MiddleCenter, FontStyle.Bold, true);

            UICurrencyPill component = pill.AddComponent<UICurrencyPill>();
            SetObjectField(component, "icon", iconImage);
            SetObjectField(component, "valueText", valueText);
            SetStringField(component, "dialogPayload", dialogPayload);

            // 资源飞入落点时鼓一下；平时不呼吸，只在指定时刻 Punch()。
            UIPunchScale punch = pill.AddComponent<UIPunchScale>();
            SetBoolField(punch, "playOnEnable", false);
            SetBoolField(punch, "loop", false);
            SetObjectField(component, "punch", punch);

            // 点击在自己的预制体里绑，窗口不需要知道
            BindClick(pill, component, "OpenDialog");

            SavePrefab(pill, PrefabDir + "/" + prefabName + ".prefab");
        }

        /// <summary>把资源格子预制体实例化到顶栏上，只覆盖位置，尺寸/内容都留在子预制体里。</summary>
        private static UICurrencyPill PlacePill(string prefabName, GameObject parent, Vector2 position)
        {
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/" + prefabName + ".prefab");
            if (asset == null)
            {
                Debug.LogError("[CommonUI] missing currency pill prefab: " + prefabName);
                return null;
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent.transform);

            // 实例化会自动记一堆「和预制体一样」的重载（锚点 / 尺寸 / 缩放），
            // 那样以后改格子尺寸顶栏不会跟着变。这里先把重载全撤掉，只留位置这一条。
            PrefabUtility.RevertPrefabInstance(instance, InteractionMode.AutomatedAction);
            instance.name = prefabName;
            ((RectTransform)instance.transform).anchoredPosition = position;
            return instance.GetComponent<UICurrencyPill>();
        }

        // ---------------------------------------------------------------- 一级分类页签

        /// <summary>
        /// 一个分类页签：圆角底 + 文字，选中态由 <see cref="UITabItem.SetSelected"/> 换色，
        /// 所以按钮的 ColorTint 关掉（否则会和换色互相覆盖）。
        /// </summary>
        private static UITabItem BuildTab(GameObject board, Sprite rounded, string label, int index, float x, float y)
        {
            GameObject tab = RectNode("Tab" + index, board.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0.5f, 0.5f), new Vector2(140f, 76f), new Vector2(x, y));
            Image background = AddImage(tab, new Color(1f, 1f, 1f, 0f), rounded, Image.Type.Sliced);
            Button button = MakeButton(tab, background, Color.white, Color.white);
            button.transition = Selectable.Transition.None;

            GameObject labelObject = Stretch("Label", tab.transform);
            Text labelText = AddText(labelObject, label, 28, TextMuted, TextAnchor.MiddleCenter,
                FontStyle.Normal, true);

            UITabItem item = tab.AddComponent<UITabItem>();
            SetIntField(item, "index", index);
            SetObjectField(item, "label", labelText);
            SetObjectField(item, "background", background);

            // 和列表行一样：按钮绑组件的 Click()，窗口订阅 Clicked 自己决定切哪个分类。
            BindClick(tab, item, "Click");
            return item;
        }

        // ---------------------------------------------------------------- 主界面

        private static void BuildMainMenu(Sprite rounded, Dictionary<string, GameObject> prefabs)
        {
            GameObject root = CreateWindow("MainMenuWindow", UILayer.Page, true);
            GameObject safe = root.transform.Find("SafeArea").gameObject;
            MainMenuWindow window = root.GetComponent<MainMenuWindow>();

            GameObject background = Stretch("Background", safe.transform);
            AddImage(background, BackgroundColor);

            // 标题
            GameObject logo = RectNode("Logo", safe.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0.5f, 0.5f), new Vector2(440f, 290f), new Vector2(0f, -330f));
            AddIcon(logo, Art("MainMenu", "logo"));

            // 任务抽屉（右上，对标 Rent_Pool TaskFloat）
            BuildTaskBanner(rounded, safe, window);

            // 转盘入口（中间的水车，逐帧动画）
            BuildWheelEntry(safe, window);

            // 左列四个运营入口：脚本用 Ade_Framework 的原版，和 Rent_Pool 的 MainPage 一一对应
            // （ShareFriend→ShareBut / Shop→IntegralGuideBut / Subscribe→FeedBut / EntryReward→SidebarBut）。
            MountAdeEntry(safe, "EntryShare", -880f, "share", "label_share", typeof(ShareBut));
            MountAdeEntry(safe, "EntryShop", -1110f, "shop", "label_shop", typeof(IntegralGuideBut));
            MountAdeEntry(safe, "EntrySubscribe", -1340f, "subscribe", "label_subscribe", typeof(FeedBut));
            MountAdeEntry(safe, "EntryReward", -1570f, "gift", "label_gift", typeof(SidebarBut));

            // 右列：排行 / 任务 / 图鉴
            BuildMenuEntry(safe, false, "EntryRank", -1080f, "rank", "label_rank", window, "OpenRank");
            BuildMenuEntry(safe, false, "EntryTask", -1310f, "task", "label_task", window, "OpenTask");
            BuildMenuEntry(safe, false, "EntryGallery", -1540f, "gallery", "label_gallery", window, "OpenGallery");

            // 底部开始
            GameObject start = RectNode("BtnStart", safe.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0.5f), new Vector2(500f, 180f), new Vector2(0f, 120f));
            Image startImage = AddImage(start, Color.white, Art("MainMenu", "mode_button"), Image.Type.Sliced);
            MakeButton(start, startImage, Color.white, new Color(0.94f, 0.94f, 0.94f, 1f));
            GameObject startLabel = Stretch("Label", start.transform);
            AddText(startLabel, "开始摸鱼", 52, TextDark, TextAnchor.MiddleCenter, FontStyle.Bold, true);
            BindClick(start, window, "StartGame");

            prefabs[root.name] = SavePrefab(root, PrefabDir + "/MainMenuWindow.prefab");
        }

        /// <summary>右侧任务条：绳框底板 + 任务名 + 进度 + 计数，整条可点开任务列表。</summary>
        /// <summary>
        /// 右上角任务条，对标 Rent_Pool 的 TaskFloat：整条是一个抽屉。
        /// 尺寸 / 锚点 / 滑出距离全用 Rent_Pool 的原值 —— 364×176、右上角对齐、收起时右移 219，
        /// 露出左边 145px 的页签（任务图标 + 「任务」字样 + 箭头）。
        /// 两张底图都自带箭头：开=task_banner_expanded 的 ▶，关=task_banner 的 ◀，所以箭头只放透明热区。
        /// 注意这两张图没有九宫格切边，必须按原生尺寸 1:1 摆，拉伸会糊。
        /// </summary>
        private static void BuildTaskBanner(Sprite rounded, GameObject safe, MainMenuWindow target)
        {
            GameObject drawer = RectNode("TaskBanner", safe.transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(1f, 1f), new Vector2(364f, 176f), new Vector2(0f, -192f));
            Image drawerImage = AddImage(drawer, Color.white, Art("MainMenu", "task_banner_expanded"));
            Button drawerBody = MakeButton(drawer, drawerImage, Color.white, new Color(0.96f, 0.96f, 0.96f, 1f));
            BindClick(drawer, target, "OnTaskClicked");

            // targetGraphic 就是底图本身，滑动期间 interactable=false 会按 disabledColor 把整条染灰，
            // 所以把禁用色也设成白色，只禁用交互、不改外观。
            ColorBlock bodyColors = drawerBody.colors;
            bodyColors.disabledColor = Color.white;
            drawerBody.colors = bodyColors;

            SetObjectField(target, "taskDrawer", (RectTransform)drawer.transform);
            SetObjectField(target, "taskDrawerBackground", drawerImage);
            SetObjectField(target, "taskBody", drawerBody);
            SetObjectField(target, "taskOpenSprite", Art("MainMenu", "task_banner_expanded"));
            SetObjectField(target, "taskClosedSprite", Art("MainMenu", "task_banner"));

            // 左侧页签：收起后只剩这一段，所以内容必须落在 0~152 这条带子里。
            GameObject icon = RectNode("TaskIcon", drawer.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(48f, 58f), new Vector2(-76f, 24f));
            AddIcon(icon, Art("MainMenu", "task"));

            GameObject label = RectNode("TaskLabel", drawer.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(84f, 48f), new Vector2(-76f, -34f));
            AddIcon(label, Art("MainMenu", "label_task"));

            // 箭头热区：箭头烘在底图里，这里只负责接点击。放在页签上面，避免被条身按钮抢走。
            GameObject toggle = RectNode("DrawerToggle", drawer.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(52f, 96f), new Vector2(42f, -3f));
            Image toggleImage = AddImage(toggle, new Color(1f, 1f, 1f, 0f));
            Button toggleButton = MakeButton(toggle, toggleImage,
                new Color(1f, 1f, 1f, 0f), new Color(1f, 1f, 1f, 0.14f));
            BindClick(toggle, target, "ToggleTaskDrawer");
            SetObjectField(target, "taskDrawerToggle", toggleButton);

            // 红点：可领取时亮，呼吸缩放提示。
            GameObject dot = RectNode("TaskDot", drawer.transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(0.5f, 0.5f), new Vector2(26f, 26f), new Vector2(-16f, -16f));
            AddImage(dot, new Color(0.86f, 0.24f, 0.20f, 1f), rounded, Image.Type.Sliced);
            UIPunchScale dotPunch = dot.AddComponent<UIPunchScale>();
            SetBoolField(dotPunch, "loop", true);
            dot.SetActive(false);
            SetObjectField(target, "taskDot", dot);

            // 右区两行：上排任务名，下排「进度 + 奖励」。右区从 152 到 364，中心在 +76。
            GameObject title = RectNode("TaskTitle", drawer.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(196f, 54f), new Vector2(72f, 34f));
            SetObjectField(target, "taskTitle",
                AddText(title, "完成 5 局摸鱼", 28, TextDark, TextAnchor.MiddleCenter, FontStyle.Bold, true));

            // 下排左：进度（对标 Rent_Pool 的 Progress，位置 16.5,-29.5 原样搬过来）
            GameObject progress = RectNode("TaskProgress", drawer.transform, new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(70f, 48f), new Vector2(14f, -30f));
            SetObjectField(target, "taskProgress",
                AddText(progress, "0/5", 24, TextMuted, TextAnchor.MiddleLeft, FontStyle.Normal, true));

            // 下排右：奖励（对标 Rent_Pool 的 Rewards 120×64 双行，位置 -70,-29.5 原样搬过来）。
            // Rent_Pool 用 TMP 的行内 sprite，框架层是 legacy Text，所以拆成「图标 Image + 数量 Text」两行。
            GameObject rewards = RectNode("TaskRewards", drawer.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(120f, 64f), new Vector2(-70f, -30f));

            GameObject coinIcon = RectNode("CoinIcon", rewards.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 1f), new Vector2(26f, 32f), Vector2.zero);
            AddIcon(coinIcon, Art("MainMenu", "coin"));

            GameObject coinAmount = RectNode("CoinAmount", rewards.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 0.5f), new Vector2(90f, 32f), new Vector2(30f, -16f));
            SetObjectField(target, "taskRewardCoin",
                AddText(coinAmount, "×100", 22, TextMuted, TextAnchor.MiddleLeft, FontStyle.Normal, true));

            GameObject ticketIcon = RectNode("TicketIcon", rewards.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 1f), new Vector2(26f, 32f), new Vector2(0f, -32f));
            AddIcon(ticketIcon, Art("MainMenu", "ticket"));

            GameObject ticketAmount = RectNode("TicketAmount", rewards.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 0.5f), new Vector2(90f, 32f), new Vector2(30f, -48f));
            SetObjectField(target, "taskRewardTicket",
                AddText(ticketAmount, "×5", 22, TextMuted, TextAnchor.MiddleLeft, FontStyle.Normal, true));
        }

        /// <summary>主界面竖排入口：图标 + 文字图（文字用美术图，保证和原项目一致）。</summary>
        private static GameObject BuildMenuEntry(GameObject safe, bool left, string name, float y,
            string iconName, string labelName, UnityEngine.Object target, string method)
        {
            Vector2 anchor = left ? new Vector2(0f, 1f) : new Vector2(1f, 1f);
            GameObject entry = RectNode(name, safe.transform, anchor, anchor,
                new Vector2(0.5f, 0.5f), new Vector2(220f, 200f), new Vector2(left ? 200f : -200f, y));

            GameObject icon = RectNode("Icon", entry.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f), new Vector2(120f, 120f), new Vector2(0f, -2f));
            AddIcon(icon, Art("MainMenu", iconName));

            GameObject label = RectNode("Label", entry.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f), new Vector2(210f, 58f), new Vector2(0f, 20f));
            AddIcon(label, Art("MainMenu", labelName));

            Button button = entry.AddComponent<Button>();
            Image hit = icon.GetComponent<Image>();
            button.targetGraphic = hit;
            hit.raycastTarget = true;
            button.transition = Selectable.Transition.None;

            // target 为 null 表示点击交给别的脚本（Ade 的运营按钮），框架不绑持久监听。
            if (target != null) BindClick(entry, target, method);
            return entry;
        }

        /// <summary>
        /// 左列运营入口：和 Rent_Pool 的 MainPage 完全一致，把 Ade_Framework Features 里的按钮脚本
        /// 直接挂在入口节点上，点击由脚本自己处理（框架层不绑持久监听，避免和脚本里的
        /// onClick.AddListener 叠加成两次触发）。
        /// </summary>
        private static void MountAdeEntry(GameObject safe, string name, float y,
            string iconName, string labelName, Type script)
        {
            GameObject entry = BuildMenuEntry(safe, true, name, y, iconName, labelName, null, null);
            if (entry.GetComponent(script) == null) entry.AddComponent(script);
        }

        // ---------------------------------------------------------------- 资源弹窗

        private static void BuildResourceDialog(Sprite rounded, Dictionary<string, GameObject> prefabs)
        {
            GameObject root = CreateWindow("ResourceDialogWindow", UILayer.Dialog, false);
            GameObject safe = root.transform.Find("SafeArea").gameObject;
            ResourceDialogWindow window = root.GetComponent<ResourceDialogWindow>();

            AddBackdrop(safe, window, "CloseSelf");

            GameObject board = RectNode("Board", safe.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(900f, 1240f), new Vector2(0f, -20f));
            AddImage(board, Color.white, Art("Popups", "popup_board"), Image.Type.Sliced).raycastTarget = true;

            // 标题条
            GameObject header = RectNode("Header", board.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0.5f, 0.5f), new Vector2(820f, 150f), new Vector2(0f, -70f));
            AddImage(header, HeaderColor, Art("Popups", "popup_board_header"), Image.Type.Sliced)
                .raycastTarget = true;
            GameObject headerLabel = Stretch("Title", header.transform);
            SetObjectField(window, "titleLabel",
                AddText(headerLabel, "兑换票", 52, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold, true));

            // 右上关闭
            GameObject close = RectNode("Close", board.transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(0.5f, 0.5f), new Vector2(112f, 108f), new Vector2(-36f, -70f));
            Image closeImage = AddIcon(close, Art("Popups", "popup_close"));
            MakeButton(close, closeImage, Color.white, new Color(0.92f, 0.92f, 0.92f, 1f));
            BindClick(close, window, "CloseSelf");

            // 当前拥有
            GameObject own = RectNode("Own", board.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0.5f, 0.5f), new Vector2(780f, 64f), new Vector2(0f, -196f));
            SetObjectField(window, "ownLabel",
                AddText(own, "当前拥有：0张", 40, TextDark, TextAnchor.MiddleCenter, FontStyle.Bold, true));

            // 白条提示
            GameObject tip = RectNode("HintRow", board.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0.5f, 0.5f), new Vector2(780f, 84f), new Vector2(0f, -286f));
            AddImage(tip, RowWhite, rounded, Image.Type.Sliced);
            GameObject tipLabel = Stretch("Label", tip.transform);
            SetObjectField(window, "hintLabel",
                AddText(tipLabel, "完成关卡或观看完整视频，领取兑换票", 26, TextMuted, TextAnchor.MiddleCenter,
                    FontStyle.Normal, true));

            // 奖励大卡片
            GameObject card = RectNode("GainCard", board.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(780f, 500f), new Vector2(0f, -40f));
            AddImage(card, CardYellow, rounded, Image.Type.Sliced);

            GameObject gain = RectNode("GainLabel", card.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0.5f, 0.5f), new Vector2(720f, 90f), new Vector2(0f, -66f));
            SetObjectField(window, "gainLabel",
                AddText(gain, "+1张兑换票", 64, TextDark, TextAnchor.MiddleCenter, FontStyle.Bold, true));

            GameObject gainIcon = RectNode("GainIcon", card.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(200f, 200f), new Vector2(0f, 10f));
            SetObjectField(window, "gainIcon", AddIcon(gainIcon, Art("MainMenu", "ticket")));

            GameObject desc = RectNode("Desc", card.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0.5f), new Vector2(720f, 80f), new Vector2(0f, 62f));
            SetObjectField(window, "descLabel",
                AddText(desc, "兑换票可以在「聚辰知物」小程序兑换礼品", 26, TextDark, TextAnchor.MiddleCenter,
                    FontStyle.Normal, true));

            // 两个绿色按钮
            GameObject primary = AddDialogButton(board, "Primary", -206f, -404f, ButtonGreen, ButtonGreenHover);
            GameObject primaryLabel = RectNode("Label", primary.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(260f, 70f), new Vector2(24f, 0f));
            GameObject primaryIcon = RectNode("Icon", primary.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f), new Vector2(52f, 52f), new Vector2(30f, 0f));
            SetObjectField(window, "primary", primary.GetComponent<Button>());
            SetObjectField(window, "primaryLabel", AddText(primaryLabel, "免费领取", 38, Color.white,
                TextAnchor.MiddleCenter, FontStyle.Bold, true));
            SetObjectField(window, "primaryIcon", AddIcon(primaryIcon, Art("MainMenu", "share")));
            BindClick(primary, window, "OnPrimary");

            GameObject secondary = AddDialogButton(board, "Secondary", 206f, -404f, ButtonGreen, ButtonGreenHover);
            GameObject secondaryLabel = RectNode("Label", secondary.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(260f, 70f), new Vector2(24f, 0f));
            GameObject secondaryIcon = RectNode("Icon", secondary.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f), new Vector2(52f, 52f), new Vector2(30f, 0f));
            SetObjectField(window, "secondary", secondary.GetComponent<Button>());
            SetObjectField(window, "secondaryLabel", AddText(secondaryLabel, "去兑换", 38, Color.white,
                TextAnchor.MiddleCenter, FontStyle.Bold, true));
            SetObjectField(window, "secondaryIcon", AddIcon(secondaryIcon, Art("MainMenu", "shop")));
            BindClick(secondary, window, "OnSecondary");

            // 底部小字
            GameObject footer = RectNode("Footer", board.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0.5f), new Vector2(780f, 56f), new Vector2(0f, 92f));
            SetObjectField(window, "footerLabel",
                AddText(footer, "还差 700 票可兑换精美礼品", 26, TextMuted, TextAnchor.MiddleCenter,
                    FontStyle.Normal, true));

            // 三种形态的图标资源
            SetObjectField(window, "staminaIcon", Art("MainMenu", "energy"));
            SetObjectField(window, "ticketIcon", Art("MainMenu", "ticket"));
            SetObjectField(window, "coinIcon", Art("MainMenu", "coin"));
            SetObjectField(window, "playIcon", Art("MainMenu", "share"));
            SetObjectField(window, "giftIcon", Art("MainMenu", "gift"));
            SetObjectField(window, "shopIcon", Art("MainMenu", "shop"));
            SetObjectField(window, "shareIcon", Art("MainMenu", "share"));

            prefabs[root.name] = SavePrefab(root, PrefabDir + "/ResourceDialogWindow.prefab");
        }

        private static GameObject AddDialogButton(GameObject board, string name, float x, float y,
            Color normal, Color hover)
        {
            GameObject buttonObject = RectNode(name, board.transform, new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(360f, 112f), new Vector2(x, y));
            Image image = AddImage(buttonObject, Color.white, EnsureRoundedSprite(), Image.Type.Sliced);
            MakeButton(buttonObject, image, normal, hover);
            return buttonObject;
        }

        // ---------------------------------------------------------------- 其它弹窗

        private static void BuildSettings(Sprite rounded, Dictionary<string, GameObject> prefabs)
        {
            GameObject root = CreateWindow("SettingsWindow", UILayer.Dialog, false);
            GameObject safe = root.transform.Find("SafeArea").gameObject;
            SettingsWindow window = root.GetComponent<SettingsWindow>();

            AddBackdrop(safe, window, "CloseSelf");
            GameObject board = AddBoard(safe, 720f, 760f);
            AddHeader(board, "设置", window, "CloseSelf");

            AddToggleRow(board, "Music", "音乐", 150f, true, rounded, window, "SetMusic");
            AddToggleRow(board, "Sfx", "音效", 20f, true, rounded, window, "SetSfx");

            GameObject status = RectNode("Status", board.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(600f, 60f), new Vector2(0f, -120f));
            SetObjectField(window, "statusText",
                AddText(status, "音乐 开     音效 开", 30, TextMuted, TextAnchor.MiddleCenter, FontStyle.Normal, true));

            GameObject close = AddFooterButton(board, "BtnClose", "关 闭", 0f, -290f, ButtonWood, ButtonWoodHover);
            BindClick(close, window, "CloseSelf");

            prefabs[root.name] = SavePrefab(root, PrefabDir + "/SettingsWindow.prefab");
        }

        private static void BuildConfirm(Sprite rounded, Dictionary<string, GameObject> prefabs)
        {
            GameObject root = CreateWindow("ConfirmDialogWindow", UILayer.Dialog, false);
            GameObject safe = root.transform.Find("SafeArea").gameObject;
            ConfirmDialogWindow window = root.GetComponent<ConfirmDialogWindow>();

            AddBackdrop(safe, window, "Cancel");
            GameObject board = AddBoard(safe, 760f, 560f);
            AddHeader(board, "提示", window, "Cancel");

            GameObject message = RectNode("Message", board.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(620f, 170f), new Vector2(0f, 40f));
            SetObjectField(window, "messageText",
                AddText(message, "确认操作？", 32, TextDark, TextAnchor.MiddleCenter, FontStyle.Normal, false));

            GameObject cancel = AddFooterButton(board, "BtnCancel", "取 消", -190f, -160f, ButtonWood, ButtonWoodHover);
            BindClick(cancel, window, "Cancel");

            GameObject confirm = AddFooterButton(board, "BtnConfirm", "确 定", 190f, -160f, ButtonGreen, ButtonGreenHover);
            BindClick(confirm, window, "Confirm");

            prefabs[root.name] = SavePrefab(root, PrefabDir + "/ConfirmDialogWindow.prefab");
        }

        private static void BuildListDialog(Sprite rounded, Dictionary<string, GameObject> prefabs)
        {
            GameObject root = CreateWindow("ListDialogWindow", UILayer.Dialog, false);
            GameObject safe = root.transform.Find("SafeArea").gameObject;
            ListDialogWindow window = root.GetComponent<ListDialogWindow>();

            AddBackdrop(safe, window, "CloseSelf");
            GameObject board = AddBoard(safe, 900f, 1180f);

            GameObject header = AddHeader(board, "通用列表", window, "CloseSelf");
            SetObjectField(window, "titleText", FindChild<Text>(header, "Title"));

            // 列表
            GameObject viewport = RectNode("Viewport", board.transform, new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(760f, 840f), new Vector2(0f, -60f));
            Image viewportImage = AddImage(viewport, new Color(1f, 1f, 1f, 0.01f));
            viewportImage.raycastTarget = true;
            Mask mask = viewport.AddComponent<Mask>();
            mask.showMaskGraphic = false;

            GameObject content = RectNode("Content", viewport.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, 840f), Vector2.zero);

            ScrollRect scroll = board.AddComponent<ScrollRect>();
            scroll.viewport = (RectTransform)viewport.transform;
            scroll.content = (RectTransform)content.transform;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;

            GameObject rowTemplate = BuildListRow(rounded);
            rowTemplate.transform.SetParent(content.transform, false);
            rowTemplate.SetActive(false);

            UIListView listView = board.AddComponent<UIListView>();
            SetObjectField(listView, "content", (RectTransform)content.transform);
            SetObjectField(listView, "itemPrefab", rowTemplate.GetComponent<DemoListItem>());
            SetIntField(listView, "itemHeight", 118);
            SetIntField(listView, "spacing", 12);
            SetObjectField(window, "listView", listView);

            GameObject close = AddFooterButton(board, "BtnClose", "关 闭", 0f, -490f, ButtonWood, ButtonWoodHover);
            BindClick(close, window, "CloseSelf");

            prefabs[root.name] = SavePrefab(root, PrefabDir + "/ListDialogWindow.prefab");
        }

        private static GameObject BuildListRow(Sprite rounded)
        {
            GameObject row = RectNode("ListItem", null, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f), new Vector2(740f, 118f), Vector2.zero);
            Image image = AddImage(row, RowWhite, rounded, Image.Type.Sliced);
            image.raycastTarget = true;
            Button button = MakeButton(row, image, Color.white, new Color(0.96f, 0.93f, 0.86f, 1f));

            GameObject label = RectNode("Label", row.transform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(-60f, 90f), new Vector2(20f, 0f));
            Text labelText = AddText(label, "第 1 名   玩家一    1000", 30, TextDark, TextAnchor.MiddleLeft,
                FontStyle.Normal, true);

            DemoListItem item = row.AddComponent<DemoListItem>();
            SetObjectField(item, "label", labelText);
            SetObjectField(item, "background", image);
            BindClick(row, item, "RaiseClick");
            return row;
        }

        // ---------------------------------------------------------------- 任务 / 排行 / 图鉴
        //
        // 三个窗口共用一套骨架：900×1240 木框板 + 橙色标题条 + 760 版心的滚动区 + 底部一行，
        // 差别只有「行预制体长什么样」和「列表几列」。滚动区 / 进度条 / 列表装配都抽在下面，
        // 以后要加「邮件」「活动」这类列表窗，照抄其中一个、换行预制体就行。

        /// <summary>
        /// 任务窗：今日进度（文字 + 进度条）+ 单列任务列表 + 底部「一键领取」。
        /// 行高 200、间距 12：上排描述 + 进度，下排奖励格，右侧前往 / 领取；一屏 4 行，超出继续滚。
        /// </summary>
        private static void BuildTask(Sprite rounded, Dictionary<string, GameObject> prefabs)
        {
            GameObject root = CreateWindow("TaskWindow", UILayer.Dialog, false);
            GameObject safe = root.transform.Find("SafeArea").gameObject;
            TaskWindow window = root.GetComponent<TaskWindow>();

            AddBackdrop(safe, window, "CloseSelf");
            GameObject board = AddBoard(safe, 900f, 1240f);
            AddHeader(board, "每日任务", window, "CloseSelf");

            GameObject summary = RectNode("Summary", board.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0.5f, 0.5f), new Vector2(760f, 52f), new Vector2(0f, -188f));
            SetObjectField(window, "summaryText",
                AddText(summary, "今日进度  0/0", 28, TextDark, TextAnchor.MiddleCenter, FontStyle.Bold, true));

            Image summaryFill;
            AddProgressBar(board, "SummaryBar", 760f, 20f, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -220f), rounded, out summaryFill);
            SetObjectField(window, "summaryFill", summaryFill);

            // 4 行 × 200 + 3 × 12 = 836。视口给到 852，最后一行完整露出，
            // 底边停在 -470，和「一键领取」按钮顶边 -478 留 8px 间隙，不会互相压。
            RectTransform content = AddScrollArea(board, 760f, 852f, -44f);
            UIListView listView = AddListView(board, content, BuildTaskRow(rounded), 1, 0f, 200f, 12f);
            SetObjectField(window, "listView", listView);

            GameObject claimAll = AddFooterButton(board, "BtnClaimAll", "一键领取", 0f, -530f,
                ButtonGreen, ButtonGreenHover);
            BindClick(claimAll, window, "ClaimAll");
            SetObjectField(window, "claimAllButton", claimAll.GetComponent<Button>());
            SetObjectField(window, "claimAllLabel", FindChild<Text>(claimAll, "Label"));

            // 奖励图标表：下标 = TaskRewardKind（0 金币 / 1 兑换票 / 2 体力），换皮只改这个数组
            SetArrayField(window, "rewardIcons", new UnityEngine.Object[]
            {
                Art("MainMenu", "coin"),
                Art("MainMenu", "ticket"),
                Art("MainMenu", "energy"),
            });

            prefabs[root.name] = SavePrefab(root, PrefabDir + "/TaskWindow.prefab");
        }

        /// <summary>
        /// 任务行 760×150，左中右三段：
        /// 左 = 任务名 / 描述 / 进度条 + 分数，中 = 金币 + 兑换票两行奖励，右 = 领取按钮。
        /// 整行和领取按钮都绑到 RaiseClick，由窗口决定是领还是提示。
        /// </summary>
        private static UIListItem BuildTaskRow(Sprite rounded)
        {
            // 上排：任务描述 +（进度/目标）；下排：一排奖励格；最右：前往 / 领取。
            GameObject row = RectNode("TaskRow", null, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f), new Vector2(760f, 200f), Vector2.zero);
            Image background = AddImage(row, Color.white, Art("Popups", "popup_row"), Image.Type.Sliced);
            background.raycastTarget = true;
            MakeButton(row, background, Color.white, new Color(0.96f, 0.93f, 0.86f, 1f));

            TaskRow item = row.AddComponent<TaskRow>();
            SetObjectField(item, "background", background);

            GameObject title = RectNode("Title", row.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 1f), new Vector2(500f, 44f), new Vector2(30f, -16f));
            SetObjectField(item, "titleText",
                AddText(title, "等级提升至 58 级（0/1）", 32, TextDark, TextAnchor.MiddleLeft, FontStyle.Bold, true));

            // 4 个奖励格：96×96、间距 12，从左边 30 起排
            TaskRewardSlot[] slots = new TaskRewardSlot[4];
            for (int i = 0; i < slots.Length; i++) slots[i] = BuildTaskRewardSlot(row, rounded, i);
            SetArrayField(item, "rewardSlots", slots);

            GameObject action = RectNode("Action", row.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f), new Vector2(160f, 88f), new Vector2(-28f, 0f));
            Image actionImage = AddImage(action, Color.white, rounded, Image.Type.Sliced);
            Button actionButton = MakeButton(action, actionImage, new Color(0.34f, 0.58f, 0.36f, 1f),
                new Color(0.42f, 0.66f, 0.44f, 1f));
            GameObject actionLabelObject = Stretch("Label", action.transform);
            Text actionLabel = AddText(actionLabelObject, "前 往", 32, Color.white, TextAnchor.MiddleCenter,
                FontStyle.Bold, true);
            SetObjectField(item, "actionButton", actionButton);
            SetObjectField(item, "actionLabel", actionLabel);
            BindClick(action, item, "RaiseClick");

            BindClick(row, item, "RaiseClick");

            GameObject prefab = SavePrefab(row, PrefabDir + "/TaskRow.prefab");
            return prefab.GetComponent<TaskRow>();
        }

        /// <summary>奖励格：上面图标 44×44，下面数量，底是描金边的米黄小方块。</summary>
        private static TaskRewardSlot BuildTaskRewardSlot(GameObject row, Sprite rounded, int index)
        {
            GameObject slot = RectNode("Reward" + index, row.transform, new Vector2(0f, 1f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(96f, 96f),
                new Vector2(30f + index * 108f, -70f));
            AddImage(slot, Color.white, Art("Popups", "popup_row"), Image.Type.Sliced);

            GameObject icon = RectNode("Icon", slot.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f), new Vector2(44f, 44f), new Vector2(0f, -10f));
            Image iconImage = AddIcon(icon, Art("MainMenu", "coin"));

            GameObject amount = RectNode("Amount", slot.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f), new Vector2(88f, 28f), new Vector2(0f, 8f));
            Text amountText = AddText(amount, "0", 24, TextDark, TextAnchor.MiddleCenter, FontStyle.Bold, true);

            TaskRewardSlot component = slot.AddComponent<TaskRewardSlot>();
            SetObjectField(component, "icon", iconImage);
            SetObjectField(component, "amount", amountText);
            return component;
        }

        /// <summary>
        /// 排行榜窗：提示行 + 单列榜单 + 底部常驻「我的排名」。
        /// 自己那一行不放进滚动区，滚动时始终可见（对标 Rent_Pool 的排行面板）。
        /// </summary>
        private static void BuildRank(Sprite rounded, Dictionary<string, GameObject> prefabs)
        {
            GameObject root = CreateWindow("RankWindow", UILayer.Dialog, false);
            GameObject safe = root.transform.Find("SafeArea").gameObject;
            RankWindow window = root.GetComponent<RankWindow>();

            AddBackdrop(safe, window, "CloseSelf");
            GameObject board = AddBoard(safe, 900f, 1240f);
            AddHeader(board, "排行榜", window, "CloseSelf");

            GameObject hint = RectNode("Hint", board.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0.5f, 0.5f), new Vector2(760f, 48f), new Vector2(0f, -196f));
            AddText(hint, "本期榜单 · 每日 00:00 结算", 24, TextMuted, TextAnchor.MiddleCenter,
                FontStyle.Normal, true);

            RectTransform content = AddScrollArea(board, 760f, 740f, -40f);
            UIListView listView = AddListView(board, content, BuildRankRow(rounded), 1, 0f, 118f, 10f);
            SetObjectField(window, "listView", listView);

            // 分隔线 + 常驻条：和滚动区留出 14+14 的呼吸，看起来才是「列表之外的另一块」
            AddDivider(board, 760f, -424f, new Color32(206, 186, 152, 255));

            GameObject selfBar = RectNode("SelfBar", board.transform, new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(760f, 140f), new Vector2(0f, -510f));
            AddImage(selfBar, new Color(1f, 0.95f, 0.82f, 1f), Art("Popups", "popup_row"), Image.Type.Sliced);
            SetObjectField(window, "selfBar", selfBar);

            GameObject selfRank = RectNode("SelfRank", selfBar.transform, new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(90f, 64f), new Vector2(30f, 0f));
            SetObjectField(window, "selfRankText",
                AddText(selfRank, "-", 40, HeaderColor, TextAnchor.MiddleCenter, FontStyle.Bold, true));

            GameObject selfName = RectNode("SelfName", selfBar.transform, new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(320f, 42f), new Vector2(140f, 16f));
            SetObjectField(window, "selfNameText",
                AddText(selfName, "我的排名", 30, TextDark, TextAnchor.MiddleLeft, FontStyle.Bold, true));

            GameObject selfCaption = RectNode("SelfCaption", selfBar.transform, new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(320f, 32f), new Vector2(140f, -20f));
            AddText(selfCaption, "我的排名 · 继续加油", 22, TextMuted, TextAnchor.MiddleLeft,
                FontStyle.Normal, true);

            GameObject selfScore = RectNode("SelfScore", selfBar.transform, new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(240f, 48f), new Vector2(-28f, 0f));
            SetObjectField(window, "selfScoreText",
                AddText(selfScore, "0", 32, HeaderColor, TextAnchor.MiddleRight, FontStyle.Bold, true));

            prefabs[root.name] = SavePrefab(root, PrefabDir + "/RankWindow.prefab");
        }

        /// <summary>榜单行 760×118：名次 / 头像 / 昵称 / 「我」标签 / 分数。</summary>
        private static UIListItem BuildRankRow(Sprite rounded)
        {
            GameObject row = RectNode("RankRow", null, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f), new Vector2(760f, 118f), Vector2.zero);
            Image background = AddImage(row, Color.white, Art("Popups", "popup_row"), Image.Type.Sliced);
            background.raycastTarget = true;
            MakeButton(row, background, Color.white, new Color(0.96f, 0.93f, 0.86f, 1f));

            RankRow item = row.AddComponent<RankRow>();
            SetObjectField(item, "background", background);

            GameObject rank = RectNode("Rank", row.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f), new Vector2(90f, 56f), new Vector2(28f, 0f));
            SetObjectField(item, "rankText",
                AddText(rank, "1", 36, TextDark, TextAnchor.MiddleCenter, FontStyle.Bold, true));

            // 头像先用同一张圆角底 + 色调区分；接真实头像只改 RankRow 里的 avatar.sprite。
            GameObject avatar = RectNode("Avatar", row.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f), new Vector2(64f, 64f), new Vector2(126f, 0f));
            SetObjectField(item, "avatar", AddImage(avatar, Color.white, rounded, Image.Type.Sliced));

            GameObject name = RectNode("Name", row.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f), new Vector2(290f, 50f), new Vector2(212f, 0f));
            SetObjectField(item, "nameText",
                AddText(name, "玩家", 28, TextDark, TextAnchor.MiddleLeft, FontStyle.Bold, true));

            GameObject selfTag = RectNode("SelfTag", row.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f), new Vector2(64f, 38f), new Vector2(-184f, 0f));
            Image tagImage = AddImage(selfTag, ButtonGreen, rounded, Image.Type.Sliced);
            GameObject tagLabel = Stretch("Label", selfTag.transform);
            AddText(tagLabel, "我", 24, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold, true);
            SetObjectField(item, "selfTag", selfTag);

            GameObject score = RectNode("Score", row.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f), new Vector2(150f, 50f), new Vector2(-26f, 0f));
            SetObjectField(item, "scoreText",
                AddText(score, "0", 30, TextDark, TextAnchor.MiddleRight, FontStyle.Bold, true));

            BindClick(row, item, "RaiseClick");

            GameObject prefab = SavePrefab(row, PrefabDir + "/RankRow.prefab");
            return prefab.GetComponent<RankRow>();
        }

        /// <summary>
        /// 图鉴窗：已解锁计数 + 4 列网格。
        /// 网格就是 UIListView 的 columns &gt; 1 模式：格子 172×210、间距 14，4 列总宽 730，在 760 版心里居中。
        /// </summary>
        private static void BuildGallery(Sprite rounded, Dictionary<string, GameObject> prefabs)
        {
            GameObject root = CreateWindow("GalleryWindow", UILayer.Dialog, false);
            GameObject safe = root.transform.Find("SafeArea").gameObject;
            GalleryWindow window = root.GetComponent<GalleryWindow>();

            AddBackdrop(safe, window, "CloseSelf");
            GameObject board = AddBoard(safe, 900f, 1240f);
            AddHeader(board, "图鉴", window, "CloseSelf");

            // 一级分类页签：5 个 140×76、间距 10，整排 740 在 760 版心里居中（第 0 个是「全部」）。
            string[] tabLabels = { "全部", "淡水", "海产", "稀有", "传说" };
            UITabItem[] tabItems = new UITabItem[tabLabels.Length];
            for (int i = 0; i < tabLabels.Length; i++)
                tabItems[i] = BuildTab(board, rounded, tabLabels[i], i, -300f + i * 150f, -200f);
            SetArrayField(window, "tabs", tabItems);
            SetStringArrayField(window, "categories", tabLabels);

            GameObject summary = RectNode("Summary", board.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0.5f, 0.5f), new Vector2(760f, 52f), new Vector2(0f, -280f));
            SetObjectField(window, "summaryText",
                AddText(summary, "已解锁  0/0", 28, TextDark, TextAnchor.MiddleCenter, FontStyle.Bold, true));

            Image summaryFill;
            AddProgressBar(board, "SummaryBar", 760f, 20f, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -314f), rounded, out summaryFill);
            SetObjectField(window, "summaryFill", summaryFill);

            RectTransform content = AddScrollArea(board, 760f, 760f, -100f);
            UIListView listView = AddListView(board, content, BuildGalleryCell(rounded), 4, 172f, 210f, 14f);
            SetObjectField(window, "listView", listView);

            GameObject footer = RectNode("Footer", board.transform, new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(760f, 44f), new Vector2(0f, -540f));
            AddText(footer, "集齐全部图鉴可解锁隐藏头像框", 24, TextMuted, TextAnchor.MiddleCenter,
                FontStyle.Normal, true);

            // 图标表：换皮只改这个数组，数据里只带索引。
            SetArrayField(window, "icons", new UnityEngine.Object[]
            {
                Art("MainMenu", "coin"),
                Art("MainMenu", "ticket"),
                Art("MainMenu", "energy"),
                Art("MainMenu", "gift"),
                Art("MainMenu", "shop"),
                Art("MainMenu", "gallery"),
            });

            prefabs[root.name] = SavePrefab(root, PrefabDir + "/GalleryWindow.prefab");
        }

        /// <summary>图鉴格子 172×210：底部名字，上面 110×110 图标；未解锁时换成大红「？」并压暗底板。</summary>
        private static UIListItem BuildGalleryCell(Sprite rounded)
        {
            GameObject cell = RectNode("GalleryCell", null, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f), new Vector2(172f, 210f), Vector2.zero);
            Image background = AddImage(cell, Color.white, Art("Popups", "popup_row"), Image.Type.Sliced);
            background.raycastTarget = true;
            MakeButton(cell, background, Color.white, new Color(0.96f, 0.93f, 0.86f, 1f));

            GalleryCell item = cell.AddComponent<GalleryCell>();
            SetObjectField(item, "background", background);

            GameObject icon = RectNode("Icon", cell.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f), new Vector2(110f, 110f), new Vector2(0f, -22f));
            SetObjectField(item, "icon", AddIcon(icon, Art("MainMenu", "gallery")));

            GameObject question = RectNode("Question", cell.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f), new Vector2(110f, 110f), new Vector2(0f, -22f));
            SetObjectField(item, "questionText",
                AddText(question, "？", 76, new Color(0.55f, 0.51f, 0.46f, 1f), TextAnchor.MiddleCenter,
                    FontStyle.Bold, true));

            // 预制体里默认显示图标，「？」等绑定数据后再由 GalleryCell 决定开哪个
            question.SetActive(false);

            GameObject name = RectNode("Name", cell.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f), new Vector2(152f, 40f), new Vector2(0f, 18f));
            SetObjectField(item, "nameText",
                AddText(name, "？？？", 26, TextDark, TextAnchor.MiddleCenter, FontStyle.Bold, true));

            BindClick(cell, item, "RaiseClick");

            GameObject prefab = SavePrefab(cell, PrefabDir + "/GalleryCell.prefab");
            return prefab.GetComponent<GalleryCell>();
        }

        // ---------------------------------------------------------------- 列表窗共用件

        /// <summary>
        /// 滚动区：Viewport（带 Mask）+ Content + ScrollRect 三件套，挂在板上。
        /// 返回 Content，窗口只需要把行喂给 UIListView。
        /// </summary>
        private static RectTransform AddScrollArea(GameObject board, float width, float height, float y)
        {
            GameObject viewport = RectNode("Viewport", board.transform, new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(width, height), new Vector2(0f, y));
            Image viewportImage = AddImage(viewport, new Color(1f, 1f, 1f, 0.01f));
            viewportImage.raycastTarget = true;
            Mask mask = viewport.AddComponent<Mask>();
            mask.showMaskGraphic = false;

            GameObject content = RectNode("Content", viewport.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, height), Vector2.zero);

            ScrollRect scroll = board.AddComponent<ScrollRect>();
            scroll.viewport = (RectTransform)viewport.transform;
            scroll.content = (RectTransform)content.transform;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;

            return (RectTransform)content.transform;
        }

        /// <summary>给板上装一个数据驱动列表：行预制体 + 列数 + 行高 / 间距，全部来自预制体 Inspector。</summary>
        private static UIListView AddListView(GameObject host, RectTransform content, UIListItem template,
            int columns, float itemWidth, float itemHeight, float spacing)
        {
            UIListView listView = host.AddComponent<UIListView>();
            SetObjectField(listView, "content", content);
            SetObjectField(listView, "itemPrefab", template);
            SetIntField(listView, "columns", columns);
            SetFloatField(listView, "itemWidth", itemWidth);
            SetFloatField(listView, "itemHeight", itemHeight);
            SetFloatField(listView, "spacing", spacing);
            return listView;
        }

        /// <summary>
        /// 细进度条：米黄底 + 绿色填充，填充量由窗口脚本按数据设 fillAmount。
        /// position 按 pivot 定位 —— 默认左上角对齐（pivot 0,1 时 position 就是左上角坐标）。
        /// </summary>
        private static GameObject AddProgressBar(GameObject parent, string name, float width, float height,
            Vector2 anchor, Vector2 pivot, Vector2 position, Sprite rounded, out Image fill)
        {
            GameObject bar = RectNode(name, parent.transform, anchor, anchor, pivot,
                new Vector2(width, height), position);
            AddImage(bar, new Color32(222, 206, 176, 255), rounded, Image.Type.Sliced);

            GameObject fillObject = Stretch("Fill", bar.transform);
            RectTransform fillRect = (RectTransform)fillObject.transform;
            // 内衬 3px，圆角才不会被底板吃掉
            fillRect.offsetMin = new Vector2(3f, 3f);
            fillRect.offsetMax = new Vector2(-3f, -3f);

            fill = AddImage(fillObject, ButtonGreen, rounded, Image.Type.Filled);
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = (int)Image.OriginHorizontal.Left;
            fill.fillAmount = 0f;
            return bar;
        }

        private static void AddDivider(GameObject parent, float width, float y, Color color)
        {
            GameObject line = RectNode("Divider", parent.transform, new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(width, 2f), new Vector2(0f, y));
            AddImage(line, color);
        }

        /// <summary>奖励小格：图标 + 数量，横排；任务行里金币 / 兑换票各一行。</summary>
        private static GameObject AddRewardGroup(Transform parent, string name, Sprite icon, string amount,
            Vector2 position, out Text amountText)
        {
            GameObject group = RectNode(name, parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 1f), new Vector2(118f, 34f), position);

            GameObject iconObject = RectNode("Icon", group.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f), new Vector2(26f, 30f), Vector2.zero);
            AddIcon(iconObject, icon);

            GameObject amountObject = RectNode("Amount", group.transform, new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(86f, 32f), new Vector2(32f, 0f));
            amountText = AddText(amountObject, amount, 24, TextDark, TextAnchor.MiddleLeft, FontStyle.Bold, true);

            return group;
        }

        private static void BuildResult(Sprite rounded, Dictionary<string, GameObject> prefabs)
        {
            GameObject root = CreateWindow("ResultWindow", UILayer.Dialog, false);
            GameObject safe = root.transform.Find("SafeArea").gameObject;
            ResultWindow window = root.GetComponent<ResultWindow>();

            AddBackdrop(safe, window, "CloseSelf");
            GameObject board = AddBoard(safe, 820f, 780f);
            GameObject header = AddHeader(board, "本局结算", window, "CloseSelf");
            SetObjectField(window, "titleText", FindChild<Text>(header, "Title"));

            GameObject reward = RectNode("Reward", board.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(680f, 240f), new Vector2(0f, 80f));
            AddImage(reward, CardYellow, rounded, Image.Type.Sliced);
            GameObject rewardLabel = Stretch("Label", reward.transform);
            SetObjectField(window, "rewardText",
                AddText(rewardLabel, "金币 +100    兑换票 +1", 38, TextDark, TextAnchor.MiddleCenter,
                    FontStyle.Bold, true));

            GameObject close = AddFooterButton(board, "BtnBack", "返回主界面", 0f, -220f, ButtonGreen, ButtonGreenHover);
            BindClick(close, window, "BackToMenu");

            prefabs[root.name] = SavePrefab(root, PrefabDir + "/ResultWindow.prefab");
        }

        private static void BuildToast(Sprite rounded, Dictionary<string, GameObject> prefabs)
        {
            GameObject root = CreateWindow("ToastWindow", UILayer.Toast, false);
            GameObject safe = root.transform.Find("SafeArea").gameObject;
            ToastWindow window = root.GetComponent<ToastWindow>();

            GameObject toast = RectNode("Toast", safe.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0.5f), new Vector2(760f, 130f), new Vector2(0f, 300f));
            AddImage(toast, new Color(0.16f, 0.12f, 0.09f, 0.9f), rounded, Image.Type.Sliced);

            GameObject label = Stretch("Label", toast.transform);
            SetObjectField(window, "label",
                AddText(label, "提示", 32, new Color32(255, 240, 210, 255), TextAnchor.MiddleCenter,
                    FontStyle.Normal, true));

            prefabs[root.name] = SavePrefab(root, PrefabDir + "/ToastWindow.prefab");
        }

        // ---------------------------------------------------------------- 弹窗共用骨架

        private static GameObject AddBoard(GameObject safe, float width, float height)
        {
            GameObject board = RectNode("Board", safe.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(width, height), new Vector2(0f, -20f));
            Image boardImage = AddImage(board, Color.white, Art("Popups", "popup_board"), Image.Type.Sliced);
            // 面板本体必须是 raycastTarget：否则点在面板的空白处会穿透到底下的全屏 Backdrop，
            // 变成「点哪儿都关窗口」（设置页连开关都点不到就是这个原因）。现在只有面板外的遮罩才关。
            boardImage.raycastTarget = true;
            return board;
        }

        /// <summary>橙色标题条 + 右上红色 X，所有二级弹窗统一。</summary>
        private static GameObject AddHeader(GameObject board, string text, UnityEngine.Object target, string closeMethod)
        {
            GameObject header = RectNode("Header", board.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0.5f, 0.5f), new Vector2(720f, 140f), new Vector2(0f, -64f));
            // popup_board_header 本身是米白描金边的横幅，乘上标题橙才是「橙标题条」，白字才看得清。
            // 标题条上沿比面板高出几像素，也要能挡点击，否则点标题边缘会漏到 Backdrop 上关窗口。
            AddImage(header, HeaderColor, Art("Popups", "popup_board_header"), Image.Type.Sliced)
                .raycastTarget = true;

            GameObject label = Stretch("Title", header.transform);
            AddText(label, text, 48, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold, true);

            GameObject close = RectNode("Close", board.transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(0.5f, 0.5f), new Vector2(104f, 100f), new Vector2(-30f, -64f));
            Image closeImage = AddIcon(close, Art("Popups", "popup_close"));
            MakeButton(close, closeImage, Color.white, new Color(0.92f, 0.92f, 0.92f, 1f));
            BindClick(close, target, closeMethod);
            return header;
        }

        private static GameObject AddFooterButton(GameObject board, string name, string label, float x, float y,
            Color normal, Color hover)
        {
            GameObject buttonObject = RectNode(name, board.transform, new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(340f, 104f), new Vector2(x, y));
            Image image = AddImage(buttonObject, Color.white, EnsureRoundedSprite(), Image.Type.Sliced);
            MakeButton(buttonObject, image, normal, hover);
            GameObject labelObject = Stretch("Label", buttonObject.transform);
            AddText(labelObject, label, 36, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold, true);
            return buttonObject;
        }

        private static void AddToggleRow(GameObject board, string name, string label, float y, bool initial,
            Sprite sprite, UnityEngine.Object target, string method)
        {
            GameObject row = RectNode(name, board.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(560f, 96f), new Vector2(0f, y));

            // 整行都是热区：Toggle 挂行节点，配一张全透明但吃射线（raycastTarget = true）的底，
            // 点文字、点开关四周都能切，不用去戳那个 72×72 的小方块。
            Image rowHit = AddImage(row, new Color(1f, 1f, 1f, 0f));
            rowHit.raycastTarget = true;

            GameObject box = RectNode("Box", row.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f), new Vector2(72f, 72f), new Vector2(40f, 0f));
            Image boxImage = AddImage(box, RowWhite, sprite, Image.Type.Sliced);
            GameObject check = RectNode("Check", box.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(44f, 44f), Vector2.zero);
            Image checkImage = AddImage(check, ButtonGreen, sprite, Image.Type.Sliced);

            Toggle toggle = row.AddComponent<Toggle>();
            toggle.targetGraphic = boxImage;
            toggle.graphic = checkImage;
            toggle.isOn = initial;

            // UIToggleBinding 带 [RequireComponent(typeof(Toggle))]，必须和 Toggle 同一节点
            UIToggleBinding binding = row.AddComponent<UIToggleBinding>();
            SetObjectField(binding, "toggle", toggle);
            BindToggle(binding, target, method);

            GameObject labelObject = RectNode("Label", row.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f), new Vector2(400f, 80f), new Vector2(140f, 0f));
            AddText(labelObject, label, 34, TextDark, TextAnchor.MiddleLeft, FontStyle.Bold, true);
        }

        // ---------------------------------------------------------------- 窗口骨架

        private static GameObject CreateWindow(string name, UILayer layer, bool exclusive)
        {
            GameObject root = new GameObject(name, typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
            RectTransform rect = (RectTransform)root.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            Canvas canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = (int)layer;

            CanvasScaler scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(DesignWidth, DesignHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0f;

            GameObject safe = Stretch("SafeArea", root.transform);
            UISafeArea safeArea = safe.AddComponent<UISafeArea>();
            safeArea.enabled = true;

            GameObject panel = Stretch("Panel", safe.transform);

            UIWindow window;
            switch (name)
            {
                case "HudWindow": window = root.AddComponent<HudWindow>(); break;
                case "MainMenuWindow": window = root.AddComponent<MainMenuWindow>(); break;
                case "ResourceDialogWindow": window = root.AddComponent<ResourceDialogWindow>(); break;
                case "SettingsWindow": window = root.AddComponent<SettingsWindow>(); break;
                case "ConfirmDialogWindow": window = root.AddComponent<ConfirmDialogWindow>(); break;
                case "ListDialogWindow": window = root.AddComponent<ListDialogWindow>(); break;
                case "TaskWindow": window = root.AddComponent<TaskWindow>(); break;
                case "RankWindow": window = root.AddComponent<RankWindow>(); break;
                case "GalleryWindow": window = root.AddComponent<GalleryWindow>(); break;
                case "LuckyWheelWindow": window = root.AddComponent<LuckyWheelWindow>(); break;
                case "ResultWindow": window = root.AddComponent<ResultWindow>(); break;
                case "ToastWindow": window = root.AddComponent<ToastWindow>(); break;
                default: throw new InvalidOperationException("unknown window: " + name);
            }

            SetObjectField(window, "canvasGroup", root.GetComponent<CanvasGroup>());
            SetObjectField(window, "panelRoot", (RectTransform)panel.transform);
            SetIntField(window, "layer", (int)layer);
            SetBoolField(window, "exclusiveLayer", exclusive);
            SetStringField(window, "windowKey", name);
            return root;
        }

        private static void AddBackdrop(GameObject safe, UnityEngine.Object target, string closeMethod)
        {
            GameObject backdrop = Stretch("Backdrop", safe.transform);
            Image image = AddImage(backdrop, BackdropColor);
            image.raycastTarget = true;
            Button button = MakeButton(backdrop, image, Color.white, Color.white);
            button.transition = Selectable.Transition.None;
            BindClick(backdrop, target, closeMethod);
        }

        // ---------------------------------------------------------------- 资产工具

        private static Sprite Art(string folder, string name)
        {
            string dir = folder == "Popups" ? PopupArtDir : MenuArtDir;
            string path = dir + "/" + name + ".png";
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) Debug.LogError("[CommonUI] art missing: " + path);
            return sprite;
        }

        private static GameObject RectNode(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 pivot, Vector2 size, Vector2 position)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            if (parent != null) go.transform.SetParent(parent, false);
            RectTransform rect = (RectTransform)go.transform;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            return go;
        }

        private static GameObject Stretch(string name, Transform parent)
        {
            return RectNode(name, parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        }

        private static T FindChild<T>(GameObject root, string childName) where T : Component
        {
            Transform child = root.transform.Find(childName);
            if (child != null)
            {
                T direct = child.GetComponent<T>();
                if (direct != null) return direct;
            }
            T[] all = root.GetComponentsInChildren<T>(true);
            return all.Length > 0 ? all[0] : null;
        }

        private static Image AddImage(GameObject go, Color color, Sprite sprite = null, Image.Type type = Image.Type.Simple)
        {
            Image image = go.GetComponent<Image>();
            if (image == null) image = go.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            if (sprite != null)
            {
                image.sprite = sprite;
                image.type = type;
            }
            return image;
        }

        /// <summary>图标：保持比例、不拉伸。</summary>
        private static Image AddIcon(GameObject go, Sprite sprite)
        {
            Image image = AddImage(go, Color.white, sprite, Image.Type.Simple);
            image.preserveAspect = true;
            return image;
        }

        private static Text AddText(GameObject go, string value, int fontSize, Color color,
            TextAnchor anchor = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Normal, bool singleLine = false)
        {
            Text text = go.GetComponent<Text>();
            if (text == null) text = go.AddComponent<Text>();
            text.font = UIFont();
            text.text = value;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = anchor;
            text.fontStyle = style;
            text.horizontalOverflow = singleLine ? HorizontalWrapMode.Overflow : HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        private static Font UIFont()
        {
            Font font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
            if (font != null) return font;
            Debug.LogWarning("[CommonUI] 字体缺失，回退到内置字体：" + FontPath);
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private static Button MakeButton(GameObject go, Image image, Color normal, Color hover)
        {
            Button button = go.GetComponent<Button>();
            if (button == null) button = go.AddComponent<Button>();
            button.targetGraphic = image;
            image.raycastTarget = true;
            button.transition = Selectable.Transition.ColorTint;
            ColorBlock colors = button.colors;
            colors.normalColor = normal;
            colors.highlightedColor = hover;
            colors.pressedColor = normal * 0.85f;
            colors.selectedColor = normal;
            colors.disabledColor = new Color(0.62f, 0.62f, 0.62f, 0.6f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            return button;
        }

        private static void BindClick(GameObject go, UnityEngine.Object target, string method)
        {
            UIButtonBinding binding = go.GetComponent<UIButtonBinding>();
            if (binding == null) binding = go.AddComponent<UIButtonBinding>();
            SetObjectField(binding, "button", go.GetComponent<Button>());
            MethodInfo info = target.GetType().GetMethod(method, BindingFlags.Public | BindingFlags.Instance);
            if (info == null)
            {
                Debug.LogError("[CommonUI] missing bind target: " + target.GetType().Name + "." + method);
                return;
            }
            UnityAction action = (UnityAction)Delegate.CreateDelegate(typeof(UnityAction), target, info);
            UnityEventTools.AddPersistentListener(binding.Click, action);
            EditorUtility.SetDirty(binding);
        }

        private static void BindToggle(UIToggleBinding binding, UnityEngine.Object target, string method)
        {
            MethodInfo info = target.GetType().GetMethod(method, BindingFlags.Public | BindingFlags.Instance);
            if (info == null)
            {
                Debug.LogError("[CommonUI] missing toggle bind target: " + target.GetType().Name + "." + method);
                return;
            }
            UnityAction<bool> action = (UnityAction<bool>)Delegate.CreateDelegate(typeof(UnityAction<bool>), target, info);
            UnityEventTools.AddPersistentListener(binding.ValueChanged, action);
            EditorUtility.SetDirty(binding);
        }

        private static void SetObjectField(UnityEngine.Object target, string field, UnityEngine.Object value)
        {
            SerializedObject serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null)
            {
                Debug.LogError("[CommonUI] missing serialized field: " + target.GetType().Name + "." + field);
                return;
            }
            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetIntField(UnityEngine.Object target, string field, int value)
        {
            SerializedObject serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null) return;
            property.intValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetBoolField(UnityEngine.Object target, string field, bool value)
        {
            SerializedObject serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null) return;
            property.boolValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetStringField(UnityEngine.Object target, string field, string value)
        {
            SerializedObject serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null) return;
            property.stringValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetFloatField(UnityEngine.Object target, string field, float value)
        {
            SerializedObject serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null) return;
            property.floatValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>给数组型序列化字段整体赋值（例如转盘的 8 个奖项文字）。</summary>
        private static void SetStringArrayField(UnityEngine.Object target, string field, string[] values)
        {
            SerializedObject serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null || !property.isArray)
            {
                Debug.LogError("[CommonUI] missing string array field: " + target.GetType().Name + "." + field);
                return;
            }

            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
                property.GetArrayElementAtIndex(i).stringValue = values[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetArrayField(UnityEngine.Object target, string field, UnityEngine.Object[] values)
        {
            SerializedObject serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null || !property.isArray)
            {
                Debug.LogError("[CommonUI] missing array field: " + target.GetType().Name + "." + field);
                return;
            }

            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>按绝对路径取 Sprite（Art 只覆盖 MainMenu / Popups，转盘素材走这个）。</summary>
        private static Sprite SpriteAt(string path)
        {
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) Debug.LogError("[CommonUI] art missing: " + path);
            return sprite;
        }

        private static GameObject SavePrefab(GameObject root, string path)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return prefab;
        }

        private static UIWindowCatalog BuildCatalog(Dictionary<string, GameObject> prefabs)
        {
            UIWindowCatalog catalog = AssetDatabase.LoadAssetAtPath<UIWindowCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<UIWindowCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }

            List<UIWindowCatalog.Entry> entries = new List<UIWindowCatalog.Entry>();
            for (int i = 0; i < Specs.Count; i++)
            {
                WindowSpec spec = Specs[i];
                GameObject prefab;
                if (!prefabs.TryGetValue(spec.key, out prefab)) continue;
                entries.Add(new UIWindowCatalog.Entry
                {
                    key = spec.key,
                    prefab = prefab,
                    layer = spec.layer,
                    exclusive = spec.exclusive
                });
            }
            catalog.entries = entries;
            EditorUtility.SetDirty(catalog);
            return catalog;
        }

        /// <summary>
        /// 增量更新示例场景：只重建本生成器自己拥有的节点（SceneUI 下的烘焙窗口），
        /// 场景里别的东西——包括手动加的 EventSystem、相机、调试对象——一律保留。
        /// 第一次生成时才新建场景。
        /// </summary>
        private static void BuildScene(Dictionary<string, GameObject> prefabs)
        {
            bool exists = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null;

            // 场景已经打开就直接用当前这一份，绝不再 OpenScene 一次 —— 那会把没保存的手工改动丢掉。
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.IsValid() || !scene.isLoaded)
            {
                scene = exists
                    ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single)
                    : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }

            EnsureMainCamera();
            EnsureEventSystem();

            // 场景里只留 UI 本身：UIManager 由 RuntimeInitializeOnLoadMethod 自动补，
            // catalog 放在 Resources 下自己加载，所以这里不摆任何辅助节点。
            // 烘焙的窗口是本生成器的产物，每次重建；其它节点不动。
            GameObject previous = FindRoot(scene, "SceneUI");
            if (previous != null) UnityEngine.Object.DestroyImmediate(previous);

            GameObject sceneUi = new GameObject("SceneUI");
            BakeWindow(sceneUi.transform, "HudWindow", prefabs);
            BakeWindow(sceneUi.transform, "MainMenuWindow", prefabs);

            // 遮挡区辅助线不烘进场景：它是排版参考，不是游戏内容。
            // 要看就在 Tools/Common UI/小游戏遮挡区预览 里看（也能一键放进/移除当前场景），
            // 预制体照常生成在 Samples/Prefabs/MiniGameNavBarGuide.prefab，随时可拖。

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        // ---------------------------------------------------------------- 幸运转盘

        /// <summary>
        /// 幸运转盘（对标 Rent_Pool 的 LuckyWheelPanel）。盘面几何全部按原项目：
        /// 外圈 710、盘面 500、文字环 170、指针 92×176 立在 (0, 312*0.87)，整体缩放 0.87。
        /// </summary>
        private static void BuildLuckyWheel(Sprite rounded, Dictionary<string, GameObject> prefabs)
        {
            GameObject root = CreateWindow("LuckyWheelWindow", UILayer.Dialog, false);
            GameObject safe = root.transform.Find("SafeArea").gameObject;
            LuckyWheelWindow window = root.GetComponent<LuckyWheelWindow>();

            // 点空白关闭
            GameObject backdrop = Stretch("Backdrop", safe.transform);
            Image backdropImage = AddImage(backdrop, new Color(0f, 0f, 0f, 0.62f));
            backdropImage.raycastTarget = true;
            Button backdropButton = backdrop.AddComponent<Button>();
            backdropButton.transition = Selectable.Transition.None;
            BindClick(backdrop, window, "CloseSelf");

            GameObject board = AddBoard(safe, 810f, 1040f);
            AddHeader(board, "幸运大转盘", window, "CloseSelf");

            const float wheelScale = 0.87f;
            Vector2 wheelCenter = new Vector2(0f, 60f);

            GameObject rim = RectNode("WheelRim", board.transform, new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(710f, 710f), wheelCenter);
            AddIcon(rim, SpriteAt(ResourcesArt + "/LuckyWheel/wheel_disc.png"));
            rim.transform.localScale = new Vector3(wheelScale, wheelScale, 1f);

            GameObject disc = RectNode("WheelDisc", board.transform, new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(500f, 500f), wheelCenter);
            AddIcon(disc, SpriteAt(ResourcesArt + "/LuckyWheel/wheel_face.png"));
            disc.transform.localScale = new Vector3(wheelScale, wheelScale, 1f);
            Outline outline = disc.AddComponent<Outline>();
            outline.effectColor = new Color32(130, 79, 31, 230);
            outline.effectDistance = new Vector2(4f, -4f);
            outline.useGraphicAlpha = true;

            // 8 条分割线：pivot 在底端，绕圆心贴边
            for (int i = 0; i < WheelSectorCount; i++)
            {
                GameObject line = RectNode("DividerLine" + i, disc.transform, new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), new Vector2(4f, 250f), Vector2.zero);
                AddImage(line, new Color32(130, 79, 31, 230));
                line.transform.localRotation = Quaternion.Euler(0f, 0f, -(i + 0.5f) * WheelSectorAngle);
            }

            // 8 个奖项文字
            Text[] amounts = new Text[WheelSectorCount];
            for (int i = 0; i < WheelSectorCount; i++)
            {
                float angle = i * WheelSectorAngle * Mathf.Deg2Rad;
                Vector2 direction = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
                GameObject prize = RectNode("Prize" + i, disc.transform, new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(102f, 76f), direction * 170f);
                GameObject label = Stretch("Amount", prize.transform);
                amounts[i] = AddText(label, "0", 34, TextDark, TextAnchor.MiddleCenter, FontStyle.Bold, true);
            }

            GameObject pointer = RectNode("WheelPointer", board.transform, new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(92f, 176f),
                wheelCenter + Vector2.up * (312f * wheelScale));
            AddIcon(pointer, SpriteAt(ResourcesArt + "/LuckyWheel/wheel_pointer.png"));
            pointer.transform.localScale = new Vector3(wheelScale, wheelScale, 1f);

            GameObject hub = RectNode("WheelHub", board.transform, new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(132f, 132f), wheelCenter);
            AddImage(hub, CardYellow, rounded, Image.Type.Sliced);
            hub.transform.localScale = new Vector3(wheelScale, wheelScale, 1f);
            GameObject hubLabel = Stretch("HubLabel", hub.transform);
            AddText(hubLabel, "GO", 34, TextDark, TextAnchor.MiddleCenter, FontStyle.Bold, true);

            GameObject caption = RectNode("Caption", board.transform, new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(680f, 44f), new Vector2(0f, -290f));
            SetObjectField(window, "caption",
                AddText(caption, string.Empty, 26, TextMuted, TextAnchor.MiddleCenter, FontStyle.Normal, true));

            GameObject status = RectNode("Status", board.transform, new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(680f, 44f), new Vector2(0f, -342f));
            SetObjectField(window, "status",
                AddText(status, string.Empty, 30, HeaderColor, TextAnchor.MiddleCenter, FontStyle.Bold, true));

            GameObject spin = RectNode("BtnSpin", board.transform, new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(420f, 116f), new Vector2(0f, 116f));
            Image spinImage = AddImage(spin, ButtonGreen, rounded, Image.Type.Sliced);
            Button spinButton = MakeButton(spin, spinImage, ButtonGreen, ButtonGreenHover);
            BindClick(spin, window, "Spin");
            GameObject spinLabel = Stretch("Label", spin.transform);
            SetObjectField(window, "spinLabel",
                AddText(spinLabel, "金币抽奖", 40, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold, true));

            SetObjectField(window, "disc", (RectTransform)disc.transform);
            SetArrayField(window, "amounts", amounts);
            SetObjectField(window, "spinButton", spinButton);

            Transform closeTransform = board.transform.Find("Close");
            if (closeTransform != null) SetObjectField(window, "closeButton", closeTransform.GetComponent<Button>());
            else Debug.LogError("[CommonUI] LuckyWheelWindow missing Close button");

            prefabs[root.name] = SavePrefab(root, PrefabDir + "/LuckyWheelWindow.prefab");
        }

        /// <summary>主界面中间的转盘入口：水车逐帧动画，点开转盘。</summary>
        private static void BuildWheelEntry(GameObject safe, MainMenuWindow window)
        {
            GameObject entry = RectNode("WheelEntry", safe.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0.5f, 0.5f), new Vector2(190f, 190f), new Vector2(0f, -1250f));
            Image hit = AddImage(entry, new Color(1f, 1f, 1f, 0f));
            MakeButton(entry, hit, new Color(1f, 1f, 1f, 0f), new Color(1f, 1f, 1f, 0.12f));
            BindClick(entry, window, "OpenWheel");

            GameObject wheel = RectNode("WaterWheel", entry.transform, new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(170f, 162f), Vector2.zero);
            AddIcon(wheel, SpriteAt(ResourcesArt + "/LuckyWheel/WaterWheel/shuiche_0000.png"));

            // 逐帧动画：帧序列运行时从 Resources 加载，编辑器里先用第一帧排版。
            UISpriteAnimation animation = wheel.AddComponent<UISpriteAnimation>();
            SetStringField(animation, "resourcePath", "LuckyWheel/WaterWheel");
            SetFloatField(animation, "framesPerSecond", 12f);
        }

        // ---------------------------------------------------------------- 小游戏遮挡区

        /// <summary>
        /// 抖音 / 微信小游戏的系统遮挡区辅助线（状态栏 + 胶囊 + 手势条）。
        /// 只做排版参考：运行时 <see cref="MiniGameNavBarGuide"/> 会把自己关掉。
        /// </summary>
        private static void BuildNavBarGuide(Sprite rounded, Dictionary<string, GameObject> prefabs)
        {
            GameObject root = new GameObject("MiniGameNavBarGuide", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler));
            RectTransform rect = (RectTransform)root.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            Canvas canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 200; // 压在所有窗口之上，才看得出谁被挡

            CanvasScaler scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(DesignWidth, DesignHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0f;

            GameObject status = RectNode("StatusBar", root.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, 127f), Vector2.zero);
            AddImage(status, new Color(0f, 0f, 0f, 0.18f));

            GameObject capsule = RectNode("Capsule", root.transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(1f, 1f), new Vector2(250f, 92f), new Vector2(-20f, -139f));
            AddImage(capsule, new Color(0f, 0f, 0f, 0.34f), rounded, Image.Type.Sliced);
            GameObject capsuleLabel = Stretch("Label", capsule.transform);
            AddText(capsuleLabel, "系统胶囊", 30, new Color(1f, 1f, 1f, 0.8f),
                TextAnchor.MiddleCenter, FontStyle.Normal, true);

            GameObject home = RectNode("HomeIndicator", root.transform, new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(386f, 14f), new Vector2(0f, 23f));
            AddImage(home, new Color(0f, 0f, 0f, 0.45f), rounded, Image.Type.Sliced);

            MiniGameNavBarGuide guide = root.AddComponent<MiniGameNavBarGuide>();
            SetObjectField(guide, "statusBar", (RectTransform)status.transform);
            SetObjectField(guide, "capsule", (RectTransform)capsule.transform);
            SetObjectField(guide, "homeIndicator", (RectTransform)home.transform);

            prefabs[root.name] = SavePrefab(root, PrefabDir + "/MiniGameNavBarGuide.prefab");
        }

        private static GameObject FindRoot(Scene scene, string name)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
                if (roots[i] != null && roots[i].name == name) return roots[i];
            return null;
        }

        private static void EnsureMainCamera()
        {
            if (Camera.main != null) return;
            if (UnityEngine.Object.FindFirstObjectByType<Camera>(FindObjectsInactive.Include) != null) return;

            GameObject cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            cameraObject.tag = "MainCamera";
            Camera camera = cameraObject.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(247, 241, 216, 255);
            camera.orthographic = true;
        }

        /// <summary>
        /// 没有 EventSystem 的 UI 场景点不动任何按钮，这里只补缺、不覆盖已有的。
        /// </summary>
        private static void EnsureEventSystem()
        {
            if (UnityEngine.Object.FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>(
                    FindObjectsInactive.Include) != null) return;

            GameObject eventSystem = new GameObject("EventSystem",
                typeof(UnityEngine.EventSystems.EventSystem),
                typeof(UnityEngine.EventSystems.StandaloneInputModule));
            eventSystem.transform.position = Vector3.zero;
        }

        private static void BakeWindow(Transform parent, string key, Dictionary<string, GameObject> prefabs)
        {
            GameObject prefab;
            if (!prefabs.TryGetValue(key, out prefab) || prefab == null) return;
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.name = key;
        }

        private static void EnsureFolder(string path)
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

        private static Sprite EnsureRoundedSprite()
        {
            Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(SpritePath);
            if (existing != null) return existing;

            const int size = 64;
            const int radius = 16;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(radius - x, x - (size - 1 - radius), 0f);
                    float dy = Mathf.Max(radius - y, y - (size - 1 - radius), 0f);
                    bool inside = dx * dx + dy * dy <= radius * radius;
                    pixels[y * size + x] = inside
                        ? new Color32(255, 255, 255, 255)
                        : new Color32(255, 255, 255, 0);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();

            string projectRoot = Application.dataPath.Substring(0, Application.dataPath.Length - "Assets".Length);
            File.WriteAllBytes(Path.Combine(projectRoot, SpritePath), texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);

            AssetDatabase.ImportAsset(SpritePath, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(SpritePath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spriteBorder = new Vector4(18f, 18f, 18f, 18f);
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(SpritePath);
        }
    }
}
