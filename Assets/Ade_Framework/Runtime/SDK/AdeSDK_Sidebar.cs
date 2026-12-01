using System;
using UnityEngine;

#if Ade_TT
using TTSDK;
using TTSDK.UNBridgeLib.LitJson;
#elif Ade_KS
using KSWASM;
#elif Ade_BiliBili
using WeChatWASM;
#endif

namespace Ade_Framework
{
    public partial class AdeSDK
    {
        #region 侧边栏

#if Ade_TT || Ade_BiliBili
        /// <summary>
        /// 侧边栏返回回调
        /// </summary>
        public Action SidebarBack;

        public void SideBarCheck()
        {
            if (!isSidebar) return;

            SidebarBut.Instance?.Show();
        }
#endif

        /// <summary>
        /// 是否有侧边栏
        /// </summary>
        public bool isSidebar;
#if Ade_TT
        /// <summary>
        /// 拉取侧边栏
        /// </summary>
        public void GetSidebar()
        {
#if Ade_Debug
            SidebarBack?.Invoke();
#else
            var data = new JsonData
            {
                ["scene"] = "sidebar",
            };
            TT.NavigateToScene(data, () =>
            {
                Debug.Log("navigate to scene success");
            }, () =>
            {
                Debug.Log("navigate to scene complete");
            }, (errCode, errMsg) =>
            {
                Debug.Log($"navigate to scene error, errCode:{errCode}, errMsg:{errMsg}");
            });
#endif
        }
#elif Ade_KS
        /// <summary>
        /// 拉取侧边栏
        /// </summary>
        public void GetSidebar()
        {
            NavigateToSceneOption sceneOption = new NavigateToSceneOption();
            sceneOption.scene = "sidebar";
            KS.NavigateToScene(sceneOption);
        }
#elif Ade_BiliBili
        /// <summary>
        /// 拉取侧边栏
        /// </summary>
        public void GetSidebar()
        {
            LogManager.Log("Bl_NavigateToScene");
            var option = new NavigeateToSceneOption()
            {
                scene = "sidebar",
                success = (res) =>
                {
                    LogManager.Log("Bl_NavigateToScene success");
                    LogManager.Log(res.errMsg);
                },
                fail = (res) =>
                {
                    LogManager.Log("Bl_NavigateToScene fail");
                    LogManager.Log(res.errMsg);
                },
                complete = (res) =>
                {
                    LogManager.Log("Bl_NavigateToScene complete");
                    LogManager.Log(res.errMsg);
                }
            };
            WX.NavigateToScene(option);
        }
#endif
        #endregion
    }
}
