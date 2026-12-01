using System;
using System.Collections.Generic;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

#if Ade_TT
using TTSDK;
using TTSDK.UNBridgeLib.LitJson;
#endif

namespace Ade_Framework
{
    public partial class AdeSDK
    {
        #region 推荐流

#if Ade_TT
        /// <summary>
        /// 推荐流启动场景类型
        /// </summary>
        public enum FeedSceneType
        {
            /// <summary>
            /// 非推荐流启动
            /// </summary>
            None,
            /// <summary>
            /// 复访版 - 用户召回场景
            /// </summary>
            FeedDirectPlay,
            /// <summary>
            /// 获客版 - 新用户获取场景
            /// </summary>
            FeedAcquisition
        }

        public bool IsFeedSubscribe;

        public bool IsFeedPlay
        {
            get => CurrentFeedScene != FeedSceneType.None && isFeedPlay;
        }

        bool isFeedPlay;

        /// <summary>
        /// 当前推荐流启动场景类型
        /// </summary>
        public FeedSceneType CurrentFeedScene { get; private set; } = FeedSceneType.None;

#if UNITY_EDITOR
        const string EditorFeedTestModeKey = "AdeConsole.FeedTestMode";

        public enum EditorFeedTestMode
        {
            None,
            DirectPlay,
            Acquisition
        }

        public static EditorFeedTestMode GetEditorFeedTestMode()
        {
            return (EditorFeedTestMode)EditorPrefs.GetInt(EditorFeedTestModeKey, (int)EditorFeedTestMode.None);
        }

        public static void SetEditorFeedTestMode(EditorFeedTestMode mode)
        {
            EditorPrefs.SetInt(EditorFeedTestModeKey, (int)mode);
            TryApplyEditorFeedSceneTestToRuntimeInstance();
        }

        static void TryApplyEditorFeedSceneTestToRuntimeInstance()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            AdeSDK instance = FindObjectOfType<AdeSDK>();
            instance?.ApplyEditorFeedSceneTestFromEditorSettings();
        }

        void ApplyEditorFeedSceneTestFromEditorSettings()
        {
            ApplyEditorFeedSceneTestMode(GetEditorFeedTestMode(), false, null, null);
        }

        bool TryHandleEditorFeedLaunchSceneTest(Action onFeedDirectPlay, Action onFeedAcquisition)
        {
            return ApplyEditorFeedSceneTestMode(GetEditorFeedTestMode(), true, onFeedDirectPlay, onFeedAcquisition);
        }

        bool ApplyEditorFeedSceneTestMode(EditorFeedTestMode mode, bool invokeCallbacks, Action onFeedDirectPlay, Action onFeedAcquisition)
        {
            switch (mode)
            {
                case EditorFeedTestMode.DirectPlay:
                    ApplyEditorFeedSceneTest(FeedSceneType.FeedDirectPlay, "[推荐流-编辑器测试] 复访版启动");
                    if (invokeCallbacks)
                    {
                        onFeedDirectPlay?.Invoke();
                    }
                    return true;
                case EditorFeedTestMode.Acquisition:
                    ApplyEditorFeedSceneTest(FeedSceneType.FeedAcquisition, "[推荐流-编辑器测试] 直玩版启动");
                    if (invokeCallbacks)
                    {
                        onFeedAcquisition?.Invoke();
                    }
                    return true;
                default:
                    ClearEditorFeedSceneState();
                    return false;
            }
        }

        void ApplyEditorFeedSceneTest(FeedSceneType sceneType, string logMessage)
        {
            isFeedPlay = true;
            CurrentFeedScene = sceneType;
            Debug.Log(logMessage);
        }

        void ClearEditorFeedSceneState()
        {
            isFeedPlay = false;
            CurrentFeedScene = FeedSceneType.None;
        }
#endif

        /// <summary>
        /// 检查并处理推荐流启动场景
        /// 应在游戏启动时调用
        /// </summary>
        /// <param name="onFeedDirectPlay">复访版启动回调(场景ID, 场景数据)</param>
        /// <param name="onFeedAcquisition">获客版启动回调</param>
        public void CheckFeedLaunchScene(Action onFeedDirectPlay, Action onFeedAcquisition, Action onNone)
        {
#if UNITY_EDITOR
            if (TryHandleEditorFeedLaunchSceneTest(onFeedDirectPlay, onFeedAcquisition))
            {
                return;
            }
#endif

            var launchOptions = TT.GetLaunchOptionsSync();

            if (launchOptions == null)
            {
                CurrentFeedScene = FeedSceneType.None;
                onNone?.Invoke();
                return;
            }

            string launchScene = launchOptions.Scene ?? string.Empty;
            Debug.Log($"启动数据GetLaunchOptionsSync.launchOptions.Scene:" + launchScene);
            // 使用LaunchOption的scene属性
            string scene = launchScene.Length > 4 ? launchScene.Substring(launchScene.Length - 4) : string.Empty;
            string feedGameChannel = string.Empty;
            if (launchOptions.Query != null && launchOptions.Query.ContainsKey("feed_game_channel"))
            {
                feedGameChannel = launchOptions.Query["feed_game_channel"]?.ToString();
            }

            if (scene == "3041")
            {
                isFeedPlay = true;
                // 判断是否为推荐流直出场景(复访版)
                if (feedGameChannel == "1")
                {
                    CurrentFeedScene = FeedSceneType.FeedDirectPlay;

                    Debug.Log($"[推荐流-复访版] 启动");

                    // 触发回调
                    onFeedDirectPlay?.Invoke();
                }
                // 判断是否为获客版场景
                else
                {
                    CurrentFeedScene = FeedSceneType.FeedAcquisition;

                    Debug.Log("[推荐流-获客版] 启动");

                    // 触发回调
                    onFeedAcquisition?.Invoke();
                }
            }
            else
            {
                Debug.Log("正常 启动");
                CurrentFeedScene = FeedSceneType.None;
                onNone?.Invoke();
            }

        }

