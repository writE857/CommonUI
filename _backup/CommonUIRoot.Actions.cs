using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
public sealed partial class CommonUIRoot
{
    private sealed class ShopProductRow
    {
        public ShopProduct product;
        public Button button;
        public TMP_Text actionLabel;
    }

    private readonly List<ShopProductRow> _shopRows = new List<ShopProductRow>();
    private ShopService _shopService;
    private TMP_Text _shopBalanceLabel;
    private LuckyWheelPanel _wheelPanel;
    private ToolRewardModal _toolRewardModal;
    private bool _pondRewardAdPending;
    private int _pondRewardAdRequest;
    private ModalView _resourceModal;
    private RewardKind _resourceModalKind;
    private int _resourceModalVersion;
    private bool _resourceRewardBusy;
    private int _resourceRewardOperation;
    private bool _reviveRequestBusy;
    private bool _failSettled;
    private bool _winRewardRequestBusy;
    private bool _winRewardClaimed;
    private int _winRewardOperation;
    private int _winCoinsReceived;
    private int _winTicketsReceived;
    private bool _ticketBonusBusy;
    private bool _ticketBonusClaimed;
    private int _ticketBonusOperation;
    private int _galleryCategory = -1;
    private GalleryCellView[] _galleryCells;

    private static void SetButton(Button button, UnityAction action)
    {
        if (button == null) return;
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(action);
    }

    private void WireHudActions(HudView view)
    {
        SetButton(view.settingsButton, OpenSettings);
        SetButton(view.backButton, OpenReturnConfirm);
        SetButton(view.staminaBox, OpenStamina);
        if (ShowHomeOperations)
        {
            SetButton(view.ticketBox, OpenTicket);
            SetButton(view.coinBox, OpenCoin);
        }
        else
        {
            MakeReadOnly(view.ticketBox);
            MakeReadOnly(view.coinBox);
        }
    }

    private static void MakeReadOnly(Button button)
    {
        if (button == null) return;
        button.transition = Selectable.Transition.None;
        button.interactable = false;
    }

    private void WireActions()
    {
        WireHudActions(hud);
        if (mainPage != null)
        {
            if (mainPage.menuHud != null) WireHudActions(mainPage.menuHud);

            SetButton(mainPage.startButton, StartGame);
            SetButton(mainPage.dailyButton, OpenDailyChallenge);
            if (ShowHomeOperations)
            {
                SetButton(mainPage.wheelButton, OpenWheel);
                SetButton(mainPage.rankButton, OpenRankModal);
                SetButton(mainPage.taskButton, OpenTaskModal);
                SetButton(mainPage.galleryButton, OpenGalleryModal);
            }
            else
            {
                ConfigureDebugMainMenu();
            }
        }
        else
        {
            Debug.LogError("[CommonUIRoot] MainPageView missing from the scene and UI assembly", this);
        }

        // 玩法页：摸鱼一局打完（订单结完 = 胜利，鱼篓爆了 = 失败）后走既有结算页。
        if (gameplayPage != null)
        {
            gameplayPage.RoundEnded += OnPondRoundEnded;
            gameplayPage.TipRequested += ShowToast;
            gameplayPage.ToolRewardRequested += OpenToolRewardModal;
            gameplayPage.OrderUnlockRequested += RequestOrderUnlock;
        }

        SetButton(resultPage.adReviveButton, () => RequestRevive(_ads, "revive_ad"));
        SetButton(resultPage.shareReviveButton, () => RequestRevive(_shares, "revive_share"));
        SetButton(resultPage.settleButton, () => SettleAndReturn(resultPage.settleButton.transform));
        // 失败面板右上 X 与「结算奖励」同一个动作（都是结算后回主界面），避免出现点了没反应的死按钮。
        SetButton(resultPage.failCloseButton, () => SettleAndReturn(resultPage.failCloseButton.transform));

        SetButton(resultPage.doubleAdButton, () => RequestDoubleWinReward(_ads, "win_double_ad",
            resultPage.doubleAdButton.transform));
        SetButton(resultPage.doubleShareButton, () => RequestDoubleWinReward(_shares, "win_double_share",
            resultPage.doubleShareButton.transform));
        SetButton(resultPage.continueButton, () => ClaimWinAndReturn(false, Vector2.zero));
        SetButton(resultPage.winCloseButton, () => ClaimWinAndReturn(false, Vector2.zero));

        if (!ShowHomeOperations) return;

        if (taskFloat != null)
        {
            SetButton(taskFloat.openButton, OpenTaskModal);
            SetButton(taskFloat.bodyButton, OnTaskBodyClicked);
            SetButton(taskFloat.drawerToggle, taskFloat.ToggleDrawer);
        }

        UIView[] genericIds = { FindPage(PageId.Rank), FindPage(PageId.Task), FindPage(PageId.Gallery), FindPage(PageId.Shop) };
        foreach (UIView view in genericIds)
        {
            GenericPageView generic = view == null ? null : view.GetComponent<GenericPageView>();
            if (generic != null && generic.closeButton != null)
                SetButton(generic.closeButton, () => ShowPage(PageId.Main));
        }

        BuildShopPage();
    }

    private void ConfigureDebugMainMenu()
    {
        Button[] hiddenEntries =
        {
            mainPage.shareFriendButton, mainPage.shopButton, mainPage.subscribeButton,
            mainPage.rankButton, mainPage.taskButton, mainPage.galleryButton, mainPage.wheelButton
        };
        foreach (Button entry in hiddenEntries)
            if (entry != null) entry.gameObject.SetActive(false);

        Button entryReward = mainPage.entryRewardButton;
        if (entryReward == null) return;
        if (!entryReward.TryGetComponent<SidebarBut>(out _))
            entryReward.gameObject.AddComponent<SidebarBut>();
        entryReward.gameObject.SetActive(true);
    }

#if Ade_Debug
    private void GrantDebugSidebarReward()
    {
        int before = _state.Tickets;
        _state.AddTickets(1);
        if (_state.Tickets > before)
            ShowToast(RewardToastMessage(RewardKind.Ticket, 1));
    }
#endif

    private void OpenWheel()
    {
        if (_wheelPanel == null)
        {
            LuckyWheelPanel prefab = Resources.Load<LuckyWheelPanel>("ui/LuckyWheelPanel");
            if (prefab == null)
            {
                ShowToast("转盘资源缺失");
                return;
            }
            Transform parent = GetComponent<UIAssembly>()?.partsRoot ?? (RectTransform)transform;
            _wheelPanel = Instantiate(prefab, parent, false);
            _wheelPanel.gameObject.SetActive(false);
            _wheelPanel.Configure(_state, _ads, (kind, amount, from) =>
            {
                RewardKind reward = kind == WheelPrizeKind.Tickets ? RewardKind.Ticket
                    : kind == WheelPrizeKind.Stamina ? RewardKind.Stamina : RewardKind.Coin;
                PlayRewardFx(reward, amount, from);
            });
        }
        _wheelPanel.Open();
    }

    private void OpenToolRewardModal(PondTool tool)
    {
        FishPondGame round = gameplayPage != null ? gameplayPage.Game : null;
        if (!IsCurrentPondRound(round)) return;
        if (_pondRewardAdPending)
        {
            ShowToast("正在等待视频结果");
            return;
        }

        if (_toolRewardModal == null)
        {
            GameObject prefab = Resources.Load<GameObject>("ui/ToolRewardModal");
            if (prefab == null || !prefab.TryGetComponent(out ToolRewardModal modalPrefab))
            {
                Debug.LogError("[CommonUIRoot] ToolRewardModal prefab missing", this);
                ShowToast("道具弹窗暂不可用");
                return;
            }
            Transform parent = GetComponent<UIAssembly>()?.partsRoot ?? (RectTransform)transform;
            _toolRewardModal = Instantiate(modalPrefab, parent, false);
        }

        _toolRewardModal.transform.SetAsLastSibling();
        _toolRewardModal.Present(tool, () => RequestToolReward(round, tool), CloseToolRewardModal);
        gameplayPage.SetToolRewardOpen(true);
    }

    private void CloseToolRewardModal()
    {
        if (_toolRewardModal != null) _toolRewardModal.gameObject.SetActive(false);
        if (gameplayPage != null) gameplayPage.SetToolRewardOpen(false);
    }

    private bool IsCurrentPondRound(FishPondGame round)
    {
        return round != null && _currentPage == PageId.Gameplay && gameplayPage != null &&
            gameplayPage.isActiveAndEnabled && gameplayPage.Running && gameplayPage.Game == round &&
            !round.Won && !round.Lost;
    }

