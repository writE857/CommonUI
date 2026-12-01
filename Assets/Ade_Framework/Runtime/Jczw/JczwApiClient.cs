using System;
using System.Collections;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using Ade_Framework.Configuration;

namespace Ade_Framework.Jczw
{
    /// <summary>
    /// JCZW 后端 HTTP 客户端。
    /// </summary>
    public sealed partial class JczwApiClient : SingleMono<JczwApiClient>
    {
        /// <summary>
        /// 当前请求超时时间，单位为秒。
        /// </summary>
        private int requestTimeoutSeconds = JczwApiConstants.DefaultRequestTimeoutSeconds;

        private void Awake()
        {
            requestTimeoutSeconds = AdeGameConfigManager.RequestTimeoutSeconds;
        }

        /// <summary>
        /// 获取或设置 UnityWebRequest 超时时间，单位为秒。
        /// </summary>
        public int RequestTimeoutSeconds
        {
            get { return requestTimeoutSeconds; }
            set { requestTimeoutSeconds = value <= 0 ? JczwApiConstants.DefaultRequestTimeoutSeconds : value; }
        }

        /// <summary>
        /// 调用服务端健康检查接口。
        /// </summary>
        /// <param name="config">当前客户端配置。</param>
        /// <param name="onSuccess">健康检查成功回调。</param>
        /// <param name="onFailure">健康检查失败回调。</param>
        /// <returns>Unity 协程枚举器。</returns>
        public IEnumerator HealthCheck(
            JczwClientConfig config,
            Action<JczwHealthResponse> onSuccess,
            Action<JczwApiError> onFailure)
        {
            if (!TryValidateConfig(config, onFailure))
            {
                yield break;
            }

            UnityWebRequest request = CreateGetRequest(BuildUrl(config, JczwApiConstants.HealthPath), null);
            yield return SendRequest<JczwHealthResponse>(
                request,
                response => response != null
                    && (string.Equals(response.status, "OK", StringComparison.OrdinalIgnoreCase) || response.code == 0),
                response => response == null ? null : response.message,
                response => response == null ? 0 : response.code,
                onSuccess,
                onFailure);
        }

        /// <summary>
        /// 获取当前项目、平台下已启用的排行榜配置。
        /// </summary>
        public IEnumerator GetLeaderboardConfigs(
            JczwClientConfig config,
            JczwSession session,
            Action<JczwLeaderboardConfigData[]> onSuccess,
            Action<JczwApiError> onFailure)
        {
            if (!TryValidateSession(config, session, onFailure))
            {
                yield break;
            }

            UnityWebRequest request = CreateGetRequest(
                BuildUrl(config, JczwApiConstants.LeaderboardConfigsPath),
                session);

            yield return SendRequest<JczwLeaderboardConfigsResponse>(
                request,
                response => response != null && response.code == 0,
                response => response == null ? null : response.message,
                response => response == null ? 0 : response.code,
                response => onSuccess?.Invoke(response.data ?? new JczwLeaderboardConfigData[0]),
                onFailure);
        }

        /// <summary>
        /// 上报当前周期排行榜成绩。成功响应为 HTTP 204，无响应正文。
        /// </summary>
        public IEnumerator ReportLeaderboardScore(
            JczwClientConfig config,
            JczwSession session,
            string boardCode,
            JczwLeaderboardReportRequest payload,
            Action onSuccess,
            Action<JczwApiError> onFailure)
        {
            if (!TryValidateSession(config, session, onFailure))
            {
                yield break;
            }

            if (string.IsNullOrEmpty(boardCode) || payload == null)
            {
                onFailure?.Invoke(JczwApiError.FromClient("Leaderboard report parameters are invalid."));
                yield break;
            }

            string path = string.Format(
                CultureInfo.InvariantCulture,
                JczwApiConstants.LeaderboardReportPathTemplate,
                Uri.EscapeDataString(boardCode));
            UnityWebRequest request = CreateJsonPostRequest(BuildUrl(config, path), payload, session);

            yield return SendRequest<JczwLeaderboardReportResponse>(
                request,
                response => response != null && response.code == 0,
                response => response == null ? null : response.message,
                response => response == null ? 0 : response.code,
                response => onSuccess?.Invoke(),
                onFailure,
                204L,
                response => response == null ? null : response.error_code);
        }

        /// <summary>
        /// 查询当前玩家上一期排行榜名次。data=null 是合法业务结果。
        /// </summary>
        public IEnumerator GetPreviousLeaderboardMe(
            JczwClientConfig config,
            JczwSession session,
            string boardCode,
            Action<JczwLeaderboardPreviousMeData> onSuccess,
            Action<JczwApiError> onFailure)
        {
            if (!TryValidateSession(config, session, onFailure))
            {
                yield break;
            }

            if (string.IsNullOrEmpty(boardCode))
            {
                onFailure?.Invoke(JczwApiError.FromClient("Leaderboard board code is empty."));
                yield break;
            }

            string path = string.Format(
                CultureInfo.InvariantCulture,
                JczwApiConstants.LeaderboardPreviousMePathTemplate,
                Uri.EscapeDataString(boardCode));
            UnityWebRequest request = CreateGetRequest(BuildUrl(config, path), session);

            yield return SendRequest<JczwLeaderboardPreviousMeResponse>(
                request,
                response => response != null && response.code == 0,
                response => response == null ? null : response.message,
                response => response == null ? 0 : response.code,
                response => onSuccess?.Invoke(response.data),
                onFailure);
        }

