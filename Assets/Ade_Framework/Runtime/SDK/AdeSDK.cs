using System;
using System.Collections.Generic;
using UnityEngine;
using Ade_Framework.Jczw;
using Ade_Framework.Configuration;

#if Ade_TT
using TTSDK;
using TTSDK.UNBridgeLib.LitJson;
#elif Ade_WX
using WeChatWASM;
#elif Ade_KS
using KSWASM;
#elif Ade_BiliBili
using WeChatWASM;
#endif

namespace Ade_Framework
{
    public partial class AdeSDK : SingleMono<AdeSDK>
    {

        Action GameShowAction;

        /// <summary>
        /// 当前平台小游戏 SDK 是否已完成初始化回调，可以安全调用平台接口。
        /// </summary>
        private bool isPlatformSdkInitialized;

#if Ade_TT
        /// <summary>
        /// 抖音小游戏从后台恢复；首次进入和重复 OnShow 不会触发。
        /// </summary>
        public event Action DouyinApplicationResumed;

        private bool wasDouyinApplicationHidden;
#endif

        /// <summary>
        /// 获取当前平台小游戏 SDK 是否已经可用。
        /// </summary>
        public bool IsPlatformSdkInitialized
        {
            get { return isPlatformSdkInitialized; }
        }

        public void Init(Action action)
        {
            // Read the selected profile before any platform, wallet or login initialization.
            _ = AdeGameConfigManager.Content;
            DouyinLeaderboardConfig = AdeGameConfigManager.CreateDouyinLeaderboardConfig();
            GameShowAction = action;
            isPlatformSdkInitialized = false;
#if UNITY_EDITOR || Ade_Debug
            LogManager.Log("UNITY_EDITOR/Ade_Debug");
            InitBack();
#elif Ade_TT
            TT.InitSDK((i, data) =>
            {
                containerEnv = data;
                InitBack();

            });
            LogManager.Log("Ade_TT");
#elif Ade_WX
            WX.InitSDK((isis) => { InitBack(); });

            LogManager.Log("Ade_WX");
#elif Ade_KS
            KS.InitSDK((index) =>
            {
                InitBack();
                LogManager.Log("Ade_KS");
            });
#elif Ade_BiliBili
            WX.InitSDK((isis) => { InitBack(); });

            LogManager.Log("Ade_WX");
#else
            LogManager.Log("Local: initialize framework without a mini-game platform SDK");
            InitBack();
#endif

        }

        public AdeDataInfo _AdeDataInfo
        {
            get
            {
                return AdeGameConfigManager.Content;
            }
        }
        public void InitBack()
        {
            isPlatformSdkInitialized = true;
            JczwLog.Info("SDK", "PLATFORM_INITIALIZED");
            LitJsonManager.Instance.Init();
            PlayerPrefsManager.Configure("");
            ResourcesManager.Instance.Init();
            TimerManager.Instance.Init();
            try
            {
                AdsControler.Instance.Init();
            }
            catch (Exception exception)
            {
                LogManager.LogError("广告初始化失败，继续启动其他业务：" + exception.Message);
            }

#if Ade_TT || Ade_WX
            StartJczwStartupLogin();
#endif
            ConfigManager.Instance.Init();

            ObjectPoolsManager.Instance.Init();
            GlobalCanvas.Instance.Init();
            AudioManager.Instance.InitAudio();

            PlatformSetting();
#if UNITY_EDITOR && Ade_TT
            ApplyEditorFeedSceneTestFromEditorSettings();
#endif

            GameShow();
        }

