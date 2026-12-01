using System;
using UnityEngine;

/// <summary>
/// 玩法页窗口控制器：订阅玩法页事件，承载道具补充与订单解锁的视频请求。
/// 按钮与事件绑定写在预制体 Inspector，代码里不再注册 UnityEvent。
/// </summary>
public sealed class GameplayController : UIWindowController
{
    private void OnEnable()
    {
        GameplayPageView page = Root != null ? Root.GameplayPage : null;
        if (page == null) return;
        page.RoundEnded += OnRoundEnded;
        page.TipRequested += OnTipRequested;
        page.ToolRewardRequested += OnToolRewardRequested;
        page.OrderUnlockRequested += OnOrderUnlockRequested;
    }

    private void OnDisable()
    {
        GameplayPageView page = Root != null ? Root.GameplayPage : null;
        if (page == null) return;
        page.RoundEnded -= OnRoundEnded;
        page.TipRequested -= OnTipRequested;
        page.ToolRewardRequested -= OnToolRewardRequested;
        page.OrderUnlockRequested -= OnOrderUnlockRequested;
    }

    public void OnRoundEnded(bool won)
    {
        // 复用既有结算流程：胜利 = 金币 100 + 兑换票 1（可在 GameConfig 调），失败 = 10 秒复活窗口。
        ResultController result = FindFirstObjectByType<ResultController>(FindObjectsInactive.Include);
        if (result != null) result.OnPondRoundEnded(won);
        else if (won)
        {
            if (Session != null) Session.SimulateWin();
        }
        else if (Session != null) Session.SimulateFail();
    }

    public void OnTipRequested(string message)
    {
        Root.ShowToast(message);
    }

    public void OnToolRewardRequested(PondTool tool)
    {
        ToolRewardController controller = FindFirstObjectByType<ToolRewardController>(FindObjectsInactive.Include);
        if (controller != null) controller.OpenToolRewardModal(tool);
    }

    public void OnOrderUnlockRequested(int slot)
    {
        RequestOrderUnlock(slot);
    }

    public bool IsCurrentPondRound(FishPondGame round)
    {
        return round != null && Root.CurrentPage == PageId.Gameplay && Root.GameplayPage != null &&
            Root.GameplayPage.isActiveAndEnabled && Root.GameplayPage.Running && Root.GameplayPage.Game == round &&
            !round.Won && !round.Lost;
    }

    public void RequestOrderUnlock(int slot)
    {
        FishPondGame round = Root.GameplayPage != null ? Root.GameplayPage.Game : null;
        if (!IsCurrentPondRound(round)) return;
        if (Root.PondRewardAdPending)
        {
            Root.ShowToast("正在等待视频结果");
            return;
        }
        if (!round.CanUnlockOrderSlot(slot))
        {
            Root.ShowToast("当前没有待分配的订单");
            return;
        }

        GameplayPageView view = Root.GameplayPage;
        view.SetOrderUnlockPending(true);
        PlayPondRewardAd("pond_order_unlock", success =>
        {
            if (view == null) return;
            view.SetOrderUnlockPending(false);
            if (!IsCurrentPondRound(round)) return;
            if (!success)
            {
                Root.ShowToast("视频未完成，请重试");
                return;
            }
            if (view.UnlockOrderSlot(slot)) Root.ShowToast("订单位已解锁");
        });
    }

    public void PlayPondRewardAd(string placement, Action<bool> onCompleted)
    {
        Root.PondRewardAdPending = true;
        int request = ++Root.PondRewardAdRequest;

        void Complete(bool success)
        {
            if (this == null || !Root.PondRewardAdPending || request != Root.PondRewardAdRequest) return;
            Root.PondRewardAdPending = false;
            onCompleted(success);
        }

        try
        {
#if UNITY_EDITOR
            if (Root.Ads != null) Root.Ads.Play(placement, Complete);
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
}
