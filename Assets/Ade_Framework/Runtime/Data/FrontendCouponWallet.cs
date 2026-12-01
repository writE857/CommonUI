using System;
using System.Collections.Generic;

/// <summary>前端获得的兑换票；与平台确认余额分开存储，暂不做后端上报。</summary>
[Serializable]
public sealed class FrontendCouponWallet
{
    public int Balance;
    public List<FrontendCouponReceipt> Receipts = new List<FrontendCouponReceipt>();

    public void Normalize()
    {
        Balance = Math.Max(0, Balance);
        Receipts = Receipts ?? new List<FrontendCouponReceipt>();
    }

    /// <summary>有奖励编号时重复调用不重复发票；普通直接加票可以不传编号。</summary>
    public bool TryAdd(int amount, string rewardId = null)
    {
        Normalize();
        if (amount <= 0)
            return false;
        if (!string.IsNullOrEmpty(rewardId))
            foreach (FrontendCouponReceipt receipt in Receipts)
                if (receipt != null && string.Equals(receipt.Id, rewardId, StringComparison.Ordinal))
                    return receipt.Amount == amount;
        if ((long)Balance + amount > int.MaxValue)
            return false;
        Balance += amount;
        if (!string.IsNullOrEmpty(rewardId))
            Receipts.Add(new FrontendCouponReceipt { Id = rewardId, Amount = amount });
        return true;
    }

    public bool TryConsume(int amount)
    {
        Normalize();
        if (amount < 0 || Balance < amount)
            return false;
        Balance -= amount;
        return true;
    }

    public int DisplayBalance(int confirmedPlatformBalance)
    {
        return (int)Math.Min(int.MaxValue, (long)Math.Max(0, confirmedPlatformBalance) + Math.Max(0, Balance));
    }
}

[Serializable]
public sealed class FrontendCouponReceipt
{
    public string Id;
    public int Amount;
}