        /// <summary>
        /// 平台设置
        /// </summary>
        public void PlatformSetting()
        {
#if UNITY_EDITOR || Ade_Debug
    #if Ade_TT
            isSidebar = true;
    #endif
            return;
#elif Ade_TT
            m_TTGameRecorder = TT.GetGameRecorder();
            m_TTGameRecorder.IsShowShareVideoToast = true;
            m_TTGameRecorder.SetEnabled(true);

            //监听生命周期 知道是从侧边栏回来的
            TT.GetAppLifeCycle().OnHide += delegate
            {
                wasDouyinApplicationHidden = true;
            };
            TT.GetAppLifeCycle().OnShow += (param) =>
            {
                HandleJczwInviteOnShow(param);
                if (wasDouyinApplicationHidden)
                {
                    wasDouyinApplicationHidden = false;
                    RefreshJczwBindingStatusIfReady();
                    DouyinApplicationResumed?.Invoke();
                }

                if (param != null && param.ContainsKey("scene")
                    && param["scene"] != null && param["scene"].ToString() == "021036")
                {
                    SidebarBack?.Invoke();
                }
            };

            //判断平台 抖音
            TT.CheckScene(TTSideBar.SceneEnum.SideBar, b =>
            {
                Debug.Log("check scene success，" + b);
                isSidebar = b;
                SideBarCheck();

            }, () =>
            {
                Debug.Log("check scene complete");
            }, (errCode, errMsg) =>
            {
                Debug.Log($"check scene error, errCode:{errCode}, errMsg:{errMsg}");
            });
            tTSystemInfo = TT.GetSystemInfo();

            Dictionary<string, object> keyValues = SDKReportEvent.Templates[ReportName.game_launch];
            keyValues["user_id"] = user_id;
            keyValues["device_type"] = tTSystemInfo.model;
            keyValues["os_version"] = tTSystemInfo.system;
            keyValues["network_type"] = "unknown";
            OnReportEvent(ReportName.game_launch, keyValues);
            CheckFeedLaunchScene(null,null,null);
#elif Ade_WX
            WX.ReportGameStart();

            Wx_windowInfo = WX.GetWindowInfo();

#elif Ade_KS
            KS.ReportGameStart();

#elif Ade_BiliBili

            WX.ReportGameStart();

            LogManager.Log("Bl_CheckScene");
            var option = new CheckSceneOption()
            {
                scene = "sidebar",
                success = (res) =>
                {
                    LogManager.Log("Bl_CheckScene success");
                    LogManager.Log(res.errMsg);
                    LogManager.Log(res.isExist.ToString());
                    isSidebar = true;
                    SideBarCheck();
                },
                fail = (res) =>
                {
                    LogManager.Log("Bl_CheckScene fail");
                    LogManager.Log(res.errMsg);
                },
                complete = (res) =>
                {
                    LogManager.Log("Bl_CheckScene complete");
                    LogManager.Log(res.errMsg);
                }
            };
            WX.CheckScene(option);
#endif

        }

        public void GameShow()
        {
            // 本地画面立即启动；登录和配置请求在后台完成，不再阻塞场景加载。
            CompleteGameShow();
            //推荐流中：直接进游戏。
            // 获客走新手引导。
            // 复访走直接进游戏，进游戏后，不能走游戏逻辑。
            // 进入后会回调：如下函数
            //OnFeedStatusChange(Action<FeedStatusEnum> FeedStatusChangeEnumAction)进入后打开压力系统
            //上报函数
            // ReportFeedSceneReady(Action onSuccess = null, Action<string> onFail = null)
            // StoreFeedData()
        }

        /// <summary>拉起支持后端消息推送的抖音客服平台。</summary>
        public void OpenCustomerService(Action<bool, string> onCompleted = null)
        {
#if Ade_TT && !UNITY_EDITOR && !Ade_Debug
            if (!IsPlatformSdkInitialized)
            {
                onCompleted?.Invoke(false, "客服初始化中，请稍后再试");
                return;
            }

            try
            {
                if (!CanIUse.OpenCustomerServiceConversation)
                {
                    onCompleted?.Invoke(false, "当前版本不支持客服，请更新抖音后重试");
                    return;
                }

                // type=3 对应抖音客服平台，消息由平台直接推送到后台配置的 URL。
                // 保持在用户点击中同步调用；账号识别由后端使用推送的 app_id/open_id 完成。
                var options = new JsonData();
                options["type"] = 3;
                Debug.Log("[CustomerService] OPEN_START type=3");
                TT.OpenCustomerServiceConversation(options, success =>
                {
                    Debug.Log("[CustomerService] " + (success ? "OPEN_SUCCESS" : "OPEN_FAILED"));
                    onCompleted?.Invoke(success, success ? string.Empty : "客服暂时无法打开，请稍后重试");
                });
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[CustomerService] OPEN_EXCEPTION " + exception.Message);
                onCompleted?.Invoke(false, "客服暂时无法打开，请稍后重试");
            }
#elif UNITY_EDITOR || Ade_Debug
            Debug.Log("[CustomerService] EDITOR_OR_DEBUG: 请在抖音真机中测试客服平台");
            onCompleted?.Invoke(false, "请在抖音真机中使用客服功能");
#else
            onCompleted?.Invoke(false, "当前平台暂不支持抖音客服");
#endif
        }

        #region TT端 变量
#if Ade_TT
        /// <summary>
        /// 初始化后 设备信息
        /// </summary>
        public ContainerEnv containerEnv;
        /// <summary>
        /// 系统信息
        /// </summary>
        public TTSystemInfo tTSystemInfo;
        public bool isIos
        {
#if Ade_Debug
            get => false;
#else
            get => TT.GetSystemInfo().platform == "ios";
#endif
        }
#endif
        #endregion

        #region WX端 变量
#if Ade_WX
        /// <summary>
        /// 系统信息
        /// </summary>
        public WindowInfo  Wx_windowInfo;
#endif
        #endregion

        #region KS端 变量
#if Ade_KS
        /// <summary>
        /// 系统信息
        /// </summary>
        public WindowInfo  KS_windowInfo;
#endif
        #endregion

    }
}
