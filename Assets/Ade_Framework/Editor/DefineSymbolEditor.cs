using UnityEditor;
using UnityEngine;
using System.Collections.Generic;
using System.Linq;

public class DefineSymbolEditor : EditorWindow
{
    public class PresetData
    {
        public string[] symbols;
    }

    private string newSymbol = "";
    private List<string> currentSymbols = new();
    private List<string> editedSymbols = new();
    private Vector2 scrollPos;

    private Dictionary<string, PresetData> presets = new()
    {
        { "Debug模式", new PresetData {
                symbols = new[] { "Ade_Debug" }
            }
        },
        { "微信", new PresetData {
                symbols = new[] { "Ade_WX" }
            }
        },
        { "抖音", new PresetData {
                symbols = new[] { "Ade_TT" }
            }
        },
        { "快手", new PresetData {
                symbols = new[] { "Ade_KS" }
            }
        },
        { "哔哩哔哩", new PresetData {
                symbols = new[] { "Ade_BiliBili" }
            }
        },
    };

    [MenuItem("Ade_Tools/宏 编辑器")]
    public static void ShowWindow() => GetWindow<DefineSymbolEditor>("宏定义编辑器");

    private void OnEnable() => LoadSymbols();

    private void OnGUI()
    {
        GUILayout.Label("当前平台：" + EditorUserBuildSettings.selectedBuildTargetGroup, EditorStyles.boldLabel);
        EditorGUILayout.Space(10);

        GUILayout.Label("预设宏配置", EditorStyles.boldLabel);
        DrawPresetButtons();

        EditorGUILayout.Space(10);
        GUILayout.Label("当前宏定义（编辑中）", EditorStyles.boldLabel);
        scrollPos = EditorGUILayout.BeginScrollView(scrollPos);
        for (int i = 0; i < editedSymbols.Count; i++)
        {
            EditorGUILayout.BeginHorizontal();
            editedSymbols[i] = EditorGUILayout.TextField(editedSymbols[i]);
            if (GUILayout.Button("删除", GUILayout.Width(60)))
            {
                editedSymbols.RemoveAt(i);
                i--;
            }
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.EndScrollView();

        EditorGUILayout.Space(10);
        GUILayout.Label("添加新宏", EditorStyles.boldLabel);
        EditorGUILayout.BeginHorizontal();
        newSymbol = EditorGUILayout.TextField(newSymbol);
        if (GUILayout.Button("添加", GUILayout.Width(60)))
        {
            if (!string.IsNullOrEmpty(newSymbol) && !editedSymbols.Contains(newSymbol))
            {
                editedSymbols.Add(newSymbol);
                newSymbol = "";
            }
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(10);
        if (GUILayout.Button("保存宏定义", GUILayout.Height(30)))
        {
            SaveSymbols();
        }
    }

    void DrawPresetButtons()
    {
        foreach (var kv in presets)
        {
            var name = kv.Key;
            var preset = kv.Value;

            if (GUILayout.Button("切换宏: " + name))
                ApplyPresetSymbols(preset, overrideAll: name != "Debug模式");
        }
    }

    void ApplyPresetSymbols(PresetData preset, bool overrideAll)
    {
        if (overrideAll)
            editedSymbols = preset.symbols.ToList();
        else
        {
            foreach (var symbol in preset.symbols)
            {
                if (!editedSymbols.Contains(symbol))
                    editedSymbols.Add(symbol);
            }
        }

        Debug.Log($"🧩 {(overrideAll ? "切换" : "叠加")}宏定义：{string.Join(", ", preset.symbols)}（仅更新编辑器）");
    }

    void LoadSymbols()
    {
        BuildTargetGroup targetGroup = EditorUserBuildSettings.selectedBuildTargetGroup;
        string symbolStr = PlayerSettings.GetScriptingDefineSymbolsForGroup(targetGroup);
        currentSymbols = symbolStr.Split(';').Where(s => !string.IsNullOrWhiteSpace(s)).ToList();
        editedSymbols = new List<string>(currentSymbols);
    }

    void SaveSymbols()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            Debug.LogWarning("⚠ Unity 正在编译或刷新资源，请稍后再试！");
            return;
        }

        BuildTargetGroup targetGroup = EditorUserBuildSettings.selectedBuildTargetGroup;
        string newDefine = string.Join(";", editedSymbols.Distinct());

        EditorApplication.delayCall += () =>
        {
            PlayerSettings.SetScriptingDefineSymbolsForGroup(targetGroup, newDefine);
            Debug.Log("✅ 宏定义已保存：" + newDefine);
            currentSymbols = new List<string>(editedSymbols);
        };
    }
}
