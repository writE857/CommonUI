using System;
using System.Linq;

#if Ade_TT
using TTSDK;
#elif Ade_WX
using WeChatWASM;
#endif

namespace Ade_Framework
{
    public partial class AdeSDK
    {
        #region 订阅

#if Ade_TT
        /// <summary>
        /// 是否订阅
        /// </summary>
        public bool IsSubscribe
        {
            get => tTSystemInfo != null && (tTSystemInfo.hostName == "Douyin" || tTSystemInfo.hostName == "douyin_lite");
        }
#endif

        public Action SubscribeSuccessAction;

        /// <summary>
        /// 拉起订阅
        /// </summary>
        /// <param name="SuccessAction">成功回调</param>
        public void OnRequestSubscribeMessage(Action SuccessAction)
        {
            LogManager.Log("拉起订阅");
#if Ade_TT
            TT.RequestSubscribeMessage(_AdeDataInfo.SubscribeTmplIds, (msg) =>
            {
                SuccessAction?.Invoke();
            });
#elif Ade_WX

            RequestSubscribeMessageOption request = new RequestSubscribeMessageOption();
            request.tmplIds = _AdeDataInfo.SubscribeTmplIds.ToArray();
            WX.RequestSubscribeMessage(request);
#endif
        }
        #endregion
    }
}
