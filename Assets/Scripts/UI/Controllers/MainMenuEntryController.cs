using UnityEngine;

/// <summary>
/// 主菜单入口窗口控制器：开始游戏、每日挑战、分享好友、订阅通知、入口有奖、返回确认。
/// 所有 public void 方法都是预制体 Inspector 的按钮绑定目标；跨窗口/跨服务调用一律走 Root。
/// </summary>
public sealed class MainMenuEntryController : UIWindowController
{
    // @trace NUM-002
    public void StartGame()
    {
        if (!Session.TryStart())
        {
            HudController hud = FindFirstObjectByType<HudController>(FindObjectsInactive.Include);
            if (hud != null) hud.OpenStamina();
            Root.ShowToast("体力不足");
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
    public void OpenDailyChallenge()
    {
        if (State == null) return;
        if (!State.DailyChallengeAvailable)
        {
            Root.ShowToast("今日挑战已完成，明天再来");
            return;
        }

        Root.OpenModal(modal =>
        {
            Root.SetupModal(modal, "每日挑战",
                $"<line-height=66><size=140%><b>通关奖励</b></size>\n{CurrencyRichText.Coin(Config.dailyCoinReward)}\n{CurrencyRichText.Ticket(Config.dailyTicketReward)}</line-height>",
                "开始挑战", "取消", ConfirmDailyChallenge, CancelModal);
            modal.ApplyPresentation(Theme.primary, centerMessage: true, messageHeight: 224f);
        });
    }

    /// <summary>每日挑战弹窗的「开始挑战」按钮。</summary>
    public void ConfirmDailyChallenge()
    {
        if (State == null) return;
        State.MarkDailyChallengePlayed();
        GameContext.Mode = GameMode.Daily;
        Root.CloseTopModal();
        SceneFlow.LoadGameplay();
    }

    // @trace UI-006
    public void ShareFriend()
    {
        // 先弹分享弹窗：中间展示分享奖励，底部「立即分享」才真正拉起分享。
        Root.OpenModal(modal =>
        {
            Root.SetupModal(modal, "分享好友",
                $"{CurrencyRichText.Ticket($"×{Config.shareTicketReward}")}\n分享给好友，双方各得一张",
                "立即分享", "取消", ConfirmShareFriend, CancelModal);
        });
    }

    /// <summary>分享弹窗的「立即分享」按钮。</summary>
    public void ConfirmShareFriend()
    {
        ModalView modal = TopModal();
        if (modal == null || Root.Douyin == null) return;
        Vector2 origin = CoinFlyHelper.GetScreenPosition(modal.primary != null ? modal.primary.transform : null);
        Root.Douyin.ShareFriend(success =>
        {
            if (!success) { Root.ShowToast("分享未完成"); return; }
            Tasks.Report("share_friend", 1);
            int before = State.Tickets;
            State.AddTickets(Config.shareTicketReward);
            int received = State.Tickets - before;
            Root.CloseTopModal();
            Root.ShowToast(Root.RewardToast(tickets: received));
            Root.PlayRewardFx(RewardKind.Ticket, received, origin);
            Root.Refresh();
        });
    }

    // @trace UI-008
    public void OpenSubscribe()
    {
        Root.OpenModal(modal =>
        {
            Root.SetupModal(modal, "订阅通知", "订阅后可及时收到活动提醒", "模拟订阅成功", "取消",
                ConfirmSubscribe, CancelModal);
        });
    }

    /// <summary>订阅弹窗的「模拟订阅成功」按钮。</summary>
    public void ConfirmSubscribe()
    {
        if (Root.Douyin == null) return;
        Root.Douyin.OpenSubscribe(success =>
        {
            Root.ShowToast(success ? "订阅成功" : "订阅未完成");
            if (success) Root.CloseTopModal();
        });
    }

    // @trace UI-009
    public void OpenEntryReward()
    {
        Root.OpenModal(modal =>
        {
            Root.SetupModal(modal, "入口有奖", $"添加入口成功后获得 {CurrencyRichText.Ticket(1)}", "模拟添加成功", "取消",
                ConfirmEntryReward, CancelModal);
        });
    }

    /// <summary>入口有奖弹窗的「模拟添加成功」按钮。</summary>
    public void ConfirmEntryReward()
    {
        ModalView modal = TopModal();
        if (modal == null || Root.Douyin == null) return;
        Vector2 origin = CoinFlyHelper.GetScreenPosition(modal.primary != null ? modal.primary.transform : null);
        Root.Douyin.OpenEntryReward(success =>
        {
            if (!success) { Root.ShowToast("添加入口未完成"); return; }
            State.AddTickets(1);
            Root.CloseTopModal();
            TicketDropController ticketDrop = FindFirstObjectByType<TicketDropController>(FindObjectsInactive.Include);
            if (ticketDrop != null) ticketDrop.ShowRewardModal(1, false, origin);
        });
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

    /// <summary>返回确认弹窗的「确定返回」按钮。</summary>
    public void ConfirmReturnToMainMenu()
    {
        // 游戏界面 → 主界面同样是跨场景跳转。
        SceneFlow.LoadMainMenu();
    }

    /// <summary>上述弹窗通用的「取消」按钮。</summary>
    public void CancelModal()
    {
        Root.CloseTopModal();
    }

    /// <summary>
    /// 非完整主页模式（如抖音 / 微信小游戏入口）下隐藏社交入口，只保留「入口奖励」。
    /// 原版 WireActions 里由 ShowHomeOperations 取反分支调用的就是这段。
    /// </summary>
    public void ConfigureDebugMainMenu()
    {
        MainPageView mainPage = Root.MainPage;
        if (mainPage == null) return;

        UnityEngine.UI.Button[] hiddenEntries =
        {
            mainPage.shareFriendButton, mainPage.shopButton, mainPage.subscribeButton,
            mainPage.rankButton, mainPage.taskButton, mainPage.galleryButton, mainPage.wheelButton
        };
        foreach (UnityEngine.UI.Button entry in hiddenEntries)
            if (entry != null) entry.gameObject.SetActive(false);

        UnityEngine.UI.Button entryReward = mainPage.entryRewardButton;
        if (entryReward == null) return;
        if (!entryReward.TryGetComponent<SidebarBut>(out _))
            entryReward.gameObject.AddComponent<SidebarBut>();
        entryReward.gameObject.SetActive(true);
    }

#if Ade_Debug
    public void GrantDebugSidebarReward()
    {
        int before = State.Tickets;
        State.AddTickets(1);
        if (State.Tickets > before)
            Root.ShowToast(Root.RewardToast(RewardKind.Ticket, 1));
    }
#endif

    private ModalView TopModal()
    {
        var stack = Root.ModalStack;
        return stack != null && stack.Count > 0 ? stack[stack.Count - 1] : null;
    }
}
