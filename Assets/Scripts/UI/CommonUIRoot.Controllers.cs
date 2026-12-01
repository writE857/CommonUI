using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// CommonUIRoot 的控制器转发层：只负责找到窗口控制器并把根生命周期事件转过去，
/// 不含任何按钮注册或业务逻辑。
/// </summary>
public sealed partial class CommonUIRoot
{
    private UIWindowController[] _controllers;

    internal void WireActions()
    {
        _controllers = GetComponentsInChildren<UIWindowController>(true);

        // GameplayController 在 OnEnable/OnDisable 里自行订阅玩法页事件，根不再注册。
        Find<HudController>()?.ConfigureHomeOperations();
        // 非完整主页模式（入口只有一个奖励按钮）沿用原版的调试主页布局。
        if (!HomeOperations) Find<MainMenuEntryController>()?.ConfigureDebugMainMenu();
        Find<TaskFloatController>()?.RefreshTaskFloat();
        Find<ShopController>()?.RefreshShopPage();
    }

    private T Find<T>() where T : UIWindowController
    {
        if (_controllers == null) _controllers = GetComponentsInChildren<UIWindowController>(true);
        for (int i = 0; i < _controllers.Length; i++)
            if (_controllers[i] is T typed) return typed;
        return null;
    }

    internal void ShowFailResult()
    {
        Find<ResultController>()?.ShowFailResult();
    }

    internal void ShowWinResult()
    {
        Find<ResultController>()?.ShowWinResult();
    }

    internal void OpenToolRewardModal(PondTool tool)
    {
        Find<ToolRewardController>()?.OpenToolRewardModal(tool);
    }

    internal void RequestOrderUnlock(int slot)
    {
        Find<GameplayController>()?.RequestOrderUnlock(slot);
    }

    internal void SyncTicketDrop(bool active)
    {
        Find<TicketDropController>()?.SyncTicketDrop(active);
    }

    internal void CloseToolRewardModal()
    {
        Find<ToolRewardController>()?.CloseToolRewardModal();
    }

    internal void PlaySettlementReward(int coins, Vector2 coinOrigin, int tickets, Vector2 ticketOrigin)
    {
        Canvas.ForceUpdateCanvases();
        PlayRewardFx(RewardKind.Coin, coins, coinOrigin);
        PlayRewardFx(RewardKind.Ticket, tickets, ticketOrigin);
    }

    internal void RefreshResourceModal()
    {
        Find<ResourceModalController>()?.RefreshResourceModal();
    }

    internal void RefreshShopPage()
    {
        Find<ShopController>()?.RefreshShopPage();
    }

    internal void RefreshGalleryGrid()
    {
        Find<GalleryController>()?.RefreshGalleryGrid();
    }

    internal void RefreshTaskFloat()
    {
        Find<TaskFloatController>()?.RefreshTaskFloat();
    }

    internal void RegisterRewardTargets()
    {
        var services = Ade_Framework.Integration.AdeOperationsServices.Instance;
        if (services == null) return;
        services.CoinTarget = TargetFor(RewardKind.Coin);
        services.TicketTarget = TargetFor(RewardKind.Ticket);
    }
}
