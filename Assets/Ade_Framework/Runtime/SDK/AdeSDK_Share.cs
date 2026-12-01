using Ade_Framework.Integration;
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Scripting;

#if Ade_TT
using TTSDK;
using TTSDK.UNBridgeLib.LitJson;
#endif

namespace Ade_Framework
{
    public partial class AdeSDK
    {
        public event Action<bool, string> ShareCompleted;
        public bool IsSharing { get; private set; }

        private int shareRequestId;
        private Action shareSuccessCallback;
        private Coroutine shareTimeout;
        private int platformShareStartedId;
        private string shareInviteMessage;

#if Ade_WX && UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern void AdeWechatShare(string receiver, int requestId, string imageUrlId);
#endif

        /// <summary>分享成功只更新进度，奖励由界面的领取按钮上报领取。</summary>
        public void OnShare(Action shareAppMessageAction = null)
        {
            if (IsSharing)
                return;

            IsSharing = true;
            int requestId = ++shareRequestId;
            shareSuccessCallback = shareAppMessageAction;
            shareInviteMessage = string.Empty;

            try
            {
#if Ade_TT && !UNITY_EDITOR && !Ade_Debug
                // 邀请 token 获取失败时降级为普通分享，不能阻断原有分享任务。
                if (TryGetCachedJczwInviteQuery(out string cachedQuery))
                {
                    StartPlatformShare(requestId, cachedQuery);
                }
                else
                {
                    StartCoroutine(PrepareInviteShare(requestId));
                }
#else
                StartPlatformShare(requestId, string.Empty);
#endif
            }
            catch (Exception)
            {
                CompleteShare(requestId, false, "分享调用失败，请重试。");
            }
        }

        private void StartPlatformShare(int requestId, string inviteQuery)
        {
            if (!IsSharing || requestId != shareRequestId || platformShareStartedId == requestId)
                return;

            platformShareStartedId = requestId;
            shareTimeout = StartCoroutine(WaitForShareResult(requestId));

            try
            {
#if Ade_Debug
                CompleteShare(requestId, true, string.Empty);
#elif UNITY_EDITOR
                CompleteShare(requestId, false, "请在真机中完成分享。");
#elif Ade_TT
                var options = new JsonData { ["templateId"] = _AdeDataInfo.ShareId };
                if (!string.IsNullOrEmpty(inviteQuery))
                    options["query"] = inviteQuery;
                TT.ShareAppMessage(options,
                    result => CompleteShare(requestId, true, string.Empty),
                    error => CompleteShare(requestId, false, "分享失败，请重试。"),
                    () => CompleteShare(requestId, false, "已取消分享"));
#elif Ade_WX && UNITY_WEBGL
                // 原生桥接不依赖微信 C# SDK 是否声明分享回调字段。
                AdeWechatShare(gameObject.name, requestId, _AdeDataInfo.ShareId);
#elif Ade_KS
                KSWASM.KS.ShareAppMessage(new KSWASM.ShareAppMessageOption());
                CompleteShare(requestId, false, "当前平台暂不支持分享奖励回调。");
#else
                CompleteShare(requestId, false, "当前平台不支持分享。");
#endif
            }
            catch (Exception)
            {
                CompleteShare(requestId, false, "分享调用失败，请重试。");
            }
        }

#if Ade_TT
        private IEnumerator PrepareInviteShare(int requestId)
        {
            bool finished = false;
            GetJczwInviteToken(data => finished = true, error => finished = true);
            float started = Time.realtimeSinceStartup;
            while (!finished && Time.realtimeSinceStartup - started < 3f)
                yield return null;

            if (!IsSharing || requestId != shareRequestId)
                yield break;
            string query;
            if (!TryGetCachedJczwInviteQuery(out query))
                shareInviteMessage = IsJczwInviteRevoked
                    ? "好友邀请已关闭，本次为普通分享。"
                    : "好友邀请暂不可用，本次为普通分享。";
            // 迟到的请求只更新缓存，不能再次弹出分享窗口。
            StartPlatformShare(requestId, query);
        }
#endif
        private IEnumerator WaitForShareResult(int requestId)
        {
            yield return new WaitForSecondsRealtime(120f);
            shareTimeout = null;
            CompleteShare(requestId, false, "未能确认分享成功，请重试。");
        }

        private void CompleteShare(int requestId, bool success, string message)
        {
            // 忽略重复回调，以及超时后到达的旧请求回调。
            if (!IsSharing || requestId != shareRequestId)
                return;

            IsSharing = false;
            if (shareTimeout != null)
            {
                StopCoroutine(shareTimeout);
                shareTimeout = null;
            }

            Action callback = shareSuccessCallback;
            shareSuccessCallback = null;
            if (success && !string.IsNullOrEmpty(shareInviteMessage))
                message = shareInviteMessage;
            if (success && !AdeOperationsServices.Instance.RecordShareSuccess())
            {
                message = "分享成功，但玩家数据尚未就绪，未记录奖励进度。";
                Debug.LogWarning("[Share] " + message);
            }

            ShareCompleted?.Invoke(success, message);
            if (success)
            {
                callback?.Invoke();
                RefreshJczwInviteStatsIfReady();
            }
        }

        [Serializable]
        private sealed class WechatShareResult
        {
            public int requestId;
            public bool success;
            public string message;
        }

        [Preserve]
        public void OnWechatShareCompleted(string json)
        {
            try
            {
                WechatShareResult result = JsonUtility.FromJson<WechatShareResult>(json);
                if (result != null)
                    CompleteShare(result.requestId, result.success, result.message);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[Share] 无法解析微信分享回调：" + exception.Message);
            }
        }
    }
}