        /// <summary>
        /// 使用平台一次性 code 换取 JCZW Bearer 会话。
        /// </summary>
        /// <param name="config">当前客户端配置，决定平台、应用类型和项目 ID。</param>
        /// <param name="platformCode">平台 SDK 刚返回的一次性 code。</param>
        /// <param name="nickname">可选昵称；没有合规来源时传空字符串。</param>
        /// <param name="onSuccess">登录成功回调。</param>
        /// <param name="onFailure">登录失败回调。</param>
        /// <returns>Unity 协程枚举器。</returns>
        public IEnumerator PlatformLogin(
            JczwClientConfig config, string platformCode, string nickname,
            Action<JczwPlatformLoginData> onSuccess, Action<JczwApiError> onFailure)
        {
            return PlatformLogin(config, platformCode, nickname, string.Empty, onSuccess, onFailure);
        }

        public IEnumerator PlatformLogin(
            JczwClientConfig config,
            string platformCode,
            string nickname,
            string inviteToken,
            Action<JczwPlatformLoginData> onSuccess,
            Action<JczwApiError> onFailure)
        {
            if (!TryValidateConfig(config, onFailure))
            {
                yield break;
            }

            if (string.IsNullOrWhiteSpace(platformCode) || platformCode.Length > 512)
            {
                onFailure?.Invoke(JczwApiError.FromClient("Platform login code is empty or too long."));
                yield break;
            }

            if (!string.IsNullOrEmpty(inviteToken) && inviteToken.Length > 2048)
            {
                onFailure?.Invoke(JczwApiError.FromClient("Invite token is too long."));
                yield break;
            }

            if (!string.IsNullOrEmpty(inviteToken) && config.platform != JczwPlatform.Douyin)
            {
                onFailure?.Invoke(JczwApiError.FromClient(
                    "Invite token is only supported by Douyin mini games.",
                    true));
                yield break;
            }

            JczwPlatformLoginRequest payload = new JczwPlatformLoginRequest
            {
                platform = config.PlatformCode,
                app_type = config.AppType,
                project_id = config.projectId,
                client_version_code = config.clientVersionCode,
                code = platformCode,
                nickname = JczwNickname.Normalize(nickname),
                invite_token = string.IsNullOrEmpty(inviteToken) ? string.Empty : inviteToken
            };

            // 仅记录字段是否存在与长度，定位空昵称；不输出昵称、code 或任何 token。
            JczwLog.Info("Auth", "LOGIN_PAYLOAD platform=" + payload.platform
                + " nicknamePresent=" + (!string.IsNullOrEmpty(payload.nickname))
                + " nicknameLength=" + payload.nickname.Length
                + " invitePresent=" + (!string.IsNullOrEmpty(payload.invite_token)));

            UnityWebRequest request = CreateJsonPostRequest(
                BuildUrl(config, JczwApiConstants.PlatformLoginPath),
                payload,
                null);

            yield return SendRequest<JczwPlatformLoginResponse>(
                request,
                response => response != null && response.code == 0 && response.data != null,
                response => response == null ? null : response.message,
                response => response == null ? 0 : response.code,
                response => onSuccess?.Invoke(response.data),
                onFailure,
                0L,
                null,
                ParsePlatformLoginResponse);
        }

        /// <summary>
        /// 调用登录后当前用户身份校验接口。
        /// </summary>
        /// <param name="config">当前客户端配置。</param>
        /// <param name="session">当前登录会话。</param>
        /// <param name="onSuccess">身份校验成功回调。</param>
        /// <param name="onFailure">身份校验失败回调。</param>
        /// <returns>Unity 协程枚举器。</returns>
        public IEnumerator GetUserMe(
            JczwClientConfig config,
            JczwSession session,
            Action<JczwUserMeData> onSuccess,
            Action<JczwApiError> onFailure)
        {
            if (!TryValidateSession(config, session, onFailure))
            {
                yield break;
            }

            string url = BuildUrl(config, JczwApiConstants.UserMePath) + BuildUserQuery(session);
            UnityWebRequest request = CreateGetRequest(url, session);

            yield return SendRequest<JczwUserMeResponse>(
                request,
                response => response != null && response.code == 0 && response.data != null,
                response => response == null ? null : response.message,
                response => response == null ? 0 : response.code,
                response => onSuccess?.Invoke(response.data),
                onFailure);
        }

        /// <summary>
        /// 查询当前用户券余额。
        /// </summary>
        /// <param name="config">当前客户端配置。</param>
        /// <param name="session">当前登录会话。</param>
        /// <param name="onSuccess">券余额查询成功回调。</param>
        /// <param name="onFailure">券余额查询失败回调。</param>
        /// <returns>Unity 协程枚举器。</returns>
        public IEnumerator GetCouponBalance(
            JczwClientConfig config,
            JczwSession session,
            Action<JczwCouponBalanceData> onSuccess,
            Action<JczwApiError> onFailure)
        {
            if (!TryValidateSession(config, session, onFailure))
            {
                yield break;
            }

            string url = BuildUrl(config, JczwApiConstants.CouponBalancePath) + BuildUserQuery(session);
            UnityWebRequest request = CreateGetRequest(url, session);

            yield return SendRequest<JczwCouponBalanceResponse>(
                request,
                response => response != null && response.code == 0 && response.data != null,
                response => response == null ? null : response.message,
                response => response == null ? 0 : response.code,
                response => onSuccess?.Invoke(response.data),
                onFailure);
        }

