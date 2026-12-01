using System;
using System.Collections;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using LitJson;

namespace Ade_Framework.Jczw
{
    /// <summary>比较玩法快照，忽略服务端维护的顶层邀请字段；未知字段仍参与比较。</summary>
    internal static class JczwUserDataComparison
    {
        private static readonly HashSet<string> InviteFields = new HashSet<string>(StringComparer.Ordinal)
        {
            "invite_metadata_version", "invite_metadata_only", "invite_token",
            "invite_token_revoked_at", "invited_user_ids", "invited_by_user_id",
            "invite_attribution_id"
        };

        internal static string GameplayFingerprint(string json)
        {
            try
            {
                JsonData root = JsonMapper.ToObject(json);
                if (root == null || !root.IsObject)
                    return null;
                var canonical = new StringBuilder();
                Append(new JsonWriter(canonical), root, true);
                using (var hash = SHA256.Create())
                    return Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(canonical.ToString())));
            }
            catch
            {
                return null;
            }
        }

        private static void Append(JsonWriter output, JsonData value, bool root = false)
        {
            if (value == null)
            {
                output.Write((string)null);
                return;
            }
            if (value.IsObject)
            {
                var keys = new List<string>();
                foreach (string key in ((IDictionary)value).Keys)
                    if (!root || !InviteFields.Contains(key))
                        keys.Add(key);
                keys.Sort(StringComparer.Ordinal);
                output.WriteObjectStart();
                foreach (string key in keys)
                {
                    output.WritePropertyName(key);
                    Append(output, value[key]);
                }
                output.WriteObjectEnd();
            }
            else if (value.IsArray)
            {
                output.WriteArrayStart();
                for (int i = 0; i < value.Count; i++)
                {
                    Append(output, value[i]);
                }
                output.WriteArrayEnd();
            }
            else
                value.ToJson(output);
        }
    }
}
