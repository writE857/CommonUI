using UnityEngine;

namespace Ade_Framework.Jczw
{
    /// <summary>
    /// JCZW 会话存储接口。
    /// </summary>
    public interface IJczwSessionStore
    {
        /// <summary>
        /// 保存指定平台的登录会话。
        /// </summary>
        /// <param name="platform">会话所属平台。</param>
        /// <param name="session">需要保存的登录会话。</param>
        void Save(JczwPlatform platform, JczwSession session);

        /// <summary>
        /// 尝试读取指定平台的本地登录会话。
        /// </summary>
        /// <param name="platform">需要读取的平台。</param>
        /// <param name="session">读取成功时返回本地会话。</param>
        /// <returns>存在可解析会话时返回 <see langword="true"/>。</returns>
        bool TryLoad(JczwPlatform platform, out JczwSession session);

        /// <summary>
        /// 清理指定平台的本地登录会话。
        /// </summary>
        /// <param name="platform">需要清理的平台。</param>
        void Clear(JczwPlatform platform);
    }

    /// <summary>
    /// 基于项目 PlayerPrefsManager 的开发期会话存储。
    /// </summary>
    /// <remarks>
    /// 微信和抖音使用不同 key，避免跨平台复用 token。正式包可通过
    /// <see cref="IJczwSessionStore"/> 替换为平台安全存储或加密存储插件。
    /// </remarks>
    public sealed class PlayerPrefsJczwSessionStore : IJczwSessionStore
    {
        /// <summary>
        /// PlayerPrefs 会话键名前缀。
        /// </summary>
        private const string SessionKeyPrefix = "JCZW_SESSION_";

        /// <summary>
        /// 保存指定平台的登录会话到当前平台本地存储。
        /// </summary>
        /// <param name="platform">会话所属平台。</param>
        /// <param name="session">需要保存的登录会话。</param>
        public void Save(JczwPlatform platform, JczwSession session)
        {
            if (session == null)
            {
                Clear(platform);
                return;
            }

            PlayerPrefsManager.SetString(BuildSessionKey(platform), JsonUtility.ToJson(session));
            JczwLog.Info("Session", string.Format(
                "SAVE platform={0} projectId={1} userId={2} expiresAt={3}",
                session.platform,
                session.project_id,
                session.user_id,
                session.expires_at_unix_seconds));
        }

        /// <summary>
        /// 从当前平台本地存储尝试读取指定平台的登录会话。
        /// </summary>
        /// <param name="platform">需要读取的平台。</param>
        /// <param name="session">读取成功时返回本地会话。</param>
        /// <returns>存在可解析会话时返回 <see langword="true"/>。</returns>
        public bool TryLoad(JczwPlatform platform, out JczwSession session)
        {
            session = null;
            string key = BuildSessionKey(platform);

            string json = PlayerPrefsManager.GetString(key, string.Empty);
            if (string.IsNullOrEmpty(json))
            {
                JczwLog.Info("Session", "LOAD_MISS platform=" + platform);
                return false;
            }

            try
            {
                session = JsonUtility.FromJson<JczwSession>(json);
                if (session != null)
                {
                    JczwLog.Info("Session", string.Format(
                        "LOAD_SUCCESS platform={0} projectId={1} userId={2} expiresAt={3} usable={4}",
                        session.platform,
                        session.project_id,
                        session.user_id,
                        session.expires_at_unix_seconds,
                        session.IsUsable));
                }

                return session != null;
            }
            catch
            {
                session = null;
                JczwLog.Warning("Session", "LOAD_PARSE_FAIL platform=" + platform);
                return false;
            }
        }

        /// <summary>
        /// 清空当前平台的本地登录会话。
        /// </summary>
        /// <param name="platform">需要清理的平台。</param>
        public void Clear(JczwPlatform platform)
        {
            PlayerPrefsManager.SetString(BuildSessionKey(platform), string.Empty);
            JczwLog.Info("Session", "CLEAR platform=" + platform);
        }

        /// <summary>
        /// 构建平台隔离的 PlayerPrefs 键名。
        /// </summary>
        /// <param name="platform">会话所属平台。</param>
        /// <returns>平台专用的会话键名。</returns>
        private static string BuildSessionKey(JczwPlatform platform)
        {
            return SessionKeyPrefix + (platform == JczwPlatform.Wechat ? "WECHAT" : "DOUYIN");
        }
    }
}
