using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// 结算页窗口控制器：失败/胜利面板、复活与双倍奖励、奖励领取。
/// 结算页所有按钮目标都是 public void，由预制体 Inspector 绑定。
/// </summary>
public sealed class ResultController : UIWindowController
{
    private Coroutine _resultRoutine;

    public void OnPondRoundEnded(bool won)
    {
        // 复用既有结算流程：胜利 = 金币 100 + 兑换票 1（可在 GameConfig 调），失败 = 10 秒复活窗口。
        if (won) Session.SimulateWin();
        else Session.SimulateFail();
    }

    public void ShowFailResult()
    {
        Root.ShowPage(PageId.Result);
        if (_resultRoutine != null) StopCoroutine(_resultRoutine);
        Root.ReviveRequestBusy = false;
        Root.FailSettled = false;
        RefreshReviveActions();

        // 失败面板与胜利面板是两套静态节点，这里只切显隐。
        Root.ResultPage.title.text = "游戏失败";
        if (Root.ResultPage.failPanel != null) Root.ResultPage.failPanel.SetActive(true);
        if (Root.ResultPage.winPanel != null) Root.ResultPage.winPanel.SetActive(false);

        Root.ResultPage.reviveGroup.SetActive(true);
        Root.ResultPage.countdownText.gameObject.SetActive(true);
        Root.ResultPage.settleButton.gameObject.SetActive(false);
        Root.ResultPage.countdownText.text = Mathf.CeilToInt(Config.failCountdownSeconds).ToString();
        _resultRoutine = StartCoroutine(FailCountdownRoutine());
    }

    /// <summary>通关：切到胜利面板并填奖励数量（数量来自 GameConfig，prefab 里只是占位）。</summary>
    public void ShowWinResult()
    {
        Root.ShowPage(PageId.Result);
        if (_resultRoutine != null) { StopCoroutine(_resultRoutine); _resultRoutine = null; }
        Root.WinRewardRequestBusy = false;
        Root.WinRewardClaimed = false;
        Root.WinRewardOperation++;

        Root.ResultPage.title.text = Session != null && Session.IsDaily ? "挑战成功" : "游戏胜利";
        if (Root.ResultPage.failPanel != null) Root.ResultPage.failPanel.SetActive(false);
        if (Root.ResultPage.winPanel != null) Root.ResultPage.winPanel.SetActive(true);

        // 每日挑战的金币/兑换票比经典模式高（数值在 GameConfig）。
        int coins = Session != null ? Session.WinCoinAmount(false) : Config.winCoinReward;
        int tickets = Session != null ? Session.WinTicketAmount : Config.winTicketReward;
        if (Root.ResultPage.winCoinText != null) Root.ResultPage.winCoinText.text = CurrencyRichText.Coin("×" + coins);
        if (Root.ResultPage.winTicketText != null) Root.ResultPage.winTicketText.text = CurrencyRichText.Ticket("×" + tickets);
        if (Session != null)
        {
            Session.AwardWinReward(out int paidCoins, out int paidTickets);
            Root.WinCoinsReceived += paidCoins;
            Root.WinTicketsReceived += paidTickets;
            Canvas.ForceUpdateCanvases();
            Root.PlayRewardFx(RewardKind.Coin, paidCoins, CoinFlyHelper.GetScreenPosition(Root.ResultPage.winCoinText?.transform));
            Root.PlayRewardFx(RewardKind.Ticket, paidTickets, CoinFlyHelper.GetScreenPosition(Root.ResultPage.winTicketText?.transform));
        }
        RefreshWinRewardActions();
    }

    public IEnumerator FailCountdownRoutine()
    {
        float elapsed = 0f;
        while (elapsed < Config.failCountdownSeconds)
        {
            elapsed += Time.unscaledDeltaTime;
            Root.ResultPage.countdownText.text = Mathf.CeilToInt(Mathf.Max(0f, Config.failCountdownSeconds - elapsed)).ToString();
            yield return null;
        }
        Root.ResultPage.reviveGroup.SetActive(false);
        Root.ResultPage.settleButton.gameObject.SetActive(true);
        Root.ResultPage.countdownText.text = "0";
        _resultRoutine = null;
    }

