using System;
using Ade_Framework.Jczw;
using UnityEngine;

namespace Ade_Framework
{
    public partial class AdeSDK
    {
        private FrontendCouponWallet frontendCouponWallet;
        private string frontendCouponWalletKey;
        private int lastPublishedDisplayedCouponBalance = -1;

        /// <summary>兑换票栏的显示余额变化，包括平台余额和前端新获得的票。</summary>
        public event Action<int> JczwDisplayedCouponBalanceChanged;

        public int JczwFrontendCouponBalance => GetFrontendCouponWallet().Balance;
        public int JczwDisplayedCouponBalance => GetFrontendCouponWallet().DisplayBalance(JczwCouponBalance);

        /// <summary>立即增加前端兑换票、保存并刷新显示。当前不调用后端接口。</summary>
        public bool AddFrontendCoupons(int amount, string rewardId = null)
        {
            FrontendCouponWallet wallet = GetFrontendCouponWallet();
            int previous = wallet.Balance;
            if (!wallet.TryAdd(amount, rewardId))
                return false;
            if (wallet.Balance != previous)
                SaveFrontendCouponWallet();
            PublishDisplayedCouponBalance();
            if (wallet.Balance > previous)
                CoinFlyHelper.PlayTickets(CoinFlyHelper.GetScreenPosition(null), wallet.Balance - previous);
            return true;
        }

        /// <summary>只扣除前端票，不修改平台确认的兑换票余额。</summary>
        public bool TryConsumeFrontendCoupons(int amount)
        {
            if (!GetFrontendCouponWallet().TryConsume(amount))
                return false;
            if (amount > 0)
                SaveFrontendCouponWallet();
            PublishDisplayedCouponBalance();
            return true;
        }

        public void SetFrontendCouponBalance(int amount)
        {
            FrontendCouponWallet wallet = GetFrontendCouponWallet();
            int balance = Math.Max(0, amount);
            if (wallet.Balance == balance)
                return;
            wallet.Balance = balance;
            SaveFrontendCouponWallet();
            PublishDisplayedCouponBalance();
        }

        private FrontendCouponWallet GetFrontendCouponWallet()
        {
            // 不在这里触发登录初始化，避免会话恢复 -> 余额通知 -> 初始化的递归。
            JczwClientConfig config = jczwClientConfig ?? JczwClientConfig.CreateForCurrentBuild();
            long userId = jczwSession == null ? 0L : jczwSession.user_id;
            string key = "FRONTEND_COUPONS_" + config.projectId + "_" + config.PlatformCode + "_" + userId;
            if (frontendCouponWallet != null && string.Equals(key, frontendCouponWalletKey, StringComparison.Ordinal))
                return frontendCouponWallet;
            string json = PlayerPrefsManager.GetString(key, string.Empty);
            FrontendCouponWallet loaded = null;
            try
            {
                if (!string.IsNullOrEmpty(json))
                    loaded = JsonUtility.FromJson<FrontendCouponWallet>(json);
            }
            catch (Exception)
            {
                Debug.LogWarning("[FrontendCoupons] 本地兑换票数据无法解析，保留原存储记录。");
            }
            frontendCouponWallet = loaded ?? new FrontendCouponWallet();
            frontendCouponWallet.Normalize();
            frontendCouponWalletKey = key;
            return frontendCouponWallet;
        }

        private void SaveFrontendCouponWallet()
        {
            // 仅写本地独立键，不混入平台会话余额或云存档的服务端钱包字段。
            PlayerPrefsManager.SetString(frontendCouponWalletKey, JsonUtility.ToJson(frontendCouponWallet));
        }

        private void PublishDisplayedCouponBalance()
        {
            int balance = JczwDisplayedCouponBalance;
            if (balance == lastPublishedDisplayedCouponBalance)
                return;
            lastPublishedDisplayedCouponBalance = balance;
            JczwDisplayedCouponBalanceChanged?.Invoke(balance);
        }
    }
}