    private void RequestToolReward(FishPondGame round, PondTool tool)
    {
        if (_pondRewardAdPending || _toolRewardModal == null || !_toolRewardModal.isActiveAndEnabled ||
            !IsCurrentPondRound(round)) return;
        _toolRewardModal.SetStatus("视频播放中…", true);

        PlayPondRewardAd("pond_tool_reward", success =>
        {
            if (!IsCurrentPondRound(round)) return;

            if (success && round.TryRestoreToolCharge(tool))
            {
                CloseToolRewardModal();
                ShowToast("已获得 1 次道具使用机会");
            }
            else if (_toolRewardModal != null && _toolRewardModal.isActiveAndEnabled)
            {
                string status = success ? "当前无法补充该道具" : "视频未完成，请重试";
                _toolRewardModal.SetStatus(status, false);
            }
        });
    }

    private void RequestOrderUnlock(int slot)
    {
        FishPondGame round = gameplayPage != null ? gameplayPage.Game : null;
        if (!IsCurrentPondRound(round)) return;
        if (_pondRewardAdPending)
        {
            ShowToast("正在等待视频结果");
            return;
        }
        if (!round.CanUnlockOrderSlot(slot))
        {
            ShowToast("当前没有待分配的订单");
            return;
        }

        GameplayPageView view = gameplayPage;
        view.SetOrderUnlockPending(true);
        PlayPondRewardAd("pond_order_unlock", success =>
        {
            if (view == null) return;
            view.SetOrderUnlockPending(false);
            if (!IsCurrentPondRound(round)) return;
            if (!success)
            {
                ShowToast("视频未完成，请重试");
                return;
            }
            if (view.UnlockOrderSlot(slot)) ShowToast("订单位已解锁");
        });
    }

    private void PlayPondRewardAd(string placement, Action<bool> onCompleted)
    {
        _pondRewardAdPending = true;
        int request = ++_pondRewardAdRequest;

        void Complete(bool success)
        {
            if (this == null || !_pondRewardAdPending || request != _pondRewardAdRequest) return;
            _pondRewardAdPending = false;
            onCompleted(success);
        }

        try
        {
#if UNITY_EDITOR
            if (_ads != null) _ads.Play(placement, Complete);
            else Complete(false);
#elif Ade_TT || Ade_WX || Ade_Debug
            ADManager.Instance.ShowReward(() => Complete(true), () => Complete(false));
#else
            Complete(false);
#endif
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            Complete(false);
        }
    }

    private void SetupModal(ModalView modal, string title, string message, string primary, string secondary)
    {
        modal.RestorePresentation();
        modal.title.text = title;
        CurrencyRichText.Bind(modal.message);
        modal.message.text = message ?? string.Empty;
        bool hasMessage = !string.IsNullOrEmpty(message);
        modal.message.gameObject.SetActive(hasMessage);
        if (modal.messageBackground != null) modal.messageBackground.SetActive(hasMessage);

        modal.primaryLabel.text = primary ?? string.Empty;
        modal.secondaryLabel.text = secondary ?? string.Empty;
        modal.primary.gameObject.SetActive(!string.IsNullOrEmpty(primary));
        modal.secondary.gameObject.SetActive(!string.IsNullOrEmpty(secondary));
        modal.primary.interactable = true;
        modal.secondary.interactable = true;
        modal.primary.onClick.RemoveAllListeners();
        modal.secondary.onClick.RemoveAllListeners();
        if (modal.toggleRoot != null) modal.toggleRoot.SetActive(false);

        if (_resourceModal == modal) _resourceModal = null;
        if (modal.resourceBalance != null) modal.resourceBalance.gameObject.SetActive(false);
        if (modal.resourceGiftProgress != null) modal.resourceGiftProgress.gameObject.SetActive(false);
        if (modal.resourceStatus != null) modal.resourceStatus.gameObject.SetActive(false);
        ResetResourceAction(modal.primaryLabel, modal.resourcePrimaryLabel, modal.resourcePrimaryIcon);
        ResetResourceAction(modal.secondaryLabel, modal.resourceSecondaryLabel, modal.resourceSecondaryIcon);
    }

    private static void ResetResourceAction(TMP_Text label, TMP_Text resourceLabel, Image icon)
    {
        label.gameObject.SetActive(true);
        if (resourceLabel != null) resourceLabel.gameObject.SetActive(false);
        if (icon != null) icon.gameObject.SetActive(false);
    }

    // @trace UI-001
    private void OpenSettings()
    {
        bool inGameplay = _currentPage == PageId.Gameplay;
        OpenModal(modal =>
        {
            SetupModal(modal, "设置", null, inGameplay ? "返回主界面" : null, null);
            if (inGameplay)
            {
                modal.ApplyPresentation(_theme.primary, centerPrimary: true);
                SetButton(modal.primary, () =>
                {
                    CloseTopModal();
                    OpenReturnConfirm();
                });
            }
            if (modal.toggleRoot == null) return;
            modal.toggleRoot.SetActive(true);
            modal.musicToggle.SetIsOnWithoutNotify(_state.Music);
            modal.sfxToggle.SetIsOnWithoutNotify(_state.Sfx);
            modal.vibrationToggle.SetIsOnWithoutNotify(_state.Vibration);
            modal.musicToggle.onValueChanged.RemoveAllListeners();
            modal.sfxToggle.onValueChanged.RemoveAllListeners();
            modal.vibrationToggle.onValueChanged.RemoveAllListeners();
            modal.musicToggle.onValueChanged.AddListener(_state.SetMusic);
            modal.sfxToggle.onValueChanged.AddListener(_state.SetSfx);
            modal.vibrationToggle.onValueChanged.AddListener(_state.SetVibration);
        });
    }

    // @trace NUM-001, NUM-002, UI-002
    private void OpenStamina()
    {
        OpenModal(modal =>
        {
            SetupModal(modal, "体力补充", StaminaDetails(), "获取", "分享领取");
            ConfigureResourceModal(modal, RewardKind.Stamina,
                ProjectIcon("gift"), ProjectIcon("share"));
            SetButton(modal.primary, () => RequestReward(_ads, "stamina_ad", RewardKind.Stamina,
                _config.adStaminaReward, modal.primary.transform));
            SetButton(modal.secondary, () => RequestReward(_shares, "stamina_share", RewardKind.Stamina,
                _config.shareStaminaReward, modal.secondary.transform));
        }, (int)RewardKind.Stamina);
    }

    // @trace UI-003, UI-007
    private void OpenTicket()
    {
        OpenModal(modal =>
        {
            SetupModal(modal, "兑换票", TicketDetails(), "去兑换", "获取");
            ConfigureResourceModal(modal, RewardKind.Ticket,
                ProjectIcon("shop"), ProjectIcon("gift"));
            SetButton(modal.primary, () =>
            {
                CloseTopModal();
                ShowPage(PageId.Shop);
            });
            SetButton(modal.secondary, () => RequestReward(_ads, "ticket_ad", RewardKind.Ticket,
                _config.adTicketReward, modal.secondary.transform));
        }, (int)RewardKind.Ticket);
    }

    /// <summary>弹窗/商城图标统一取项目 MainMenu 素材，不再使用 HTML 提取的 Fishpond/ico_*.png。</summary>
    private Sprite ProjectIcon(string key)
    {
        if (_theme == null) return null;
        MainMenuArt menu = _theme.mainMenu;
        if (menu == null) return null;
        switch (key)
        {
            case "energy": return menu.energy != null ? menu.energy : _theme.iconEnergy;
            case "ticket": return menu.ticket != null ? menu.ticket : _theme.iconTicket;
            case "coin": return menu.coin != null ? menu.coin : _theme.iconCoin;
            case "gift": return menu.gift != null ? menu.gift : _theme.iconGift;
            case "share": return menu.share != null ? menu.share : _theme.iconShare;
            case "shop": return menu.shop != null ? menu.shop : _theme.iconShop;
            default: return null;
        }
    }

    private void ConfigureResourceModal(ModalView modal, RewardKind kind, Sprite primaryIcon, Sprite secondaryIcon)
    {
        _resourceModal = modal;
        _resourceModalKind = kind;
        _resourceModalVersion++;

        if (modal.resourceBalance != null) modal.resourceBalance.gameObject.SetActive(true);
        CurrencyRichText.Bind(modal.resourceBalance);

        bool preferredPrefab = modals != null && (int)kind < modals.Length && modals[(int)kind] == modal;
        ShowResourceAction(modal.primaryLabel, modal.resourcePrimaryLabel, modal.resourcePrimaryIcon,
            primaryIcon, preferredPrefab);
        ShowResourceAction(modal.secondaryLabel, modal.resourceSecondaryLabel, modal.resourceSecondaryIcon,
            secondaryIcon, preferredPrefab);
        RefreshResourceModal();
    }

