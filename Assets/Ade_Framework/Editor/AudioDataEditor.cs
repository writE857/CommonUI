using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(AudioData))]
public class AudioDataEditor : Editor
{
    private static string className = "AudioDataNameClass";
    public override void OnInspectorGUI()
    {
        // 绘制原始Inspector界面
        DrawDefaultInspector();

        // 拿到目标对象
        AudioData audioData = (AudioData)target;

        GUILayout.Space(10);
        EditorGUILayout.LabelField("🎵 自定义操作", EditorStyles.boldLabel);

        if (GUILayout.Button("打印所有音效名称"))
        {
            foreach (var sound in audioData.sounds)
            {
                Debug.Log($"音效名: {sound.name}");
            }
        }

        if (GUILayout.Button("初始化默认音量"))
        {
            foreach (var sound in audioData.sounds)
            {
                sound.volume = 1f;
                sound.pitch = 1f;
            }

            // 标记已修改
            EditorUtility.SetDirty(audioData);
            Debug.Log("音效数据已重置！");
        }

        if (GUILayout.Button("更新Name代码"))
        {
            GeneratorClass(audioData);
        }
    }
    void GeneratorClass(AudioData audioData) 
    {
        List<string> list = new List<string>();
        foreach (var item in audioData.sounds)
        {
            list.Add(item.name);
        }
        CodeGenerator.GenerateStaticClassFile(className, list);
    }
}
