using System;

namespace Ade_Framework.Jczw
{
    /// <summary>
    /// 一次小游戏事件的扣券请求。服务端固定消耗一张券。
    /// </summary>
    [Serializable]
    public sealed class JczwConsumeCouponRequest
    {
        public long project_id;
        public string platform;
        public long user_id;
        public string client_event_id;
    }

    /// <summary>
    /// 服务端确认的扣券结果与绝对余额。
    /// </summary>
    [Serializable]
    public sealed class JczwConsumeCouponData
    {
        public string status;
        public int coupon_balance_current = -1;
        public int coupon_balance = -1;
        public bool idempotent_replay;

        public bool IsConsumed
        {
            get { return string.Equals(status, "CONSUMED", StringComparison.Ordinal); }
        }

        public bool IsInsufficientBalance
        {
            get
            {
                return string.Equals(status, "INSUFFICIENT_COUPON_BALANCE", StringComparison.Ordinal);
            }
        }
    }

    [Serializable]
    public sealed class JczwConsumeCouponResponse
    {
        public int code = -1;
        public string message;
        public JczwConsumeCouponData data;
    }
}