    private static void ShowResourceAction(TMP_Text label, TMP_Text resourceLabel, Image icon, Sprite sprite,
        bool usePrefabIcon)
    {
        if (resourceLabel == null || icon == null) return;
        Sprite artwork = usePrefabIcon && icon.sprite != null ? icon.sprite : sprite;
        if (artwork == null) return;

        icon.overrideSprite = artwork;
        icon.gameObject.SetActive(true);
        resourceLabel.text = label.text;
        resourceLabel.gameObject.SetActive(true);
        label.gameObject.SetActive(false);
    }

    private void RefreshResourceModal()
    {
        ModalView modal = _resourceModal;
        if (modal == null || !modal.gameObject.activeSelf) return;

        TMP_Text balance = modal.resourceBalance;
        if (balance != null)
        {
            balance.text = _resourceModalKind == RewardKind.Stamina
                ? CurrencyRichText.Energy($"{_state.Stamina}/{_state.MaxStamina}")
                : _resourceModalKind == RewardKind.Ticket ? CurrencyRichText.Ticket(_state.Tickets)
                : CurrencyRichText.Coin(_state.Coins);
        }

        if (modal.message != null)
            modal.message.text = _resourceModalKind == RewardKind.Stamina ? StaminaDetails()
                : _resourceModalKind == RewardKind.Ticket ? TicketDetails() : CoinDetails();

        bool staminaCanReceive = _resourceModalKind != RewardKind.Stamina || _state.Stamina < _state.MaxStamina;
        if (modal.primary != null) modal.primary.interactable = !_resourceRewardBusy && staminaCanReceive;
        if (modal.secondary != null)
        {
            bool canExchange = _resourceModalKind != RewardKind.Coin || CanExchangeCoinProduct();
            bool canReceive = _resourceModalKind != RewardKind.Stamina || staminaCanReceive;
            modal.secondary.interactable = !_resourceRewardBusy && canExchange && canReceive;
        }
    }

    private string StaminaDetails() => _state.Stamina >= _state.MaxStamina
        ? "体力已满"
        : $"恢复时间 {StaminaRecoveryTime()}";

    private string TicketDetails()
    {
        int remaining = Mathf.Max(0, _config.giftTicketGoal - _state.Tickets);
        if (remaining == 0) return "精美礼品已可兑换";
        string ticketAmount = CurrencyRichText.Ticket($"<color=#AD4030>{remaining}</color>");
        return $"还差 {ticketAmount} 可兑换精美礼品";
    }

    private string CoinDetails() => $"单次可获取 {CurrencyRichText.Coin(_config.adCoinReward)}";

    private ShopProduct FindCoinExchangeProduct()
    {
        foreach (ShopProduct product in ShopService.Products)
            if (product != null && product.costType == "ticket" && product.rewardType == "coin") return product;
        return null;
    }

    private bool CanExchangeCoinProduct()
    {
        if (_shopService == null) _shopService = GameContext.Shop ?? new ShopService(_state);
        ShopProduct product = FindCoinExchangeProduct();
        return product != null && _shopService.CanBuy(product);
    }

    private void BuildShopPage()
    {
        GenericPageView page = FindPage(PageId.Shop)?.GetComponent<GenericPageView>();
        if (page == null || page.content == null) return;

        _shopService = GameContext.Shop ?? new ShopService(_state);
        if (page.title != null) page.title.text = "兑换商城";

        for (int i = page.content.childCount - 1; i >= 0; i--)
            Destroy(page.content.GetChild(i).gameObject);

        _shopRows.Clear();
        _shopBalanceLabel = UIWidgets.Text("CurrencyBalance", page.content,
            string.Empty, 30f, _theme.textPrimary, TextAlignmentOptions.Center, _theme.ResolvedFont);
        RectTransform balanceRect = _shopBalanceLabel.rectTransform;
        balanceRect.anchorMin = new Vector2(0f, 1f);
        balanceRect.anchorMax = new Vector2(1f, 1f);
        balanceRect.pivot = new Vector2(0.5f, 1f);
        balanceRect.sizeDelta = new Vector2(0f, 58f);
        balanceRect.anchoredPosition = new Vector2(0f, -18f);

        for (int i = 0; i < ShopService.Products.Length; i++)
            BuildShopRow(page.content, ShopService.Products[i], i);

        RefreshShopPage();
    }

    private void BuildShopRow(RectTransform content, ShopProduct product, int index)
    {
        Image background = UIWidgets.Image("Shop_" + product.id, content,
            _theme.cardBackground, _theme.cardSprite ?? _theme.roundedSprite);
        RectTransform row = background.rectTransform;
        row.anchorMin = row.anchorMax = new Vector2(0.5f, 1f);
        row.pivot = new Vector2(0.5f, 1f);
        row.sizeDelta = new Vector2(900f, 138f);
        row.anchoredPosition = new Vector2(0f, -94f - index * 154f);

        Sprite currency = ProjectIcon(product.costType == "ticket" ? "ticket" : "coin");
        Image icon = UIWidgets.Image("CostIcon", row, Color.white, currency);
        PlaceShopRect(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(68f, 68f), new Vector2(50f, 0f));

        TMP_Text title = UIWidgets.Text("ProductTitle", row, product.title, 30f,
            _theme.textPrimary, TextAlignmentOptions.MidlineLeft, _theme.ResolvedFont);
        PlaceShopRect(title.rectTransform, new Vector2(0f, 1f), new Vector2(510f, 44f), new Vector2(104f, -20f));

        TMP_Text subtitle = UIWidgets.Text("ProductDetail", row, product.subtitle, 24f,
            _theme.textSecondary, TextAlignmentOptions.MidlineLeft, _theme.ResolvedFont);
        PlaceShopRect(subtitle.rectTransform, new Vector2(0f, 1f), new Vector2(510f, 46f), new Vector2(104f, -66f));

        Button button = UIWidgets.Button("Exchange", row, "兑换", _theme.ResolvedFont,
            _theme.success, Color.white, 23f, _theme.greenButtonSprite ?? _theme.roundedSprite);
        PlaceShopRect(button.GetComponent<RectTransform>(), new Vector2(1f, 0.5f),
            new Vector2(174f, 76f), new Vector2(-106f, 0f));

        int productIndex = index;
        SetButton(button, () => BuyShopProduct(productIndex));
        _shopRows.Add(new ShopProductRow
        {
            product = product,
            button = button,
            actionLabel = button.GetComponentInChildren<TMP_Text>(true)
        });
    }

    private static void PlaceShopRect(RectTransform rect, Vector2 anchor, Vector2 size, Vector2 position)
    {
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = anchor;
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
    }

    private void RefreshShopPage()
    {
        if (_shopBalanceLabel == null || _shopService == null) return;
        _shopBalanceLabel.text = $"兑换票 {_state.Tickets} 张     ·     金币 {_state.Coins}";
        for (int i = 0; i < _shopRows.Count; i++)
        {
            ShopProductRow row = _shopRows[i];
            row.actionLabel.text = _shopService.ActionLabel(row.product);
            row.button.interactable = _shopService.CanBuy(row.product);
        }
    }

    private void BuyShopProduct(int index)
    {
        if (_shopService == null || index < 0 || index >= _shopRows.Count) return;
        ShopProductRow row = _shopRows[index];
        ShopProduct product = row.product;
        if (!_shopService.Buy(product))
        {
            ShowToast(_shopService.ActionLabel(product));
            RefreshShopPage();
            return;
        }

        RewardKind rewardKind = product.rewardType == "ticket" ? RewardKind.Ticket
            : product.rewardType == "coin" ? RewardKind.Coin : RewardKind.Stamina;
        PlayRewardFx(rewardKind, product.amount, CoinFlyHelper.GetScreenPosition(row.button.transform));
        ShowToast(RewardToastMessage(rewardKind, product.amount));
        RefreshShopPage();
    }

    // @trace UI-014
    private void OpenCoin()
    {
        OpenModal(modal =>
        {
            SetupModal(modal, "金币", CoinDetails(), "获取", "兑换");
            ConfigureResourceModal(modal, RewardKind.Coin,
                ProjectIcon("gift"), ProjectIcon("ticket"));
            SetButton(modal.primary, () => RequestReward(_ads, "coin_ad", RewardKind.Coin,
                _config.adCoinReward, modal.primary.transform));
            SetButton(modal.secondary, () => ExchangeCoinProduct(modal.secondary.transform));
        }, (int)RewardKind.Coin);
    }

