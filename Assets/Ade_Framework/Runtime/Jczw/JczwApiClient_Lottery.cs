using System;
using System.Collections;
using UnityEngine.Networking;

namespace Ade_Framework.Jczw
{
    public sealed partial class JczwApiClient
    {
        /// <summary>读取 Bearer Token 所属小游戏项目的抽奖配置。每次调用都重新请求服务端。</summary>
        public IEnumerator GetLotteryConfig(
            JczwClientConfig config,
            JczwSession session,
            Action<JczwLotteryConfigData> onSuccess,
            Action<JczwApiError> onFailure)
        {
            if (!TryValidateSession(config, session, onFailure)) yield break;

            long projectId = session.project_id;
            UnityWebRequest request = CreateGetRequest(
                BuildUrl(config, JczwApiConstants.LotteryConfigPath), session);
            yield return SendRequest<JczwLotteryConfigResponse>(
                request,
                response => response != null && response.code == 0 && response.data != null,
                response => response == null ? null : response.message,
                response => response == null ? -1 : response.code,
                response =>
                {
                    if (response.data.project_id != projectId)
                        onFailure?.Invoke(JczwApiError.FromClient("Lottery configuration project does not match the current session.", true));
                    else
                        onSuccess?.Invoke(response.data);
                },
                onFailure,
                200L,
                response => response == null ? null : response.error_code,
                JczwLotteryConfigParser.Parse);
        }
    }
}
