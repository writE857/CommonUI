using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 兑换票掉落窗口控制器：定时生成掉落票、票的飘落、点击领奖与广告/分享双倍。
/// 掉落票与奖励弹窗上的按钮由预制体 Inspector 绑定到本控制器的 public void 方法。
/// </summary>
public sealed class TicketDropController : UIWindowController
{
    // @trace UI-014, UI-015, UI-016
    // Root 桥未暴露掉落协程槽位，这里只保留一个本窗口自己的协程句柄。
    private Coroutine _ticketDropRoutine;
    private int _rewardBaseAmount;

    public void SyncTicketDrop(bool active)
    {
        TicketDropView ticketDrop = Root != null ? Root.TicketDrop : null;
        if (active && _ticketDropRoutine == null)
            _ticketDropRoutine = StartCoroutine(TicketDropRoutine());
        else if (!active && _ticketDropRoutine != null)
        {
            StopCoroutine(_ticketDropRoutine);
            _ticketDropRoutine = null;
            if (ticketDrop == null || ticketDrop.layer == null) return;
            for (int i = ticketDrop.layer.childCount - 1; i >= 0; i--)
            {
                Transform child = ticketDrop.layer.GetChild(i);
                // 模板是静态配置，藏在层里，清场时不能删掉它。
                if (ticketDrop.ticketTemplate != null && child == ticketDrop.ticketTemplate) continue;
                Destroy(child.gameObject);
            }
        }
    }

    public IEnumerator TicketDropRoutine()
    {
        while (true)
        {
            yield return new WaitForSecondsRealtime(Config.ticketDropIntervalSeconds);
            // 硬约束：同屏只允许一张兑换票。上一张没飘完就不刷新，避免并排出现。
            // 模板是静态子节点，不计入在屏数量。
            TicketDropView ticketDrop = Root != null ? Root.TicketDrop : null;
            if (ticketDrop == null || ticketDrop.layer == null) continue;
            int active = ticketDrop.ticketTemplate != null ? ticketDrop.layer.childCount - 1 : ticketDrop.layer.childCount;
            if (active < 1) SpawnTicket();
        }
    }

