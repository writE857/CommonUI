using System;
using System.Collections;
using System.Globalization;

namespace Ade_Framework.Jczw
{
    /// <summary>
    /// 平台授权昵称的统一清洗规则。
    /// </summary>
    public static class JczwNickname
    {
        /// <summary>
        /// 后端允许的昵称最大 UTF-16 长度。
        /// </summary>
        public const int MaxLength = 100;

        /// <summary>
        /// 清理空白并在不拆分 Unicode 文本元素的前提下限制长度。
        /// </summary>
        public static string Normalize(string nickname)
        {
            if (string.IsNullOrWhiteSpace(nickname))
            {
                return string.Empty;
            }

            string normalized = nickname.Trim();
            if (normalized.Length <= MaxLength)
            {
                return normalized;
            }

            int[] textElementStarts = StringInfo.ParseCombiningCharacters(normalized);
            int safeLength = 0;
            for (int index = 0; index < textElementStarts.Length; index++)
            {
                int nextStart = index + 1 < textElementStarts.Length
                    ? textElementStarts[index + 1]
                    : normalized.Length;
                if (nextStart > MaxLength)
                {
                    break;
                }

                safeLength = nextStart;
            }

            return safeLength <= 0
                ? string.Empty
                : normalized.Substring(0, safeLength).TrimEnd();
        }
    }

    /// <summary>
    /// 客户端请求平台登录接口时提交的数据。
    /// </summary>
    [Serializable]
    public sealed class JczwPlatformLoginRequest
    {
        /// <summary>
        /// 平台标识，可选值为 <c>WECHAT</c> 或 <c>DOUYIN</c>。
        /// </summary>
        public string platform;

        /// <summary>
        /// 应用类型，Unity 小游戏固定为 <c>MINI_GAME</c>。
        /// </summary>
        public string app_type;

        /// <summary>
        /// JCZW 后端内部项目 ID。
        /// </summary>
        public long project_id;

        /// <summary>
        /// 当前客户端的整数构建版本号，用于服务端控制跳转小程序按钮展示。
        /// </summary>
        public int client_version_code;

        /// <summary>
        /// 平台 SDK 刚返回的一次性登录 code；禁止记录日志或保存到本地。
        /// </summary>
        public string code;

        /// <summary>
        /// 可选昵称；没有合规来源时保持空字符串。
        /// </summary>
        public string nickname;

        /// <summary>
        /// 抖音好友邀请 token；没有分享来源时保持空字符串。
        /// </summary>
        public string invite_token;
    }

    /// <summary>
    /// 平台登录响应中的好友邀请处理结果。
    /// </summary>
    [Serializable]
    public sealed class JczwInviteLoginData
    {
        /// <summary>
        /// 本次登录是否成功完成邀请归因。
        /// </summary>
        public bool accepted;

        /// <summary>
        /// 邀请处理状态，例如 <c>BOUND</c>、<c>NO_TOKEN</c> 或 <c>INVALID_TOKEN</c>。
        /// </summary>
        public string status;

        /// <summary>
        /// 当前被邀请人的唯一归因 ID。
        /// </summary>
        public string attribution_id;
    }

    /// <summary>
    /// 平台登录成功后返回的会话数据。
    /// </summary>
    [Serializable]
    public sealed class JczwPlatformLoginData
    {
        /// <summary>
        /// 服务端签发的 Bearer token；禁止写入日志。
        /// </summary>
        public string token;

        /// <summary>
        /// token 类型，当前固定为 <c>Bearer</c>。
        /// </summary>
        public string token_type;

        /// <summary>
        /// token 有效时长，单位为秒。
        /// </summary>
        public long expires_in;

        /// <summary>
        /// 用户所属平台标识。
        /// </summary>
        public string platform;

        /// <summary>
        /// 用户所属应用类型。
        /// </summary>
        public string app_type;

        /// <summary>
        /// 服务端内部用户 ID。
        /// </summary>
        public long user_id;

        /// <summary>
        /// 当前用户券余额。
        /// </summary>
        public int coupon_balance;

        /// <summary>
        /// 抖音账号绑定状态。微信响应为 <c>null</c> 时 JsonUtility 保持默认值 0，微信业务不得依赖此字段。
        /// </summary>
        public int union_bind_status;

        /// <summary>
        /// 是否为本项目首次登录的新用户。
        /// </summary>
        public bool is_new_user;

        /// <summary>
        /// 服务端是否允许展示跳转小程序按钮。
        /// </summary>
        public bool show_mini_program_button;

        /// <summary>
        /// 登录响应中是否明确包含跳转小程序按钮开关；仅由响应解析器设置。
        /// </summary>
        [NonSerialized]
        public bool has_show_mini_program_button;

