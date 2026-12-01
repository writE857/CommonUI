using UnityEngine;
using UnityEngine.UI;

namespace CommonUI.Samples
{
    /// <summary>
    /// 资源弹窗（Dialog 层）：一个预制体，三种形态 —— 体力补充 / 兑换票 / 获取金币。
    /// 结构与 Rent_Pool 的资源弹窗一致：橙色标题条 + 右上 X + 当前拥有 + 白条提示 +
    /// 大号奖励卡片 + 两个绿色按钮 + 底部小字。具体形态由打开时传的 payload 决定。
    /// </summary>
    public sealed class ResourceDialogWindow : UIWindow
    {
        public const string KindStamina = "stamina";
        public const string KindTicket = "ticket";
        public const string KindCoin = "coin";

        [SerializeField] private Text titleLabel;
        [SerializeField] private Text ownLabel;
        [SerializeField] private Text hintLabel;
        [SerializeField] private Text gainLabel;
        [SerializeField] private Image gainIcon;
        [SerializeField] private Text descLabel;
        [SerializeField] private Button primary;
        [SerializeField] private Text primaryLabel;
        [SerializeField] private Image primaryIcon;
        [SerializeField] private Button secondary;
        [SerializeField] private Text secondaryLabel;
        [SerializeField] private Image secondaryIcon;
        [SerializeField] private Text footerLabel;

        [SerializeField] private Sprite staminaIcon;
        [SerializeField] private Sprite ticketIcon;
        [SerializeField] private Sprite coinIcon;
        [SerializeField] private Sprite playIcon;
        [SerializeField] private Sprite giftIcon;
        [SerializeField] private Sprite shopIcon;
        [SerializeField] private Sprite shareIcon;

        private string _kind = KindStamina;

        private void OnEnable()
        {
            DemoState.Changed += RefreshNumbers;
        }

        private void OnDisable()
        {
            DemoState.Changed -= RefreshNumbers;
        }

        protected override void OnOpen(object payload)
        {
            string kind = payload as string;
            _kind = string.IsNullOrEmpty(kind) ? KindStamina : kind;
            ApplyKind();
            RefreshNumbers();
        }

        // ------------------------------------------------------------ 三种形态

        private void ApplyKind()
        {
            switch (_kind)
            {
                case KindTicket:
                    SetText(titleLabel, "兑换票");
                    SetText(hintLabel, "完成关卡或观看完整视频，领取兑换票");
                    SetText(gainLabel, "+" + DemoState.AdTicket + "张兑换票");
                    SetText(descLabel, "兑换票可以在「聚辰知物」小程序兑换礼品");
                    SetText(primaryLabel, "免费领取");
                    SetText(secondaryLabel, "去兑换");
                    SetIcon(gainIcon, ticketIcon);
                    SetIcon(primaryIcon, playIcon);
                    SetIcon(secondaryIcon, shopIcon);
                    break;

                case KindCoin:
                    SetText(titleLabel, "获取金币");
                    SetText(hintLabel, "观看完整视频或消耗一张兑换票获得");
                    SetText(gainLabel, "+" + DemoState.AdCoin + "金币");
                    SetText(descLabel, "看完视频免费领，或用 1 张兑换票换取 " + DemoState.AdCoin + " 金币");
                    SetText(primaryLabel, "免费领取");
                    SetText(secondaryLabel, "1张票兑换");
                    SetIcon(gainIcon, coinIcon);
                    SetIcon(primaryIcon, playIcon);
                    SetIcon(secondaryIcon, ticketIcon);
                    break;

                default:
                    SetText(titleLabel, "体力补充");
                    SetText(hintLabel, "每局消耗 " + DemoState.StaminaCost + " 点体力，看完视频立刻补满");
                    SetText(gainLabel, "+" + DemoState.AdStamina + "体力");
                    SetText(descLabel, "体力不足以开局时，看视频或分享给好友都能补");
                    SetText(primaryLabel, "免费领取");
                    SetText(secondaryLabel, "分享领取");
                    SetIcon(gainIcon, staminaIcon);
                    SetIcon(primaryIcon, playIcon);
                    SetIcon(secondaryIcon, shareIcon);
                    break;
            }
        }