        /// <summary>
        /// 上报推荐流场景加载完成
        /// 场景加载完成后必须调用,否则游戏不会在推荐流中展示
        /// </summary>
        /// <param name="sceneId">场景ID</param>
        /// <param name="onSuccess">成功回调</param>
        /// <param name="onFail">失败回调</param>
        public void ReportFeedSceneReady(Action onSuccess = null, Action<string> onFail = null)
        {
            isFeedPlay = false;
            //TimerManager.Instance.SetTimeScale(0);
            var param = new JsonData
            {
                ["costTime"] = Time.time,

                ["sceneId"] = 7001
            };
            Debug.Log("上报推荐流场景加载完成");
            TT.ReportScene(param);
        }

        /// <summary>
        /// 请求订阅推荐流提醒
        /// </summary>
        /// <param name="onSuccess">订阅成功回调</param>
        /// <param name="onFail">订阅失败回调</param>
        public void RequestFeedSubscribe(Action onSuccess = null, Action<string> onFail = null)
        {
#if Ade_Debug
            IsFeedSubscribe = true;
            onSuccess?.Invoke();
            return;
#endif
            // 检查是否配置了contentIDs
            if (_AdeDataInfo.FeedContentIDs == null || _AdeDataInfo.FeedContentIDs.Count == 0)
            {
                Debug.LogError("[推荐流] FeedContentIDs未配置! 请在TTDataInfo中配置推荐流内容ID");
                onFail?.Invoke("FeedContentIDs未配置");
                return;
            }

            // 构建contentIDs数组
            var contentIDsArray = new JsonData();
            contentIDsArray.SetJsonType(JsonType.Array);
            foreach (var id in _AdeDataInfo.FeedContentIDs)
            {
                contentIDsArray.Add(id);
            }

            //var param = new JsonData
            //{
            //    ["type"] = "play",              // 订阅类型: play=直玩
            //    ["scene"] = 3,                  // 场景类型: 3=推荐流
            //    ["contentIDs"] = contentIDsArray  // 内容ID数组,需在抖音开放平台配置
            //};

            var param = new JsonData
            {
                ["type"] = "play",
                ["allScene"] = true,
            };

            Debug.Log($"[推荐流] 请求订阅 - ContentIDs: {contentIDsArray}");

            TT.RequestFeedSubscribe(param,
                (result) =>
                {
                    FeedResponse res = JsonUtility.FromJson<FeedResponse>(result.ToString());
                    if (res.success)
                    {
                        Debug.Log($"[推荐流] 订阅成功" + result);
                        IsFeedSubscribe = true;
                        onSuccess?.Invoke();
                    }
                },
                (errCode, errMsg) =>
                {
                    Debug.LogWarning($"[推荐流] 订阅失败 - 错误码:{errCode}, 错误信息:{errMsg}");
                    onFail?.Invoke(errMsg);
                });

        }
        public class FeedResponse
        {
            public bool success;
            public string errMsg;
        }

        /// <summary>
        /// 查询推荐流订阅状态
        /// </summary>
        /// <param name="onResult">结果回调(是否已订阅)</param>
        public void CheckFeedSubscribeStatus(Action<bool> onResult)
        {
#if UNITY_EDITOR || Ade_Debug
            onResult?.Invoke(IsFeedSubscribe);
            return;
#endif
            var param = new JsonData
            {
                ["type"] = "play",      // 订阅类型: play=直玩
                ["scene"] = 2,          // 场景类型: 3=推荐流
            };

            TT.CheckFeedSubscribeStatus(param,
                (result) =>
                {
                    bool isSubscribed = result.ContainsKey("status") && (bool)result["status"];
                    Debug.Log($"[推荐流] 订阅状态查询: {(isSubscribed ? "已订阅" : "未订阅")}");
                    IsFeedSubscribe = isSubscribed;
                    onResult?.Invoke(isSubscribed);
                },
                (errCode, errMsg) =>
                {
                    Debug.LogError($"[推荐流] 订阅状态查询失败 - 错误码:{errCode}, 错误信息:{errMsg}");
                    onResult?.Invoke(false);
                });
        }

