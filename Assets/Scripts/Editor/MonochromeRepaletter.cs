using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 把已生成的 UI prefab / 场景从旧的深色（深蓝底 + 橙色强调）重刷成黑白单色模板：
/// 逐个组件扫序列化属性里的 Color，按「旧色 → 新色」映射替换，所以 prefab 的 GUID 不变、
/// 场景里烘焙好的实例引用也不会断。
///
/// 只在换配色时跑一次；平时改配色直接改 UITheme.asset 再重建 prefab 即可。
/// 一次性任务入口：MonochromeRepaletter.Apply
/// </summary>
public static class MonochromeRepaletter
{
    private const string PrefabFolder = "Assets/Prefabs";
    private const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";
    private const string GameplayScenePath = "Assets/Scenes/Gameplay.unity";

    private const float Tolerance = 0.02f;

    /// <summary>旧深色板 → 新黑白板（顺序敏感：更具体的先匹配）。</summary>
    private static readonly (Color from, Color to)[] Palette =
    {
        // 开关轨道 / 悬停 / 按下（UIWidgets 里写死的灰蓝）
        (new Color(0.24f, 0.27f, 0.36f), new Color(0.85f, 0.85f, 0.85f)),
        (new Color(0.31f, 0.35f, 0.46f), new Color(0.92f, 0.92f, 0.92f)),
        (new Color(0.19f, 0.22f, 0.30f), new Color(0.75f, 0.75f, 0.75f)),
        // 主题色
        (new Color(0.07f, 0.08f, 0.13f), new Color(0.96f, 0.96f, 0.96f)), // pageBackground
        (new Color(0.13f, 0.15f, 0.23f), new Color(1f, 1f, 1f)),           // cardBackground
        (new Color(0.10f, 0.11f, 0.18f), new Color(0.92f, 0.92f, 0.92f)),  // barBackground
        (new Color(0.20f, 0.23f, 0.34f), new Color(0.88f, 0.88f, 0.88f)),  // buttonBackground
        (new Color(1f, 0.62f, 0.25f), new Color(0.07f, 0.07f, 0.07f)),     // primary（橙 → 黑）
        (new Color(0.36f, 0.82f, 0.55f), new Color(0.24f, 0.24f, 0.24f)),  // success（绿 → 深灰）
        (new Color(1f, 0.35f, 0.36f), new Color(0.33f, 0.33f, 0.33f)),     // warning（红 → 灰）
        (new Color(0.96f, 0.96f, 0.98f), new Color(0.07f, 0.07f, 0.07f)),  // textPrimary
        (new Color(0.68f, 0.71f, 0.78f), new Color(0.42f, 0.42f, 0.42f)),  // textSecondary
        (new Color(0.1f, 0.08f, 0.05f), new Color(1f, 1f, 1f)),            // 旧主按钮文字（深褐 → 白）
    };

    /// <summary>浅底上的纯白文字（开关标签之类）要翻成黑字；按钮里的白字保留。</summary>
    private static readonly Color WhiteText = new Color(0.07f, 0.07f, 0.07f, 1f);

    public static void Apply()
    {
        try
        {
            int touched = 0;
            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { PrefabFolder });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (RepalettePrefab(path)) touched++;
            }
            Debug.Log($"[MonochromeRepaletter] prefabs repainted: {touched}");

            RepaintScene(MainMenuScenePath);
            RepaintScene(GameplayScenePath);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[MonochromeRepaletter] done");
        }
        catch (Exception e)
        {
            Debug.LogError("[MonochromeRepaletter] failed: " + e);
            throw;
        }
    }

    private static bool RepalettePrefab(string path)
    {
        GameObject contents = PrefabUtility.LoadPrefabContents(path);
        bool changed = false;
        try
        {
            foreach (Component component in contents.GetComponentsInChildren<Component>(true))
            {
                if (component == null) continue;
                changed |= RepaletteComponent(component);
            }
            if (changed) PrefabUtility.SaveAsPrefabAsset(contents, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
        return changed;
    }

    private static bool RepaletteComponent(Component component)
    {
        bool changed = false;
        var so = new SerializedObject(component);
        SerializedProperty prop = so.GetIterator();
        while (prop.NextVisible(true))
        {
            if (prop.propertyType != SerializedPropertyType.Color) continue;
            Color current = prop.colorValue;
            Color mapped = MapColor(current);
            if (mapped != current)
            {
                prop.colorValue = mapped;
                changed = true;
            }
        }
        if (changed) so.ApplyModifiedPropertiesWithoutUndo();

        // 图片占位块（列表行图标）：原本用 cardBackground 的白色，在浅底上看不见，改成灰块。
        if (component is Image image && image.gameObject.name == "Icon" && IsWhite(image.color))
        {
            image.color = new Color(0.78f, 0.78f, 0.78f, 1f);
            changed = true;
        }

        // 纯白文字：按钮内的保留（按钮底已经是黑的），其余翻成黑字。
        if (component is TMPro.TMP_Text text && IsWhite(text.color) && !HasButtonAncestor(text.transform))
        {
            text.color = WhiteText;
            changed = true;
        }
        return changed;
    }

    private static Color MapColor(Color color)
    {
        // 半透明黑色遮罩：深色主题下 0.62 太重，浅色主题降到 0.35。
        if (color.r < 0.02f && color.g < 0.02f && color.b < 0.02f &&
            Mathf.Abs(color.a - 0.62f) < 0.01f)
            return new Color(0f, 0f, 0f, 0.35f);

        foreach (var pair in Palette)
        {
            if (Mathf.Abs(color.r - pair.from.r) <= Tolerance &&
                Mathf.Abs(color.g - pair.from.g) <= Tolerance &&
                Mathf.Abs(color.b - pair.from.b) <= Tolerance)
            {
                return new Color(pair.to.r, pair.to.g, pair.to.b, color.a);
            }
        }
        return color;
    }

    private static bool IsWhite(Color color)
    {
        return color.r > 0.97f && color.g > 0.97f && color.b > 0.97f && color.a > 0.5f;
    }

    private static bool HasButtonAncestor(Transform transform)
    {
        for (Transform t = transform; t != null; t = t.parent)
            if (t.GetComponent<Button>() != null) return true;
        return false;
    }

    private static void RepaintScene(string scenePath)
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) == null) return;
        Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        int cameras = 0;
        foreach (Camera camera in UnityEngine.Object.FindObjectsOfType<Camera>(true))
        {
            camera.backgroundColor = new Color(0.96f, 0.96f, 0.96f, 1f);
            EditorUtility.SetDirty(camera);
            cameras++;
        }
        // 场景实例上的 UI 颜色理论上都来自 prefab；这里只兜底改相机底色，不碰实例 override。
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, scenePath);
        Debug.Log($"[MonochromeRepaletter] scene repainted: {scenePath}, cameras={cameras}");
    }
}
