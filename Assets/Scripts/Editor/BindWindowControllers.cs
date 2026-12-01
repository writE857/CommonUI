using System;
using System.Reflection;
using CommonUI;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// 把 Rent_Pool 原版窗口预制体上的按钮 / 开关事件改为预制体 Inspector 里的持久绑定，
/// 目标为对应窗口控制器的 public 方法，替换掉 CommonUIRoot.Actions.cs 的代码注册。
///
/// 菜单：Tools/Common UI/Bind RentPool Window Controllers
/// 重复执行安全：每次先清掉旧的持久监听再重新加，不会叠加。
/// </summary>
public static class BindWindowControllers
{
    private const string Base = "Assets/Prefabs/UI/Parts/";

    private sealed class Bind
    {
        public string prefab;
        public string viewType;
        public string field;
        public string controllerType;
        public string method;
        /// <summary>允许字段为空（例如主界面顶栏本来就没有「退出」按钮）。</summary>
        public bool optional;
    }

    /// <summary>Toggle.onValueChanged 的绑定（设置弹窗里的三个开关）。</summary>
    private sealed class ToggleBind
    {
        public string prefab;
        public string viewType;
        public string field;
        public string controllerType;
        public string method;
    }

    /// <summary>只需要挂上控制器、按钮由别的窗口注入动作的预制体。</summary>
    private sealed class Attach
    {
        public string prefab;
        public string controllerType;
    }

