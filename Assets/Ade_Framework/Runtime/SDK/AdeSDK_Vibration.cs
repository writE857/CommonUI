using UnityEngine;

#if Ade_TT
using TTSDK;
#elif Ade_WX
using WeChatWASM;
#endif

namespace Ade_Framework
{
    public partial class AdeSDK
    {
        #region 震动
        public void Vibrate()
        {
#if Ade_Debug
#elif Ade_TT && !UNITY_EDITOR
            TT.VibrateShort(new VibrateShortParam()
            {
                Success = (res) =>
                {
                    Debug.Log("TT.VibrateShort Success");
                },
                Fail = (errInfo) =>
                {
                    Debug.Log($"TT.VibrateShort Fail, {errInfo}");
                },
                Complete = () =>
                {
                    Debug.Log("TT.VibrateShort Complete");
                }
            });
#elif Ade_WX
            WX.VibrateShort(new VibrateShortOption() { type = "medium" });
#endif
        }
        #endregion
    }
}
