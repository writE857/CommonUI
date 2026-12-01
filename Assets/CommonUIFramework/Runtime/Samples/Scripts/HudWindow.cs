using System;
using System.Collections;
using UnityEngine;

namespace CommonUI.Samples
{
    /// <summary>
    /// 顶栏窗口（Hud 层，常驻）：左边设置齿轮，右边体力 / 兑换票 / 金币三个资源格子。
    ///
    /// 三个格子是**三个独立预制体**（CurrencyStamina / CurrencyTicket / CurrencyCoin），
    /// 每个预制体自带「图标 + 数字 + 加号 + 点开哪个弹窗」，各调各的；
    /// 本窗口只持有三个 <see cref="UICurrencyPill"/> 引用，负责刷新数字和播到账动画。
    ///
    /// 资源到账时这里负责三件事，业务方都不用额外调用：
    /// 1. 图标从来源节点爆开、飞进对应格子（<see cref="UIRewardFly"/>）；
    /// 2. 落点时格子鼓一下（<see cref="UIPunchScale"/>）；
    /// 3. 数字从旧值滚到新值（EaseOutCubic，0.35s）。
    /// </summary>
    public sealed class HudWindow : UIWindow
    {
        [Header("三个资源格子（各自一个预制体实例）")]
        [SerializeField] private UICurrencyPill staminaPill;
        [SerializeField] private UICurrencyPill ticketPill;
        [SerializeField] private UICurrencyPill coinPill;

        [Header("数字滚动")]
        [SerializeField, Min(0.01f)] private float rollDuration = 0.35f;

        private int _shownStamina = -1;
        private int _shownTickets = -1;
        private int _shownCoins = -1;

        private Coroutine _staminaRoll;
        private Coroutine _ticketRoll;
        private Coroutine _coinRoll;

        private void OnEnable()
        {
            DemoState.Changed += HandleChanged;
            DemoState.Gained += HandleGained;
            RefreshValues(false);
        }

        private void OnDisable()
        {
            DemoState.Changed -= HandleChanged;
            DemoState.Gained -= HandleGained;
            StopRolls();
        }

        protected override void OnOpen(object payload)
        {
            RefreshValues(false);
        }

        // ------------------------------------------------------------ 数据刷新

        private void HandleChanged()
        {
            RefreshValues(true);
        }

        /// <summary><paramref name="animate"/> 为 false 时直接跳到目标值（首次显示 / 重新打开）。</summary>
        private void RefreshValues(bool animate)
        {
            if (staminaPill == null || ticketPill == null || coinPill == null) return;

            if (!animate || _shownStamina < 0)
            {
                StopRolls();
                _shownStamina = DemoState.Stamina;
                _shownTickets = DemoState.Tickets;
                _shownCoins = DemoState.Coins;
                ApplyStamina(_shownStamina);
                ApplyTickets(_shownTickets);
                ApplyCoins(_shownCoins);
                return;
            }

            RollTo(ref _staminaRoll, _shownStamina, DemoState.Stamina, ApplyStamina);
            RollTo(ref _ticketRoll, _shownTickets, DemoState.Tickets, ApplyTickets);
            RollTo(ref _coinRoll, _shownCoins, DemoState.Coins, ApplyCoins);
        }

        private void ApplyStamina(int value)
        {
            _shownStamina = value;
            if (staminaPill != null) staminaPill.SetText(value + "/" + DemoState.MaxStamina);
        }

        private void ApplyTickets(int value)
        {
            _shownTickets = value;
            if (ticketPill != null) ticketPill.SetText(value);
        }

        private void ApplyCoins(int value)
        {
            _shownCoins = value;
            if (coinPill != null) coinPill.SetText(value);
        }

        private void RollTo(ref Coroutine routine, int from, int to, Action<int> apply)
        {
            if (routine != null)
            {
                StopCoroutine(routine);
                routine = null;
            }

            if (!isActiveAndEnabled || from == to)
            {
                apply(to);
                return;
            }

            routine = StartCoroutine(RollRoutine(from, to, apply));
        }

        private IEnumerator RollRoutine(int from, int to, Action<int> apply)
        {
            float elapsed = 0f;
            while (elapsed < rollDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = UIEaseUtility.Evaluate(UIEase.EaseOutCubic, Mathf.Clamp01(elapsed / rollDuration));
                apply(Mathf.RoundToInt(Mathf.Lerp(from, to, t)));
                yield return null;
            }

            apply(to);
        }

        private void StopRolls()
        {
            if (_staminaRoll != null) { StopCoroutine(_staminaRoll); _staminaRoll = null; }
            if (_ticketRoll != null) { StopCoroutine(_ticketRoll); _ticketRoll = null; }
            if (_coinRoll != null) { StopCoroutine(_coinRoll); _coinRoll = null; }
        }

        // ------------------------------------------------------------ 到账动画

        private void HandleGained(ResourceKind kind, int amount, RectTransform source)
        {
            UICurrencyPill pill = PillOf(kind);
            if (pill == null || pill.Icon == null) return;

            // 飞几张按增量走：+1 票只飞一张太单薄，最少 2 张、最多 12 张。
            int count = Mathf.Clamp(amount, 2, 12);

            UIRewardFly.Play(pill.Icon.sprite, source, pill.Rect, count, pill.Punch);
        }

        private UICurrencyPill PillOf(ResourceKind kind)
        {
            switch (kind)
            {
                case ResourceKind.Stamina: return staminaPill;
                case ResourceKind.Ticket: return ticketPill;
                case ResourceKind.Coin: return coinPill;
                default: return null;
            }
        }

        // 以下 public 方法即预制体里按钮的绑定目标（三个资源格子的点击在自己的预制体里绑）。
        public void OpenSettings()
        {
            UIManager.Instance.Open("SettingsWindow");
        }
    }
}