    private static readonly Bind[] Bindings =
    {
        // 顶栏
        new Bind { prefab = "HudBar.prefab", viewType = "HudView", field = "settingsButton", controllerType = "HudController", method = "OpenSettings" },
        new Bind { prefab = "HudBar.prefab", viewType = "HudView", field = "backButton", controllerType = "HudController", method = "OpenReturnConfirm" },
        new Bind { prefab = "HudBar.prefab", viewType = "HudView", field = "staminaBox", controllerType = "HudController", method = "OpenStamina" },
        new Bind { prefab = "HudBar.prefab", viewType = "HudView", field = "ticketBox", controllerType = "HudController", method = "OpenTicket" },
        new Bind { prefab = "HudBar.prefab", viewType = "HudView", field = "coinBox", controllerType = "HudController", method = "OpenCoin" },

        // 主界面：内嵌的 menuHud 是头图上方那条顶栏，和 HudBar 是同一套按钮，都要绑。
        new Bind { prefab = "MainPage.prefab", viewType = "HudView", field = "settingsButton", controllerType = "HudController", method = "OpenSettings" },
        new Bind { prefab = "MainPage.prefab", viewType = "HudView", field = "backButton", controllerType = "HudController", method = "OpenReturnConfirm", optional = true },
        new Bind { prefab = "MainPage.prefab", viewType = "HudView", field = "staminaBox", controllerType = "HudController", method = "OpenStamina" },
        new Bind { prefab = "MainPage.prefab", viewType = "HudView", field = "ticketBox", controllerType = "HudController", method = "OpenTicket" },
        new Bind { prefab = "MainPage.prefab", viewType = "HudView", field = "coinBox", controllerType = "HudController", method = "OpenCoin" },

        new Bind { prefab = "MainPage.prefab", viewType = "MainPageView", field = "startButton", controllerType = "MainMenuEntryController", method = "StartGame" },
        new Bind { prefab = "MainPage.prefab", viewType = "MainPageView", field = "dailyButton", controllerType = "MainMenuEntryController", method = "OpenDailyChallenge" },
        new Bind { prefab = "MainPage.prefab", viewType = "MainPageView", field = "shareFriendButton", controllerType = "MainMenuEntryController", method = "ShareFriend" },
        new Bind { prefab = "MainPage.prefab", viewType = "MainPageView", field = "subscribeButton", controllerType = "MainMenuEntryController", method = "OpenSubscribe" },
        new Bind { prefab = "MainPage.prefab", viewType = "MainPageView", field = "entryRewardButton", controllerType = "MainMenuEntryController", method = "OpenEntryReward" },
        new Bind { prefab = "MainPage.prefab", viewType = "MainPageView", field = "wheelButton", controllerType = "WheelController", method = "OpenWheel" },
        new Bind { prefab = "MainPage.prefab", viewType = "MainPageView", field = "rankButton", controllerType = "RankController", method = "OpenRankModal" },
        new Bind { prefab = "MainPage.prefab", viewType = "MainPageView", field = "taskButton", controllerType = "TaskController", method = "OpenTaskModal" },
        new Bind { prefab = "MainPage.prefab", viewType = "MainPageView", field = "galleryButton", controllerType = "GalleryController", method = "OpenGalleryModal" },

        // 结算页
        new Bind { prefab = "ResultPage.prefab", viewType = "ResultPageView", field = "failCloseButton", controllerType = "ResultController", method = "CloseFail" },
        new Bind { prefab = "ResultPage.prefab", viewType = "ResultPageView", field = "adReviveButton", controllerType = "ResultController", method = "AdRevive" },
        new Bind { prefab = "ResultPage.prefab", viewType = "ResultPageView", field = "shareReviveButton", controllerType = "ResultController", method = "ShareRevive" },
        new Bind { prefab = "ResultPage.prefab", viewType = "ResultPageView", field = "settleButton", controllerType = "ResultController", method = "Settle" },
        new Bind { prefab = "ResultPage.prefab", viewType = "ResultPageView", field = "winCloseButton", controllerType = "ResultController", method = "CloseWin" },
        new Bind { prefab = "ResultPage.prefab", viewType = "ResultPageView", field = "doubleAdButton", controllerType = "ResultController", method = "DoubleAd" },
        new Bind { prefab = "ResultPage.prefab", viewType = "ResultPageView", field = "doubleShareButton", controllerType = "ResultController", method = "DoubleShare" },
        new Bind { prefab = "ResultPage.prefab", viewType = "ResultPageView", field = "continueButton", controllerType = "ResultController", method = "Continue" },

        // 任务浮条
        new Bind { prefab = "TaskFloat.prefab", viewType = "TaskFloatView", field = "openButton", controllerType = "TaskFloatController", method = "OpenTaskModal" },
        new Bind { prefab = "TaskFloat.prefab", viewType = "TaskFloatView", field = "bodyButton", controllerType = "TaskFloatController", method = "OnTaskBodyClicked" },
        new Bind { prefab = "TaskFloat.prefab", viewType = "TaskFloatView", field = "drawerToggle", controllerType = "TaskFloatView", method = "ToggleDrawer" },

        // 二级页（排行 / 任务 / 图鉴 / 商城）右上角 X
        new Bind { prefab = "RankPage.prefab", viewType = "GenericPageView", field = "closeButton", controllerType = "GenericPageController", method = "CloseToMain" },
        new Bind { prefab = "TaskPage.prefab", viewType = "GenericPageView", field = "closeButton", controllerType = "GenericPageController", method = "CloseToMain" },
        new Bind { prefab = "GalleryPage.prefab", viewType = "GenericPageView", field = "closeButton", controllerType = "GenericPageController", method = "CloseToMain" },
        new Bind { prefab = "ShopPage.prefab", viewType = "GenericPageView", field = "closeButton", controllerType = "GenericPageController", method = "CloseToMain" },

        // 通用弹窗：四个入口固定绑死，动作由打开它的人注入
        new Bind { prefab = "Modal0.prefab", viewType = "ModalView", field = "primary", controllerType = "ModalController", method = "OnPrimaryClicked" },
        new Bind { prefab = "Modal0.prefab", viewType = "ModalView", field = "secondary", controllerType = "ModalController", method = "OnSecondaryClicked" },
        new Bind { prefab = "Modal0.prefab", viewType = "ModalView", field = "close", controllerType = "ModalController", method = "OnCloseClicked" },
        new Bind { prefab = "Modal0.prefab", viewType = "ModalView", field = "backdrop", controllerType = "ModalController", method = "OnBackdropClicked" },
        new Bind { prefab = "Modal1.prefab", viewType = "ModalView", field = "primary", controllerType = "ModalController", method = "OnPrimaryClicked" },
        new Bind { prefab = "Modal1.prefab", viewType = "ModalView", field = "secondary", controllerType = "ModalController", method = "OnSecondaryClicked" },
        new Bind { prefab = "Modal1.prefab", viewType = "ModalView", field = "close", controllerType = "ModalController", method = "OnCloseClicked" },
        new Bind { prefab = "Modal1.prefab", viewType = "ModalView", field = "backdrop", controllerType = "ModalController", method = "OnBackdropClicked" },
        new Bind { prefab = "Modal2.prefab", viewType = "ModalView", field = "primary", controllerType = "ModalController", method = "OnPrimaryClicked" },
        new Bind { prefab = "Modal2.prefab", viewType = "ModalView", field = "secondary", controllerType = "ModalController", method = "OnSecondaryClicked" },
        new Bind { prefab = "Modal2.prefab", viewType = "ModalView", field = "close", controllerType = "ModalController", method = "OnCloseClicked" },
        new Bind { prefab = "Modal2.prefab", viewType = "ModalView", field = "backdrop", controllerType = "ModalController", method = "OnBackdropClicked" },

        // 图鉴二级网格页复用弹窗结构
        new Bind { prefab = "GalleryGridModal.prefab", viewType = "ModalView", field = "primary", controllerType = "ModalController", method = "OnPrimaryClicked" },
        new Bind { prefab = "GalleryGridModal.prefab", viewType = "ModalView", field = "secondary", controllerType = "ModalController", method = "OnSecondaryClicked" },
        new Bind { prefab = "GalleryGridModal.prefab", viewType = "ModalView", field = "close", controllerType = "ModalController", method = "OnCloseClicked" },
        new Bind { prefab = "GalleryGridModal.prefab", viewType = "ModalView", field = "backdrop", controllerType = "ModalController", method = "OnBackdropClicked" },

        // 列表型弹窗
        new Bind { prefab = "ListRankModal.prefab", viewType = "ListModalView", field = "close", controllerType = "ListModalController", method = "OnCloseClicked" },
        new Bind { prefab = "ListRankModal.prefab", viewType = "ListModalView", field = "backdrop", controllerType = "ListModalController", method = "OnBackdropClicked" },
        new Bind { prefab = "ListTaskModal.prefab", viewType = "ListModalView", field = "close", controllerType = "ListModalController", method = "OnCloseClicked" },
        new Bind { prefab = "ListTaskModal.prefab", viewType = "ListModalView", field = "backdrop", controllerType = "ListModalController", method = "OnBackdropClicked" },
        new Bind { prefab = "ListGalleryModal.prefab", viewType = "ListModalView", field = "close", controllerType = "ListModalController", method = "OnCloseClicked" },
        new Bind { prefab = "ListGalleryModal.prefab", viewType = "ListModalView", field = "backdrop", controllerType = "ListModalController", method = "OnBackdropClicked" }
    };

