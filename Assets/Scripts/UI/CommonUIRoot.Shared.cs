using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
public sealed partial class CommonUIRoot
{
    internal sealed class ShopProductRow
    {
        public ShopProduct product;
        public Button button;
        public TMP_Text actionLabel;
    }

    internal readonly List<ShopProductRow> _shopRows = new List<ShopProductRow>();
    internal ShopService _shopService;
    internal TMP_Text _shopBalanceLabel;
    internal LuckyWheelPanel _wheelPanel;
    internal ToolRewardModal _toolRewardModal;
    internal bool _pondRewardAdPending;
    internal int _pondRewardAdRequest;
    internal ModalView _resourceModal;
    internal RewardKind _resourceModalKind;
    internal int _resourceModalVersion;
    internal bool _resourceRewardBusy;
    internal int _resourceRewardOperation;
    internal bool _reviveRequestBusy;
    internal bool _failSettled;
    internal bool _winRewardRequestBusy;
    internal bool _winRewardClaimed;
    internal int _winRewardOperation;
    internal int _winCoinsReceived;
    internal int _winTicketsReceived;
    internal bool _ticketBonusBusy;
    internal bool _ticketBonusClaimed;
    internal int _ticketBonusOperation;
    internal int _galleryCategory = -1;
    internal GalleryCellView[] _galleryCells;

    internal static void MakeReadOnly(Button button)
    {
        if (button == null) return;
        button.transition = Selectable.Transition.None;
        button.interactable = false;
    }

    /// <summary>
    /// 配置一个通用弹窗。按钮的点击事件本身在预制体 Inspector 里已经绑好（ModalController 的四个入口），
    /// 这里只负责把「这一次要做什么」注入进去，所以同一个弹窗预制体能被 20 多个业务场景复用。
    /// </summary>
    internal void SetupModal(ModalView modal, string title, string message, string primary, string secondary,
        System.Action primaryAction = null, System.Action secondaryAction = null)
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
        // 不要 RemoveAllListeners：按钮的点击是预制体上的持久监听，由 UIButtonBinding 在
        // OnEnable 里挂的运行时监听转发；清运行时监听会把转发器一起清掉，按钮就彻底点不动了。
        if (modal.toggleRoot != null) modal.toggleRoot.SetActive(false);

        if (_resourceModal == modal) _resourceModal = null;
        if (modal.resourceBalance != null) modal.resourceBalance.gameObject.SetActive(false);
        if (modal.resourceGiftProgress != null) modal.resourceGiftProgress.gameObject.SetActive(false);
        if (modal.resourceStatus != null) modal.resourceStatus.gameObject.SetActive(false);
        ResetResourceAction(modal.primaryLabel, modal.resourcePrimaryLabel, modal.resourcePrimaryIcon);
        ResetResourceAction(modal.secondaryLabel, modal.resourceSecondaryLabel, modal.resourceSecondaryIcon);

        ModalController controller = modal.GetComponent<ModalController>();
        if (controller != null) controller.SetActions(primaryAction, secondaryAction);
    }

    internal static void ShowResourceAction(TMP_Text label, TMP_Text resourceLabel, Image icon, Sprite sprite,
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

    internal static void ResetResourceAction(TMP_Text label, TMP_Text resourceLabel, Image icon)
    {
        label.gameObject.SetActive(true);
        if (resourceLabel != null) resourceLabel.gameObject.SetActive(false);
        if (icon != null) icon.gameObject.SetActive(false);
    }

    /// <summary>弹窗/商城图标统一取项目 MainMenu 素材，不再使用 HTML 提取的 Fishpond/ico_*.png。</summary>
    internal Sprite ProjectIcon(string key)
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

    internal enum ListModalIndex
    {
        Rank = 0,
        Task = 1,
        Gallery = 2
    }

    internal ListModalView FindListModal(ListModalIndex index)
    {
        if (listModals == null) return null;
        int i = (int)index;
        if (i < 0 || i >= listModals.Length) return null;
        return listModals[i];
    }

    /// <summary>排行榜示例数据：名次 + 头像位 + 昵称 + 分数。接入真实榜单时替换本方法即可。</summary>
    internal static List<ListRowData> BuildRankRows()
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

    internal int RewardBalance(RewardKind kind) => kind switch
    {
        RewardKind.Stamina => _state.Stamina,
        RewardKind.Ticket => _state.Tickets,
        _ => _state.Coins
    };

    internal static string RewardToastMessage(RewardKind kind, int amount) => kind switch
    {
        RewardKind.Stamina => RewardToastMessage(stamina: amount),
        RewardKind.Ticket => RewardToastMessage(tickets: amount),
        _ => RewardToastMessage(coins: amount)
    };

    internal static string RewardToastMessage(int coins = 0, int tickets = 0, int stamina = 0)
    {
        var items = new List<string>(3);
        if (coins > 0) items.Add(CurrencyRichText.Coin($"+{coins}"));
        if (tickets > 0) items.Add(CurrencyRichText.Ticket($"+{tickets}"));
        if (stamina > 0) items.Add(CurrencyRichText.Energy($"+{stamina}"));
        return items.Count > 0 ? "获得  " + string.Join("    ", items) : string.Empty;
    }

    internal void PlayRewardFx(RewardKind kind, int amount, Vector2 source)
    {
        if (rewardFx == null || amount <= 0) return;
        int count = kind == RewardKind.Coin ? Mathf.Clamp(amount / 4, 6, 16) : Mathf.Clamp(amount, 1, 12);
        rewardFx.Play(SpriteFor(kind), source, TargetFor(kind), count);
    }

    /// <summary>奖励图标：体力/票/金币都用主界面美术图（assets/Art/UI/MainMenu）。</summary>
    internal Sprite SpriteFor(RewardKind kind)
    {
        if (_theme == null || _theme.mainMenu == null) return null;
        switch (kind)
        {
            case RewardKind.Stamina: return _theme.mainMenu.energy;
            case RewardKind.Ticket: return _theme.mainMenu.ticket;
            default: return _theme.mainMenu.coin;
        }
    }

    internal RectTransform TargetFor(RewardKind kind)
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
}
