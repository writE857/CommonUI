using System.Collections.Generic;
using UnityEngine;

#if Ade_TT
using TTSDK;
#endif

namespace Ade_Framework
{
    public partial class AdeSDK
    {
        #region 自定义上报
        /// <summary>
        /// 自定义上报
        /// </summary>
        /// <param name="eventName">事件名称</param>
        /// <param name="data">事件数据</param>
        /// <summary>
        public static void OnReportEvent(ReportName eventName, Dictionary<string, object> keyValues)
        {

#if Ade_Debug || UNITY_EDITOR && !Ade_TT && !Ade_WX

#elif Ade_TT
            TT.ReportAnalytics(eventName.ToString(), keyValues);
#elif Ade_WX
            //Dictionary<string, string> result = keyValues.ToDictionary
            //    (
            //        kvp => kvp.Key,
            //        kvp => kvp.Value?.ToString() ?? string.Empty
            //    );
            //WX.ReportEvent(eventName.ToString(), result);
#endif

            Debug.Log($"上报自定义埋点：{eventName}\n" + keyValues.Values);
        }

        #endregion
    }
}