    private void ExchangeCoinProduct(Transform source)
    {
        if (_shopService == null) _shopService = GameContext.Shop ?? new ShopService(_state);
        ShopProduct product = FindCoinExchangeProduct();
        if (product == null || !_shopService.Buy(product))
        {
            ShowToast(product == null ? "兑换暂不可用" : _shopService.ActionLabel(product));
            RefreshResourceModal();
            return;
        }

        Vector2 origin = CoinFlyHelper.GetScreenPosition(source);
        int amount = product.amount;
        if (_resourceModal != null && _resourceModal.gameObject.activeSelf
            && _modalStack.Count > 0 && _modalStack[_modalStack.Count - 1] == _resourceModal)
            CloseTopModal();
        ShowToast(RewardToastMessage(coins: amount));
        PlayRewardFx(RewardKind.Coin, amount, origin);
        Refresh();
    }

    // 参考图：右侧三个入口以弹窗形式叠加在主页面上，而不是切换整页。
    // 排版参考 RangWoHuangHuang：遮罩 + 居中面板 + 滚动列表，而不是一段居中的纯文本。
    private void OpenRankModal()
    {
#if Ade_TT
        if (Ade_Framework.GlobalCanvas.Instance != null)
        {
            Ade_Framework.GlobalCanvas.Instance.OpenUI(nameof(RankUI), Ade_Framework.UILayer.MiddleTop);
            return;
        }
#endif
        ListModalView modal = FindListModal(ListModalIndex.Rank);
        if (modal == null) return;
        modal.onRowClicked = null;
        modal.onActionClicked = null;
        OpenListModal(modal, "排行榜", BuildRankRows());
    }

    private void OpenTaskModal()
    {
#if Ade_TT || Ade_WX
        if (Ade_Framework.GlobalCanvas.Instance != null)
        {
            Ade_Framework.GlobalCanvas.Instance.OpenUI(nameof(TaskUI));
            return;
        }
#endif
        ListModalView modal = FindListModal(ListModalIndex.Task);
        if (modal == null) return;
        modal.onRowClicked = null;
        // 面板里的「领取」和任务条右边的「领取」走同一个领取逻辑。
        modal.onActionClicked = ClaimTaskAt;
        OpenListModal(modal, "任务", BuildTaskRows());
    }

    // 图鉴是两级：一级=目录列表（10 个生物分类），二级=网格页（点分类进去看该类素材）。
    private void OpenGalleryModal()
    {
        ListModalView modal = FindListModal(ListModalIndex.Gallery);
        if (modal == null) return;
        modal.onRowClicked = category => OpenGalleryGrid(category);
        modal.onActionClicked = null;
        OpenListModal(modal, "图鉴", BuildGalleryRows());
    }

    /// <summary>打开图鉴二级网格页（静态 prefab，格子烘焙在 YAML 里，按分类筛选显隐）。</summary>
    private void OpenGalleryGrid(int category)
    {
        ModalView modal = galleryGridModal;
        if (modal == null || _state == null || category < 0 || category >= GalleryCatalog.CategoryCount) return;

        _galleryCategory = category;
        modal.gameObject.SetActive(true);
        if (modal.group != null) { modal.group.alpha = 1f; modal.group.blocksRaycasts = true; }
        if (modal.title != null) modal.title.text = GalleryCatalog.CategoryNames[category];
        if (modal.message != null) modal.message.gameObject.SetActive(true);
        if (modal.toggleRoot != null) modal.toggleRoot.SetActive(false);

        if (_galleryCells == null)
        {
            _galleryCells = modal.GetComponentsInChildren<GalleryCellView>(true);
            foreach (GalleryCellView cell in _galleryCells)
                SetButton(cell.claim, () => ClaimGalleryCell(cell));
        }
        RefreshGalleryGrid();

        ScrollRect scroll = modal.GetComponentInChildren<ScrollRect>();
        if (scroll != null)
        {
            Canvas.ForceUpdateCanvases();
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 1f;
        }

        // X / 遮罩：整个图鉴关掉，回到主页面。
        SetButton(modal.close, CloseGalleryAll);
        SetButton(modal.backdrop, CloseGalleryAll);
        // 「< 返回图鉴列表」：只退回一级目录。
        SetButton(modal.primary, CloseGalleryGrid);
        // 「一键领取」：批量领取可领取的格子。
        SetButton(modal.secondary, ClaimAllGallery);

        // 二级页是整页覆盖：先把一级目录收起来，避免两层面板的标题、按钮互相透出。
        SetGalleryListActive(false);

        if (modal.popAnim != null && _config != null)
            modal.popAnim.PlayPop(_config.popFrom, _config.popDuration, _config.popBounce);
    }

    private void RefreshGalleryGrid()
    {
        if (_galleryCells == null || _galleryCategory < 0 || !galleryGridModal.gameObject.activeSelf) return;
        int discoveredCount = 0;
        int canClaimCount = 0;
        foreach (GalleryCellView cell in _galleryCells)
        {
            bool visible = cell.category == _galleryCategory;
            if (cell.cell != null) cell.cell.SetActive(visible);
            if (!visible) continue;
            int index = cell.atlasIndex;
            bool discovered = _state.IsGalleryDiscovered(index);
            bool canClaim = _state.CanClaimGalleryReward(index);
            cell.ShowProgress(discovered, _state.IsGalleryClaimed(index), canClaim);
            if (discovered) discoveredCount++;
            if (canClaim) canClaimCount++;
        }

        ModalView modal = galleryGridModal;
        if (modal.message != null)
        {
            int total = GalleryCatalog.CountOf(_galleryCategory);
            modal.message.text = discoveredCount == 0 ? $"已收录 0/{total} · 捞到即可收录" : $"已收录 {discoveredCount}/{total}";
        }
        if (modal.secondary != null) modal.secondary.interactable = canClaimCount > 0;
        if (modal.secondaryLabel != null)
            modal.secondaryLabel.text = canClaimCount > 0 ? $"一键领取（{canClaimCount}）" : "一键领取";
    }

    /// <summary>关闭图鉴二级网格页，回到一级目录列表。</summary>
    private void CloseGalleryGrid()
    {
        ModalView modal = galleryGridModal;
        if (modal == null) return;
        if (modal.popAnim != null && _config != null)
            modal.popAnim.PlayShrink(0.78f, 0.12f, () =>
            {
                modal.gameObject.SetActive(false);
                _galleryCategory = -1;
                SetGalleryListActive(true);
            });
        else
        {
            modal.gameObject.SetActive(false);
            _galleryCategory = -1;
            SetGalleryListActive(true);
        }
    }

    /// <summary>关掉整个图鉴（两级），回到主页面。</summary>
    private void CloseGalleryAll()
    {
        ModalView modal = galleryGridModal;
        if (modal == null) return;

        void Hide()
        {
            modal.gameObject.SetActive(false);
            _galleryCategory = -1;
            ListModalView list = FindListModal(ListModalIndex.Gallery);
            if (list == null) return;
            _listModalStack.Remove(list);
            list.gameObject.SetActive(false);
        }

        if (modal.popAnim != null && _config != null)
            modal.popAnim.PlayShrink(0.78f, 0.12f, Hide);
        else
            Hide();
    }

    /// <summary>显示 / 隐藏图鉴一级目录列表。</summary>
    private void SetGalleryListActive(bool active)
    {
        ListModalView list = FindListModal(ListModalIndex.Gallery);
        if (list == null) return;
        list.gameObject.SetActive(active);
        if (active) list.RefreshRows(BuildGalleryRows());
    }

    private void ClaimGalleryCell(GalleryCellView cell)
    {
        if (cell.category != _galleryCategory || !galleryGridModal.gameObject.activeSelf) return;
        ShowGalleryReward(_state.ClaimGalleryReward(cell.atlasIndex), cell.claim.transform);
    }

    private void ClaimAllGallery()
    {
        if (_galleryCategory < 0 || !galleryGridModal.gameObject.activeSelf) return;
        int amount = _state.ClaimGalleryRewards(GalleryCatalog.CategorySpecies[_galleryCategory]);
        ShowGalleryReward(amount, galleryGridModal.secondary.transform);
    }

    private void ShowGalleryReward(int amount, Transform from)
    {
        if (amount <= 0) return;
        PlayRewardFx(RewardKind.Coin, amount, CoinFlyHelper.GetScreenPosition(from));
        ShowToast(RewardToastMessage(coins: amount));
    }

    private enum ListModalIndex
    {
        Rank = 0,
        Task = 1,
        Gallery = 2
    }

    private ListModalView FindListModal(ListModalIndex index)
    {
        if (listModals == null) return null;
        int i = (int)index;
        if (i < 0 || i >= listModals.Length) return null;
        return listModals[i];
    }

