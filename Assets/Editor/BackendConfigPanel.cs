// BackendConfigPanel.cs (Rent_Pool)
// 编辑器内的 JCZW 后端配置拉取面板。只在编辑器里用，不参与打包。
//
// 菜单：RentPool ▸ 后端配置拉取
//   · 默认使用当前游戏配置中的环境和项目 ID。
//   · 管理后台按 project_id 查表，AppID 不参与查询。
//   · 玩家侧接口（游戏内任务列表、领奖）需要玩家 Bearer token，管理 token 不适用。
//   · 「任务配置」拉取结果会写进编辑器会话缓存，Play Mode 下任务面板用它预览后端任务表。
//
// 账号只保存在本次窗口会话的内存里，不写盘、不进日志。

using System;
using System.Text;
using System.Text.RegularExpressions;
using Ade_Framework.Configuration;
using Ade_Framework.Jczw;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;

namespace RentPool.EditorTools
{
    public sealed class BackendConfigPanel : EditorWindow
    {
        internal const string AchievementConfigSessionKey = "RentPool.BackendConfig.AchievementConfigs";

        private string apiBase = JczwApiConstants.DefaultApiBaseUrl;
        private long projectId;
        private string douyinAppId = string.Empty;
        private string username = string.Empty;
        private string password = string.Empty;
        private string token = string.Empty;
        private string loginHost = string.Empty;
        private string status = "未登录";
        private string result = string.Empty;
        private Vector2 scroll;
        private UnityWebRequest pending;
        private string pendingKind = string.Empty;
        private string pendingKey = string.Empty;

        [MenuItem("RentPool/后端配置拉取")]
        private static void Open()
        {
            GetWindow<BackendConfigPanel>("后端配置拉取");
        }

        private void OnEnable()
        {
            if (AdeGameConfigManager.TryGetCurrent(out AdeGameConfig game) && game.backend != null)
            {
                apiBase = game.backend.apiBaseUrl;
                projectId = game.backend.projectId;
                douyinAppId = game.douyin?.appId ?? string.Empty;
            }
            EditorApplication.update += Tick;
        }
        private void OnDisable()
        {
            EditorApplication.update -= Tick;
            if (pending != null) { pending.Abort(); pending.Dispose(); pending = null; }
        }

        private void Tick()
        {
            if (pending == null || !pending.isDone) return;
            UnityWebRequest request = pending;
            pending = null;
            string kind = pendingKind;
            pendingKind = string.Empty;
            string queryKey = pendingKey;
            pendingKey = string.Empty;

            string error = null;
            string response = string.Empty;
            if (request.result != UnityWebRequest.Result.Success)
                error = request.error + "（HTTP " + request.responseCode + "）";
            else if (request.responseCode >= 400)
                error = "HTTP " + request.responseCode + "：" + request.downloadHandler.text;
            else
                response = request.downloadHandler.text;
            request.Dispose();

            if (kind == "login")
            {
                if (error != null) { status = "登录失败：" + error; Repaint(); return; }
                Match match = Regex.Match(response, "\"token\"\\s*:\\s*\"([^\"]+)\"");
                status = match.Success ? "已登录（管理账号）" : "登录失败：响应里没有 token。";
                if (match.Success) token = match.Groups[1].Value;
                Repaint();
                return;
            }

            if (error != null) { status = "拉取失败：" + error; Repaint(); return; }
            Match total = Regex.Match(response, "\"total\"\\s*:\\s*(\\d+)");
            status = "「" + kind + "」已拉取" + (total.Success ? "，共 " + total.Groups[1].Value + " 条（本页最多 200）" : "。");
            result = Pretty(response);
            if (queryKey == "achievementConfigs")
            {
                SessionState.SetString(AchievementConfigSessionKey, response);
                TaskSystem.NotifyBackendConfigPreview();
            }
            Repaint();
        }

        private void Send(string url, string body, string authToken, string kind, string queryKey = "")
        {
            if (pending != null) { status = "上一个请求还没结束。"; Repaint(); return; }
            UnityWebRequest request = new UnityWebRequest(url, "POST");
            byte[] bytes = Encoding.UTF8.GetBytes(body);
            request.uploadHandler = new UploadHandlerRaw(bytes);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            request.SetRequestHeader("Accept", "application/json");
            if (!string.IsNullOrEmpty(authToken)) request.SetRequestHeader("Authorization", "Bearer " + authToken);
            request.timeout = 20;
            pending = request;
            pendingKind = kind;
            pendingKey = queryKey;
            status = "正在请求「" + kind + "」…";
            request.SendWebRequest();
        }

        private void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);

