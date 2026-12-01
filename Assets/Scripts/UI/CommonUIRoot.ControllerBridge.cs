using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 控制器桥：把 CommonUIRoot 的视图引用与共享状态暴露给各窗口控制器。
/// CommonUIRoot 只作为服务宿主，不再写按钮逻辑。
/// </summary>
public sealed partial class CommonUIRoot
{
    internal HudView Hud => hud;
    internal UIView[] Pages => pages;
    internal ModalView[] Modals => modals;
    internal ListModalView[] ListModals => listModals;
    internal ModalView GalleryGridModal => galleryGridModal;
    internal MainPageView MainPage => mainPage;
    internal GameplayPageView GameplayPage => gameplayPage;
    internal ResultPageView ResultPage => resultPage;
    internal TaskFloatView TaskFloat => taskFloat;
    internal TicketDropView TicketDrop => ticketDrop;
    internal ToastView Toast => toast;
    internal RewardFxView RewardFx => rewardFx;

    internal List<ModalView> ModalStack => _modalStack;
    internal List<ListModalView> ListModalStack => _listModalStack;

    internal List<ShopProductRow> ShopRows => _shopRows;
    internal ShopService ShopService { get => _shopService; set => _shopService = value; }
    internal TMP_Text ShopBalanceLabel { get => _shopBalanceLabel; set => _shopBalanceLabel = value; }

    internal LuckyWheelPanel WheelPanel { get => _wheelPanel; set => _wheelPanel = value; }
    internal ToolRewardModal ToolRewardModal { get => _toolRewardModal; set => _toolRewardModal = value; }
    internal bool PondRewardAdPending { get => _pondRewardAdPending; set => _pondRewardAdPending = value; }
    internal int PondRewardAdRequest { get => _pondRewardAdRequest; set => _pondRewardAdRequest = value; }

    internal ModalView ResourceModal { get => _resourceModal; set => _resourceModal = value; }
    internal RewardKind ResourceModalKind { get => _resourceModalKind; set => _resourceModalKind = value; }
    internal int ResourceModalVersion { get => _resourceModalVersion; set => _resourceModalVersion = value; }
    internal bool ResourceRewardBusy { get => _resourceRewardBusy; set => _resourceRewardBusy = value; }
    internal int ResourceRewardOperation { get => _resourceRewardOperation; set => _resourceRewardOperation = value; }

    internal bool ReviveRequestBusy { get => _reviveRequestBusy; set => _reviveRequestBusy = value; }
    internal bool FailSettled { get => _failSettled; set => _failSettled = value; }
    internal bool WinRewardRequestBusy { get => _winRewardRequestBusy; set => _winRewardRequestBusy = value; }
    internal bool WinRewardClaimed { get => _winRewardClaimed; set => _winRewardClaimed = value; }
    internal int WinRewardOperation { get => _winRewardOperation; set => _winRewardOperation = value; }
    internal int WinCoinsReceived { get => _winCoinsReceived; set => _winCoinsReceived = value; }
    internal int WinTicketsReceived { get => _winTicketsReceived; set => _winTicketsReceived = value; }
    internal bool TicketBonusBusy { get => _ticketBonusBusy; set => _ticketBonusBusy = value; }
    internal bool TicketBonusClaimed { get => _ticketBonusClaimed; set => _ticketBonusClaimed = value; }
    internal int TicketBonusOperation { get => _ticketBonusOperation; set => _ticketBonusOperation = value; }

    internal int GalleryCategory { get => _galleryCategory; set => _galleryCategory = value; }
    internal GalleryCellView[] GalleryCells { get => _galleryCells; set => _galleryCells = value; }

    internal bool HomeOperations => ShowHomeOperations;

    internal void ShowResourceActionUI(TMP_Text label, TMP_Text resourceLabel, Image icon, Sprite sprite,
        bool usePrefabIcon)
    {
        ShowResourceAction(label, resourceLabel, icon, sprite, usePrefabIcon);
    }

    internal string RewardToast(RewardKind kind, int amount)
    {
        return RewardToastMessage(kind, amount);
    }

    internal string RewardToast(int coins = 0, int tickets = 0, int stamina = 0)
    {
        return RewardToastMessage(coins, tickets, stamina);
    }
}
