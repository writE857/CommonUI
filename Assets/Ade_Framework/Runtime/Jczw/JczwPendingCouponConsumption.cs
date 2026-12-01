using System;
using System.Globalization;

namespace Ade_Framework.Jczw
{
    /// <summary>按账号和业务入口保存未确认的扣券请求，不保存 token。</summary>
    [Serializable]
    public sealed class JczwPendingCouponConsumption
    {
        public long project_id;
        public long user_id;
        public string platform;
        public string event_key;
        public string client_event_id;

        public bool IsValid => project_id > 0 && user_id > 0
            && (platform == "WECHAT" || platform == "DOUYIN")
            && !string.IsNullOrWhiteSpace(event_key) && event_key.Length <= 128
            && !string.IsNullOrWhiteSpace(client_event_id) && client_event_id.Length <= 64;

        public bool BelongsTo(JczwSession session)
        {
            return session != null && project_id == session.project_id && user_id == session.user_id
                && string.Equals(platform, session.platform, StringComparison.Ordinal);
        }

        public static JczwPendingCouponConsumption Create(JczwSession session, string eventKey)
        {
            return new JczwPendingCouponConsumption
            {
                project_id = session.project_id, user_id = session.user_id, platform = session.platform,
                event_key = eventKey, client_event_id = Guid.NewGuid().ToString("N")
            };
        }

        public static string BuildStorageKey(JczwSession session, string eventKey)
        {
            return "JCZW_PENDING_COUPON_CONSUME_"
                + session.project_id.ToString(CultureInfo.InvariantCulture) + "_" + session.platform + "_"
                + session.user_id.ToString(CultureInfo.InvariantCulture) + "_" + Uri.EscapeDataString(eventKey);
        }
    }
}
