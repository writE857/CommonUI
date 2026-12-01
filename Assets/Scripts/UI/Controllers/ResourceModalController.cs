using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>资源弹窗控制器：体力补充、兑换票与金币弹窗的展示、刷新与奖励动作。</summary>
public sealed class ResourceModalController : UIWindowController
{
    // @trace NUM-001, NUM-002, UI-002
    public void OpenStamina()
    {
        Root.OpenModal(modal =>
        {
            Root.SetupModal(modal, "体力补充", StaminaDetails(), "获取", "分享领取",
                OnPrimaryAction, OnSecondaryAction);
            ConfigureResourceModal(modal, RewardKind.Stamina, Root.ProjectIcon("gift"), Root.ProjectIcon("share"));
        }, (int)RewardKind.Stamina);
    }

    // @trace UI-003, UI-007
    public void OpenTicket()
    {
        Root.OpenModal(modal =>
        {
            Root.SetupModal(modal, "兑换票", TicketDetails(), "去兑换", "获取",
                OnPrimaryAction, OnSecondaryAction);
            ConfigureResourceModal(modal, RewardKind.Ticket, Root.ProjectIcon("shop"), Root.ProjectIcon("gift"));
        }, (int)RewardKind.Ticket);
    }

    // @trace UI-014
    public void OpenCoin()
    {
        Root.OpenModal(modal =>
        {
            Root.SetupModal(modal, "金币", CoinDetails(), "获取", "兑换",
                OnPrimaryAction, OnSecondaryAction);
            ConfigureResourceModal(modal, RewardKind.Coin, Root.ProjectIcon("gift"), Root.ProjectIcon("ticket"));
        }, (int)RewardKind.Coin);
    }

    /// <summary>资源弹窗主按钮：体力看广告、票去兑换商城、金币看广告。</summary>
    public void OnPrimaryAction()
    {
        ModalView modal = Root.ResourceModal;
        if (modal == null || modal.primary == null) return;
        switch (Root.ResourceModalKind)
        {
            case RewardKind.Stamina:
                RequestReward(Root.Ads, "stamina_ad", RewardKind.Stamina, Config.adStaminaReward, modal.primary.transform);
                break;
            case RewardKind.Ticket:
                Root.CloseTopModal();
                Root.ShowPage(PageId.Shop);
                break;
            case RewardKind.Coin:
                RequestReward(Root.Ads, "coin_ad", RewardKind.Coin, Config.adCoinReward, modal.primary.transform);
                break;
        }
    }

    /// <summary>资源弹窗次按钮：体力分享领取、票看广告、金币兑换。</summary>
    public void OnSecondaryAction()
    {
        ModalView modal = Root.ResourceModal;
        if (modal == null || modal.secondary == null) return;
        switch (Root.ResourceModalKind)
        {
            case RewardKind.Stamina:
                RequestReward(Root.Shares, "stamina_share", RewardKind.Stamina, Config.shareStaminaReward, modal.secondary.transform);
                break;
            case RewardKind.Ticket:
                RequestReward(Root.Ads, "ticket_ad", RewardKind.Ticket, Config.adTicketReward, modal.secondary.transform);
                break;
            case RewardKind.Coin:
                ExchangeCoinProduct();
                break;
        }
    }

    public void ConfigureResourceModal(ModalView modal, RewardKind kind, Sprite primaryIcon, Sprite secondaryIcon)
    {
        Root.ResourceModal = modal;
        Root.ResourceModalKind = kind;
        Root.ResourceModalVersion++;

        if (modal.resourceBalance != null) modal.resourceBalance.gameObject.SetActive(true);
        CurrencyRichText.Bind(modal.resourceBalance);

        bool preferredPrefab = Root.Modals != null && (int)kind < Root.Modals.Length && Root.Modals[(int)kind] == modal;
        Root.ShowResourceActionUI(modal.primaryLabel, modal.resourcePrimaryLabel, modal.resourcePrimaryIcon,
            primaryIcon, preferredPrefab);
        Root.ShowResourceActionUI(modal.secondaryLabel, modal.resourceSecondaryLabel, modal.resourceSecondaryIcon,
            secondaryIcon, preferredPrefab);
        RefreshResourceModal();
    }

    public void RefreshResourceModal()
    {
        ModalView modal = Root.ResourceModal;
        if (modal == null || !modal.gameObject.activeSelf) return;

        TMP_Text balance = modal.resourceBalance;
        if (balance != null)
        {
            balance.text = Root.ResourceModalKind == RewardKind.Stamina
                ? CurrencyRichText.Energy($"{State.Stamina}/{State.MaxStamina}")
                : Root.ResourceModalKind == RewardKind.Ticket ? CurrencyRichText.Ticket(State.Tickets)
                : CurrencyRichText.Coin(State.Coins);
        }

        if (modal.message != null)
            modal.message.text = Root.ResourceModalKind == RewardKind.Stamina ? StaminaDetails()
                : Root.ResourceModalKind == RewardKind.Ticket ? TicketDetails() : CoinDetails();

        bool staminaCanReceive = Root.ResourceModalKind != RewardKind.Stamina || State.Stamina < State.MaxStamina;
        if (modal.primary != null) modal.primary.interactable = !Root.ResourceRewardBusy && staminaCanReceive;
        if (modal.secondary != null)
        {
            bool canExchange = Root.ResourceModalKind != RewardKind.Coin || CanExchangeCoinProduct();
            bool canReceive = Root.ResourceModalKind != RewardKind.Stamina || staminaCanReceive;
            modal.secondary.interactable = !Root.ResourceRewardBusy && canExchange && canReceive;
        }
    }