            EditorGUILayout.LabelField("JCZW 后端配置拉取（仅编辑器 / Rent_Pool）", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "管理账号可读取任务、抽奖、玩家任务完成等配置表；游戏内玩家接口需要玩家 token，两者不通用。" +
                "「任务配置」拉取后，Play Mode 的任务面板会显示后端任务表（仅编辑器，不打包）。",
                MessageType.Info);

            apiBase = EditorGUILayout.TextField("API 根地址", apiBase);
            projectId = EditorGUILayout.LongField("项目 ID", projectId);
            EditorGUILayout.LabelField("抖音 AppID（当前游戏配置）", douyinAppId);
            username = EditorGUILayout.TextField("账号", username);
            password = EditorGUILayout.PasswordField("密码", password);

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(pending != null))
                {
                    if (GUILayout.Button("登录")) Login();
                    if (GUILayout.Button("清除登录")) { token = string.Empty; status = "已清除登录。"; }
                }
            }
            EditorGUILayout.LabelField("状态", status);

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("配置表", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("任务配置")) Query("achievementConfigs", "任务配置");
                if (GUILayout.Button("抽奖配置")) Query("lotteryConfigs", "抽奖配置");
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("玩家任务完成")) Query("playerEventCompletions", "玩家任务完成");
                if (GUILayout.Button("券流水")) Query("couponLedger", "券流水");
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("项目信息")) Query("projects", "项目");
                if (GUILayout.Button("平台应用")) Query("platformApps", "平台应用");
            }

            EditorGUILayout.Space(8);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("复制结果")) GUIUtility.systemCopyBuffer = result;
                if (GUILayout.Button("清空结果"))
                {
                    result = string.Empty;
                    status = "已清空结果。";
                    SessionState.SetString(AchievementConfigSessionKey, string.Empty);
                    TaskSystem.NotifyBackendConfigPreview();
                }
            }
            result = EditorGUILayout.TextArea(result, GUILayout.MinHeight(360));

            EditorGUILayout.EndScrollView();
        }

        private void Login()
        {
            string host = Normalize(apiBase);
            if (!Uri.TryCreate(host, UriKind.Absolute, out Uri uri) || uri.Scheme != Uri.UriSchemeHttps)
            {
                status = "请输入 HTTPS API 根地址。";
                return;
            }
            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
            {
                status = "请输入管理账号和密码。";
                return;
            }
            token = string.Empty;
            loginHost = host;
            Send(host + "/api/admin/auth/login",
                "{\"username\":\"" + Escape(username) + "\",\"password\":\"" + Escape(password) + "\"}",
                null, "login");
            password = string.Empty;
        }

        private void Query(string key, string label)
        {
            if (string.IsNullOrEmpty(token) || Normalize(apiBase) != loginHost)
            { status = "请先登录当前后台。"; Repaint(); return; }
            if (key != "projects" && projectId <= 0)
            { status = "请输入有效的项目 ID。"; Repaint(); return; }
            string url = loginHost + "/api/admin/console/tables/" + key + "/query";
            string filters = key == "projects"
                ? "[]"
                : "[{\"field\":\"project_id\",\"operator\":\"EQ\",\"value\":\"" + projectId + "\"}]";
            string body = "{\"page\":1,\"page_size\":200,\"filters\":" + filters + "}";
            Send(url, body, token, label, key);
        }

        private static string Normalize(string url)
        {
            return string.IsNullOrWhiteSpace(url) ? JczwApiConstants.DefaultApiBaseUrl : url.Trim().TrimEnd('/');
        }

        private static string Escape(string value)
        {
            return (value ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"");
        }

        private static string Pretty(string json)
        {
            if (string.IsNullOrEmpty(json)) return string.Empty;
            var builder = new StringBuilder(json.Length + 64);
            int depth = 0;
            bool inString = false;
            bool escaped = false;
            foreach (char c in json)
            {
                if (inString)
                {
                    builder.Append(c);
                    if (escaped) escaped = false;
                    else if (c == '\\') escaped = true;
                    else if (c == '"') inString = false;
                    continue;
                }
                if (c == '"') { inString = true; builder.Append(c); continue; }
                if (c == '{' || c == '[') { depth++; builder.Append(c).Append('\n').Append(new string(' ', depth * 2)); continue; }
                if (c == '}' || c == ']') { depth = Math.Max(0, depth - 1); builder.Append('\n').Append(new string(' ', depth * 2)).Append(c); continue; }
                if (c == ',') { builder.Append(',').Append('\n').Append(new string(' ', depth * 2)); continue; }
                if (c == ':') { builder.Append(": "); continue; }
                builder.Append(c);
            }
            return builder.ToString();
        }
    }
}