    private static readonly ToggleBind[] ToggleBindings =
    {
        new ToggleBind { prefab = "Modal0.prefab", viewType = "ModalView", field = "musicToggle", controllerType = "ModalController", method = "OnMusicToggle" },
        new ToggleBind { prefab = "Modal0.prefab", viewType = "ModalView", field = "sfxToggle", controllerType = "ModalController", method = "OnSfxToggle" },
        new ToggleBind { prefab = "Modal0.prefab", viewType = "ModalView", field = "vibrationToggle", controllerType = "ModalController", method = "OnVibrationToggle" },
        new ToggleBind { prefab = "Modal1.prefab", viewType = "ModalView", field = "musicToggle", controllerType = "ModalController", method = "OnMusicToggle" },
        new ToggleBind { prefab = "Modal1.prefab", viewType = "ModalView", field = "sfxToggle", controllerType = "ModalController", method = "OnSfxToggle" },
        new ToggleBind { prefab = "Modal1.prefab", viewType = "ModalView", field = "vibrationToggle", controllerType = "ModalController", method = "OnVibrationToggle" },
        new ToggleBind { prefab = "Modal2.prefab", viewType = "ModalView", field = "musicToggle", controllerType = "ModalController", method = "OnMusicToggle" },
        new ToggleBind { prefab = "Modal2.prefab", viewType = "ModalView", field = "sfxToggle", controllerType = "ModalController", method = "OnSfxToggle" },
        new ToggleBind { prefab = "Modal2.prefab", viewType = "ModalView", field = "vibrationToggle", controllerType = "ModalController", method = "OnVibrationToggle" }
    };

    private static readonly Attach[] Attachments =
    {
        // 体力 / 兑换票 / 金币弹窗的业务动作在 ResourceModalController 里，它挂在顶栏上。
        new Attach { prefab = "HudBar.prefab", controllerType = "ResourceModalController" }
    };

    [MenuItem("Tools/Common UI/Bind RentPool Window Controllers")]
    public static void BindAll()
    {
        int bound = 0;
        int toggled = 0;

        for (int i = 0; i < Bindings.Length; i++)
        {
            Bind bind = Bindings[i];
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Base + bind.prefab);
            if (prefab == null) { Debug.LogError("[CommonUI] prefab missing: " + bind.prefab); continue; }

            Component controller = ResolveController(prefab, bind.prefab, bind.controllerType);
            Button button = ResolveField<Button>(prefab, bind.prefab, bind.viewType, bind.field, bind.optional);
            if (controller == null || button == null) continue;

            MethodInfo method = controller.GetType().GetMethod(bind.method, BindingFlags.Public | BindingFlags.Instance);
            if (method == null)
            {
                Debug.LogError("[CommonUI] controller method missing: " + bind.controllerType + "." + bind.method);
                continue;
            }

            UIButtonBinding binding = button.GetComponent<UIButtonBinding>();
            if (binding == null) binding = button.gameObject.AddComponent<UIButtonBinding>();
            for (int p = binding.Click.GetPersistentEventCount() - 1; p >= 0; p--)
                UnityEventTools.RemovePersistentListener(binding.Click, p);
            SerializedObject serialized = new SerializedObject(binding);
            SerializedProperty buttonProperty = serialized.FindProperty("button");
            if (buttonProperty != null) buttonProperty.objectReferenceValue = button;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            UnityAction action = (UnityAction)Delegate.CreateDelegate(typeof(UnityAction), controller, method);
            UnityEventTools.AddPersistentListener(binding.Click, action);
            EditorUtility.SetDirty(binding);
            EditorUtility.SetDirty(prefab);
            bound++;
        }