    /// <summary>排行榜示例数据：名次 + 头像位 + 昵称 + 分数。接入真实榜单时替换本方法即可。</summary>
    private static List<ListRowData> BuildRankRows()
    {
        string[] names = { "玩家一", "玩家二", "玩家三", "玩家四", "玩家五" };
        int[] scores = { 1000, 800, 600, 420, 260 };
        var rows = new List<ListRowData>(names.Length);
        for (int i = 0; i < names.Length; i++)
        {
            rows.Add(new ListRowData
            {
                rank = i + 1,
                title = names[i],
                subtitle = "Lv." + (20 - i * 2),
                value = scores[i].ToString(),
                icon = true,
                progress = -1f
            });
        }
        return rows;
    }

    /// <summary>
    /// 任务面板数据：直接读 TaskConfig / PlayerState，三行都是真实进度与领取状态。
    /// 未完成 → 按钮置灰「未完成」；已达成 → 黑色「领取」；已领取 → 灰色「已完成」。
    /// </summary>
    private List<ListRowData> BuildTaskRows()
    {
        var rows = new List<ListRowData>();
        if (_tasks == null || _state == null) return rows;
        for (int i = 0; i < _tasks.Count; i++)
        {
            TaskDef def = _tasks.Get(i);
            if (def == null) continue;
            int current = Mathf.Min(_state.GetTaskProgress(def.id), def.target);
            bool complete = _tasks.IsComplete(def);
            bool claimed = _tasks.IsClaimed(def);
            rows.Add(new ListRowData
            {
                title = def.title,
                progress = def.target > 0 ? current / (float)def.target : 0f,
                progressText = $"（{current}/{def.target}）",
                icon = true,
                reward = TaskRewardAmount(def),
                rewardName = TaskRewardName(def),
                action = true,
                actionLabel = claimed ? "已完成" : (complete ? "领取" : "未完成"),
                actionEnabled = complete && !claimed
            });
        }
        return rows;
    }

    /// <summary>任务奖励数量（模板里一行只展示一种奖励，金币优先）。</summary>
    private static string TaskRewardAmount(TaskDef def)
    {
        int amount = def.rewardCoins > 0 ? def.rewardCoins : def.rewardTickets;
        return "×" + amount;
    }

    /// <summary>任务奖励名称。</summary>
    private static string TaskRewardName(TaskDef def)
    {
        if (def.rewardCoins > 0 && def.rewardTickets > 0) return "金币 + 兑换票";
        if (def.rewardTickets > 0) return "兑换票";
        return "金币";
    }

    /// <summary>任务面板里点了某一行的「领取」。</summary>
    private void ClaimTaskAt(int index, Transform source)
    {
        if (_tasks == null) return;
        Vector2 origin = CoinFlyHelper.GetScreenPosition(source);
        TaskDef def = TaskAt(index);
        if (def == null || !ClaimTaskReward(def, origin)) return;
        Refresh();

        // 领取后重排面板：该行变成灰色「已完成」，下一行的状态也可能变化。
        ListModalView modal = FindListModal(ListModalIndex.Task);
        if (modal != null && modal.gameObject.activeSelf) modal.SetRows(BuildTaskRows());
    }

    /// <summary>
    /// 第 index 行对应的任务。BuildTaskRows 会跳过空配置，所以不能直接用 _tasks.Get(index)，
    /// 这里按同样的「跳过 null」规则数到第 index 个。
    /// </summary>
    private TaskDef TaskAt(int index)
    {
        if (_tasks == null || index < 0) return null;
        int seen = 0;
        for (int i = 0; i < _tasks.Count; i++)
        {
            TaskDef def = _tasks.Get(i);
            if (def == null) continue;
            if (seen == index) return def;
            seen++;
        }
        return null;
    }

    /// <summary>图鉴一级目录：10 个生物分类，副标题给出该类说明，左侧用该类代表素材，右侧显示已收录 / 总数。</summary>
    private List<ListRowData> BuildGalleryRows()
    {
        Sprite[] sprites = _theme != null ? _theme.galleryFishSprites : null;
        var rows = new List<ListRowData>(GalleryCatalog.CategoryCount);
        for (int i = 0; i < GalleryCatalog.CategoryCount; i++)
        {
            int count = GalleryCatalog.CountOf(i);
            int[] members = GalleryCatalog.CategorySpecies[i];
            int collected = 0;
            int pending = 0;
            int iconIndex = members[0];
            foreach (int index in members)
            {
                if (_state.IsGalleryDiscovered(index))
                {
                    if (collected == 0) iconIndex = index;
                    collected++;
                }
                if (_state.CanClaimGalleryReward(index)) pending++;
            }
            Sprite iconSprite = sprites != null && iconIndex < sprites.Length ? sprites[iconIndex] : null;
            rows.Add(new ListRowData
            {
                title = GalleryCatalog.CategoryNames[i],
                subtitle = pending > 0
                    ? $"可领 {CurrencyRichText.Coin(pending * GalleryCatalog.CoinReward)}"
                    : GalleryCatalog.CategoryNotes[i],
                progress = count > 0 ? collected / (float)count : 0f,
                progressText = collected + "/" + count,
                icon = true,
                iconSprite = iconSprite
            });
        }
        return rows;
    }

    // @trace NUM-002
    private void StartGame()
    {
        if (!_session.TryStart())
        {
            OpenStamina();
            ShowToast("体力不足");
        }
        else
        {
            GameContext.Mode = GameMode.Classic;
            // 主界面 → 游戏界面是跨场景跳转（各自一个 .unity），不是同场景内切页面。
            SceneFlow.LoadGameplay();
        }
    }

    /// <summary>
    /// 每日挑战：免体力、当天固定鱼群、鱼篓少一格，通关奖励按 GameConfig 的 daily* 发放。
    /// 打包后每天一次；编辑器里不限次数，方便反复调试。
    /// </summary>
    private void OpenDailyChallenge()
    {
        if (_state == null) return;
        if (!_state.DailyChallengeAvailable)
        {
            ShowToast("今日挑战已完成，明天再来");
            return;
        }

        OpenModal(modal =>
        {
            SetupModal(modal, "每日挑战",
                $"<line-height=66><size=140%><b>通关奖励</b></size>\n{CurrencyRichText.Coin(_config.dailyCoinReward)}\n{CurrencyRichText.Ticket(_config.dailyTicketReward)}</line-height>",
                "开始挑战", "取消");
            modal.ApplyPresentation(_theme.primary, centerMessage: true, messageHeight: 224f);

            SetButton(modal.primary, () =>
            {
                _state.MarkDailyChallengePlayed();
                GameContext.Mode = GameMode.Daily;
                CloseTopModal();
                SceneFlow.LoadGameplay();
            });
            SetButton(modal.secondary, CloseTopModal);
        });
    }

    // @trace UI-006
    private void ShareFriend()
    {
        // 先弹分享弹窗：中间展示分享奖励，底部「立即分享」才真正拉起分享。
        OpenModal(modal =>
        {
            SetupModal(modal, "分享好友",
                $"{CurrencyRichText.Ticket($"×{_config.shareTicketReward}")}\n分享给好友，双方各得一张",
                "立即分享", "取消");

            SetButton(modal.primary, () =>
            {
                Vector2 origin = CoinFlyHelper.GetScreenPosition(modal.primary.transform);
                _douyin.ShareFriend(success =>
                {
                    if (!success) { ShowToast("分享未完成"); return; }
                    _tasks.Report("share_friend", 1);
                    int before = _state.Tickets;
                    _state.AddTickets(_config.shareTicketReward);
                    int received = _state.Tickets - before;
                    CloseTopModal();
                    ShowToast(RewardToastMessage(tickets: received));
                    PlayRewardFx(RewardKind.Ticket, received, origin);
                    Refresh();
                });
            });
            SetButton(modal.secondary, CloseTopModal);
        });
    }

    // @trace UI-008
    private void OpenSubscribe()
    {
        OpenModal(modal =>
        {
            SetupModal(modal, "订阅通知", "订阅后可及时收到活动提醒", "模拟订阅成功", "取消");
            SetButton(modal.primary, () =>
            {
                _douyin.OpenSubscribe(success =>
                {
                    ShowToast(success ? "订阅成功" : "订阅未完成");
                    if (success) CloseTopModal();
                });
            });
            SetButton(modal.secondary, CloseTopModal);
        });
    }

    // @trace UI-009
    private void OpenEntryReward()
    {
        OpenModal(modal =>
        {
            SetupModal(modal, "入口有奖", $"添加入口成功后获得 {CurrencyRichText.Ticket(1)}", "模拟添加成功", "取消");
            SetButton(modal.primary, () =>
            {
                Vector2 origin = CoinFlyHelper.GetScreenPosition(modal.primary.transform);
                _douyin.OpenEntryReward(success =>
                {
                    if (!success) { ShowToast("添加入口未完成"); return; }
                    _state.AddTickets(1);
                    CloseTopModal();
                    ShowRewardModal(1, false, origin);
                });
            });
            SetButton(modal.secondary, CloseTopModal);
        });
    }