    public string StaminaDetails() => State.Stamina >= State.MaxStamina
        ? "体力已满"
        : $"恢复时间 {Root.StaminaRecoveryTime()}";

    public string TicketDetails()
    {
        int remaining = Mathf.Max(0, Config.giftTicketGoal - State.Tickets);
        if (remaining == 0) return "精美礼品已可兑换";
        string ticketAmount = CurrencyRichText.Ticket($"<color=#AD4030>{remaining}</color>");
        return $"还差 {ticketAmount} 可兑换精美礼品";
    }

    public string CoinDetails() => $"单次可获取 {CurrencyRichText.Coin(Config.adCoinReward)}";

    private static ShopProduct FindCoinExchangeProduct()
    {
        foreach (ShopProduct product in ShopService.Products)
            if (product != null && product.costType == "ticket" && product.rewardType == "coin") return product;
        return null;
    }

    public bool CanExchangeCoinProduct()
    {
        if (Root.ShopService == null) Root.ShopService = GameContext.Shop ?? new ShopService(State);
        ShopProduct product = FindCoinExchangeProduct();
        return product != null && Root.ShopService.CanBuy(product);
    }

    /// <summary>金币弹窗「兑换」按钮：把兑换票换成金币。</summary>
    public void ExchangeCoinProduct()
    {
        ModalView modal = Root.ResourceModal;
        if (modal == null || modal.secondary == null) return;
        ExchangeCoinProduct(modal.secondary.transform);
    }

    private void ExchangeCoinProduct(Transform source)
    {
        if (Root.ShopService == null) Root.ShopService = GameContext.Shop ?? new ShopService(State);
        ShopProduct product = FindCoinExchangeProduct();
        if (product == null || !Root.ShopService.Buy(product))
        {
            ShowToast(product == null ? "兑换暂不可用" : Root.ShopService.ActionLabel(product));
            RefreshResourceModal();
            return;
        }

        Vector2 origin = CoinFlyHelper.GetScreenPosition(source);
        int amount = product.amount;
        if (Root.ResourceModal != null && Root.ResourceModal.gameObject.activeSelf
            && Root.ModalStack.Count > 0 && Root.ModalStack[Root.ModalStack.Count - 1] == Root.ResourceModal)
            Root.CloseTopModal();
        ShowToast(Root.RewardToast(coins: amount));
        Root.PlayRewardFx(RewardKind.Coin, amount, origin);
        RefreshRoot();
    }

    private void RequestReward<T>(T service, string placement, RewardKind kind, int amount, Transform source) where T : class
    {
        if (Root.ResourceRewardBusy || State == null || amount <= 0) return;
        Root.ResourceRewardBusy = true;
        int request = ++Root.ResourceRewardOperation;
        PlayerState requestedState = State;
        GameSession requestedSession = Session;
        ModalView requestedModal = Root.ResourceModal;
        int requestedVersion = Root.ResourceModalVersion;
        Vector2 origin = CoinFlyHelper.GetScreenPosition(source);
        RefreshResourceModal();
        bool completed = false;
        System.Action<bool> onDone = success =>
        {
            if (this == null || completed || request != Root.ResourceRewardOperation
                || !ReferenceEquals(requestedState, State) || !ReferenceEquals(requestedSession, Session)) return;
            completed = true;
            Root.ResourceRewardBusy = false;
            bool sameModal = requestedModal != null && requestedModal == Root.ResourceModal
                && requestedVersion == Root.ResourceModalVersion;
            if (!success)
            {
                RefreshResourceModal();
                ShowToast("未完成，奖励未发放");
                return;
            }
            int before = Root.RewardBalance(kind);
            if (kind == RewardKind.Stamina) State.AddStamina(amount);
            else if (kind == RewardKind.Ticket) State.AddTickets(amount);
            else State.AddCoins(amount);
            int received = Root.RewardBalance(kind) - before;
            if (sameModal && Root.ModalStack.Count > 0
                && Root.ModalStack[Root.ModalStack.Count - 1] == requestedModal)
                Root.CloseTopModal();
            ShowToast(received > 0 ? Root.RewardToast(kind, received) : "余额已满");
            Root.PlayRewardFx(kind, received, origin);
            RefreshRoot();
        };
        if (service is IAdService ads) ads.Play(placement, onDone);
        else if (service is IShareService shares) shares.Open(placement, onDone);
        else
        {
            Root.ResourceRewardBusy = false;
            RefreshResourceModal();
            ShowToast("当前获取方式暂不可用");
        }
    }
}