        /// <summary>
        /// 获取当前项目、平台和用户对应的完整云存档。
        /// </summary>
        public IEnumerator GetUserData(
            JczwClientConfig config,
            JczwSession session,
            Action<JczwUserDataSnapshot> onSuccess,
            Action<JczwApiError> onFailure)
        {
            if (!TryValidateSession(config, session, onFailure))
            {
                yield break;
            }

            UnityWebRequest request = CreateGetRequest(
                BuildUrl(config, JczwApiConstants.UserDataPath),
                session);

            yield return SendRequest<JczwUserDataGetResponse>(
                request,
                response => response != null
                    && response.code == 0
                    && response.data != null
                    && response.data.IsValid,
                response => response == null ? null : response.message,
                response => response == null ? 0 : response.code,
                response => onSuccess?.Invoke(response.data),
                onFailure,
                200L,
                response => response == null ? string.Empty : response.GetBusinessStatus(),
                TryParseUserDataGetResponse);
        }

        /// <summary>
        /// 使用乐观并发版本完整替换当前用户的云存档。
        /// </summary>
        /// <remarks>
        /// 网络结果未知时，调用方必须使用完全相同的参数重试，尤其不能替换 requestId。
        /// </remarks>
        public IEnumerator PutUserData(
            JczwClientConfig config,
            JczwSession session,
            string baseRevision,
            int schemaVersion,
            string requestId,
            string dataJson,
            Action<JczwUserDataSaveResult> onSuccess,
            Action<JczwApiError> onFailure)
        {
            if (!TryValidateSession(config, session, onFailure))
            {
                yield break;
            }

            string requestJson;
            string validationError;
            if (!TryBuildUserDataSaveJson(
                baseRevision,
                schemaVersion,
                requestId,
                dataJson,
                out requestJson,
                out validationError))
            {
                onFailure?.Invoke(JczwApiError.FromClient(validationError, true));
                yield break;
            }

            UnityWebRequest request = CreateJsonRequest(
                BuildUrl(config, JczwApiConstants.UserDataPath),
                UnityWebRequest.kHttpVerbPUT,
                requestJson,
                session);

            yield return SendRequest<JczwUserDataSaveResponse>(
                request,
                response => response != null
                    && response.code == 0
                    && response.data != null
                    && response.data.IsValid,
                response => response == null ? null : response.message,
                response => response == null ? 0 : response.code,
                response => onSuccess?.Invoke(response.data),
                onFailure,
                200L,
                response => response == null ? string.Empty : response.GetBusinessStatus(),
                TryParseUserDataSaveResponse,
                response => response == null ? string.Empty : response.GetCurrentRevision());
        }

        /// <summary>
        /// 获取当前用户当前周期的全部成就与任务事件。
        /// </summary>
        public IEnumerator GetAchievementEvents(
            JczwClientConfig config,
            JczwSession session,
            Action<JczwAchievementEventsData> onSuccess,
            Action<JczwApiError> onFailure)
        {
            if (!TryValidateSession(config, session, onFailure))
            {
                yield break;
            }

            string url = BuildUrl(config, JczwApiConstants.AchievementEventsQueryPath)
                + BuildAchievementEventsQuery(config, session);
            UnityWebRequest request = CreateGetRequest(url, session);

            yield return SendRequest<JczwAchievementEventsResponse>(
                request,
                response => response != null && response.code == 0 && response.data != null,
                response => response == null ? null : response.message,
                response => response == null ? 0 : response.code,
                response => onSuccess?.Invoke(response.data),
                onFailure,
                200L);
        }

        /// <summary>
        /// 提交一次成就任务领取请求；网络重试必须复用同一 client_event_id。
        /// </summary>
        public IEnumerator ClaimAchievementTask(
            JczwClientConfig config,
            JczwSession session,
            int taskId,
            string clientEventId,
            Action<JczwAchievementClaimResult> onSuccess,
            Action<JczwApiError> onFailure)
        {
            if (!TryValidateSession(config, session, onFailure))
            {
                yield break;
            }

            if (taskId <= 0 || string.IsNullOrEmpty(clientEventId) || clientEventId.Length > 64)
            {
                onFailure?.Invoke(JczwApiError.FromClient(
                    "TaskID or client_event_id is invalid.",
                    true));
                yield break;
            }

            JczwAchievementClaimRequest payload = new JczwAchievementClaimRequest
            {
                project_id = config.projectId,
                platform = config.PlatformCode,
                user_id = session.user_id,
                TaskID = taskId,
                client_event_id = clientEventId
            };
            UnityWebRequest request = CreateJsonPostRequest(
                BuildUrl(config, JczwApiConstants.AchievementEventsClaimPath),
                payload,
                session);

            yield return SendRequest<JczwAchievementClaimResponse>(
                request,
                response => response != null
                    && response.code == 0
                    && response.data != null
                    && response.data.IsValid(clientEventId, taskId),
                response => response == null ? null : response.message,
                response => response == null ? 0 : response.code,
                response => onSuccess?.Invoke(response.data),
                onFailure,
                200L,
                response => response == null ? string.Empty : response.GetBusinessStatus());
        }

        /// <summary>
        /// 生成抖音小游戏绑定码。
        /// </summary>
        /// <param name="config">必须为抖音平台的客户端配置。</param>
        /// <param name="session">当前抖音登录会话。</param>
        /// <param name="onSuccess">绑定码生成成功回调。</param>
        /// <param name="onFailure">绑定码生成失败回调。</param>
        /// <returns>Unity 协程枚举器。</returns>
        public IEnumerator CreateDouyinBindCode(
            JczwClientConfig config,
            JczwSession session,
            Action<JczwDouyinBindCodeData> onSuccess,
            Action<JczwApiError> onFailure)
        {
            if (config == null || config.platform != JczwPlatform.Douyin)
            {
                onFailure?.Invoke(JczwApiError.FromClient(
                    "Douyin bind-code API requires a Douyin client config.",
                    true));
                yield break;
            }

            if (!TryValidateSession(config, session, onFailure))
            {
                yield break;
            }

            JczwDouyinBindCodeRequest payload = new JczwDouyinBindCodeRequest
            {
                platform = config.PlatformCode,
                project_id = config.projectId,
                user_id = session.user_id
            };

            UnityWebRequest request = CreateJsonPostRequest(
                BuildUrl(config, JczwApiConstants.DouyinBindCodePath),
                payload,
                session);

            yield return SendRequest<JczwDouyinBindCodeResponse>(
                request,
                response => response != null && response.code == 0 && response.data != null,
                response => response == null ? null : response.message,
                response => response == null ? 0 : response.code,
                response => onSuccess?.Invoke(response.data),
                onFailure,
                200L,
                null,
                ParseDouyinBindCodeResponse);
        }

