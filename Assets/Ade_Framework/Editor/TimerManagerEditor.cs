#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Ade_Framework;

[CustomEditor(typeof(TimerManager))]
public class TimerManagerEditor : Editor
{
    // 自定义富文本样式：绿色颜色显示
    private GUIStyle greenStyle;
    private bool showDebugInfo = true;  // 控制是否显示调试信息

    // 用于确保每一帧都刷新 Inspector
    private static bool isEditorUpdating = false;

    private void OnEnable()
    {
        greenStyle = new GUIStyle(EditorStyles.label)
        {
            richText = true
        };

        // 启动持续更新
        if (!isEditorUpdating)
        {
            isEditorUpdating = true;
            EditorApplication.update += Update;
        }
    }

    private void OnDisable()
    {
        // 停止持续更新
        if (isEditorUpdating)
        {
            isEditorUpdating = false;
            EditorApplication.update -= Update;
        }
    }

    // 持续刷新界面
    private void Update()
    {
        Repaint();  // 强制刷新 Inspector
    }

    public override void OnInspectorGUI()
    {
        // 先绘制默认的 Inspector 信息
        DrawDefaultInspector();

        TimerManager tm = (TimerManager)target;

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("【运行时调试信息】", EditorStyles.boldLabel);

        // 添加按钮来控制是否显示调试信息
        showDebugInfo = EditorGUILayout.Toggle("显示调试信息", showDebugInfo);

        // 仅在 Play 模式下显示运行时调试信息
        if (!Application.isPlaying)
        {
            EditorGUILayout.HelpBox("只有在 Play 模式下，才显示实时调试信息。", MessageType.Info);
            return;
        }

        if (showDebugInfo)
        {
            EditorGUILayout.LabelField("IsPlaying:", tm.IsPlaying.ToString());
            EditorGUILayout.LabelField("Time.timeScale:", Time.timeScale.ToString());
            EditorGUILayout.Space();

            // 显示当前帧时间和帧率
            float delta = Time.deltaTime;
            float fps = delta > 0f ? 1f / delta : 0f;
            EditorGUILayout.LabelField("当前帧时间:", delta.ToString("F4") + " 秒");
            EditorGUILayout.LabelField("当前帧率:", fps.ToString("F0") + " FPS");

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Update Actions", EditorStyles.boldLabel);
            if (tm.DebugUpdataActions != null)
            {
                foreach (var key in tm.DebugUpdataActions.Keys)
                {
                    EditorGUILayout.LabelField(" - " + key);
                }
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("LateUpdate Actions", EditorStyles.boldLabel);
            if (tm.DebugLateUpdataActions != null)
            {
                foreach (var key in tm.DebugLateUpdataActions.Keys)
                {
                    EditorGUILayout.LabelField(" - " + key);
                }
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("FixedUpdate Actions", EditorStyles.boldLabel);
            if (tm.DebugFixedUpdataActions != null)
            {
                foreach (var key in tm.DebugFixedUpdataActions.Keys)
                {
                    EditorGUILayout.LabelField(" - " + key);
                }
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("UNUpdata Actions", EditorStyles.boldLabel);
            if (tm.DebugUNUpdataActions != null)
            {
                foreach (var key in tm.DebugUNUpdataActions.Keys)
                {
                    EditorGUILayout.LabelField(" - " + key);
                }
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Controllable Countdowns", EditorStyles.boldLabel);
            if (tm.DebugControllableCountdowns != null)
            {
                foreach (KeyValuePair<string, TimerManager.Countdown> kvp in tm.DebugControllableCountdowns)
                {
                    var cd = kvp.Value;
                    float elapsed = cd.InitialDuration - cd.TimeLeft;
                    // 使用富文本显示绿色数字
                    string label = string.Format("{0} -- 剩余时间: <color=green>{1:F2}</color>， 已过时间: <color=green>{2:F2}</color>",
                        kvp.Key, cd.TimeLeft, elapsed);
                    EditorGUILayout.LabelField(label, greenStyle);
                }
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Uncontrollable Countdowns", EditorStyles.boldLabel);
            if (tm.DebugUncontrollableCountdowns != null)
            {
                foreach (KeyValuePair<string, TimerManager.Countdown> kvp in tm.DebugUncontrollableCountdowns)
                {
                    var cd = kvp.Value;
                    float elapsed = cd.InitialDuration - cd.TimeLeft;
                    string label = string.Format("{0} -- 剩余时间: <color=green>{1:F2}</color>， 已过时间: <color=green>{2:F2}</color>",
                        kvp.Key, cd.TimeLeft, elapsed);
                    EditorGUILayout.LabelField(label, greenStyle);
                }
            }
        }
    }
}
#endif
