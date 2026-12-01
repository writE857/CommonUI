using System;
using UnityEngine;

namespace CommonUI.Samples
{
    /// <summary>三种资源，用来告诉顶栏「飞哪个图标、飞到哪个格子」。</summary>
    public enum ResourceKind
    {
        Stamina = 0,
        Ticket = 1,
        Coin = 2,
    }

    /// <summary>
    /// 示例用的轻量状态：体力 / 兑换票 / 金币。
    /// 真实项目里换成你自己的存档服务即可，窗口只依赖这几个读写口，不关心数据从哪来。
    /// </summary>
    public static class DemoState
    {
        public const int MaxStamina = 60;
        public const int StaminaCost = 10;
        public const int AdStamina = 30;
        public const int AdCoin = 50;
        public const int AdTicket = 1;

        /// <summary>转盘：每日总次数 / 其中前几次用金币 / 单次金币消耗。</summary>
        public const int WheelDailyLimit = 5;
        public const int WheelCoinSpins = 3;
        public const int WheelCoinCost = 100;

        public static event Action Changed;

        /// <summary>
        /// **真的加到了**资源时触发（体力满了加不上就不会触发），带实际增量与来源节点。
        /// 顶栏用它播「飞进格子」的动画：<c>source</c> 为空就退化从屏幕中心飞。
        /// </summary>
        public static event Action<ResourceKind, int, RectTransform> Gained;

        private static int _stamina = 30;
        private static int _tickets;
        private static int _coins;
        private static int _wheelSpins;

        public static int Stamina => _stamina;
        public static int Tickets => _tickets;
        public static int Coins => _coins;

        public static bool CanPlay => _stamina >= StaminaCost;

        /// <summary>体力是否已满（满了就不能再靠广告补）。</summary>
        public static bool StaminaFull => _stamina >= MaxStamina;

        public static void AddStamina(int amount, RectTransform source = null)
        {
            int before = _stamina;
            _stamina = Math.Min(MaxStamina, Math.Max(0, _stamina + amount));
            Notify();
            RaiseGained(ResourceKind.Stamina, _stamina - before, source);
        }

        public static void AddTickets(int amount, RectTransform source = null)
        {
            int before = _tickets;
            _tickets = Math.Max(0, _tickets + amount);
            Notify();
            RaiseGained(ResourceKind.Ticket, _tickets - before, source);
        }

        public static void AddCoins(int amount, RectTransform source = null)
        {
            int before = _coins;
            _coins = Math.Max(0, _coins + amount);
            Notify();
            RaiseGained(ResourceKind.Coin, _coins - before, source);
        }

        /// <summary>开一局扣体力；不够就不扣返回 false。</summary>
        public static bool ConsumeStamina()
        {
            if (!CanPlay) return false;
            _stamina -= StaminaCost;
            Notify();
            return true;
        }

        /// <summary>扣金币；不够返回 false。</summary>
        public static bool SpendCoins(int amount)
        {
            if (amount <= 0) return true;
            if (_coins < amount) return false;
            _coins -= amount;
            Notify();
            return true;
        }

        // ------------------------------------------------------------ 转盘

        public static int WheelSpinsToday => _wheelSpins;

        public static int WheelSpinsLeft => Math.Max(0, WheelDailyLimit - _wheelSpins);

        /// <summary>这一天还能用金币抽几次。</summary>
        public static int WheelCoinSpinsLeft => Math.Max(0, WheelCoinSpins - _wheelSpins);

        /// <summary>抽一次（先扣次数的边界判断由调用方做）。</summary>
        public static void ConsumeWheelSpin()
        {
            _wheelSpins++;
            Notify();
        }

        private static void Notify()
        {
            if (Changed != null) Changed();
        }

        private static void RaiseGained(ResourceKind kind, int delta, RectTransform source)
        {
            if (delta <= 0 || Gained == null) return;
            Gained(kind, delta, source);
        }
    }
}