        /// <summary>
        /// Parses and validates the Link V2 fields without changing the bind-code request contract.
        /// </summary>
        private static JczwDouyinBindCodeResponse ParseDouyinBindCodeResponse(string body)
        {
            LitJson.JsonData root = TryParseJsonObject(body);
            if (root == null)
            {
                return null;
            }

            LitJson.JsonData apiCode;
            if (!TryGetJsonProperty(root, "code", out apiCode) || apiCode == null || !apiCode.IsInt)
            {
                return null;
            }

            var response = new JczwDouyinBindCodeResponse
            {
                code = GetJsonInt(root, "code"),
                message = GetJsonString(root, "message")
            };

            LitJson.JsonData data;
            if (!TryGetJsonProperty(root, "data", out data) || data == null || !data.IsObject)
            {
                return response;
            }

            LitJson.JsonData linkType;
            if (TryGetJsonProperty(data, "link_type", out linkType)
                && linkType != null && !linkType.IsString)
            {
                return response;
            }

            LitJson.JsonData status;
            LitJson.JsonData unionBindStatus;
            bool hasUnionBindStatus = TryGetJsonProperty(data, "union_bind_status", out unionBindStatus);
            response.data = new JczwDouyinBindCodeData
            {
                link_type = GetDouyinLinkString(data, "link_type"),
                union_bind_status = hasUnionBindStatus && unionBindStatus != null && unionBindStatus.IsInt
                    ? (int)unionBindStatus
                    : -1,
                has_union_bind_status = hasUnionBindStatus,
                has_null_bind_fields = IsJsonNullProperty(data, "exchange_code")
                    && IsJsonNullProperty(data, "status") && IsJsonNullProperty(data, "expire_at"),
                exchange_code = GetDouyinLinkString(data, "exchange_code"),
                status = TryGetJsonProperty(data, "status", out status) && status != null && status.IsInt
                    ? (int)status
                    : -1,
                expire_at = GetDouyinLinkString(data, "expire_at"),
                url_link = GetDouyinLinkString(data, "url_link"),
                url_link_verified = GetDouyinLinkBool(data, "url_link_verified"),
                jump_available = GetDouyinLinkBool(data, "jump_available"),
                url_link_expire_at = GetDouyinLinkString(data, "url_link_expire_at")
            };

            LitJson.JsonData flag;
            response.data.has_url_link_verified = TryGetJsonProperty(data, "url_link_verified", out flag);
            response.data.has_jump_available = TryGetJsonProperty(data, "jump_available", out flag);
            return response;
        }

        private static string GetDouyinLinkString(LitJson.JsonData data, string propertyName)
        {
            LitJson.JsonData value;
            return TryGetJsonProperty(data, propertyName, out value) && value != null && value.IsString
                ? (string)value
                : null;
        }

        private static bool GetDouyinLinkBool(LitJson.JsonData data, string propertyName)
        {
            LitJson.JsonData value;
            return TryGetJsonProperty(data, propertyName, out value) && value != null && value.IsBoolean
                && (bool)value;
        }

        private static bool IsJsonNullProperty(LitJson.JsonData data, string propertyName)
        {
            LitJson.JsonData value;
            return TryGetJsonProperty(data, propertyName, out value) && value == null;
        }

        /// <summary>
        /// 获取当前抖音玩家的永久好友邀请 token。
        /// </summary>
        public IEnumerator GetInviteToken(
            JczwClientConfig config,
            JczwSession session,
            Action<JczwInviteTokenData> onSuccess,
            Action<JczwApiError> onFailure)
        {
            if (config == null || config.platform != JczwPlatform.Douyin)
            {
                onFailure?.Invoke(JczwApiError.FromClient(
                    "Invite token API requires a Douyin client config.",
                    true));
                yield break;
            }

            if (!TryValidateSession(config, session, onFailure))
            {
                yield break;
            }

            UnityWebRequest request = CreateGetRequest(
                BuildUrl(config, JczwApiConstants.InviteTokenPath),
                session);

            yield return SendRequest<JczwInviteTokenResponse>(
                request,
                response => response != null
                    && response.code == 0
                    && response.data != null
                    && response.data.IsValid,
                response => response == null ? null : response.message,
                response => response == null ? 0 : response.code,
                response => onSuccess?.Invoke(response.data),
                onFailure,
                200L,
                response => response.error_code);
        }

