using System;
using UnityEngine;

#if Ade_TT
using TTSDK;
#endif

namespace Ade_Framework
{
    public partial class AdeSDK
    {
        #region 录制 & 分享

#if Ade_TT
        /// <summary>
        /// 录屏组件
        /// </summary>
        private TTGameRecorder m_TTGameRecorder;
#endif

        Action<bool> RecordPlay;
        Action<VideoRecordState> RecordEnd;
        /// <summary>
        /// 开始 录屏
        /// </summary>
        /// <param name="play">true=开始成功</param>
        /// <param name="end"></param>
        public void OnVideoRecord(Action<bool> play, Action<VideoRecordState> end)
        {
            return;
            RecordPlay = play;
            RecordEnd = end;
#if UNITY_EDITOR && !Ade_TT && !Ade_WX

#elif Ade_TT
            if (m_TTGameRecorder.GetVideoRecordState() != TTGameRecorder.VideoRecordState.RECORD_STARTED)
            {
                m_TTGameRecorder.Start(true, 600, OnRecordStart, (errCode, errMsg) => { OnRecordError(); }, OnRecordTimeout);
            }
            else
            {
                LogManager.Log("Recorder is started");
            }
#elif Ade_WX

#endif

            LogManager.Log("开始录制", Color.gray);
        }

        /// <summary>
        /// 停止录屏
        /// </summary>
        public void OnStopButtonTapped()
        {
#if UNITY_EDITOR && !Ade_TT && !Ade_WX

#elif Ade_TT
            //m_TTGameRecorder.Stop(OnRecordComplete, (errCode, errMsg) => { OnRecordErrorCallback(); });
#elif Ade_WX

#endif
        }

        void OnRecordStart()
        {
            RecordPlay?.Invoke(true);
            RecordPlay = null;
            LogManager.Log("OnRecordStart");
        }
        void OnRecordError()
        {
            RecordPlay?.Invoke(false);
            RecordPlay = null;
            RecordEnd = null;
            LogManager.LogError("OnRecordError");
        }
        void OnRecordTimeout(string videoPath)
        {
            RecordVideoPath = videoPath;
            RecordEnd?.Invoke(VideoRecordState.RECORD_COMPLETED);
            RecordEnd = null;

        }

        void OnRecordComplete(string videoPath)
        {
            RecordVideoPath = videoPath;
            RecordEnd?.Invoke(VideoRecordState.RECORD_COMPLETED);
            RecordEnd = null;

        }

        void OnRecordErrorCallback()
        {
            RecordEnd?.Invoke(VideoRecordState.RECORD_COMPLETED);
            RecordEnd = null;
            Debug.Log("OnRecordErrorCallback");
        }

        /// <summary>
        /// 获取录屏状态
        /// </summary>
        /// <returns></returns>
        public VideoRecordState GetVideoRecordState()
        {
#if Ade_Debug
              return VideoRecordState.RECORD_ERROR;
#elif !Ade_TT && !Ade_WX
              return VideoRecordState.RECORD_ERROR;
#elif Ade_TT
            return (VideoRecordState)m_TTGameRecorder.GetVideoRecordState();

#elif Ade_WX
              return VideoRecordState.RECORD_ERROR;
#endif
        }

        /// <summary>
        /// 获取录屏长度
        /// </summary>
        /// <returns></returns>
        public int GetVideoRecordDuration()
        {
#if Ade_Debug
              return 0;
#elif !Ade_TT && !Ade_WX
              return 0;
#elif Ade_TT
                return 99;

#elif Ade_WX
              return 0;
#endif
        }
        string RecordVideoPath;
        /// <summary>
        /// 分享录屏
        /// </summary>
        /// <param name="action"></param>
        public void RecordVideoTestShare(Action<bool> action)
        {
            RecordVideoTestShareBack = action;
#if Ade_Debug
            action?.Invoke(true);
            RecordVideoTestShareBack = null;
#elif UNITY_EDITOR && !Ade_TT && !Ade_WX

#elif Ade_TT
            LogManager.Log(GetVideoRecordState());
            m_TTGameRecorder.ShareVideo(OnShareVideoSuccess, OnShareVideoFailed, OnShareVideoCancelled);
            Debug.Log("转发id" + _AdeDataInfo.ShareId);
            //var param = new JsonData
            //{
            //    ["query"] = "",
            //    ["channel"] = "video",
            //    ["templateId"] = _AdeDataInfo.ShareId,
            //    ["extra"] =
            //    {
            //    ["videoPath"] = m_TTGameRecorder.
            //    }
            //}; //m_TTGameRecorder
            //TT.ShareAppMessage(param);
#elif Ade_WX

#endif

        }
        Action<bool> RecordVideoTestShareBack;
        private void OnShareVideoCancelled()
        {
            RecordVideoTestShareBack?.Invoke(false);
            RecordVideoTestShareBack = null;
            LogManager.Log("OnShareVideoCancelled");
        }

        private void OnShareVideoFailed<T>(T tt)
        {
            RecordVideoTestShareBack?.Invoke(false);
            RecordVideoTestShareBack = null;
            LogManager.Log($"OnShareVideoFailed - errMsg: {tt}");
        }

        private void OnShareVideoSuccess<T>(T tt)
        {
            RecordVideoTestShareBack?.Invoke(true);
            RecordVideoTestShareBack = null;
            LogManager.Log("OnShareVideoSuccess");
        }

        #endregion
    }
}

// 摘要:
/// <summary>
///    录屏状态枚举
/// </summary>
public enum VideoRecordState
{
    /// <summary>
    ///    录制开始中
    /// </summary>
    RECORD_STARTING,
    //
    // 摘要:
    /// <summary>
    ///     录制已开始
    /// </summary>
    RECORD_STARTED,
    //
    // 摘要:
    /// <summary>
    ///     录制暂停中
    /// </summary>
    RECORD_PAUSING,
    //
    // 摘要:
    /// <summary>
    ///     录制已暂停
    /// </summary>
    RECORD_PAUSED,
    //
    // 摘要:
    /// <summary>
    ///     录制停止中
    /// </summary>
    RECORD_STOPING,
    //
    // 摘要:
    /// <summary>
    ///     录制已停止
    /// </summary>
    RECORD_STOPED,
    //
    // 摘要:
    /// <summary>
    ///     录制结束
    /// </summary>
    RECORD_COMPLETED,
    //
    // 摘要:
    /// <summary>
    ///     录制错误
    /// </summary>
    RECORD_ERROR,
    //
    // 摘要:
    /// <summary>
    ///     录制的视频时长太短
    /// </summary>
    RECORD_VIDEO_TOO_SHORT
}
