using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using Ade_Framework.Configuration;

#if Ade_TT
using TTSDK;
#else

#endif

namespace Ade_Framework
{
    public static class PlayerPrefsManager
    {
        #region 设置相关
        /// <summary>
        /// 保存设置
        /// </summary>
        /// <param name="key">加密密钥</param>
        /// <param name="autoSaveSetting">是否自动保存</param>
        /// <param name="encryption">是否开启加密</param>
        public static void Configure(string key, bool autoSaveSetting = true, bool encryption = false)
        {
            encryptionKey = key;
            autoSave = autoSaveSetting;

        }

        #endregion
        private static string encryptionKey = "your-secure-key-123"; // 加密密钥
        /// <summary>
        /// 是否自动保存
        /// </summary>
        private static bool autoSave = true;



        #region 基础数据类型支持
        public static void SetInt(string key, int value)
        {
            SetValue(key, value.ToString());
        }

        public static int GetInt(string key, int defaultValue = 0)
        {
            return int.Parse(GetValue(key, defaultValue.ToString()));
        }

        public static void SetFloat(string key, float value)
        {
            SetValue(key, value.ToString());
        }

        public static float GetFloat(string key, float defaultValue = 0f)
        {
            return float.Parse(GetValue(key, defaultValue.ToString()));
        }

        public static void SetString(string key, string value)
        {
            SetValue(key, value);
        }

        public static string GetString(string key, string defaultValue = "")
        {
            return GetValue(key, defaultValue);
        }

        public static void SetBool(string key, bool value)
        {
            SetValue(key, value ? "1" : "0");
        }

        public static bool GetBool(string key, bool defaultValue = false)
        {
            string val = GetValue(key, defaultValue ? "1" : "0");
            return val == "1";
        }
        #endregion

        #region 扩展数据类型支持
        public static void SetVector3(string key, Vector3 value)
        {
            SetValue(key, $"{value.x},{value.y},{value.z}");
        }

        public static Vector3 GetVector3(string key, Vector3 defaultValue = default)
        {
            string[] parts = GetValue(key, $"{defaultValue.x},{defaultValue.y},{defaultValue.z}").Split(',');
            return new Vector3(
                float.Parse(parts[0]),
                float.Parse(parts[1]),
                float.Parse(parts[2])
            );
        }

        public static void SetColor(string key, Color value)
        {
            SetValue(key, ColorUtility.ToHtmlStringRGBA(value));
        }

        public static Color GetColor(string key, Color defaultValue = default)
        {
            if (!ColorUtility.TryParseHtmlString("#" + GetValue(key, ""), out Color color))
                return defaultValue;
            return color;
        }

        /// <summary>
        /// 保存 int类型列表
        /// </summary>
        /// <param name="key"></param>
        /// <param name="list"></param>
        public static void SetListInt(string key, List<int> list)
        {
            SetValue(key, string.Join(",", list));
        }
        /// <summary>
        /// 获取int类型列表
        /// </summary>
        /// <param name="key"></param>
        /// <returns></returns>
        public static List<int> GetListInt(string key, List<int> list = null)
        {
            if (list == null) return new List<int>();
            string aa = GetValue(key, string.Join(",", list));
            if (string.IsNullOrEmpty(aa)) return new List<int>();
            return aa.Split(',').Select(int.Parse).ToList();
        }

        // 从 PlayerPrefs 读取枚举值
        public static T GetEnum<T>(string key, T defaultValue) where T : Enum
        {
            int enumValue = GetInt(key, Convert.ToInt32(defaultValue));
            return (T)Enum.ToObject(typeof(T), enumValue);
        }

        // 保存枚举值到 PlayerPrefs
        public static void SetEnum<T>(string key, T enumValue) where T : Enum
        {
            SetInt(key, Convert.ToInt32(enumValue));
        }
        #endregion

        #region 对象类型支持

        /// <summary>
        /// 读取对象数据
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="key"></param>
        /// <returns></returns>
        public static T LoadData<T>(string key)
        {
            string jsonData = GetValue(key, null);
            T loadData = default;
            if (!string.IsNullOrEmpty(jsonData))
            {
                try
                {
                    loadData = LitJsonManager.Instance.ToData<T>(jsonData);
                }
                catch
                {
                    LogManager.Log(key + "数据解析失败，请检查数据格式是否正确");
                }
            }
            return loadData;
        }

        /// <summary>
        /// 保存对象数据
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="key"></param>
        /// <param name="data">(数据类，列表{数值,枚举，键值对，类，字符}，键值对)</param>
        public static void SaveData<T>(string key, T data)
        {
            string jsonData = LitJsonManager.Instance.ToJson<T>(data);
            SetValue(key, jsonData);
        }
        #endregion


        #region 加密处理
        
        private static void SetValue(string key, string value)
        {
            string processedKey = AdeGameConfigManager.GetStorageKey(key);
            string processedValue = value;
#if Ade_TT && !UNITY_EDITOR

            TT.PlayerPrefs.SetString(processedKey, processedValue);
            TT.PlayerPrefs.Save();
#else
            PlayerPrefs.SetString(processedKey, processedValue);
            if (autoSave) Save();
#endif
        }

        private static string GetValue(string key, string defaultValue)
        {
#if Ade_TT && !UNITY_EDITOR
            string processedKey = AdeGameConfigManager.GetStorageKey(key);
            string value = TT.PlayerPrefs.GetString(processedKey, defaultValue);
            string processedValue = string.Empty;
            if (!string.IsNullOrEmpty(value))
            {
                processedValue = value;
            }
            return processedValue;
#else
            string processedKey = AdeGameConfigManager.GetStorageKey(key);
            string value = PlayerPrefs.GetString(processedKey, defaultValue);
            string processedValue = string.Empty;
            if (!string.IsNullOrEmpty(value))
            {
                processedValue =  value;
            }
            return processedValue;
#endif

        }

        #endregion

        #region 读取保存
        /// <summary>
        /// 判断给定的键 是否保存
        /// </summary>
        /// <param name="key"></param>
        /// <returns></returns>
        public static bool HasKey(string key)
        {
#if Ade_TT && !UNITY_EDITOR
            return TT.PlayerPrefs.HasKey(AdeGameConfigManager.GetStorageKey(key));
#else
            return PlayerPrefs.HasKey(AdeGameConfigManager.GetStorageKey(key));
#endif
        }

        public static void DeleteKey(string key)
        {
#if Ade_TT && !UNITY_EDITOR
            TT.PlayerPrefs.DeleteKey(AdeGameConfigManager.GetStorageKey(key));
#else
            PlayerPrefs.DeleteKey(AdeGameConfigManager.GetStorageKey(key));
#endif
            if (autoSave) Save();
        }

        public static void DeleteAll()
        {
#if Ade_TT && !UNITY_EDITOR
            TT.PlayerPrefs.DeleteAll();
#else
            PlayerPrefs.DeleteAll();
#endif
            if (autoSave) Save();
        }
        public static void Save()
        {
#if Ade_TT && !UNITY_EDITOR
            TT.PlayerPrefs.Save();
#else
            PlayerPrefs.Save();
#endif
        }
        #endregion
    }
}