    private void RequestRevive<T>(T service, string placement) where T : class
    {
        if (Root.ReviveRequestBusy || Root.FailSettled || Session == null) return;
        Root.ReviveRequestBusy = true;
        GameSession requestedSession = Session;
        RefreshReviveActions();
        bool completed = false;
        Action<bool> onDone = success =>
        {
            if (this == null || completed || !ReferenceEquals(requestedSession, Session)) return;
            completed = true;
            Root.ReviveRequestBusy = false;
            if (!success)
            {
                RefreshReviveActions();
                Root.ShowToast("复活条件未完成");
                return;
            }
            if (_resultRoutine != null) { StopCoroutine(_resultRoutine); _resultRoutine = null; }
            if (Root.GameplayPage != null) Root.GameplayPage.Revive();
            Root.ShowPage(PageId.Gameplay);
            Root.ShowToast("复活成功");
        };
        if (service is IAdService ads) ads.Play(placement, onDone);
        else if (service is IShareService shares) shares.Open(placement, onDone);
        else
        {
            Root.ReviveRequestBusy = false;
            RefreshReviveActions();
        }
    }

    public void RefreshReviveActions()
    {
        bool available = !Root.ReviveRequestBusy && !Root.FailSettled;
        if (Root.ResultPage.adReviveButton != null) Root.ResultPage.adReviveButton.interactable = available;
        if (Root.ResultPage.shareReviveButton != null) Root.ResultPage.shareReviveButton.interactable = available;
        if (Root.ResultPage.settleButton != null) Root.ResultPage.settleButton.interactable = available;
        if (Root.ResultPage.failCloseButton != null) Root.ResultPage.failCloseButton.interactable = available;
    }

    public void SettleAndReturn(Transform source)
    {
        if (Root.FailSettled || Root.ReviveRequestBusy || Session == null) return;
        Root.FailSettled = true;
        int before = State.Coins;
        Session.Settle();
        int coins = State.Coins - before;
        // 结算完立刻切回主界面场景，Toast 会随旧场景销毁，所以挂到跨场景队列里。
        SceneFlow.PendingToast = coins > 0 ? Root.RewardToast(coins: coins) : "本局结束，明天再来挑战";
        SceneFlow.QueueRewardFlight(coins, CoinFlyHelper.GetScreenPosition(source), 0, Vector2.zero);
        SceneFlow.LoadMainMenu();
    }

    /// <summary>领取通关奖励后回主界面；doubled 为 true 时金币按配置倍率翻倍。</summary>
    public void ClaimWinAndReturn(bool doubled)
    {
        ClaimWinAndReturn(doubled, Vector2.zero);
    }

    public void ClaimWinAndReturn(bool doubled, Vector2 bonusOrigin)
    {
        if (Root.WinRewardClaimed || Root.WinRewardRequestBusy || Session == null) return;
        Root.WinRewardClaimed = true;
        Root.WinRewardOperation++;
        int bonusCoins = doubled ? Session.ClaimWinBonus() : 0;
        if (bonusCoins > 0)
            SceneFlow.QueueRewardFlight(bonusCoins, bonusOrigin, 0, Vector2.zero);

        SceneFlow.PendingToast = Root.RewardToast(coins: Root.WinCoinsReceived + bonusCoins,
            tickets: Root.WinTicketsReceived);
        SceneFlow.LoadMainMenu();
    }

    public void RefreshWinRewardActions()
    {
        bool canClaim = !Root.WinRewardRequestBusy && !Root.WinRewardClaimed;
        bool hasBonus = Session != null && !Session.WinBonusClaimed
            && Session.WinCoinAmount(true) > Session.WinCoinAmount(false);
        if (Root.ResultPage.doubleAdButton != null) Root.ResultPage.doubleAdButton.interactable = canClaim && hasBonus;
        if (Root.ResultPage.doubleShareButton != null) Root.ResultPage.doubleShareButton.interactable = canClaim && hasBonus;
        if (Root.ResultPage.continueButton != null) Root.ResultPage.continueButton.interactable = canClaim;
        if (Root.ResultPage.winCloseButton != null) Root.ResultPage.winCloseButton.interactable = canClaim;
    }