        /// <summary>
        /// 只有服务端明确返回 <see langword="false"/> 时才隐藏按钮。
        /// </summary>
        public bool ShouldShowMiniProgramButton
        {
            get { return !has_show_mini_program_button || show_mini_program_button; }
        }

        /// <summary>
        /// 抖音好友邀请处理结果。
        /// </summary>
        public JczwInviteLoginData invite;
    }

    /// <summary>
    /// 平台登录接口响应体。
    /// </summary>
    [Serializable]
    public sealed class JczwPlatformLoginResponse
    {
        /// <summary>
        /// 服务端业务状态码，0 表示成功。
        /// </summary>
        public int code;

        /// <summary>
        /// 服务端返回的简短消息。
        /// </summary>
        public string message;

        /// <summary>
        /// 登录成功后的会话数据。
        /// </summary>
        public JczwPlatformLoginData data;
    }

    /// <summary>
    /// 平台登录响应新增字段的向后兼容解析。
    /// </summary>
    internal static class JczwPlatformLoginResponseCompatibility
    {
        /// <summary>
        /// 从完整响应中读取按钮开关，同时保留字段是否存在的信息。
        /// </summary>
        internal static void ApplyMiniProgramButtonSetting(
            JczwPlatformLoginData target,
            string responseBody)
        {
            if (target == null)
            {
                return;
            }

            target.has_show_mini_program_button = false;
            target.show_mini_program_button = false;
            if (string.IsNullOrWhiteSpace(responseBody))
            {
                return;
            }

            try
            {
                LitJson.JsonData root = LitJson.JsonMapper.ToObject(responseBody);
                LitJson.JsonData data;
                if (root == null
                    || !root.IsObject
                    || !TryGetJsonProperty(root, "data", out data))
                {
                    return;
                }

                LitJson.JsonData showButton;
                if (data == null
                    || !data.IsObject
                    || !TryGetJsonProperty(data, "show_mini_program_button", out showButton))
                {
                    return;
                }

                if (showButton == null || !showButton.IsBoolean)
                {
                    return;
                }

                target.has_show_mini_program_button = true;
                target.show_mini_program_button = (bool)showButton;
            }
            catch
            {
                // 完整响应仍由主解析器处理；兼容字段解析失败时按旧响应展示。
            }
        }

        private static bool TryGetJsonProperty(
            LitJson.JsonData source,
            string propertyName,
            out LitJson.JsonData value)
        {
            value = null;
            IDictionary dictionary = source as IDictionary;
            if (dictionary == null || !dictionary.Contains(propertyName))
            {
                return false;
            }

            value = source[propertyName];
            return true;
        }
    }

    /// <summary>
    /// 获取当前玩家永久邀请 token 的返回数据。
    /// </summary>
    [Serializable]
    public sealed class JczwInviteTokenData
    {
        /// <summary>
        /// 永久邀请 token；客户端不得拆解或记录。
        /// </summary>
        public string invite_token;

        /// <summary>
        /// 已完成 URL 编码、可直接放入抖音分享参数的 query。
        /// </summary>
        public string query;

        /// <summary>
        /// token 是否已经被撤销。
        /// </summary>
        public bool revoked;

        public bool IsValid
        {
            get { return revoked || (!string.IsNullOrWhiteSpace(invite_token)
                && invite_token.Length <= 2048 && !string.IsNullOrWhiteSpace(query)); }
        }
    }

    /// <summary>
    /// 获取当前玩家邀请成功数量的返回数据。
    /// </summary>
    [Serializable]
    public sealed class JczwInviteStatsData
    {
        public int successful_invite_count;

        public int SuccessfulInviteCount
        {
            get { return Math.Max(0, successful_invite_count); }
        }
    }

    /// <summary>
    /// 撤销当前玩家邀请 token 的返回数据。
    /// </summary>
    [Serializable]
    public sealed class JczwInviteTokenRevokeData
    {
        public bool revoked;
        public string revoked_at;
    }

    [Serializable]
    public sealed class JczwInviteTokenResponse
    {
        public int code;
        public string error_code;
        public string message;
        public JczwInviteTokenData data;
    }

    [Serializable]
    public sealed class JczwInviteStatsResponse
    {
        public int code;
        public string error_code;
        public string message;
        public JczwInviteStatsData data;
    }

    [Serializable]
    public sealed class JczwInviteTokenRevokeResponse
    {
        public int code;
        public string error_code;
        public string message;
        public JczwInviteTokenRevokeData data;
    }

    /// <summary>
    /// 当前用户身份校验接口返回的数据。
    /// </summary>
    [Serializable]
    public sealed class JczwUserMeData
    {
        /// <summary>
        /// 用户所属平台标识。
        /// </summary>
        public string platform;