        /// <summary>
        /// 获取当前抖音玩家成功邀请的去重数量。
        /// </summary>
        public IEnumerator GetInviteStats(
            JczwClientConfig config,
            JczwSession session,
            Action<JczwInviteStatsData> onSuccess,
            Action<JczwApiError> onFailure)
        {
            if (config == null || config.platform != JczwPlatform.Douyin)
            {
                onFailure?.Invoke(JczwApiError.FromClient(
                    "Invite stats API requires a Douyin client config.",
                    true));
                yield break;
            }

            if (!TryValidateSession(config, session, onFailure))
            {
                yield break;
            }

            UnityWebRequest request = CreateGetRequest(
                BuildUrl(config, JczwApiConstants.InviteStatsPath),
                session);

            yield return SendRequest<JczwInviteStatsResponse>(
                request,
                response => response != null
                    && response.code == 0
                    && response.data != null && response.data.successful_invite_count >= 0,
                response => response == null ? null : response.message,
                response => response == null ? 0 : response.code,
                response => onSuccess?.Invoke(response.data),
                onFailure,
                200L,
                response => response.error_code,
                ParseInviteStatsResponse);
        }

        private static JczwInviteStatsResponse ParseInviteStatsResponse(string body)
        {
            var root = TryParseJsonObject(body);
            if (root == null)
                return null;
            var response = new JczwInviteStatsResponse
            {
                code = GetJsonInt(root, "code"),
                error_code = GetJsonString(root, "error_code"),
                message = GetJsonString(root, "message")
            };
            LitJson.JsonData data, count, code;
            if (TryGetJsonProperty(root, "code", out code) && code != null && code.IsInt
                && TryGetJsonProperty(root, "data", out data) && data != null && data.IsObject
                && TryGetJsonProperty(data, "successful_invite_count", out count) && count != null && count.IsInt)
                response.data = new JczwInviteStatsData { successful_invite_count = (int)count };
            return response;
        }

        /// <summary>
        /// 撤销当前抖音玩家的永久好友邀请 token。
        /// </summary>
        public IEnumerator RevokeInviteToken(
            JczwClientConfig config,
            JczwSession session,
            Action<JczwInviteTokenRevokeData> onSuccess,
            Action<JczwApiError> onFailure)
        {
            if (config == null || config.platform != JczwPlatform.Douyin)
            {
                onFailure?.Invoke(JczwApiError.FromClient(
                    "Invite token revoke API requires a Douyin client config.",
                    true));
                yield break;
            }

            if (!TryValidateSession(config, session, onFailure))
            {
                yield break;
            }

            UnityWebRequest request = CreateJsonRequest(
                BuildUrl(config, JczwApiConstants.InviteTokenRevokePath),
                UnityWebRequest.kHttpVerbPOST,
                "{}",
                session);

            yield return SendRequest<JczwInviteTokenRevokeResponse>(
                request,
                response => response != null
                    && response.code == 0
                    && response.data != null && response.data.revoked,
                response => response == null ? null : response.message,
                response => response == null ? 0 : response.code,
                response => onSuccess?.Invoke(response.data),
                onFailure,
                200L,
                response => response.error_code);
        }

        /// <summary>
        /// 创建 JSON POST 请求。
        /// </summary>
        /// <typeparam name="TPayload">请求体类型。</typeparam>
        /// <param name="url">完整请求地址。</param>
        /// <param name="payload">请求体对象。</param>
        /// <param name="session">可选登录会话；存在时附加 Authorization 请求头。</param>
        /// <returns>已配置请求头和请求体的 UnityWebRequest。</returns>
        private static UnityWebRequest CreateJsonPostRequest<TPayload>(
            string url,
            TPayload payload,
            JczwSession session)
        {
            string json = JsonUtility.ToJson(payload);
            return CreateJsonRequest(url, UnityWebRequest.kHttpVerbPOST, json, session);
        }

        /// <summary>
        /// 创建使用原始 JSON 对象文本的请求。
        /// </summary>
        private static UnityWebRequest CreateJsonRequest(
            string url,
            string method,
            string json,
            JczwSession session)
        {
            byte[] body = Encoding.UTF8.GetBytes(json);
            UnityWebRequest request = new UnityWebRequest(url, method);
            request.uploadHandler = new UploadHandlerRaw(body);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            request.SetRequestHeader("Accept", "application/json");
            ApplyAuthorizationHeader(request, session);
            return request;
        }

        /// <summary>
        /// 创建 GET 请求。
        /// </summary>
        /// <param name="url">完整请求地址。</param>
        /// <param name="session">可选登录会话；存在时附加 Authorization 请求头。</param>
        /// <returns>已配置请求头的 UnityWebRequest。</returns>
        private static UnityWebRequest CreateGetRequest(string url, JczwSession session)
        {
            UnityWebRequest request = UnityWebRequest.Get(url);
            request.SetRequestHeader("Accept", "application/json");
            ApplyAuthorizationHeader(request, session);
            return request;
        }