        private void RefreshNumbers()
        {
            switch (_kind)
            {
                case KindTicket:
                    SetText(ownLabel, "当前拥有：" + DemoState.Tickets + "张");
                    int remaining = Mathf.Max(0, 700 - DemoState.Tickets);
                    SetText(footerLabel, remaining > 0
                        ? "还差 " + remaining + " 票可兑换精美礼品"
                        : "精美礼品已可兑换");
                    SetEnabled(primary, primaryLabel, primaryIcon, true);
                    SetEnabled(secondary, secondaryLabel, secondaryIcon, true);
                    break;

                case KindCoin:
                    SetText(ownLabel, "当前拥有：" + DemoState.Coins + "金币");
                    bool enough = DemoState.Tickets >= 1;
                    SetText(footerLabel, enough ? "用 1 张兑换票换 " + DemoState.AdCoin + " 金币" : "兑换票不足，至少需要 1 张");
                    SetEnabled(primary, primaryLabel, primaryIcon, true);
                    SetEnabled(secondary, secondaryLabel, secondaryIcon, enough);
                    break;

                default:
                    SetText(ownLabel, "当前拥有：" + DemoState.Stamina + "/" + DemoState.MaxStamina);
                    SetText(footerLabel, DemoState.StaminaFull
                        ? "体力已满，先去玩一局吧"
                        : "体力 " + DemoState.Stamina + "/" + DemoState.MaxStamina + "，每局消耗 " + DemoState.StaminaCost + " 点");
                    SetEnabled(primary, primaryLabel, primaryIcon, !DemoState.StaminaFull);
                    SetEnabled(secondary, secondaryLabel, secondaryIcon, !DemoState.StaminaFull);
                    break;
            }
        }

        // ------------------------------------------------------------ 两个按钮

        /// <summary>左按钮：看视频免费领取。奖励在激励回调成功后发放。</summary>
        public void OnPrimary()
        {
            RewardCenter.Request(RewardChannel.RewardedVideo, success =>
            {
                if (this == null || !isActiveAndEnabled) return;

                if (!success)
                {
                    ShowToast("视频未完成，未发放奖励");
                    return;
                }

                switch (_kind)
                {
                    case KindTicket:
                        DemoState.AddTickets(DemoState.AdTicket, (RectTransform)transform);
                        ShowToast("观看完成，兑换票 +" + DemoState.AdTicket);
                        break;

                    case KindCoin:
                        DemoState.AddCoins(DemoState.AdCoin, (RectTransform)transform);
                        ShowToast("观看完成，金币 +" + DemoState.AdCoin);
                        break;

                    default:
                        if (DemoState.StaminaFull)
                        {
                            ShowToast("体力已满");
                            return;
                        }
                        DemoState.AddStamina(DemoState.AdStamina, (RectTransform)transform);
                        ShowToast("体力 +" + DemoState.AdStamina);
                        break;
                }

                RefreshNumbers();
            }, "resource_ad");
        }

        /// <summary>右按钮：兑换票「去兑换」；金币「1 张票兑换」；体力「分享领取」。</summary>
        public void OnSecondary()
        {
            switch (_kind)
            {
                case KindTicket:
                    ShowToast("打开积分商城（示例）");
                    break;

                case KindCoin:
                    if (DemoState.Tickets < 1)
                    {
                        ShowToast("兑换票不足，至少需要 1 张");
                        return;
                    }
                    DemoState.AddTickets(-1);
                    DemoState.AddCoins(DemoState.AdCoin, (RectTransform)transform);
                    ShowToast("消耗 1 张兑换票，金币 +" + DemoState.AdCoin);
                    break;

                default:
                    // 分享也是激励：回调成功才发体力。
                    RewardCenter.Request(RewardChannel.Share, success =>
                    {
                        if (this == null || !isActiveAndEnabled || !success) return;
                        DemoState.AddStamina(DemoState.AdStamina, (RectTransform)transform);
                        ShowToast("分享成功，体力 +" + DemoState.AdStamina);
                        RefreshNumbers();
                    }, "resource_share");
                    break;
            }

            RefreshNumbers();
        }

        public void CloseSelf()
        {
            UIManager.Instance.Close(Key);
        }

        // ------------------------------------------------------------ 小工具

        private static void SetText(Text label, string value)
        {
            if (label != null) label.text = value;
        }

        private static void SetIcon(Image icon, Sprite sprite)
        {
            if (icon == null || sprite == null) return;
            icon.sprite = sprite;
            icon.preserveAspect = true;
        }

        /// <summary>不可点时按钮、文字、图标一起变灰，和原项目的置灰表现一致。</summary>
        private static void SetEnabled(Button button, Text label, Image icon, bool value)
        {
            if (button != null) button.interactable = value;
            Color color = value ? Color.white : new Color(0.86f, 0.86f, 0.86f, 0.7f);
            if (label != null) label.color = color;
            if (icon != null) icon.color = color;
        }
    }
}