    // @trace UI-010
    private void OpenReturnConfirm()
    {
        OpenModal(modal =>
        {
            SetupModal(modal, "确定返回主菜单？", "当前关卡进度将不会保存。", "确定返回", "取消");
            modal.ApplyPresentation(_theme.primary, centerMessage: true);
            SetButton(modal.primary, () =>
            {
                // 游戏界面 → 主界面同样是跨场景跳转。
                SceneFlow.LoadMainMenu();
            });
            SetButton(modal.secondary, CloseTopModal);
        });
    }

    // @trace UI-014, UI-015, UI-016
    private void OnPondRoundEnded(bool won)
    {
        // 复用既有结算流程：胜利 = 金币 100 + 兑换票 1（可在 GameConfig 调），失败 = 10 秒复活窗口。
        if (won) _session.SimulateWin();
        else _session.SimulateFail();
    }

    private void ShowFailResult()
    {
        ShowPage(PageId.Result);
        if (_resultRoutine != null) StopCoroutine(_resultRoutine);
        _reviveRequestBusy = false;
        _failSettled = false;
        RefreshReviveActions();

        // 失败面板与胜利面板是两套静态节点，这里只切显隐。
        resultPage.title.text = "游戏失败";
        if (resultPage.failPanel != null) resultPage.failPanel.SetActive(true);
        if (resultPage.winPanel != null) resultPage.winPanel.SetActive(false);

        resultPage.reviveGroup.SetActive(true);
        resultPage.countdownText.gameObject.SetActive(true);
        resultPage.settleButton.gameObject.SetActive(false);
        resultPage.countdownText.text = Mathf.CeilToInt(_config.failCountdownSeconds).ToString();
        _resultRoutine = StartCoroutine(FailCountdownRoutine());
    }

    /// <summary>通关：切到胜利面板并填奖励数量（数量来自 GameConfig，prefab 里只是占位）。</summary>
    private void ShowWinResult()
    {
        ShowPage(PageId.Result);
        if (_resultRoutine != null) { StopCoroutine(_resultRoutine); _resultRoutine = null; }
        _winRewardRequestBusy = false;
        _winRewardClaimed = false;
        _winRewardOperation++;

        resultPage.title.text = _session != null && _session.IsDaily ? "挑战成功" : "游戏胜利";
        if (resultPage.failPanel != null) resultPage.failPanel.SetActive(false);
        if (resultPage.winPanel != null) resultPage.winPanel.SetActive(true);

        // 每日挑战的金币/兑换票比经典模式高（数值在 GameConfig）。
        int coins = _session != null ? _session.WinCoinAmount(false) : _config.winCoinReward;
        int tickets = _session != null ? _session.WinTicketAmount : _config.winTicketReward;
        if (resultPage.winCoinText != null) resultPage.winCoinText.text = CurrencyRichText.Coin("×" + coins);
        if (resultPage.winTicketText != null) resultPage.winTicketText.text = CurrencyRichText.Ticket("×" + tickets);
        if (_session != null)
        {
            _session.AwardWinReward(out int paidCoins, out int paidTickets);
            _winCoinsReceived += paidCoins;
            _winTicketsReceived += paidTickets;
            Canvas.ForceUpdateCanvases();
            PlayRewardFx(RewardKind.Coin, paidCoins, CoinFlyHelper.GetScreenPosition(resultPage.winCoinText?.transform));
            PlayRewardFx(RewardKind.Ticket, paidTickets, CoinFlyHelper.GetScreenPosition(resultPage.winTicketText?.transform));
        }
        RefreshWinRewardActions();
    }

    private IEnumerator FailCountdownRoutine()
    {
        float elapsed = 0f;
        while (elapsed < _config.failCountdownSeconds)
        {
            elapsed += Time.unscaledDeltaTime;
            resultPage.countdownText.text = Mathf.CeilToInt(Mathf.Max(0f, _config.failCountdownSeconds - elapsed)).ToString();
            yield return null;
        }
        resultPage.reviveGroup.SetActive(false);
        resultPage.settleButton.gameObject.SetActive(true);
        resultPage.countdownText.text = "0";
        _resultRoutine = null;
    }

    private void RequestRevive<T>(T service, string placement) where T : class
    {
        if (_reviveRequestBusy || _failSettled || _session == null) return;
        _reviveRequestBusy = true;
        GameSession requestedSession = _session;
        RefreshReviveActions();
        bool completed = false;
        Action<bool> onDone = success =>
        {
            if (this == null || completed || !ReferenceEquals(requestedSession, _session)) return;
            completed = true;
            _reviveRequestBusy = false;
            if (!success)
            {
                RefreshReviveActions();
                ShowToast("复活条件未完成");
                return;
            }
            if (_resultRoutine != null) { StopCoroutine(_resultRoutine); _resultRoutine = null; }
            if (gameplayPage != null) gameplayPage.Revive();
            ShowPage(PageId.Gameplay);
            ShowToast("复活成功");
        };
        if (service is IAdService ads) ads.Play(placement, onDone);
        else if (service is IShareService shares) shares.Open(placement, onDone);
        else
        {
            _reviveRequestBusy = false;
            RefreshReviveActions();
        }
    }

    private void RefreshReviveActions()
    {
        bool available = !_reviveRequestBusy && !_failSettled;
        if (resultPage.adReviveButton != null) resultPage.adReviveButton.interactable = available;
        if (resultPage.shareReviveButton != null) resultPage.shareReviveButton.interactable = available;
        if (resultPage.settleButton != null) resultPage.settleButton.interactable = available;
        if (resultPage.failCloseButton != null) resultPage.failCloseButton.interactable = available;
    }

    private void SettleAndReturn(Transform source)
    {
        if (_failSettled || _reviveRequestBusy || _session == null) return;
        _failSettled = true;
        int before = _state.Coins;
        _session.Settle();
        int coins = _state.Coins - before;
        // 结算完立刻切回主界面场景，Toast 会随旧场景销毁，所以挂到跨场景队列里。
        SceneFlow.PendingToast = coins > 0 ? RewardToastMessage(coins: coins) : "本局结束，明天再来挑战";
        SceneFlow.QueueRewardFlight(coins, CoinFlyHelper.GetScreenPosition(source), 0, Vector2.zero);
        SceneFlow.LoadMainMenu();
    }

    /// <summary>领取通关奖励后回主界面；doubled 为 true 时金币按配置倍率翻倍。</summary>
    private void ClaimWinAndReturn(bool doubled)
    {
        ClaimWinAndReturn(doubled, Vector2.zero);
    }

    private void ClaimWinAndReturn(bool doubled, Vector2 bonusOrigin)
    {
        if (_winRewardClaimed || _winRewardRequestBusy || _session == null) return;
        _winRewardClaimed = true;
        _winRewardOperation++;
        int bonusCoins = doubled ? _session.ClaimWinBonus() : 0;
        if (bonusCoins > 0)
            SceneFlow.QueueRewardFlight(bonusCoins, bonusOrigin, 0, Vector2.zero);

        SceneFlow.PendingToast = RewardToastMessage(coins: _winCoinsReceived + bonusCoins,
            tickets: _winTicketsReceived);
        SceneFlow.LoadMainMenu();
    }

    private void RefreshWinRewardActions()
    {
        bool canClaim = !_winRewardRequestBusy && !_winRewardClaimed;
        bool hasBonus = _session != null && !_session.WinBonusClaimed
            && _session.WinCoinAmount(true) > _session.WinCoinAmount(false);
        if (resultPage.doubleAdButton != null) resultPage.doubleAdButton.interactable = canClaim && hasBonus;
        if (resultPage.doubleShareButton != null) resultPage.doubleShareButton.interactable = canClaim && hasBonus;
        if (resultPage.continueButton != null) resultPage.continueButton.interactable = canClaim;
        if (resultPage.winCloseButton != null) resultPage.winCloseButton.interactable = canClaim;
    }

    internal void PlaySettlementReward(int coins, Vector2 coinOrigin, int tickets, Vector2 ticketOrigin)
    {
        Canvas.ForceUpdateCanvases();
        PlayRewardFx(RewardKind.Coin, coins, coinOrigin);
        PlayRewardFx(RewardKind.Ticket, tickets, ticketOrigin);
    }

