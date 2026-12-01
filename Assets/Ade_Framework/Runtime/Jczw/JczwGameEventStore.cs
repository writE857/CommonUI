using System;
using UnityEngine;

namespace Ade_Framework.Jczw
{
    [Serializable]
    public sealed class JczwPendingAchievementClaim
    {
        public int task_id;
        public string client_event_id;
        public long project_id;
        public long user_id;
        public string platform;
        public long created_at_unix_seconds;

        public bool IsValid
        {
            get
            {
                return task_id > 0
                    && IsValidClientEventId(client_event_id)
                    && project_id > 0L
                    && user_id > 0L
                    && !string.IsNullOrWhiteSpace(platform)
                    && created_at_unix_seconds > 0L;
            }
        }

        public bool BelongsTo(JczwSession session)
        {
            return session != null
                && user_id == session.user_id
                && project_id == session.project_id
                && string.Equals(platform, session.platform, StringComparison.Ordinal);
        }

        private static bool IsValidClientEventId(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length > 64)
            {
                return false;
            }

            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (!(c >= 'A' && c <= 'Z')
                    && !(c >= 'a' && c <= 'z')
                    && !(c >= '0' && c <= '9')
                    && c != '.' && c != '_' && c != ':' && c != '-')
                {
                    return false;
                }
            }

            return true;
        }
    }

    public interface IJczwPendingAchievementClaimStore
    {
        void Save(JczwPlatform platform, JczwPendingAchievementClaim pendingClaim);
        bool TryLoad(JczwPlatform platform, out JczwPendingAchievementClaim pendingClaim);
        void Clear(JczwPlatform platform);
    }

    public sealed class PlayerPrefsJczwPendingAchievementClaimStore : IJczwPendingAchievementClaimStore
    {
        private const string PendingClaimKeyPrefix = "JCZW_PENDING_ACHIEVEMENT_CLAIM_";

        public void Save(JczwPlatform platform, JczwPendingAchievementClaim pendingClaim)
        {
            if (pendingClaim == null || !pendingClaim.IsValid)
            {
                Clear(platform);
                return;
            }

            PlayerPrefsManager.SetString(BuildKey(platform), JsonUtility.ToJson(pendingClaim));
            JczwLog.Info("Achievement", string.Format(
                "PENDING_SAVE platform={0} projectId={1} userId={2} taskId={3}",
                pendingClaim.platform,
                pendingClaim.project_id,
                pendingClaim.user_id,
                pendingClaim.task_id));
        }

        public bool TryLoad(JczwPlatform platform, out JczwPendingAchievementClaim pendingClaim)
        {
            pendingClaim = null;
            string json = PlayerPrefsManager.GetString(BuildKey(platform), string.Empty);
            if (string.IsNullOrEmpty(json))
            {
                return false;
            }

            try
            {
                pendingClaim = JsonUtility.FromJson<JczwPendingAchievementClaim>(json);
                if (pendingClaim == null || !pendingClaim.IsValid)
                {
                    Clear(platform);
                    pendingClaim = null;
                    return false;
                }

                return true;
            }
            catch
            {
                Clear(platform);
                pendingClaim = null;
                return false;
            }
        }

        public void Clear(JczwPlatform platform)
        {
            PlayerPrefsManager.SetString(BuildKey(platform), string.Empty);
            JczwLog.Info("Achievement", "PENDING_CLEAR platform=" + platform);
        }

        private static string BuildKey(JczwPlatform platform)
        {
            return PendingClaimKeyPrefix
                + (platform == JczwPlatform.Wechat ? "WECHAT" : "DOUYIN");
        }
    }
}
