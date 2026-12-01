using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace CommonUI.Samples
{
    /// <summary>
    /// 顶栏窗口（Hud 层，常驻）：左边设置齿轮，右边体力 / 兑换票 / 金币三个资源格子。
    /// 每个格子都是「图标 + 数字 + 加号」，点格子或加号都打开对应的资源弹窗。
    /// 排版对齐 Rent_Pool 的 HudBar，按钮全部在预制体 Inspector 里绑定。
    ///
    /// 资源到账时这里负责三件事，业务方都不用额外调用：
    /// 1. 图标从来源节点爆开、飞进对应格子（<see cref="UIRewardFly"/>）；
    /// 2. 落点时格子鼓一下（<see cref="UIPunchScale"/>）；
    /// 3. 数字从旧值滚到新值（EaseOutCubic，0.35s）。
    /// </summary>
    public sealed class HudWindow : UIWindow
    {
        [SerializeField] private Text staminaLabel;
        [SerializeField] private Text ticketLabel;
        [SerializeField] private Text coinLabel;

        [Header("资源飞行动画的目标格子（生成器自动填）")]
        [SerializeField] private RectTransform staminaPill;
        [SerializeField] private RectTransform ticketPill;
        [SerializeField] private RectTransform coinPill;
        [SerializeField] private Image staminaIcon;
        [SerializeField] private Image ticketIcon;
        [SerializeField] private Image coinIcon;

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
            if (staminaLabel == null || ticketLabel == null || coinLabel == null) return;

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
            if (staminaLabel != null) staminaLabel.text = value + "/" + DemoState.MaxStamina;
        }

        private void ApplyTickets(int value)
        {
            _shownTickets = value;
            if (ticketLabel != null) ticketLabel.text = value.ToString();
        }

        private void ApplyCoins(int value)
        {
            _shownCoins = value;
            if (coinLabel != null) coinLabel.text = value.ToString();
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
            RectTransform target = PillOf(kind);
            Image icon = IconOf(kind);
            if (target == null || icon == null) return;

            // 飞几张按增量走：+1 票只飞一张太单薄，最少 2 张、最多 12 张。
            int count = Mathf.Clamp(amount, 2, 12);

            UIRewardFly.Play(icon.sprite, source, target, count, () => Punch(target));
        }

        private void Punch(RectTransform target)
        {
            if (target == null) return;

            UIPunchScale punch = target.GetComponent<UIPunchScale>();
            if (punch == null) punch = target.gameObject.AddComponent<UIPunchScale>();
            punch.Punch();
        }

        private RectTransform PillOf(ResourceKind kind)
        {
            switch (kind)
            {
                case ResourceKind.Stamina: return staminaPill;
                case ResourceKind.Ticket: return ticketPill;
                case ResourceKind.Coin: return coinPill;
                default: return null;
            }
        }

        private Image IconOf(ResourceKind kind)
        {
            switch (kind)
            {
                case ResourceKind.Stamina: return staminaIcon;
                case ResourceKind.Ticket: return ticketIcon;
                case ResourceKind.Coin: return coinIcon;
                default: return null;
            }
        }

        // 以下 public 方法即预制体里按钮的绑定目标。
        public void OpenSettings()
        {
            UIManager.Instance.Open("SettingsWindow");
        }

        public void OpenStamina()
        {
            UIManager.Instance.Open("ResourceDialogWindow", "stamina");
        }

        public void OpenTicket()
        {
            UIManager.Instance.Open("ResourceDialogWindow", "ticket");
        }

        public void OpenCoin()
        {
            UIManager.Instance.Open("ResourceDialogWindow", "coin");
        }
    }
}