    /// <summary>胜利面板的两个「双倍奖励」：广告 / 分享看完后按倍率发放。</summary>
    private void RequestDoubleWinReward<T>(T service, string placement, Transform source) where T : class
    {
        if (_winRewardClaimed || _winRewardRequestBusy || _session == null) return;
        _winRewardRequestBusy = true;
        int request = ++_winRewardOperation;
        GameSession requestedSession = _session;
        Vector2 origin = CoinFlyHelper.GetScreenPosition(source);
        RefreshWinRewardActions();
        bool completed = false;
        Action<bool> onDone = success =>
        {
            if (this == null || completed || request != _winRewardOperation
                || !ReferenceEquals(requestedSession, _session)) return;
            completed = true;
            _winRewardRequestBusy = false;
            if (!success)
            {
                RefreshWinRewardActions();
                ShowToast("双倍奖励条件未完成");
                return;
            }
            ClaimWinAndReturn(true, origin);
        };
        if (service is IAdService ads) ads.Play(placement, onDone);
        else if (service is IShareService shares) shares.Open(placement, onDone);
        else
        {
            _winRewardRequestBusy = false;
            RefreshWinRewardActions();
        }
    }

    private void RequestReward<T>(T service, string placement, RewardKind kind, int amount, Transform source) where T : class
    {
        if (_resourceRewardBusy || _state == null || amount <= 0) return;
        _resourceRewardBusy = true;
        int request = ++_resourceRewardOperation;
        PlayerState requestedState = _state;
        GameSession requestedSession = _session;
        ModalView requestedModal = _resourceModal;
        int requestedVersion = _resourceModalVersion;
        Vector2 origin = CoinFlyHelper.GetScreenPosition(source);
        RefreshResourceModal();
        bool completed = false;
        Action<bool> onDone = success =>
        {
            if (this == null || completed || request != _resourceRewardOperation
                || !ReferenceEquals(requestedState, _state) || !ReferenceEquals(requestedSession, _session)) return;
            completed = true;
            _resourceRewardBusy = false;
            bool sameModal = requestedModal != null && requestedModal == _resourceModal
                && requestedVersion == _resourceModalVersion;
            if (!success)
            {
                RefreshResourceModal();
                ShowToast("未完成，奖励未发放");
                return;
            }
            int before = RewardBalance(kind);
            if (kind == RewardKind.Stamina) _state.AddStamina(amount);
            else if (kind == RewardKind.Ticket) _state.AddTickets(amount);
            else _state.AddCoins(amount);
            int received = RewardBalance(kind) - before;
            if (sameModal && _modalStack.Count > 0 && _modalStack[_modalStack.Count - 1] == requestedModal)
                CloseTopModal();
            ShowToast(received > 0 ? RewardToastMessage(kind, received) : "余额已满");
            PlayRewardFx(kind, received, origin);
            Refresh();
        };
        if (service is IAdService ads) ads.Play(placement, onDone);
        else if (service is IShareService shares) shares.Open(placement, onDone);
        else
        {
            _resourceRewardBusy = false;
            RefreshResourceModal();
            ShowToast("当前获取方式暂不可用");
        }
    }

    // @trace MECH-001, MECH-002, MECH-003
    private void SyncTicketDrop(bool active)
    {
        if (active && _ticketDropRoutine == null)
            _ticketDropRoutine = StartCoroutine(TicketDropRoutine());
        else if (!active && _ticketDropRoutine != null)
        {
            StopCoroutine(_ticketDropRoutine);
            _ticketDropRoutine = null;
            for (int i = ticketDrop.layer.childCount - 1; i >= 0; i--)
            {
                Transform child = ticketDrop.layer.GetChild(i);
                // 模板是静态配置，藏在层里，清场时不能删掉它。
                if (ticketDrop.ticketTemplate != null && child == ticketDrop.ticketTemplate) continue;
                Destroy(child.gameObject);
            }
        }
    }

    private IEnumerator TicketDropRoutine()
    {
        while (true)
        {
            yield return new WaitForSecondsRealtime(_config.ticketDropIntervalSeconds);
            // 硬约束：同屏只允许一张兑换票。上一张没飘完就不刷新，避免并排出现。
            // 模板是静态子节点，不计入在屏数量。
            int active = ticketDrop.ticketTemplate != null ? ticketDrop.layer.childCount - 1 : ticketDrop.layer.childCount;
            if (active < 1) SpawnTicket();
        }
    }

