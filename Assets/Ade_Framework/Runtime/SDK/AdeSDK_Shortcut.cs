using System;

#if Ade_TT
using TTSDK;
#elif Ade_KS
using KSWASM;
#elif Ade_BiliBili
using WeChatWASM;
#endif

namespace Ade_Framework
{
    public partial class AdeSDK
    {
        #region 添加桌面
        /// <summary>
        /// 添加桌面快捷方式
        /// </summary>
        public void AddShortcut(Action successAction = null, Action failAction = null)
        {
#if UNITY_EDITOR || Ade_Debug
            successAction?.Invoke();
#elif Ade_TT
            LogManager.Log("TT_AddShortcut");
            TT.AddShortcut((isSuccess) =>
            {
                if (isSuccess)
                {
                    LogManager.Log("TT_AddShortcut success");
                    successAction?.Invoke();
                    return;
                }

                LogManager.Log("TT_AddShortcut fail");
                failAction?.Invoke();
            }, true);
#elif Ade_KS
            LogManager.Log("KS_AddShortcut");
            var option = new AddShortcutOption()
            {
                success = (res) =>
                {
                    LogManager.Log("KS_AddShortcut success");
                    successAction?.Invoke();
                },
                fail = (res) =>
                {
                    LogManager.Log("KS_AddShortcut fail");
                    failAction?.Invoke();
                },
                complete = (res) =>
                {
                    LogManager.Log("KS_AddShortcut complete");
                }
            };
            KS.AddShortcut(option);
#elif Ade_BiliBili
            LogManager.Log("Bl_AddShortcut");
            var option = new AddShortcutOption()
            {
                success = (res) =>
                {
                    LogManager.Log("Bl_AddShortcut success");
                    LogManager.Log(res.errMsg);
                    successAction?.Invoke();
                },
                fail = (res) =>
                {
                    LogManager.Log("Bl_AddShortcut fail");
                    LogManager.Log(res.errMsg);
                    failAction?.Invoke();
                },
                complete = (res) =>
                {
                    LogManager.Log("Bl_AddShortcut complete");
                    LogManager.Log(res.errMsg);
                }
            };
            WX.AddShortcut(option);
#elif Ade_WX
            LogManager.Log("WX_AddShortcut unsupported");
            failAction?.Invoke();
#else
            failAction?.Invoke();
#endif
        }

        /// <summary>
        /// 检查是否已添加桌面快捷方式
        /// </summary>
        public void CheckShortcut(Action<bool> shortcutAction)
        {
#if UNITY_EDITOR || Ade_Debug
            shortcutAction?.Invoke(false);
#elif Ade_TT
            LogManager.Log("TT_CheckShortcut");
            TT.CheckShortcut((isAdded) =>
            {
                shortcutAction?.Invoke(isAdded);
            });
#elif Ade_KS
            LogManager.Log("KS_CheckShortcut");
            var option = new CheckShortcutOption()
            {
                success = (res) =>
                {
                    shortcutAction?.Invoke(res.installed);
                },
                fail = (res) =>
                {
                    shortcutAction?.Invoke(false);
                },
                complete = (res) =>
                {
                    LogManager.Log("KS_CheckShortcut complete");
                }
            };
            KS.CheckShortcut(option);
#elif Ade_BiliBili
            LogManager.Log("Bl_CheckShortcut");
            var option = new CheckShortcutOption()
            {
                success = (res) =>
                {
                    shortcutAction?.Invoke(true);
                },
                fail = (res) =>
                {
                    shortcutAction?.Invoke(false);
                },
                complete = (res) =>
                {
                    LogManager.Log("Bl_CheckShortcut complete");
                    LogManager.Log(res.errMsg);
                }
            };
            WX.CheckShortcut(option);
#else
            shortcutAction?.Invoke(false);
#endif
        }
        #endregion
    }
}
