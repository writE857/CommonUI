using System.Collections;
using System.Collections.Generic;
using System.IO;

using UnityEditor;
using UnityEngine;

public class LoadingViewer : EditorWindow
{
    static List<string> LoseResources = new List<string>() { "ABPathData", "ResourcesPathData", "NotDynamic" , "EditorImages" };

    private static string className = "PathDataNameClass";

    [MenuItem("AdeTools/load/Resources 资源路径保存")]
    static void Res_Load()
    {
        string[] folderPath = new string[]
        {
            AdeFrameworkEditorPaths.Resources,
            AdeFrameworkEditorPaths.SampleResources,
        };
        List<string> resourceName = new List<string>();
        List<string> resourcePath = new List<string>();

        for (int i = 0; i < folderPath.Length; i++)
        {
            if (!AssetDatabase.IsValidFolder(folderPath[i])) continue;
            string[] guids = AssetDatabase.FindAssets("", new[] { folderPath[i] });

            foreach (var guid in guids)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                // 检查是否在 NotDynamic 文件夹内
                if (assetPath.Contains("/NotDynamic/"))
                {
                    continue;
                }


                string assetName = System.IO.Path.GetFileNameWithoutExtension(assetPath);
                if (!Directory.Exists(assetPath) && !LoseResources.Contains(assetName) && !LoseResources.Contains(assetPath))
                {
                    assetPath = Path.ChangeExtension(assetPath, null);
                    assetPath = assetPath.Substring((folderPath[i] + "/").Length);

                    resourceName.Add(assetName);
                    resourcePath.Add(assetPath);
                    Debug.Log(assetName + ": " + assetPath);
                }
            }
        }

        PathData data = Resources.Load<PathData>("ScriptableObject/ResourcesPathData");
        data.resourceName.Clear();
        data.resourceName = resourceName;
        data.resourcePath.Clear();
        data.resourcePath = resourcePath;

        //
        List<string> validNames = new List<string>();
        foreach (var name in resourceName)
        {
            if (IsValidIdentifier(name))
            {
                validNames.Add(name);
            }
            else
            {
                Debug.LogWarning($"资源名 \"{name}\" 不合法，跳过生成常量。");
            }
        }

        CodeGenerator.GenerateStaticClassFile(className, validNames);
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    [MenuItem("AdeTools/load/AB包 资源路径保存")]
    static void AB_Load()
    {
        string folderPath = "Assets/GameData";
        string[] guids = AssetDatabase.FindAssets("", new[] { folderPath });

        List<string> resourceName = new List<string>();
        List<string> resourcePath = new List<string>();

        foreach (var guid in guids)
        {
            string assetPath = AssetDatabase.GUIDToAssetPath(guid);

            // 检查是否在 NotDynamic 文件夹内
            if (assetPath.Contains("/NotDynamic/"))
            {
                continue;
            }

            string assetName = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            if (!Directory.Exists(assetPath) && !LoseResources.Contains(assetName))
            {
                assetPath = Path.ChangeExtension(assetPath, null);
                assetPath = assetPath.Substring((folderPath + "/").Length);

                resourceName.Add(assetName);
                resourcePath.Add(assetPath);
                Debug.Log(assetName + ": " + assetPath);
            }
        }

        PathData data = Resources.Load<PathData>("ScriptableObject/ABPathData");
        data.resourceName.Clear();
        data.resourceName = resourceName;
        data.resourcePath.Clear();
        data.resourcePath = resourcePath;
        CodeGenerator.GenerateStaticClassFile(className, data.resourceName);
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    static bool IsValidIdentifier(string name)
    {
        if (string.IsNullOrEmpty(name)) return false;

        name = name.Trim();

        // 必须是字母或下划线开头
        if (!char.IsLetter(name[0]) && name[0] != '_') return false;

        foreach (char c in name)
        {
            // 只能是字母、数字、下划线
            if (!char.IsLetterOrDigit(c) && c != '_')
            {
                // 如果是连字符、空格、点、其他符号，都判非法
                return false;
            }
        }

        return true;
    }


}