    private void SpawnTicket()
    {
        RectTransform rt;
        Image image;
        if (ticketDrop != null && ticketDrop.ticketTemplate != null)
        {
            // 票的外观在 TicketDropLayer.prefab 里的 FallingTicket 模板上编辑：
            // 精灵、颜色、尺寸、子节点、Button 全都以预制体为准。
            rt = Instantiate(ticketDrop.ticketTemplate, ticketDrop.layer, false);
            rt.gameObject.SetActive(true);
            image = rt.GetComponent<Image>();
        }
        else
        {
            // 兼容没有模板的旧预制体：沿用原来的程序化生成。
            Sprite sprite = _theme.circleSprite;
            image = new GameObject("FallingTicket", typeof(RectTransform)).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = _theme.primary;
            image.raycastTarget = true;
            rt = image.rectTransform;
            rt.SetParent(ticketDrop.layer, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(72f, 72f);
            Button button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            UIButtonBounce.Attach(button);
        }

        // 初始 x 取横向活动区中间一段，避免一出生就贴边（贴边会立刻反弹，看起来像抽搐）。
        float half = TicketHalfWidth(rt);
        float x = UnityEngine.Random.Range(-half * 0.5f, half * 0.5f);
        rt.anchoredPosition = new Vector2(x, 1000f);

        Button clickButton = image != null ? image.GetComponent<Button>() : null;
        if (clickButton != null)
        {
            UIButtonBounce.Attach(clickButton);
            SetButton(clickButton, () => OnTicketClicked(rt.gameObject));
        }
        StartCoroutine(TicketFallRoutine(rt, x));
        int active = ticketDrop.ticketTemplate != null ? ticketDrop.layer.childCount - 1 : ticketDrop.layer.childCount;
        Debug.Log($"[TicketDrop] spawned, active={active}, fall={TicketFallSeconds}s");
    }

    // 兑换票掉落：飘出屏幕 → 飘回来，慢速下降。
    // 横向匀速直线穿过屏幕边缘、继续飘到屏幕外的隐藏点，再折返回来，
    // 所以票会先离开画面片刻，再从同一侧飘回，形成完整的「飘出去再飘回来」。
    // 纵向始终匀速下降；整段用固定时长。改下面几个常量即可调形状/速度。
    private const float TicketFallSeconds = 17.5f;     // 下落总时长
    private const float TicketHorizontalSpeed = 168f;  // 横向速度（参考分辨率 px/s）
    private const float TicketEdgePadding = 8f;       // 屏幕边缘距票自身的余量
    private const float TicketOutsideDistance = 160f;  // 飘出屏幕后再多走的距离（完全离开画面才折返）

    /// <summary>票横向走到屏幕边缘的位置（含票自身半宽与余量）。</summary>
    private float TicketHalfWidth(RectTransform rt)
    {
        if (ticketDrop == null || ticketDrop.layer == null) return 496f;
        float width = ticketDrop.layer.rect.width;
        if (width <= 0f) width = 1080f;
        float half = width * 0.5f - rt.sizeDelta.x * 0.5f - TicketEdgePadding;
        return Mathf.Max(0f, half);
    }

    private IEnumerator TicketFallRoutine(RectTransform rt, float x)
    {
        float t = 0f;
        // 首段朝屏幕中心走，保证票先在画面里穿行一段再飘出去。
        float dir = x > 0f ? -1f : 1f;
        // 当前折返点：走到屏幕边缘外的隐藏点才反向。
        float limit = TicketHalfWidth(rt) + TicketOutsideDistance;
        while (t < TicketFallSeconds && rt != null)
        {
            float dt = Time.unscaledDeltaTime;
            t += dt;
            float k = Mathf.Clamp01(t / TicketFallSeconds);

            // 横向：匀速前进，超出屏幕外的隐藏点立即反向（票会先完全飘出画面，再飘回来）。
            x += dir * TicketHorizontalSpeed * dt;
            if (x >= limit) { x = limit; dir = -1f; }
            else if (x <= -limit) { x = -limit; dir = 1f; }

            // 纵向：匀速下降。
            rt.anchoredPosition = new Vector2(x, Mathf.Lerp(1000f, -1000f, k));
            yield return null;
        }
        if (rt != null) Destroy(rt.gameObject);
    }

    private void OnTicketClicked(GameObject ticket)
    {
        Vector2 origin = CoinFlyHelper.GetScreenPosition(ticket != null ? ticket.transform : null);
        if (ticket != null) Destroy(ticket);
        _ads.Play("ticket_drop", success =>
        {
            if (!success) { ShowToast("观看未完成"); return; }
            _state.AddTickets(_config.adTicketReward);
            ShowRewardModal(_config.adTicketReward, true, origin);
        });
    }

    // @trace MECH-002
    private void ShowRewardModal(int baseAmount, bool fromDrop, Vector2 origin)
    {
        _ticketBonusBusy = false;
        _ticketBonusClaimed = false;
        _ticketBonusOperation++;
        OpenModal(modal =>
        {
            string reward = CurrencyRichText.Ticket($"+{baseAmount}");
            SetupModal(modal, "获得兑换票", fromDrop ? reward : $"{reward}  入口奖励",
                "广告翻倍", "分享翻倍");
            modal.ApplyPresentation(_theme.primary);
            SetButton(modal.primary, () => DoubleReward(_ads, "ticket_double_ad", baseAmount,
                modal, modal.primary.transform));
            SetButton(modal.secondary, () => DoubleReward(_shares, "ticket_double_share", baseAmount,
                modal, modal.secondary.transform));
            PlayRewardFx(RewardKind.Ticket, baseAmount, origin);
        });
    }

    private void DoubleReward<T>(T service, string placement, int baseAmount, ModalView modal, Transform source) where T : class
    {
        if (_ticketBonusBusy || _ticketBonusClaimed || _state == null || baseAmount <= 0) return;
        _ticketBonusBusy = true;
        int request = ++_ticketBonusOperation;
        PlayerState requestedState = _state;
        GameSession requestedSession = _session;
        modal.primary.interactable = false;
        modal.secondary.interactable = false;
        Vector2 origin = CoinFlyHelper.GetScreenPosition(source);
        bool completed = false;
        Action<bool> onDone = success =>
        {
            if (this == null || completed || request != _ticketBonusOperation
                || !ReferenceEquals(requestedState, _state) || !ReferenceEquals(requestedSession, _session)) return;
            completed = true;
            _ticketBonusBusy = false;
            if (!success)
            {
                modal.primary.interactable = true;
                modal.secondary.interactable = true;
                ShowToast("双倍领取未完成");
                return;
            }
            _ticketBonusClaimed = true;
            long requestedAmount = (long)baseAmount * Mathf.Max(0, _config.doubleRewardMultiplier - 1);
            int amount = (int)Math.Min(int.MaxValue - (long)_state.Tickets,
                Math.Min(int.MaxValue, requestedAmount));
            if (amount <= 0)
            {
                ShowToast("兑换票已达上限");
                return;
            }
            _state.AddTickets(amount);
            if (modal.gameObject.activeSelf && _modalStack.Count > 0
                && _modalStack[_modalStack.Count - 1] == modal)
                CloseTopModal();
            ShowToast(RewardToastMessage(tickets: amount));
            PlayRewardFx(RewardKind.Ticket, amount, origin);
            Refresh();
        };
        if (service is IAdService ads) ads.Play(placement, onDone);
        else if (service is IShareService shares) shares.Open(placement, onDone);
        else
        {
            _ticketBonusBusy = false;
            modal.primary.interactable = true;
            modal.secondary.interactable = true;
            ShowToast("当前获取方式暂不可用");
        }
    }

    /// <summary>奖励飞行动画的种类：决定用哪个图标、飞向顶栏哪个数值。</summary>
    private enum RewardKind { Stamina, Ticket, Coin }

    private int RewardBalance(RewardKind kind) => kind switch
    {
        RewardKind.Stamina => _state.Stamina,
        RewardKind.Ticket => _state.Tickets,
        _ => _state.Coins
    };

    private static string RewardToastMessage(RewardKind kind, int amount) => kind switch
    {
        RewardKind.Stamina => RewardToastMessage(stamina: amount),
        RewardKind.Ticket => RewardToastMessage(tickets: amount),
        _ => RewardToastMessage(coins: amount)
    };

    private static string RewardToastMessage(int coins = 0, int tickets = 0, int stamina = 0)
    {
        var items = new List<string>(3);
        if (coins > 0) items.Add(CurrencyRichText.Coin($"+{coins}"));
        if (tickets > 0) items.Add(CurrencyRichText.Ticket($"+{tickets}"));
        if (stamina > 0) items.Add(CurrencyRichText.Energy($"+{stamina}"));
        return items.Count > 0 ? "获得  " + string.Join("    ", items) : string.Empty;
    }

    private void PlayRewardFx(RewardKind kind, int amount, Vector2 source)
    {
        if (rewardFx == null || amount <= 0) return;
        int count = kind == RewardKind.Coin ? Mathf.Clamp(amount / 4, 6, 16) : Mathf.Clamp(amount, 1, 12);
        rewardFx.Play(SpriteFor(kind), source, TargetFor(kind), count);
    }

    private void RegisterRewardTargets()
    {
        var services = Ade_Framework.Integration.AdeOperationsServices.Instance;
        services.CoinTarget = TargetFor(RewardKind.Coin);
        services.TicketTarget = TargetFor(RewardKind.Ticket);
    }

    /// <summary>奖励图标：体力/票/金币都用主界面美术图（assets/Art/UI/MainMenu）。</summary>
    private Sprite SpriteFor(RewardKind kind)
    {
        if (_theme == null || _theme.mainMenu == null) return null;
        switch (kind)
        {
            case RewardKind.Stamina: return _theme.mainMenu.energy;
            case RewardKind.Ticket: return _theme.mainMenu.ticket;
            default: return _theme.mainMenu.coin;
        }
    }

    private RectTransform TargetFor(RewardKind kind)
    {
        HudView hud = ActiveHud;
        if (hud == null) return null;
        switch (kind)
        {
            case RewardKind.Stamina: return hud.staminaAnchor;
            case RewardKind.Ticket: return hud.ticketAnchor;
            default: return hud.coinAnchor;
        }
    }

    // @trace UI-005
    private TaskDef CurrentTask(out bool complete)
    {
        complete = false;
        if (_tasks == null) return null;
        for (int i = 0; i < _tasks.Count; i++)
        {
            TaskDef def = _tasks.Get(i);
            if (def == null || _tasks.IsClaimed(def)) continue;
            complete = _tasks.IsComplete(def);
            return def;
        }
        return null;
    }

    private void RefreshTaskFloat()
    {
        if (taskFloat == null || _tasks == null) return;
        bool complete;
        TaskDef def = CurrentTask(out complete);
        if (def == null)
        {
            taskFloat.title.text = "任务已全部完成";
            taskFloat.SetTaskDetails(string.Empty, 0, 0);
            if (taskFloat.dot != null) taskFloat.dot.SetActive(false);
            return;
        }

        taskFloat.title.text = def.title;
        int current = Mathf.Min(_state.GetTaskProgress(def.id), def.target);
        string accent = _theme != null ? ColorUtility.ToHtmlStringRGB(_theme.textSecondary) : "6B6B6B";
        taskFloat.SetTaskDetails($"<color=#{accent}>{current}/{def.target}</color>", def.rewardCoins, def.rewardTickets);
        if (taskFloat.dot != null) taskFloat.dot.SetActive(complete);
    }

    /// <summary>任务条右侧信息区的点击：已完成就直接领，未完成就打开面板看全部任务。</summary>
    private void OnTaskBodyClicked()
    {
        bool complete;
        TaskDef def = CurrentTask(out complete);
        if (complete && def != null) ClaimCurrentTask();
        else OpenTaskModal();
    }

    /// <summary>直接领当前这条任务（不弹面板），领完任务条会自动切到下一条。</summary>
    private void ClaimCurrentTask()
    {
        bool complete;
        TaskDef def = CurrentTask(out complete);
        if (def == null || !complete || _tasks == null) return;
        Vector2 origin = CoinFlyHelper.GetScreenPosition(taskFloat.bodyButton.transform);
        if (!ClaimTaskReward(def, origin)) return;
        // Claim 内部会 Notify → Refresh → RefreshTaskFloat，任务条会自动切到下一条。
        Debug.Log("[TaskBar] claimed " + def.id);
    }

    private bool ClaimTaskReward(TaskDef def, Vector2 origin)
    {
        int coinsBefore = _state.Coins;
        int ticketsBefore = _state.Tickets;
        if (!_tasks.Claim(def)) return false;

        int coins = _state.Coins - coinsBefore;
        int tickets = _state.Tickets - ticketsBefore;
        PlayRewardFx(RewardKind.Coin, coins, origin);
        PlayRewardFx(RewardKind.Ticket, tickets, origin);
        ShowToast(RewardToastMessage(coins: coins, tickets: tickets));
        return true;
    }
}