        /// <summary>
        /// 发送请求并解析统一 JSON 响应。
        /// </summary>
        /// <typeparam name="TResponse">响应体类型。</typeparam>
        /// <param name="request">待发送请求。</param>
        /// <param name="isSuccess">判断响应是否业务成功的函数。</param>
        /// <param name="getMessage">从响应中读取消息的函数。</param>
        /// <param name="getApiCode">从响应中读取业务状态码的函数。</param>
        /// <param name="onSuccess">成功回调。</param>
        /// <param name="onFailure">失败回调。</param>
        /// <param name="expectedHttpStatusCode">要求的 HTTP 状态码；0 表示接受 Unity 判定成功的任意 2xx 状态码。</param>
        /// <param name="getBusinessStatus">可选字符串业务状态读取函数。</param>
        /// <param name="parseResponse">可选响应解析器；为空时使用 JsonUtility。</param>
        /// <param name="getCurrentRevision">可选云存档冲突版本读取函数。</param>
        /// <returns>Unity 协程枚举器。</returns>
        private IEnumerator SendRequest<TResponse>(
            UnityWebRequest request,
            Func<TResponse, bool> isSuccess,
            Func<TResponse, string> getMessage,
            Func<TResponse, int> getApiCode,
            Action<TResponse> onSuccess,
            Action<JczwApiError> onFailure,
            long expectedHttpStatusCode = 0L,
            Func<TResponse, string> getBusinessStatus = null,
            Func<string, TResponse> parseResponse = null,
            Func<TResponse, string> getCurrentRevision = null)
            where TResponse : class
        {
            using (request)
            {
                string requestName = BuildSafeRequestName(request);
                float startedAt = Time.realtimeSinceStartup;
                JczwLog.Info("HTTP", "START " + requestName);

                request.timeout = requestTimeoutSeconds;
                yield return request.SendWebRequest();

                string body = request.downloadHandler == null ? string.Empty : request.downloadHandler.text;
                TResponse response = parseResponse == null
                    ? TryParseResponse<TResponse>(body)
                    : TryParseResponse(body, parseResponse);
                bool networkError = IsNetworkError(request);
                string businessStatus = response == null || getBusinessStatus == null
                    ? string.Empty
                    : getBusinessStatus(response);
                string currentRevision = response == null || getCurrentRevision == null
                    ? string.Empty
                    : getCurrentRevision(response);

                if (request.result != UnityWebRequest.Result.Success)
                {
                    int apiCode = response == null ? 0 : getApiCode(response);
                    JczwLog.Warning("HTTP", string.Format(
                        CultureInfo.InvariantCulture,
                        "FAIL {0} http={1} api={2} status={3} network={4} durationMs={5}",
                        requestName,
                        request.responseCode,
                        apiCode,
                        businessStatus,
                        networkError,
                        GetElapsedMilliseconds(startedAt)));

                    onFailure?.Invoke(JczwApiError.FromRequest(
                        request.responseCode,
                        apiCode,
                        response == null ? request.error : getMessage(response),
                        networkError,
                        businessStatus,
                        currentRevision));
                    yield break;
                }

                // The report endpoint intentionally returns 204 with no JSON body.
                if (expectedHttpStatusCode == 204L && request.responseCode == 204L)
                {
                    onSuccess?.Invoke(null);
                    yield break;
                }

                if (response == null)
                {
                    JczwLog.Warning("HTTP", string.Format(
                        CultureInfo.InvariantCulture,
                        "PARSE_FAIL {0} http={1} durationMs={2}",
                        requestName,
                        request.responseCode,
                        GetElapsedMilliseconds(startedAt)));

                    onFailure?.Invoke(JczwApiError.FromRequest(
                        request.responseCode,
                        0,
                        "Response parse failed.",
                        false,
                        string.Empty,
                        string.Empty));
                    yield break;
                }

                if (expectedHttpStatusCode > 0L && request.responseCode != expectedHttpStatusCode)
                {
                    int apiCode = getApiCode(response);
                    JczwLog.Warning("HTTP", string.Format(
                        CultureInfo.InvariantCulture,
                        "STATUS_MISMATCH {0} http={1} expectedHttp={2} api={3} status={4} durationMs={5}",
                        requestName,
                        request.responseCode,
                        expectedHttpStatusCode,
                        apiCode,
                        businessStatus,
                        GetElapsedMilliseconds(startedAt)));

                    onFailure?.Invoke(JczwApiError.FromRequest(
                        request.responseCode,
                        apiCode,
                        "Unexpected HTTP status code.",
                        false,
                        businessStatus,
                        currentRevision));
                    yield break;
                }

                if (!isSuccess(response))
                {
                    int apiCode = getApiCode(response);
                    JczwLog.Warning("HTTP", string.Format(
                        CultureInfo.InvariantCulture,
                        "BUSINESS_FAIL {0} http={1} api={2} status={3} durationMs={4}",
                        requestName,
                        request.responseCode,
                        apiCode,
                        businessStatus,
                        GetElapsedMilliseconds(startedAt)));

                    onFailure?.Invoke(JczwApiError.FromRequest(
                        request.responseCode,
                        apiCode,
                        getMessage(response),
                        false,
                        businessStatus,
                        currentRevision));
                    yield break;
                }

                JczwLog.Info("HTTP", string.Format(
                    CultureInfo.InvariantCulture,
                    "SUCCESS {0} http={1} api={2} durationMs={3}",
                    requestName,
                    request.responseCode,
                    getApiCode(response),
                    GetElapsedMilliseconds(startedAt)));
                onSuccess?.Invoke(response);
            }
        }

        /// <summary>
        /// 构建不包含查询参数、请求体和鉴权信息的安全请求名称。
        /// </summary>
        /// <param name="request">待记录的请求。</param>
        /// <returns>HTTP 方法和接口路径。</returns>
        private static string BuildSafeRequestName(UnityWebRequest request)
        {
            Uri uri;
            string path = Uri.TryCreate(request.url, UriKind.Absolute, out uri)
                ? uri.AbsolutePath
                : "unknown-path";

            return request.method + " " + path;
        }

        /// <summary>
        /// 计算请求耗时，单位为毫秒。
        /// </summary>
        /// <param name="startedAt">请求开始时的 realtimeSinceStartup。</param>
        /// <returns>不小于 0 的请求耗时毫秒数。</returns>
        private static int GetElapsedMilliseconds(float startedAt)
        {
            return Mathf.Max(0, Mathf.RoundToInt((Time.realtimeSinceStartup - startedAt) * 1000f));
        }