        /// <summary>
        /// 查询推荐流未订阅则拉起订阅
        /// </summary>
        public void CheckAndRequestFeed()
        {
            LogManager.Log("查询推荐流未订阅则拉起订阅");
            CheckFeedSubscribeStatus((ison) =>
            {
                if (!ison)
                {
                    RequestFeedSubscribe();
                }
            });
        }

        /// <summary>
        /// 注册从feed流进入和退出
        /// </summary>
        public void OnFeedStatusChange(Action<FeedStatusEnum> FeedStatusChangeEnumAction)
        {
#if Ade_TT && !UNITY_EDITOR
            TT.OnFeedStatusChange((result) =>
            {
                LogManager.Log($"从Feed流中:{(result.Type.ToString() == "FeedEnter" ? "进入" : "退出")}");
                FeedStatusChangeEnumAction?.Invoke(result.Type);
                switch (result.Type)
                {
                    case FeedStatusEnum.FeedEnter:

                        break;
                    case FeedStatusEnum.FeedExit:

                        break;
                    default:
                        break;
                }
            });
#endif
        }

        /// <summary>
        /// 复访推荐流
        /// </summary>
        public void StoreFeedData()
        {
            LogManager.Log("复访推荐流单独上报");
            StoreFeedDataParam storeFeedData = new StoreFeedDataParam();
            // 期望 30s 后出卡
            var currentTime = DateTimeOffset.UtcNow;
            var milliseconds = currentTime.ToUnixTimeMilliseconds();
            var targetMilliSeconds = milliseconds + 30 * 1000;
            storeFeedData.ContentID = _AdeDataInfo.FeedRepeatContentID;
            storeFeedData.Scene = 3;
            storeFeedData.Status = 1;
            storeFeedData.Operator = ">=";
            storeFeedData.Extra = "";
            storeFeedData.RightValue = targetMilliSeconds.ToString();
            storeFeedData.LeftValue = "timeStampMs";

            storeFeedData.Fail = (info) =>
            {
                LogManager.Log("复访推荐流单独上报错误：" + info.ErrMsg);
            };
#if !UNITY_EDITOR && !Ade_Debug
            TT.StoreFeedData(storeFeedData);
#endif

        }
        /// <summary>
        /// 体力恢复复访推荐流
        /// </summary>
        public void StoreFeedDataforVit()
        {
            LogManager.Log("复访推荐流单独上报");
            StoreFeedDataParam storeFeedData = new StoreFeedDataParam();
            // 期望 30s 后出卡
            var currentTime = DateTimeOffset.UtcNow;
            var milliseconds = currentTime.ToUnixTimeMilliseconds();
            var targetMilliSeconds = milliseconds + 30 * 1000;
            storeFeedData.ContentID = _AdeDataInfo.FeedRepeatContentID;
            storeFeedData.Scene = 2;
            storeFeedData.Status = 1;
            storeFeedData.Operator = ">=";
            storeFeedData.Extra = "";
            storeFeedData.RightValue = targetMilliSeconds.ToString();
            storeFeedData.LeftValue = "timeStampMs";

            storeFeedData.Fail = (info) =>
            {
                LogManager.Log("复访推荐流单独上报错误：" + info.ErrMsg);
            };
#if !UNITY_EDITOR && !Ade_Debug
            TT.StoreFeedData(storeFeedData);
#endif

        }

        /// <summary>
        /// 推荐流数据统计 - 启动
        /// </summary>
        /// <param name="sceneType">场景类型</param>
        private void ReportFeedLaunch(FeedSceneType sceneType)
        {
            Dictionary<string, object> eventData = new Dictionary<string, object>
            {
                ["scene_type"] = sceneType.ToString(),
                ["timestamp"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
            };

            OnReportEvent(ReportName.feed_direct_launch, eventData);
        }

        /// <summary>
        /// 推荐流数据统计 - 场景加载
        /// </summary>
        /// <param name="sceneId">场景ID</param>
        /// <param name="loadTime">加载时长(毫秒)</param>
        public void ReportFeedSceneLoad(string sceneId, long loadTime)
        {
            Dictionary<string, object> eventData = new Dictionary<string, object>
            {
                ["scene_id"] = sceneId,
                ["load_time"] = loadTime
            };

            OnReportEvent(ReportName.feed_scene_load, eventData);
        }

        /// <summary>
        /// 推荐流数据统计 - 用户留存(复访版)
        /// </summary>
        /// <param name="day">留存天数(1=次日, 7=7日)</param>
        public void ReportFeedRetention(int day)
        {
            Dictionary<string, object> eventData = new Dictionary<string, object>
            {
                ["day"] = day,
                ["source"] = "feed_direct"
            };

            OnReportEvent(ReportName.feed_retention, eventData);
        }

        /// <summary>
        /// 推荐流数据统计 - 获客转化(获客版)
        /// </summary>
        public void ReportFeedAcquisitionConversion()
        {
            Dictionary<string, object> eventData = new Dictionary<string, object>
            {
                ["source"] = "feed_acquisition",
                ["timestamp"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
            };

            OnReportEvent(ReportName.acquisition_conversion, eventData);
        }
#endif

        #endregion
    }
}