        /// <summary>
        /// 用户所属应用类型。
        /// </summary>
        public string app_type;

        /// <summary>
        /// 服务端内部用户 ID。
        /// </summary>
        public long user_id;

        /// <summary>
        /// 当前用户券余额。
        /// </summary>
        public int coupon_balance;

        /// <summary>
        /// 抖音账号绑定状态；微信业务不得依赖此字段。
        /// </summary>
        public int union_bind_status;
    }

    /// <summary>
    /// 当前用户身份校验接口响应体。
    /// </summary>
    [Serializable]
    public sealed class JczwUserMeResponse
    {
        /// <summary>
        /// 服务端业务状态码，0 表示成功。
        /// </summary>
        public int code;

        /// <summary>
        /// 服务端返回的简短消息。
        /// </summary>
        public string message;

        /// <summary>
        /// 当前用户身份数据。
        /// </summary>
        public JczwUserMeData data;
    }

    /// <summary>
    /// 券余额查询接口返回的数据。
    /// </summary>
    [Serializable]
    public sealed class JczwCouponBalanceData
    {
        /// <summary>
        /// 用户所属平台标识。
        /// </summary>
        public string platform;

        /// <summary>
        /// 服务端内部用户 ID。
        /// </summary>
        public long user_id;

        /// <summary>
        /// 当前用户券余额。
        /// </summary>
        public int coupon_balance;
    }

    /// <summary>
    /// 券余额查询接口响应体。
    /// </summary>
    [Serializable]
    public sealed class JczwCouponBalanceResponse
    {
        /// <summary>
        /// 服务端业务状态码，0 表示成功。
        /// </summary>
        public int code;

        /// <summary>
        /// 服务端返回的简短消息。
        /// </summary>
        public string message;

        /// <summary>
        /// 当前用户券余额数据。
        /// </summary>
        public JczwCouponBalanceData data;
    }

    /// <summary>
    /// 项目用户云存档接口错误码。
    /// </summary>
    public static class JczwUserDataErrorCodes
    {
        public const string InvalidBaseRevision = "INVALID_BASE_REVISION";
        public const string InvalidSchemaVersion = "INVALID_SCHEMA_VERSION";
        public const string InvalidRequestId = "INVALID_REQUEST_ID";
        public const string InvalidUserData = "INVALID_USER_DATA";
        public const string RevisionConflict = "USER_DATA_REVISION_CONFLICT";
        public const string RequestIdConflict = "USER_DATA_REQUEST_ID_CONFLICT";
        public const string TooLarge = "USER_DATA_TOO_LARGE";
        public const string StorageUnavailable = "PROJECT_USER_DATA_STORAGE_UNAVAILABLE";
    }

    /// <summary>
    /// 当前项目、平台和用户对应的云存档快照。
    /// </summary>
    [Serializable]
    public sealed class JczwUserDataSnapshot
    {
        /// <summary>
        /// 服务端是否已经保存过该用户的云存档。
        /// </summary>
        public bool exists;

        /// <summary>
        /// 游戏客户端定义的数据结构版本。
        /// </summary>
        public int schema_version;

        /// <summary>
        /// 服务端并发控制版本。保存时必须原样作为 base_revision 提交。
        /// </summary>
        public string revision;

        /// <summary>
        /// 服务端计算的规范化 JSON SHA-256。
        /// </summary>
        public string content_hash;

        /// <summary>
        /// 完整云存档 JSON 对象的原始文本；不存在存档时为 <see langword="null"/>。
        /// </summary>
        public string data_json;

        /// <summary>
        /// 服务端最后更新时间；不存在存档时为空。
        /// </summary>
        public string updated_at;

        /// <summary>
        /// 判断响应是否满足云存档基础契约。
        /// </summary>
        public bool IsValid
        {
            get
            {
                if (!IsUnsignedDecimal(revision) || schema_version < 0)
                {
                    return false;
                }

                return exists
                    ? schema_version > 0 && !string.IsNullOrWhiteSpace(data_json)
                    : string.Equals(revision, "0", StringComparison.Ordinal)
                        && schema_version == 0
                        && string.IsNullOrEmpty(data_json);
            }
        }

        internal static bool IsUnsignedDecimal(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return false;
            }

