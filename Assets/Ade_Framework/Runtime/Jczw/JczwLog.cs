using UnityEngine;

namespace Ade_Framework.Jczw
{
    /// <summary>
    /// JCZW 开发者工具日志入口。
    /// </summary>
    /// <remarks>
    /// 日志只允许输出流程状态和非敏感业务字段，禁止传入平台 code、token、
    /// Authorization 请求头、openid、unionid、绑定码或完整响应正文。
    /// </remarks>
    public static class JczwLog
    {
        /// <summary>
        /// 获取或设置是否输出 JCZW 日志；开发联调阶段默认开启。
        /// </summary>
        public static bool Enabled { get; set; } = true;

        /// <summary>
        /// 输出普通流程日志。
        /// </summary>
        /// <param name="category">日志分类，例如 Auth、HTTP、SDK 或 Session。</param>
        /// <param name="message">不包含敏感数据的日志内容。</param>
        public static void Info(string category, string message)
        {
            if (Enabled)
            {
                Debug.Log(Format(category, message));
            }
        }

        /// <summary>
        /// 输出流程警告日志。
        /// </summary>
        /// <param name="category">日志分类。</param>
        /// <param name="message">不包含敏感数据的警告内容。</param>
        public static void Warning(string category, string message)
        {
            if (Enabled)
            {
                Debug.LogWarning(Format(category, message));
            }
        }

        /// <summary>
        /// 输出流程错误日志。
        /// </summary>
        /// <param name="category">日志分类。</param>
        /// <param name="message">不包含敏感数据的错误内容。</param>
        public static void Error(string category, string message)
        {
            if (Enabled)
            {
                LogManager.Log(Format(category, message));
            }
        }

        /// <summary>
        /// 构建统一的开发者工具日志前缀。
        /// </summary>
        /// <param name="category">日志分类。</param>
        /// <param name="message">日志正文。</param>
        /// <returns>带 JCZW 分类前缀的日志文本。</returns>
        private static string Format(string category, string message)
        {
            string safeCategory = string.IsNullOrEmpty(category) ? "General" : category;
            return "[JCZW][" + safeCategory + "] " + message;
        }
    }
}