    public void SpawnTicket()
    {
        RectTransform rt;
        Image image;
        TicketDropView ticketDrop = Root != null ? Root.TicketDrop : null;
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
            Sprite sprite = Theme != null ? Theme.circleSprite : null;
            image = new GameObject("FallingTicket", typeof(RectTransform)).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = Theme != null ? Theme.primary : Color.white;
            image.raycastTarget = true;
            rt = image.rectTransform;
            rt.SetParent(ticketDrop != null ? ticketDrop.layer : null, false);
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
            // 点击事件交给预制体 Inspector 绑定到 OnTicketClicked()，代码里不再注册 UnityEvent。
        }
        StartCoroutine(TicketFallRoutine(rt, x));
        int active = ticketDrop != null && ticketDrop.layer != null
            ? (ticketDrop.ticketTemplate != null ? ticketDrop.layer.childCount - 1 : ticketDrop.layer.childCount)
            : 0;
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
        TicketDropView ticketDrop = Root != null ? Root.TicketDrop : null;
        if (ticketDrop == null || ticketDrop.layer == null) return 496f;
        float width = ticketDrop.layer.rect.width;
        if (width <= 0f) width = 1080f;
        float half = width * 0.5f - rt.sizeDelta.x * 0.5f - TicketEdgePadding;
        return Mathf.Max(0f, half);
    }

    public IEnumerator TicketFallRoutine(RectTransform rt, float x)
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

    public void OnTicketClicked(GameObject ticket)
    {
        Vector2 origin = CoinFlyHelper.GetScreenPosition(ticket != null ? ticket.transform : null);
        if (ticket != null) Destroy(ticket);
        if (Root.Ads == null)
        {
            Root.ShowToast("观看未完成");
            return;
        }
        Root.Ads.Play("ticket_drop", success =>
        {
            if (!success) { Root.ShowToast("观看未完成"); return; }
            State.AddTickets(Config.adTicketReward);
            ShowRewardModal(Config.adTicketReward, true, origin);
        });
    }

    /// <summary>掉落票 Button 的 Inspector 绑定目标：取当前被点击的票再走领奖逻辑。</summary>
    public void OnTicketClicked()
    {
        GameObject ticket = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        OnTicketClicked(ticket);
    }

    // @trace MECH-002
    public void ShowRewardModal(int baseAmount, bool fromDrop, Vector2 origin)
    {
        _rewardBaseAmount = baseAmount;
        Root.TicketBonusBusy = false;
        Root.TicketBonusClaimed = false;
        Root.TicketBonusOperation++;
        Root.OpenModal(modal =>
        {
            string reward = CurrencyRichText.Ticket($"+{baseAmount}");
            Root.SetupModal(modal, "获得兑换票", fromDrop ? reward : $"{reward}  入口奖励",
                "广告翻倍", "分享翻倍", DoubleRewardByAd, DoubleRewardByShare);
            modal.ApplyPresentation(Theme.primary);
            Root.PlayRewardFx(RewardKind.Ticket, baseAmount, origin);
        });
    }

    /// <summary>奖励弹窗「广告翻倍」按钮。</summary>
    public void DoubleRewardByAd()
    {
        ModalView modal = TopModal();
        if (modal == null || Root.Ads == null) return;
        DoubleReward(Root.Ads, "ticket_double_ad", _rewardBaseAmount, modal,
            modal.primary != null ? modal.primary.transform : null);
    }

    /// <summary>奖励弹窗「分享翻倍」按钮。</summary>
    public void DoubleRewardByShare()
    {
        ModalView modal = TopModal();
        if (modal == null || Root.Shares == null) return;
        DoubleReward(Root.Shares, "ticket_double_share", _rewardBaseAmount, modal,
            modal.secondary != null ? modal.secondary.transform : null);
    }

    public void DoubleReward<T>(T service, string placement, int baseAmount, ModalView modal, Transform source) where T : class
    {
        if (Root.TicketBonusBusy || Root.TicketBonusClaimed || State == null || baseAmount <= 0) return;
        Root.TicketBonusBusy = true;
        int request = ++Root.TicketBonusOperation;
        PlayerState requestedState = State;
        GameSession requestedSession = Session;
        modal.primary.interactable = false;
        modal.secondary.interactable = false;
        Vector2 origin = CoinFlyHelper.GetScreenPosition(source);
        bool completed = false;
        Action<bool> onDone = success =>
        {
            if (this == null || completed || request != Root.TicketBonusOperation
                || !ReferenceEquals(requestedState, State) || !ReferenceEquals(requestedSession, Session)) return;
            completed = true;
            Root.TicketBonusBusy = false;
            if (!success)
            {
                modal.primary.interactable = true;
                modal.secondary.interactable = true;
                Root.ShowToast("双倍领取未完成");
                return;
            }
            Root.TicketBonusClaimed = true;
            long requestedAmount = (long)baseAmount * Mathf.Max(0, Config.doubleRewardMultiplier - 1);
            int amount = (int)Math.Min(int.MaxValue - (long)State.Tickets,
                Math.Min(int.MaxValue, requestedAmount));
            if (amount <= 0)
            {
                Root.ShowToast("兑换票已达上限");
                return;
            }
            State.AddTickets(amount);
            if (modal.gameObject.activeSelf && Root.ModalStack.Count > 0
                && Root.ModalStack[Root.ModalStack.Count - 1] == modal)
                Root.CloseTopModal();
            Root.ShowToast(Root.RewardToast(tickets: amount));
            Root.PlayRewardFx(RewardKind.Ticket, amount, origin);
            Root.Refresh();
        };
        if (service is IAdService ads) ads.Play(placement, onDone);
        else if (service is IShareService shares) shares.Open(placement, onDone);
        else
        {
            Root.TicketBonusBusy = false;
            modal.primary.interactable = true;
            modal.secondary.interactable = true;
            Root.ShowToast("当前获取方式暂不可用");
        }
    }

    /// <summary>奖励余额：体力/兑换票/金币，数值都来自 State。</summary>
    public int RewardBalance(RewardKind kind) => kind switch
    {
        RewardKind.Stamina => State != null ? State.Stamina : 0,
        RewardKind.Ticket => State != null ? State.Tickets : 0,
        _ => State != null ? State.Coins : 0
    };

    private ModalView TopModal()
    {
        var stack = Root.ModalStack;
        return stack != null && stack.Count > 0 ? stack[stack.Count - 1] : null;
    }
}
