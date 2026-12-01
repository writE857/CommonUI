using System;
using System.Collections;
using UnityEngine.Networking;

namespace Ade_Framework.Jczw
{
    public sealed partial class JczwApiClient
    {
        /// <summary>
        /// 为同一小游戏事件消耗一张券；超时或重试必须复用原 clientEventId。
        /// </summary>
        public IEnumerator ConsumeCoupon(
            JczwClientConfig config,
            JczwSession session,
            string clientEventId,
            Action<JczwConsumeCouponData> onSuccess,
            Action<JczwApiError> onFailure)
        {
            if (!TryValidateSession(config, session, onFailure))
            {
                yield break;
            }

            if (string.IsNullOrWhiteSpace(clientEventId) || clientEventId.Length > 64)
            {
                onFailure?.Invoke(JczwApiError.FromClient("Coupon client_event_id is empty or exceeds 64 characters."));
                yield break;
            }

            JczwConsumeCouponRequest payload = new JczwConsumeCouponRequest
            {
                project_id = session.project_id,
                platform = session.platform,
                user_id = session.user_id,
                client_event_id = clientEventId
            };
            UnityWebRequest request = CreateJsonPostRequest(
                BuildUrl(config, JczwApiConstants.ConsumeCouponPath), payload, session);

            JczwConsumeCouponResponse parsedResponse = null;
            yield return SendRequest<JczwConsumeCouponResponse>(
                request,
                response => response != null
                    && response.code == 0
                    && response.data != null
                    && response.data.IsConsumed
                    && response.data.coupon_balance_current >= 0,
                response => response == null ? null : response.message,
                response => response == null ? -1 : response.code,
                response => onSuccess?.Invoke(response.data),
                error =>
                {
                    if (error != null
                        && error.httpStatusCode == 409
                        && !error.isNetworkError
                        && parsedResponse != null
                        && parsedResponse.data != null
                        && parsedResponse.data.IsInsufficientBalance
                        && parsedResponse.data.coupon_balance >= 0)
                    {
                        error.couponBalance = parsedResponse.data.coupon_balance;
                    }

                    onFailure?.Invoke(error);
                },
                200L,
                response => response == null || response.data == null ? string.Empty : response.data.status,
                body => parsedResponse = ParseConsumeCouponResponse(body));
        }

        /// <summary>
        /// 严格读取扣券结果，缺失字段或类型错误不能被当作成功和零余额。
        /// </summary>
        private static JczwConsumeCouponResponse ParseConsumeCouponResponse(string body)
        {
            LitJson.JsonData root = TryParseJsonObject(body);
            if (root == null)
            {
                return null;
            }

            LitJson.JsonData code;
            JczwConsumeCouponResponse response = new JczwConsumeCouponResponse
            {
                code = TryGetJsonProperty(root, "code", out code) && code != null && code.IsInt
                    ? (int)code : -1,
                message = GetJsonString(root, "message")
            };
            LitJson.JsonData data;
            LitJson.JsonData status;
            if (!TryGetJsonProperty(root, "data", out data)
                || data == null
                || !data.IsObject
                || !TryGetJsonProperty(data, "status", out status)
                || status == null
                || !status.IsString)
            {
                return response;
            }

            JczwConsumeCouponData result = new JczwConsumeCouponData { status = (string)status };
            LitJson.JsonData replay;
            if (TryGetJsonProperty(data, "idempotent_replay", out replay))
            {
                if (replay == null || !replay.IsBoolean)
                {
                    return response;
                }

                result.idempotent_replay = (bool)replay;
            }

            if (result.IsConsumed)
            {
                int balance;
                if (!TryGetCouponBalance(data, "coupon_balance_current", out balance))
                {
                    return response;
                }

                result.coupon_balance_current = balance;
            }
            else if (result.IsInsufficientBalance)
            {
                int balance;
                if (!TryGetCouponBalance(data, "coupon_balance", out balance))
                {
                    return response;
                }

                result.coupon_balance = balance;
            }

            response.data = result;
            return response;
        }

        private static bool TryGetCouponBalance(LitJson.JsonData data, string propertyName, out int balance)
        {
            balance = -1;
            LitJson.JsonData value;
            if (!TryGetJsonProperty(data, propertyName, out value) || value == null || !value.IsInt)
            {
                return false;
            }

            balance = (int)value;
            return balance >= 0;
        }
    }
}