        /// <summary>
        /// 尝试解析 JSON 响应体。响应正文只在内存中解析，不写入日志。
        /// </summary>
        /// <typeparam name="TResponse">响应体类型。</typeparam>
        /// <param name="body">响应体文本。</param>
        /// <returns>解析成功时返回响应对象，否则返回 <see langword="null"/>。</returns>
        private static TResponse TryParseResponse<TResponse>(string body)
            where TResponse : class
        {
            if (string.IsNullOrEmpty(body))
            {
                return null;
            }

            try
            {
                return JsonUtility.FromJson<TResponse>(body);
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// 使用指定结构化解析器读取响应体，并把解析异常转换为空响应。
        /// </summary>
        private static TResponse TryParseResponse<TResponse>(
            string body,
            Func<string, TResponse> parser)
            where TResponse : class
        {
            if (string.IsNullOrEmpty(body) || parser == null)
            {
                return null;
            }

            try
            {
                return parser(body);
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// 验证并构建包含原始 data_json 对象的云存档 PUT 请求体。
        /// </summary>
        private static bool TryBuildUserDataSaveJson(
            string baseRevision,
            int schemaVersion,
            string requestId,
            string dataJson,
            out string requestJson,
            out string errorMessage)
        {
            requestJson = string.Empty;

            if (!JczwUserDataSnapshot.IsUnsignedDecimal(baseRevision))
            {
                errorMessage = "Cloud user data base_revision must be a decimal string.";
                return false;
            }

            if (schemaVersion <= 0)
            {
                errorMessage = "Cloud user data schema_version must be greater than zero.";
                return false;
            }

            if (!IsValidUserDataRequestId(requestId))
            {
                errorMessage = "Cloud user data request_id is invalid.";
                return false;
            }

            LitJson.JsonData parsedData = TryParseJsonObject(dataJson);
            if (parsedData == null)
            {
                errorMessage = "Cloud user data data_json must be a JSON object.";
                return false;
            }

            string normalizedDataJson = parsedData.ToJson();
            if (Encoding.UTF8.GetByteCount(normalizedDataJson)
                > JczwApiConstants.MaxUserDataJsonUtf8Bytes)
            {
                errorMessage = "Cloud user data data_json exceeds the 1 MiB limit.";
                return false;
            }

            LitJson.JsonData payload = new LitJson.JsonData();
            payload["base_revision"] = baseRevision;
            payload["schema_version"] = schemaVersion;
            payload["request_id"] = requestId;
            payload["data_json"] = parsedData;

            requestJson = payload.ToJson();
            errorMessage = string.Empty;
            return true;
        }

        /// <summary>
        /// 解析获取云存档响应，并保留任意结构的 data_json 原文。
        /// </summary>
        private static JczwUserDataGetResponse TryParseUserDataGetResponse(string body)
        {
            LitJson.JsonData root = TryParseJsonObject(body);
            if (root == null)
            {
                return null;
            }

            JczwUserDataGetResponse response = new JczwUserDataGetResponse
            {
                code = GetJsonInt(root, "code"),
                error_code = GetJsonString(root, "error_code"),
                message = GetJsonString(root, "message")
            };

            LitJson.JsonData data;
            if (!TryGetJsonProperty(root, "data", out data) || data == null || !data.IsObject)
            {
                return response;
            }

            LitJson.JsonData dataJson;
            string rawDataJson = null;
            if (TryGetJsonProperty(data, "data_json", out dataJson)
                && dataJson != null
                && dataJson.IsObject)
            {
                rawDataJson = dataJson.ToJson();
            }

            response.data = new JczwUserDataSnapshot
            {
                exists = GetJsonBool(data, "exists"),
                schema_version = GetJsonInt(data, "schema_version"),
                revision = GetJsonString(data, "revision"),
                content_hash = GetJsonString(data, "content_hash"),
                data_json = rawDataJson,
                updated_at = GetJsonString(data, "updated_at")
            };
            return response;
        }

        /// <summary>
        /// 解析云存档保存成功或版本冲突响应。
        /// </summary>
        private static JczwUserDataSaveResponse TryParseUserDataSaveResponse(string body)
        {
            LitJson.JsonData root = TryParseJsonObject(body);
            if (root == null)
            {
                return null;
            }

            JczwUserDataSaveResponse response = new JczwUserDataSaveResponse
            {
                code = GetJsonInt(root, "code"),
                error_code = GetJsonString(root, "error_code"),
                message = GetJsonString(root, "message")
            };

            LitJson.JsonData data;
            if (!TryGetJsonProperty(root, "data", out data) || data == null || !data.IsObject)
            {
                return response;
            }

            if (response.code == 0)
            {
                response.data = new JczwUserDataSaveResult
                {
                    schema_version = GetJsonInt(data, "schema_version"),
                    revision = GetJsonString(data, "revision"),
                    content_hash = GetJsonString(data, "content_hash"),
                    data_size = GetJsonInt(data, "data_size"),
                    updated_at = GetJsonString(data, "updated_at")
                };
            }
            else
            {
                response.conflict_data = new JczwUserDataConflictData
                {
                    current_revision = GetJsonString(data, "current_revision")
                };
            }

            return response;
        }

        /// <summary>
        /// 解析并验证顶层 JSON 对象。
        /// </summary>
        private static LitJson.JsonData TryParseJsonObject(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return null;
            }

            try
            {
                LitJson.JsonData parsed = LitJson.JsonMapper.ToObject(json);
                return parsed != null && parsed.IsObject ? parsed : null;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// 解析平台登录响应，并保留跳转小程序按钮开关是否存在的信息。
        /// </summary>
        /// <remarks>
        /// Unity JsonUtility 会把缺失的布尔字段和明确返回的 false 都解析为 false，
        /// 因此需要用 LitJson 单独记录字段是否存在，以兼容未返回该字段的旧服务。
        /// </remarks>
        private static JczwPlatformLoginResponse ParsePlatformLoginResponse(string body)
        {
            JczwPlatformLoginResponse response = TryParseResponse<JczwPlatformLoginResponse>(body);
            if (response == null || response.data == null)
            {
                return response;
            }

            JczwPlatformLoginResponseCompatibility.ApplyMiniProgramButtonSetting(response.data, body);
            return response;
        }

        /// <summary>
        /// 检查云存档幂等请求 ID 是否符合服务端字符约束。
        /// </summary>
        private static bool IsValidUserDataRequestId(string requestId)
        {
            if (string.IsNullOrEmpty(requestId) || requestId.Length > 128)
            {
                return false;
            }

            for (int i = 0; i < requestId.Length; i++)
            {
                char character = requestId[i];
                bool isAllowed = (character >= 'a' && character <= 'z')
                    || (character >= 'A' && character <= 'Z')
                    || (character >= '0' && character <= '9')
                    || character == '.'
                    || character == '_'
                    || character == ':'
                    || character == '-';
                if (!isAllowed)
                {
                    return false;
                }
            }

            return true;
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

        private static string GetJsonString(LitJson.JsonData source, string propertyName)
        {
            LitJson.JsonData value;
            return TryGetJsonProperty(source, propertyName, out value) && value != null
                ? value.ToString()
                : null;
        }

        private static int GetJsonInt(LitJson.JsonData source, string propertyName)
        {
            int result;
            LitJson.JsonData value;
            return TryGetJsonProperty(source, propertyName, out value)
                && value != null
                && int.TryParse(
                    value.ToString(),
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out result)
                ? result
                : 0;
        }

        private static bool GetJsonBool(LitJson.JsonData source, string propertyName)
        {
            bool result;
            LitJson.JsonData value;
            return TryGetJsonProperty(source, propertyName, out value)
                && value != null
                && bool.TryParse(value.ToString(), out result)
                && result;
        }

        /// <summary>
        /// 检查请求失败是否属于网络层错误。
        /// </summary>
        /// <param name="request">已完成的 UnityWebRequest。</param>
        /// <returns>网络层错误返回 <see langword="true"/>。</returns>
        private static bool IsNetworkError(UnityWebRequest request)
        {
            return request.result == UnityWebRequest.Result.ConnectionError
                || request.result == UnityWebRequest.Result.DataProcessingError;
        }

        /// <summary>
        /// 为请求追加 Bearer token 请求头。
        /// </summary>
        /// <param name="request">待配置的 UnityWebRequest。</param>
        /// <param name="session">当前登录会话。</param>
        private static void ApplyAuthorizationHeader(UnityWebRequest request, JczwSession session)
        {
            if (session != null && !string.IsNullOrEmpty(session.token))
            {
                request.SetRequestHeader("Authorization", "Bearer " + session.token);
            }
        }

        /// <summary>
        /// 构建完整接口地址。
        /// </summary>
        /// <param name="config">当前客户端配置。</param>
        /// <param name="path">接口路径。</param>
        /// <returns>完整接口地址。</returns>
        private static string BuildUrl(JczwClientConfig config, string path)
        {
            return config.NormalizedApiBaseUrl + path;
        }

        /// <summary>
        /// 构建带平台和用户 ID 的查询字符串。
        /// </summary>
        /// <param name="session">当前登录会话。</param>
        /// <returns>已经转义的查询字符串。</returns>
        private static string BuildUserQuery(JczwSession session)
        {
            return "?platform=" + UnityWebRequest.EscapeURL(session.platform)
                + "&user_id=" + session.user_id.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// 构建成就任务清单所需的项目、平台和用户参数。
        /// </summary>
        /// <param name="config">当前项目配置。</param>
        /// <param name="session">当前登录会话。</param>
        /// <returns>已经转义的任务清单查询字符串。</returns>
        private static string BuildAchievementEventsQuery(
            JczwClientConfig config,
            JczwSession session)
        {
            return "?project_id=" + config.projectId.ToString(CultureInfo.InvariantCulture)
                + "&platform=" + UnityWebRequest.EscapeURL(session.platform)
                + "&user_id=" + session.user_id.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// 校验客户端配置是否可用于请求。
        /// </summary>
        /// <param name="config">当前客户端配置。</param>
        /// <param name="onFailure">校验失败回调。</param>
        /// <returns>配置有效时返回 <see langword="true"/>。</returns>
        private static bool TryValidateConfig(JczwClientConfig config, Action<JczwApiError> onFailure)
        {
            string errorMessage = string.Empty;
            if (config == null || !config.TryValidate(out errorMessage))
            {
                onFailure?.Invoke(JczwApiError.FromClient(
                    config == null ? "JCZW client config is missing." : errorMessage,
                    true));
                return false;
            }

            return true;
        }

        /// <summary>
        /// 校验会话是否可用于当前配置和受保护接口。
        /// </summary>
        /// <param name="config">当前客户端配置。</param>
        /// <param name="session">当前登录会话。</param>
        /// <param name="onFailure">校验失败回调。</param>
        /// <returns>配置和会话均有效且身份平台一致时返回 <see langword="true"/>。</returns>
        private static bool TryValidateSession(
            JczwClientConfig config,
            JczwSession session,
            Action<JczwApiError> onFailure)
        {
            if (!TryValidateConfig(config, onFailure))
            {
                return false;
            }

            if (session == null || !session.IsUsableFor(config))
            {
                onFailure?.Invoke(JczwApiError.FromClient("JCZW session is missing, expired, or platform-mismatched."));
                return false;
            }

            return true;
        }
    }
}