        for (int i = 0; i < ToggleBindings.Length; i++)
        {
            ToggleBind bind = ToggleBindings[i];
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Base + bind.prefab);
            if (prefab == null) { Debug.LogError("[CommonUI] prefab missing: " + bind.prefab); continue; }

            Component controller = ResolveController(prefab, bind.prefab, bind.controllerType);
            Toggle toggle = ResolveField<Toggle>(prefab, bind.prefab, bind.viewType, bind.field);
            if (controller == null || toggle == null) continue;

            MethodInfo method = controller.GetType().GetMethod(bind.method, BindingFlags.Public | BindingFlags.Instance);
            if (method == null)
            {
                Debug.LogError("[CommonUI] controller method missing: " + bind.controllerType + "." + bind.method);
                continue;
            }

            for (int p = toggle.onValueChanged.GetPersistentEventCount() - 1; p >= 0; p--)
                UnityEventTools.RemovePersistentListener(toggle.onValueChanged, p);
            UnityAction<bool> action = (UnityAction<bool>)Delegate.CreateDelegate(typeof(UnityAction<bool>), controller, method);
            UnityEventTools.AddBoolPersistentListener(toggle.onValueChanged, action, true);
            EditorUtility.SetDirty(toggle);
            EditorUtility.SetDirty(prefab);
            toggled++;
        }

        int attached = 0;
        for (int i = 0; i < Attachments.Length; i++)
        {
            Attach attach = Attachments[i];
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Base + attach.prefab);
            if (prefab == null) { Debug.LogError("[CommonUI] prefab missing: " + attach.prefab); continue; }
            if (ResolveController(prefab, attach.prefab, attach.controllerType) != null) attached++;
        }

        AssetDatabase.SaveAssets();
        Debug.Log("[CommonUI] bound window controller events: " + bound +
                  ", toggles: " + toggled + ", controllers attached: " + attached);
    }

    private static Component ResolveController(GameObject prefab, string prefabName, string controllerType)
    {
        Type type = FindType(controllerType);
        if (type == null)
        {
            Debug.LogError("[CommonUI] controller type missing: " + controllerType);
            return null;
        }
        Component controller = prefab.GetComponent(type);
        if (controller == null) controller = prefab.AddComponent(type);
        return controller;
    }

    /// <summary>
    /// 在预制体里取视图的 public 字段（Button / Toggle 等）。
    /// 优先取预制体根上的视图，没有再往下找 —— MainPage 的内嵌 menuHud 就是子节点上的 HudView。
    /// </summary>
    private static T ResolveField<T>(GameObject prefab, string prefabName, string viewType, string field,
        bool optional = false) where T : class
    {
        Type type = FindType(viewType);
        if (type == null)
        {
            Debug.LogError("[CommonUI] view type missing: " + viewType);
            return null;
        }

        Component view = prefab.GetComponent(type);
        if (view == null) view = prefab.GetComponentInChildren(type, true);
        if (view == null)
        {
            Debug.LogError("[CommonUI] view missing: " + prefabName + " / " + viewType);
            return null;
        }

        FieldInfo info = type.GetField(field, BindingFlags.Public | BindingFlags.Instance);
        if (info == null)
        {
            Debug.LogError("[CommonUI] view field missing: " + viewType + "." + field);
            return null;
        }

        T value = info.GetValue(view) as T;
        if (value == null)
        {
            if (optional) Debug.Log("[CommonUI] skipped empty field: " + prefabName + "." + field);
            else Debug.LogError("[CommonUI] field not assignable: " + prefabName + "." + field);
        }
        return value;
    }

    private static Type FindType(string name)
    {
        Type type = Type.GetType(name + ", Assembly-CSharp");
        if (type != null) return type;
        foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            type = assembly.GetType(name);
            if (type != null) return type;
        }
        return null;
    }
}