    /// <summary>胜利面板的两个「双倍奖励」：广告 / 分享看完后按倍率发放。</summary>
    private void RequestDoubleWinReward<T>(T service, string placement, Transform source) where T : class
    {
        if (Root.WinRewardClaimed || Root.WinRewardRequestBusy || Session == null) return;
        Root.WinRewardRequestBusy = true;
        int request = ++Root.WinRewardOperation;
        GameSession requestedSession = Session;
        Vector2 origin = CoinFlyHelper.GetScreenPosition(source);
        RefreshWinRewardActions();
        bool completed = false;
        Action<bool> onDone = success =>
        {
            if (this == null || completed || request != Root.WinRewardOperation
                || !ReferenceEquals(requestedSession, Session)) return;
            completed = true;
            Root.WinRewardRequestBusy = false;
            if (!success)
            {
                RefreshWinRewardActions();
                Root.ShowToast("双倍奖励条件未完成");
                return;
            }
            ClaimWinAndReturn(true, origin);
        };
        if (service is IAdService ads) ads.Play(placement, onDone);
        else if (service is IShareService shares) shares.Open(placement, onDone);
        else
        {
            Root.WinRewardRequestBusy = false;
            RefreshWinRewardActions();
        }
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
        Root.Refresh();
        bool completed = false;
        Action<bool> onDone = success =>
        {
            if (this == null || completed || request != Root.ResourceRewardOperation
                || !ReferenceEquals(requestedState, State) || !ReferenceEquals(requestedSession, Session)) return;
            completed = true;
            Root.ResourceRewardBusy = false;
            bool sameModal = requestedModal != null && requestedModal == Root.ResourceModal
                && requestedVersion == Root.ResourceModalVersion;
            if (!success)
            {
                Root.Refresh();
                Root.ShowToast("未完成，奖励未发放");
                return;
            }
            int before = Root.RewardBalance(kind);
            if (kind == RewardKind.Stamina) State.AddStamina(amount);
            else if (kind == RewardKind.Ticket) State.AddTickets(amount);
            else State.AddCoins(amount);
            int received = Root.RewardBalance(kind) - before;
            if (sameModal && Root.ModalStack.Count > 0 && Root.ModalStack[Root.ModalStack.Count - 1] == requestedModal)
                Root.CloseTopModal();
            Root.ShowToast(received > 0 ? Root.RewardToast(kind, received) : "余额已满");
            Root.PlayRewardFx(kind, received, origin);
            Root.Refresh();
        };
        if (service is IAdService ads) ads.Play(placement, onDone);
        else if (service is IShareService shares) shares.Open(placement, onDone);
        else
        {
            Root.ResourceRewardBusy = false;
            Root.Refresh();
            Root.ShowToast("当前获取方式暂不可用");
        }
    }

    // 结算页按钮回调：预制体 Inspector 直接绑定下列 public void 方法。
    public void AdRevive() => RequestRevive(Root.Ads, "revive_ad");

    public void ShareRevive() => RequestRevive(Root.Shares, "revive_share");

    public void Settle() => SettleAndReturn(Root.ResultPage.settleButton.transform);

    // 失败面板右上 X 与「结算奖励」同一个动作（都是结算后回主界面），避免出现点了没反应的死按钮。
    public void CloseFail() => SettleAndReturn(Root.ResultPage.failCloseButton.transform);

    public void DoubleAd() => RequestDoubleWinReward(Root.Ads, "win_double_ad",
        Root.ResultPage.doubleAdButton.transform);

    public void DoubleShare() => RequestDoubleWinReward(Root.Shares, "win_double_share",
        Root.ResultPage.doubleShareButton.transform);

    public void Continue() => ClaimWinAndReturn(false, Vector2.zero);

    public void CloseWin() => ClaimWinAndReturn(false, Vector2.zero);

    // @trace MECH-001, MECH-002, MECH-003
}
