using System;
using UnityEngine;

#if Ade_TT
using TTSDK;
#endif

namespace Ade_Framework.Jczw
{
    /// <summary>
    /// JCZW 小游戏平台剪贴板适配器。
    /// </summary>
    /// <remarks>
    /// 抖音正式运行环境使用 <c>TT.SetClipboardData</c>；Unity Editor 使用系统剪贴板便于本地测试。
    /// 平台未启用或能力不可用时返回受控错误，不会把待复制文本写入日志。
    /// </remarks>
    public static class JczwPlatformClipboard
    {
        /// <summary>
        /// 把指定文本写入当前平台剪贴板。
        /// </summary>
        /// <param name="text">待复制文本；调用方不得把该值写入日志或埋点。</param>
        /// <param name="onSuccess">平台确认复制成功后的回调。</param>
        /// <param name="onFailure">复制失败回调；参数为不包含待复制文本的安全错误说明。</param>
        public static void CopyText(
            string text,
            Action onSuccess,
            Action<string> onFailure)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                onFailure?.Invoke("Clipboard text is empty.");
                return;
            }

#if UNITY_EDITOR
            GUIUtility.systemCopyBuffer = text;
            onSuccess?.Invoke();
#elif Ade_TT && !Ade_Debug
            try
            {
                TT.SetClipboardData(
                    text,
                    (success, message) =>
                    {
                        if (success)
                        {
                            onSuccess?.Invoke();
                            return;
                        }

                        onFailure?.Invoke(NormalizeError(message));
                    });
            }
            catch (Exception)
            {
                onFailure?.Invoke("Douyin clipboard call failed unexpectedly.");
            }
#else
            onFailure?.Invoke("Clipboard is unavailable for the current build platform.");
#endif
        }

        /// <summary>
        /// 规范化平台剪贴板错误，不包含待复制文本。
        /// </summary>
        /// <param name="message">平台返回的错误说明。</param>
        /// <returns>可安全展示的非空错误说明。</returns>
        private static string NormalizeError(string message)
        {
            return string.IsNullOrWhiteSpace(message)
                ? "Douyin clipboard request failed."
                : message;
        }
    }
}