            for (int i = 0; i < value.Length; i++)
            {
                if (value[i] < '0' || value[i] > '9')
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>
    /// 完整上传云存档后的服务端结果。
    /// </summary>
    [Serializable]
    public sealed class JczwUserDataSaveResult
    {
        public int schema_version;
        public string revision;
        public string content_hash;
        public int data_size;
        public string updated_at;

        /// <summary>
        /// 判断保存响应是否包含可供下一次保存使用的新版本。
        /// </summary>
        public bool IsValid
        {
            get
            {
                return schema_version > 0
                    && JczwUserDataSnapshot.IsUnsignedDecimal(revision)
                    && data_size >= 0;
            }
        }
    }

    /// <summary>
    /// 云存档版本冲突时返回的当前服务端版本。
    /// </summary>
    [Serializable]
    public sealed class JczwUserDataConflictData
    {
        public string current_revision;
    }

    /// <summary>
    /// 获取云存档接口响应体。
    /// </summary>
    [Serializable]
    public sealed class JczwUserDataGetResponse
    {
        public int code;
        public string error_code;
        public string message;
        public JczwUserDataSnapshot data;

        public string GetBusinessStatus()
        {
            return string.IsNullOrWhiteSpace(error_code) ? string.Empty : error_code;
        }
    }

    /// <summary>
    /// 完整上传云存档接口响应体。
    /// </summary>
    [Serializable]
    public sealed class JczwUserDataSaveResponse
    {
        public int code;
        public string error_code;
        public string message;
        public JczwUserDataSaveResult data;
        public JczwUserDataConflictData conflict_data;

        public string GetBusinessStatus()
        {
            return string.IsNullOrWhiteSpace(error_code) ? string.Empty : error_code;
        }

        public string GetCurrentRevision()
        {
            return conflict_data == null ? string.Empty : conflict_data.current_revision;
        }
    }

    /// <summary>
    /// 生成抖音小游戏绑定码时提交的数据。
    /// </summary>
    [Serializable]
    public sealed class JczwDouyinBindCodeRequest
    {
        /// <summary>
        /// 平台标识，固定为 <c>DOUYIN</c>。
        /// </summary>
        public string platform;

        /// <summary>
        /// JCZW 后端内部项目 ID。
        /// </summary>
        public long project_id;

        /// <summary>
        /// 当前登录会话对应的内部用户 ID。
        /// </summary>
        public long user_id;
    }

    /// <summary>
    /// 抖音小游戏商城链接接口返回的数据，包含未绑定和已绑定两种链接。
    /// </summary>
    [Serializable]
    public sealed class JczwDouyinBindCodeData
    {
        private const long MaximumBindCodeLifetimeSeconds = 660L;

        /// <summary>
        /// BIND 打开绑定页，SHOP 打开普通商城页。旧后端可能不返回该字段。
        /// </summary>
        public string link_type;

        /// <summary>
        /// 本次响应对应的账号绑定状态；缺失或无效时为 -1。
        /// </summary>
        public int union_bind_status = -1;

        [NonSerialized]
        public bool has_union_bind_status;

        /// <summary>
        /// 解析器确认 SHOP 的三个绑定字段均明确返回 JSON null。
        /// </summary>
        [NonSerialized]
        public bool has_null_bind_fields;

        /// <summary>
        /// 8 位绑定码，用于引导玩家到抖音小程序完成绑定；禁止写入长期日志或埋点。
        /// </summary>
        public string exchange_code;

        /// <summary>
        /// BIND 绑定码状态，未使用为 0；SHOP 的 null 或无效值保留为 -1。
        /// </summary>
        public int status = -1;

        /// <summary>
        /// BIND 绑定码的过期时间；SHOP 为 null。
        /// </summary>
        public string expire_at;

        /// <summary>
        /// 后端生成的完整 Link V2 HTTPS 地址，不得追加参数或输出到日志。
        /// </summary>
        public string url_link;

        /// <summary>
        /// 后端是否已核验 Link V2 地址。
        /// </summary>
        public bool url_link_verified;

        [NonSerialized]
        public bool has_url_link_verified;

        /// <summary>
        /// 当前 Link V2 是否可供前端拉起。
        /// </summary>
        public bool jump_available;

        [NonSerialized]
        public bool has_jump_available;

        /// <summary>
        /// Link V2 地址自身的到期时间；BIND 还受 <see cref="expire_at"/> 限制。
        /// </summary>
        public string url_link_expire_at;

        /// <summary>
        /// 解析服务端链接类型并校验与响应绑定状态的一致性。
        /// 未返回类型的旧响应只允许继续作为 BIND 校验，不能根据本地会话推测 SHOP。
        /// </summary>
        public bool TryGetLinkType(out string resolvedLinkType)
        {
            resolvedLinkType = null;
            if (string.Equals(link_type, "BIND", StringComparison.Ordinal))
            {
                if (union_bind_status != 0)
                {
                    return false;
                }

                resolvedLinkType = "BIND";
                return true;
            }

            if (string.Equals(link_type, "SHOP", StringComparison.Ordinal))
            {
                if (union_bind_status != 1)
                {
                    return false;
                }

                resolvedLinkType = "SHOP";
                return true;
            }

            if (!string.IsNullOrEmpty(link_type)
                || (union_bind_status != 0 && (has_union_bind_status || union_bind_status != -1)))
            {
                return false;
            }

            resolvedLinkType = "BIND";
            return true;
        }

        /// <summary>
        /// 尝试将服务端过期时间解析为 UTC 时间。
        /// </summary>
        /// <param name="expireAtUtc">解析成功时返回 UTC 过期时间。</param>
        /// <returns>字段存在且格式有效时返回 <see langword="true"/>。</returns>
        public bool TryGetExpireAtUtc(out DateTimeOffset expireAtUtc)
        {
            DateTimeOffset parsed;
            if (DateTimeOffset.TryParse(
                expire_at,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out parsed))
            {
                expireAtUtc = parsed;
                return true;
            }

            expireAtUtc = default(DateTimeOffset);
            return false;
        }

        /// <summary>
        /// 根据服务端过期时间计算剩余秒数。
        /// </summary>
        /// <param name="utcNow">用于计算的当前 UTC 时间。</param>
        /// <returns>向上取整后的剩余秒数；已过期或格式无效时返回 0。</returns>
        public long GetRemainingSeconds(DateTimeOffset utcNow)
        {
            DateTimeOffset expireAtUtc;
            if (!TryGetExpireAtUtc(out expireAtUtc))
            {
                return 0;
            }

            double seconds = (expireAtUtc - utcNow.ToUniversalTime()).TotalSeconds;
            return seconds <= 0d ? 0L : (long)Math.Ceiling(seconds);
        }

        /// <summary>
        /// 根据服务端链接到期时间计算剩余秒数。
        /// </summary>
        public long GetUrlLinkRemainingSeconds(DateTimeOffset utcNow)
        {
            DateTimeOffset linkExpireAtUtc;
            if (!DateTimeOffset.TryParse(
                url_link_expire_at,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out linkExpireAtUtc))
            {
                return 0L;
            }

            double seconds = (linkExpireAtUtc - utcNow.ToUniversalTime()).TotalSeconds;
            return seconds <= 0d ? 0L : (long)Math.Ceiling(seconds);
        }

        public long GetJumpLinkRemainingSeconds(DateTimeOffset utcNow)
        {
            string resolvedLinkType;
            if (!TryGetLinkType(out resolvedLinkType))
            {
                return 0L;
            }

            long linkRemaining = GetUrlLinkRemainingSeconds(utcNow);
            return resolvedLinkType == "SHOP"
                ? linkRemaining
                : Math.Min(GetRemainingSeconds(utcNow), linkRemaining);
        }

        public bool IsUrlLinkUsable(DateTimeOffset utcNow)
        {
            string resolvedLinkType;
            Uri url;
            if (!TryGetLinkType(out resolvedLinkType)
                || !url_link_verified || !jump_available
                || GetUrlLinkRemainingSeconds(utcNow) <= 0L
                || !Uri.TryCreate(url_link, UriKind.Absolute, out url)
                || !string.Equals(url.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
                || string.IsNullOrWhiteSpace(url.Host))
            {
                return false;
            }

            if (resolvedLinkType == "SHOP")
            {
                return has_null_bind_fields && exchange_code == null && status == -1 && expire_at == null;
            }

            long codeRemaining = GetRemainingSeconds(utcNow);
            return status == 0 && exchange_code != null && exchange_code.Length == 8
                && codeRemaining > 0L && codeRemaining <= MaximumBindCodeLifetimeSeconds;
        }
    }

    /// <summary>
    /// 抖音小游戏绑定码接口响应体。
    /// </summary>
    [Serializable]
    public sealed class JczwDouyinBindCodeResponse
    {
        /// <summary>
        /// 服务端业务状态码，0 表示成功。
        /// </summary>
        public int code;

        /// <summary>
        /// 服务端返回的简短消息。
        /// </summary>
        public string message;

        /// <summary>
        /// 绑定页或普通商城页的链接数据。
        /// </summary>
        public JczwDouyinBindCodeData data;
    }

    /// <summary>
    /// 健康检查接口响应体。
    /// </summary>
    [Serializable]
    public sealed class JczwHealthResponse
    {
        /// <summary>
        /// 健康状态文本，正常情况下为 <c>OK</c>。
        /// </summary>
        public string status;

        /// <summary>
        /// 兼容统一响应格式的业务状态码。
        /// </summary>
        public int code;

        /// <summary>
        /// 兼容统一响应格式的服务端消息。
        /// </summary>
        public string message;
    }

    /// <summary>
    /// 后端榜单对应的抖音参数。具体值由服务端配置返回。
    /// </summary>
    [Serializable]
    public sealed class JczwLeaderboardDouyinConfig
    {
        public string appId;
        public string zoneId;
        public int dataType;
        public string rankType;
        public string relationType;
    }

    /// <summary>
    /// 后端当前启用的排行榜配置。
    /// </summary>
    [Serializable]
    public sealed class JczwLeaderboardConfigData
    {
        public string board_code;
        public string name;
        public string description;
        public string period_type;
        public int config_version;
        public string timezone;
        public int history_limit;
        public string period_key;
        public string start_at;
        public string end_at;
        public string server_time;
        public JczwLeaderboardDouyinConfig douyin;
    }

    [Serializable]
    public sealed class JczwLeaderboardConfigsResponse
    {
        public int code;
        public string message;
        public JczwLeaderboardConfigData[] data;
    }

    /// <summary>
    /// 后端排行榜成绩上报请求。网络重试必须复用同一 report_id。
    /// </summary>
    [Serializable]
    public sealed class JczwLeaderboardReportRequest
    {
        public string report_id;
        public string period_key;
        public int config_version;
        public int score;
    }

    [Serializable]
    public sealed class JczwLeaderboardReportResponse
    {
        public int code;
        public string error_code;
        public string message;
    }

    /// <summary>
    /// 本地待上报的排行榜成绩。period_key、config_version、score 和 report_id
    /// 在重试期间必须保持不变，不能用新周期配置覆盖。
    /// </summary>
    [Serializable]
    public sealed class JczwLeaderboardPendingReport
    {
        public string report_id;
        public string board_code;
        public string period_key;
        public int config_version;
        public int score;
        public bool blocked;
        public string blocked_reason;
    }

    [Serializable]
    public sealed class JczwLeaderboardPendingReportQueue
    {
        public JczwLeaderboardPendingReport[] items;
    }

    /// <summary>
    /// 当前玩家上一期排行榜名次。
    /// </summary>
    [Serializable]
    public sealed class JczwLeaderboardPreviousMeData
    {
        public string board_code;
        public string period_key;
        public string start_at;
        public string end_at;
        public int rank;
    }

    [Serializable]
    public sealed class JczwLeaderboardPreviousMeResponse
    {
        public int code;
        public string message;
        public JczwLeaderboardPreviousMeData data;
    }

    /// <summary>
    /// 客户端本地保存的 JCZW 登录会话。
    /// </summary>
    [Serializable]
    public sealed class JczwSession
    {
        /// <summary>
        /// 服务端签发的 Bearer token；禁止写入日志。
        /// </summary>
        public string token;

        /// <summary>
        /// token 类型，当前固定为 <c>Bearer</c>。
        /// </summary>
        public string token_type;

        /// <summary>
        /// token 有效时长，单位为秒。
        /// </summary>
        public long expires_in;

        /// <summary>
        /// 客户端计算出的过期 Unix 时间戳，单位为秒。
        /// </summary>
        public long expires_at_unix_seconds;

        /// <summary>
        /// 当前 token 绑定的 JCZW 项目 ID；旧缓存缺少该字段时为 0 并自动失效。
        /// </summary>
        public long project_id;

        /// <summary>
        /// 用户所属平台标识。
        /// </summary>
        public string platform;

        /// <summary>
        /// 用户所属应用类型。
        /// </summary>
        public string app_type;

        /// <summary>
        /// 服务端内部用户 ID。
        /// </summary>
        public long user_id;

        /// <summary>
        /// 当前用户券余额。
        /// </summary>
        public int coupon_balance;

        /// <summary>
        /// 抖音账号绑定状态；微信业务不得依赖此字段。
        /// </summary>
        public int union_bind_status;

        /// <summary>
        /// 是否为本项目首次登录的新用户。
        /// </summary>
        public bool is_new_user;

        /// <summary>
        /// 最近一次平台登录是否明确返回了跳转小程序按钮开关。
        /// </summary>
        public bool has_show_mini_program_button;

        /// <summary>
        /// 最近一次平台登录返回的跳转小程序按钮开关值。
        /// </summary>
        public bool show_mini_program_button;

        /// <summary>
        /// 获取当前会话是否允许展示跳转小程序按钮；旧响应和旧缓存默认展示。
        /// </summary>
        public bool ShouldShowMiniProgramButton
        {
            get { return !has_show_mini_program_button || show_mini_program_button; }
        }

        /// <summary>
        /// 本次登录的好友邀请状态。
        /// </summary>
        public string invite_status;

        /// <summary>
        /// 本次登录返回的邀请归因 ID。
        /// </summary>
        public string invite_attribution_id;

        /// <summary>
        /// 获取当前会话是否包含必要身份字段且尚未过期。
        /// </summary>
        public bool IsUsable
        {
            get
            {
                return !string.IsNullOrEmpty(token)
                    && user_id > 0
                    && project_id > 0
                    && !string.IsNullOrEmpty(platform)
                    && string.Equals(app_type, JczwApiConstants.MiniGameAppType, StringComparison.Ordinal)
                    && GetUnixTimeSeconds() < expires_at_unix_seconds;
            }
        }

        /// <summary>
        /// 根据平台登录接口结果创建本地会话，并校验返回身份与请求配置一致。
        /// </summary>
        /// <param name="data">平台登录接口返回的会话数据。</param>
        /// <param name="config">发起登录时使用的客户端配置。</param>
        /// <returns>合法的本地会话；响应身份不匹配时返回 <see langword="null"/>。</returns>
        public static JczwSession FromLoginData(JczwPlatformLoginData data, JczwClientConfig config)
        {
            if (data == null
                || config == null
                || string.IsNullOrEmpty(data.token)
                || data.user_id <= 0
                || data.expires_in <= 0
                || !string.Equals(data.platform, config.PlatformCode, StringComparison.Ordinal)
                || !string.Equals(data.app_type, config.AppType, StringComparison.Ordinal))
            {
                return null;
            }

            return new JczwSession
            {
                token = data.token,
                token_type = string.IsNullOrEmpty(data.token_type) ? "Bearer" : data.token_type,
                expires_in = data.expires_in,
                expires_at_unix_seconds = GetUnixTimeSeconds() + data.expires_in,
                project_id = config.projectId,
                platform = data.platform,
                app_type = data.app_type,
                user_id = data.user_id,
                coupon_balance = data.coupon_balance,
                union_bind_status = data.union_bind_status,
                is_new_user = data.is_new_user,
                has_show_mini_program_button = data.has_show_mini_program_button,
                show_mini_program_button = data.show_mini_program_button,
                invite_status = data.invite == null ? string.Empty : data.invite.status,
                invite_attribution_id = data.invite == null ? string.Empty : data.invite.attribution_id
            };
        }

        /// <summary>
        /// 判断会话是否可用于指定客户端配置。
        /// </summary>
        /// <param name="config">当前客户端配置。</param>
        /// <returns>会话有效且平台、应用类型均匹配时返回 <see langword="true"/>。</returns>
        public bool IsUsableFor(JczwClientConfig config)
        {
            return config != null
                && IsUsable
                && project_id == config.projectId
                && string.Equals(platform, config.PlatformCode, StringComparison.Ordinal)
                && string.Equals(app_type, config.AppType, StringComparison.Ordinal);
        }

        /// <summary>
        /// 判断用户校验结果是否属于当前会话身份。
        /// </summary>
        /// <param name="data">用户校验接口返回的数据。</param>
        /// <returns>平台、应用类型和用户 ID 全部一致时返回 <see langword="true"/>。</returns>
        public bool MatchesIdentity(JczwUserMeData data)
        {
            return data != null
                && string.Equals(platform, data.platform, StringComparison.Ordinal)
                && string.Equals(app_type, data.app_type, StringComparison.Ordinal)
                && user_id == data.user_id;
        }

        /// <summary>
        /// 判断券余额结果是否属于当前会话身份。
        /// </summary>
        /// <param name="data">券余额接口返回的数据。</param>
        /// <returns>平台和用户 ID 均一致时返回 <see langword="true"/>。</returns>
        public bool MatchesIdentity(JczwCouponBalanceData data)
        {
            return data != null
                && string.Equals(platform, data.platform, StringComparison.Ordinal)
                && user_id == data.user_id;
        }

        /// <summary>
        /// 使用用户校验结果更新会话中的非敏感业务状态。
        /// </summary>
        /// <param name="data">身份已经核对一致的用户数据。</param>
        public void UpdateFromUserMe(JczwUserMeData data)
        {
            if (!MatchesIdentity(data))
            {
                return;
            }

            coupon_balance = data.coupon_balance;
            union_bind_status = data.union_bind_status;
        }

        /// <summary>
        /// 使用券余额接口结果更新会话余额。
        /// </summary>
        /// <param name="data">身份已经核对一致的券余额数据。</param>
        public void UpdateFromCouponBalance(JczwCouponBalanceData data)
        {
            if (MatchesIdentity(data))
            {
                coupon_balance = data.coupon_balance;
            }
        }

        /// <summary>
        /// 使用成就任务领取成功响应中的服务端绝对余额更新内存数据。
        /// </summary>
        /// <remarks>
        /// 该方法不会执行本地累加；调用后仍需请求券余额接口完成最终同步。
        /// </remarks>
        /// <param name="couponBalanceAfter">服务端返回的任务领取后绝对券余额。</param>
        public void UpdateCouponBalanceAfterAchievementTask(int couponBalanceAfter)
        {
            if (couponBalanceAfter >= 0)
            {
                coupon_balance = couponBalanceAfter;
            }
        }

        /// <summary>
        /// 获取当前 UTC Unix 时间戳，单位为秒。
        /// </summary>
        /// <returns>当前 UTC Unix 时间戳。</returns>
        private static long GetUnixTimeSeconds()
        {
            return DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        }
    }

    /// <summary>
    /// JCZW 接口调用失败时传递给业务层的错误信息。
    /// </summary>
    [Serializable]
    public sealed class JczwApiError
    {
        /// <summary>
        /// HTTP 状态码；客户端本地错误使用 0。
        /// </summary>
        public long httpStatusCode;

        /// <summary>
        /// 服务端业务状态码；没有响应体时使用 0。
        /// </summary>
        public int apiCode;

        /// <summary>
        /// 服务端返回的字符串业务状态，例如 <c>LIMIT_REACHED</c> 或 <c>NOT_FOUND</c>。
        /// </summary>
        public string businessStatus;

        /// <summary>
        /// 可展示或记录的简短错误消息，不包含 token 或平台 code。
        /// </summary>
        public string message;

        /// <summary>
        /// 是否为网络层错误。
        /// </summary>
        public bool isNetworkError;

        /// <summary>
        /// 是否需要清理会话并重新获取平台一次性 code。
        /// </summary>
        public bool requiresNewPlatformCode;

        /// <summary>
        /// 是否需要修正客户端或服务端配置后才能继续。
        /// </summary>
        public bool isBlocking;

        /// <summary>
        /// 云存档版本冲突时服务端返回的当前 revision；其他错误为空字符串。
        /// </summary>
        public string currentRevision;

        /// <summary>
        /// 扣券余额不足响应中服务端返回的当前余额；其他情况为 -1。
        /// </summary>
        public int couponBalance = -1;

        /// <summary>
        /// 创建客户端本地错误。
        /// </summary>
        /// <param name="message">简短错误消息。</param>
        /// <param name="isBlocking">是否属于配置类阻断错误。</param>
        /// <returns>客户端本地错误对象。</returns>
        public static JczwApiError FromClient(string message, bool isBlocking = false)
        {
            return new JczwApiError
            {
                httpStatusCode = 0,
                apiCode = 0,
                businessStatus = string.Empty,
                message = NormalizeMessage(message),
                isNetworkError = false,
                requiresNewPlatformCode = false,
                isBlocking = isBlocking,
                currentRevision = string.Empty
            };
        }

        /// <summary>
        /// 创建 HTTP 或网络请求错误。
        /// </summary>
        /// <param name="httpStatusCode">HTTP 状态码。</param>
        /// <param name="apiCode">服务端业务状态码。</param>
        /// <param name="message">服务端简短消息或网络错误消息。</param>
        /// <param name="isNetworkError">是否为网络层错误。</param>
        /// <param name="businessStatus">可选字符串业务状态。</param>
        /// <param name="currentRevision">云存档冲突时的服务端当前版本。</param>
        /// <returns>接口请求错误对象。</returns>
        public static JczwApiError FromRequest(
            long httpStatusCode,
            int apiCode,
            string message,
            bool isNetworkError,
            string businessStatus = "",
            string currentRevision = "")
        {
            return new JczwApiError
            {
                httpStatusCode = httpStatusCode,
                apiCode = apiCode,
                businessStatus = string.IsNullOrWhiteSpace(businessStatus)
                    ? string.Empty
                    : businessStatus,
                message = NormalizeMessage(message),
                isNetworkError = isNetworkError,
                requiresNewPlatformCode = httpStatusCode == 401,
                isBlocking = httpStatusCode == 400
                    || httpStatusCode == 403
                    || httpStatusCode == 404
                    || httpStatusCode == 409
                    || httpStatusCode == 413
                    || httpStatusCode == 503,
                currentRevision = string.IsNullOrWhiteSpace(currentRevision)
                    ? string.Empty
                    : currentRevision
            };
        }

        /// <summary>
        /// 生成不包含 token、平台 code 或响应正文的错误摘要。
        /// </summary>
        /// <returns>适合 UI 或受控日志展示的错误摘要。</returns>
        public override string ToString()
        {
            return string.Format(
                "HTTP:{0}, API:{1}, Status:{2}, Message:{3}",
                httpStatusCode,
                apiCode,
                businessStatus,
                message);
        }

        /// <summary>
        /// 规范化错误消息，避免空消息进入业务层。
        /// </summary>
        /// <param name="message">原始错误消息。</param>
        /// <returns>非空错误消息。</returns>
        private static string NormalizeMessage(string message)
        {
            return string.IsNullOrEmpty(message) ? "Request failed." : message;
        }
    }
}
