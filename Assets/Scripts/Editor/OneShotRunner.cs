using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 一次性任务执行器：工程正被 Unity 编辑器占用时（跑不了 -batchmode），
/// 在工程根目录放一个 Temp/oneshot.txt（内容为「类型名.方法名」），
/// 编辑器刷新编译后会自动调用该静态方法，并把输出写到 Logs/oneshot.log。
/// 用完即删，不需要长期留在工程里。
/// </summary>
[InitializeOnLoad]
public static class OneShotRunner
{
    private const string SentinelPath = "Temp/oneshot.txt";
    private const string LogPath = "Logs/oneshot.log";
    private static double _nextPoll;

    static OneShotRunner()
    {
        Application.logMessageReceivedThreaded += OnLog;
        EditorApplication.update += Poll;
        EditorApplication.delayCall += Run;
    }

    private static void OnLog(string condition, string stackTrace, LogType type)
    {
        try
        {
            Directory.CreateDirectory("Logs");
            File.AppendAllText(LogPath,
                $"[{DateTime.Now:HH:mm:ss}] {type}: {condition}\n");
        }
        catch (Exception)
        {
            // 日志写入失败不影响主流程。
        }
    }

    /// <summary>每帧轮询一次指令文件：编辑器在 Play 模式下不会发生域重载，只能靠轮询触发。</summary>
    private static void Poll()
    {
        double now = EditorApplication.timeSinceStartup;
        if (now < _nextPoll) return;
        _nextPoll = now + 1.0;
        Run();
    }

    private static void Run()
    {
        try
        {
            if (!File.Exists(SentinelPath)) return;

            string spec = File.ReadAllText(SentinelPath).Trim();
            File.Delete(SentinelPath);
            if (string.IsNullOrEmpty(spec)) return;

            int dot = spec.LastIndexOf('.');
            string typeName = dot > 0 ? spec.Substring(0, dot) : "CommonUITemplateBuilder";
            string methodName = dot > 0 ? spec.Substring(dot + 1) : spec;

            Type target = FindType(typeName);
            if (target == null)
            {
                Debug.LogError("[OneShotRunner] type not found: " + typeName);
                return;
            }

            MethodInfo method = target.GetMethod(methodName,
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            if (method == null)
            {
                Debug.LogError("[OneShotRunner] method not found: " + spec);
                return;
            }

            Debug.Log("[OneShotRunner] running " + spec);
            method.Invoke(null, null);
            Debug.Log("[OneShotRunner] done " + spec);
        }
        catch (Exception e)
        {
            Debug.LogError("[OneShotRunner] failed: " + e);
        }
    }

    private static Type FindType(string fullName)
    {
        Type[] types = typeof(OneShotRunner).Assembly.GetTypes();
        for (int i = 0; i < types.Length; i++)
            if (types[i].FullName == fullName || types[i].Name == fullName)
                return types[i];
        return null;
    }
}
