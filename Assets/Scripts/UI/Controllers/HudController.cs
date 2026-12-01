using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// HUD 窗口控制器：顶栏的设置、返回确认，以及体力 / 兑换票 / 金币三个入口。
/// 顶栏按钮在 HudBar.prefab 与 MainPage.prefab 的 Inspector 里直接绑定到下面这些 public 方法。
/// </summary>
public sealed class HudController : UIWindowController
{
    // @trace UI-001
    public void OpenSettings()
    {
        bool inGameplay = Root.CurrentPage == PageId.Gameplay;
        System.Action primary = inGameplay ? (System.Action)SettingsReturnToMain : null;
        Root.OpenModal(modal =>
        {
            Root.SetupModal(modal, "设置", null, inGameplay ? "返回主界面" : null, null, primary);
            if (inGameplay)
                modal.ApplyPresentation(Theme.primary, centerPrimary: true);
            if (modal.toggleRoot == null) return;
            modal.toggleRoot.SetActive(true);
            modal.musicToggle.SetIsOnWithoutNotify(State.Music);
            modal.sfxToggle.SetIsOnWithoutNotify(State.Sfx);
            modal.vibrationToggle.SetIsOnWithoutNotify(State.Vibration);
        });
    }

    /// <summary>设置弹窗的「返回主界面」：先关设置，再弹返回确认。</summary>
    public void SettingsReturnToMain()
    {
        Root.CloseTopModal();
        OpenReturnConfirm();
    }

    // @trace UI-010
    public void OpenReturnConfirm()
    {
        Root.OpenModal(modal =>
        {
            Root.SetupModal(modal, "确定返回主菜单？", "当前关卡进度将不会保存。", "确定返回", "取消",
                ConfirmReturnToMainMenu, CancelModal);
            modal.ApplyPresentation(Theme.primary, centerMessage: true);
        });
    }

    /// <summary>返回确认弹窗的「确定返回」：跨场景跳回主界面。</summary>
    public void ConfirmReturnToMainMenu()
    {
        SceneFlow.LoadMainMenu();
    }

    /// <summary>通用「取消」。</summary>
    public void CancelModal()
    {
        Root.CloseTopModal();
    }

    // 三个资源入口的动作统一由 ResourceModalController 实现，顶栏只做转发。
    // @trace NUM-001, NUM-002, UI-002
    public void OpenStamina()
    {
        ResourceModalController controller = FindResourceModal();
        if (controller != null) controller.OpenStamina();
    }

    // @trace UI-003, UI-007
    public void OpenTicket()
    {
        ResourceModalController controller = FindResourceModal();
        if (controller != null) controller.OpenTicket();
    }

    // @trace UI-014
    public void OpenCoin()
    {
        ResourceModalController controller = FindResourceModal();
        if (controller != null) controller.OpenCoin();
    }

    private static ResourceModalController FindResourceModal()
    {
        ResourceModalController controller = FindFirstObjectByType<ResourceModalController>(FindObjectsInactive.Include);
        if (controller == null)
            Debug.LogError("[CommonUI] ResourceModalController 未挂到 HudBar.prefab 上，体力/兑换票/金币弹窗会点不开");
        return controller;
    }

    /// <summary>非完整主页模式下把票 / 金币入口置灰（原 MakeReadOnly 逻辑内联）。</summary>
    public void ConfigureHomeOperations()
    {
        if (Root.HomeOperations) return;
        MakeReadOnly(Root.Hud);
        if (Root.MainPage != null) MakeReadOnly(Root.MainPage.menuHud);
    }

    private static void MakeReadOnly(HudView view)
    {
        if (view == null) return;
        MakeReadOnly(view.ticketBox);
        MakeReadOnly(view.coinBox);
    }

    private static void MakeReadOnly(Button button)
    {
        if (button == null) return;
        button.transition = Selectable.Transition.None;
        button.interactable = false;
    }
}
