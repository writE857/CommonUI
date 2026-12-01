using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Ade_Framework.Editor
{
    /// <summary>
    /// Keeps the framework's source roots and runtime-loaded resources together.
    /// Art, fonts and other serialized dependencies are collected by AssetDatabase.
    /// </summary>
    public static class AdeFrameworkPackageExporter
    {
        private const string PackageName = "Ade_Framework.unitypackage";
        private const string SampleRoot = AdeFrameworkEditorPaths.Samples + "/";
        private const string LegacySampleRoot = SampleRoot + "Legacy/";

        // Resources.Load paths and optional platform code cannot all be inferred
        // from scene dependencies, so these roots are deliberately explicit.
        private static readonly string[] ExportRoots =
        {
            AdeFrameworkEditorPaths.Root,
            "Assets/Plugins/ByteGame",
            "Assets/TextMesh Pro/Resources/TMP Settings.asset",
            "Assets/TextMesh Pro/Shaders",
        };

        [MenuItem("Ade_Tools/框架维护/导出框架包")]
        public static void Export()
        {
            string directory = GetDefaultDirectory();
            Directory.CreateDirectory(directory);
            string destination = EditorUtility.SaveFilePanel(
                "导出 Ade 框架包", directory, "Ade_Framework", "unitypackage");
            if (string.IsNullOrEmpty(destination))
                return;

            ExportTo(destination);
        }

        /// <summary>
        /// Unity -batchmode -quit -projectPath ...
        /// -executeMethod Ade_Framework.Editor.AdeFrameworkPackageExporter.ExportBatch
        /// Optional: -adeFrameworkOutput path/to/Ade_Framework.unitypackage
        /// </summary>
        public static void ExportBatch()
        {
            string destination = Path.Combine(GetDefaultDirectory(), PackageName);
            string[] arguments = Environment.GetCommandLineArgs();
            for (int index = 0; index < arguments.Length; index++)
            {
                if (!string.Equals(arguments[index], "-adeFrameworkOutput", StringComparison.Ordinal))
                    continue;
                if (index + 1 >= arguments.Length || arguments[index + 1].StartsWith("-", StringComparison.Ordinal))
                    throw new ArgumentException("-adeFrameworkOutput 后必须指定 unitypackage 文件路径。");
                destination = arguments[index + 1];
                break;
            }

            ExportTo(destination);
        }

        public static void ExportTo(string destination)
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请在编译和资源导入完成后，退出 Play 模式再导出框架。");
            if (string.IsNullOrWhiteSpace(destination)
                || !string.Equals(Path.GetExtension(destination), ".unitypackage", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("导出路径必须以 .unitypackage 结尾。", nameof(destination));

            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            string output = Path.GetFullPath(Path.IsPathRooted(destination)
                ? destination : Path.Combine(projectRoot, destination));
            string assetsRoot = Path.GetFullPath(Application.dataPath) + Path.DirectorySeparatorChar;
            if (output.StartsWith(assetsRoot, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("请把框架包导出到 Assets 之外，例如项目根目录的 Exports。", nameof(destination));

            AssetDatabase.SaveAssets();
            string[] assets = CollectAssets();
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            // Dependencies are already resolved and filtered. Do not ask ExportPackage
            // to expand them again, which could bring optional SDKs or project settings back.
            AssetDatabase.ExportPackage(assets, output, ExportPackageOptions.Default);
            Debug.Log($"[Ade Framework] 已导出 {assets.Length} 项资源：{output}\n"
                + "Package Manager 依赖请参照包内 Ade_Framework/Documentation/Dependencies/manifest.fragment.json；"
                + "平台 AppID、后端项目 ID 和广告配置需在目标项目中设置。");
        }

        private static string[] CollectAssets()
        {
            var assets = new HashSet<string>(StringComparer.Ordinal);
            foreach (string root in ExportRoots)
            {
                if (!AssetDatabase.IsValidFolder(root) && AssetDatabase.LoadMainAssetAtPath(root) == null)
                    throw new FileNotFoundException("框架导出根路径不存在，请先完整导入框架：" + root, root);

                if (AssetDatabase.IsValidFolder(root))
                {
                    foreach (string guid in AssetDatabase.FindAssets(string.Empty, new[] { root }))
                        AddAsset(assets, AssetDatabase.GUIDToAssetPath(guid));
                }
                else
                {
                    AddAsset(assets, root);
                }
            }

            foreach (string dependency in AssetDatabase.GetDependencies(assets.ToArray(), true))
                AddAsset(assets, dependency);
            return assets.OrderBy(path => path, StringComparer.Ordinal).ToArray();
        }

        private static void AddAsset(HashSet<string> assets, string path)
        {
            if (!path.StartsWith("Assets/", StringComparison.Ordinal)
                || AssetDatabase.IsValidFolder(path)
                || path.StartsWith(LegacySampleRoot, StringComparison.Ordinal)
                || path.StartsWith("Assets/WX-WASM-SDK-V2/", StringComparison.Ordinal)
                || string.Equals(path, "Assets/Editor/StarkBuilderSetting.asset", StringComparison.Ordinal)
                || (path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase)
                    && !path.StartsWith(SampleRoot, StringComparison.Ordinal)))
                return;
            assets.Add(path);
        }

        private static string GetDefaultDirectory()
        {
            return Path.Combine(Path.GetDirectoryName(Application.dataPath), "Exports");
        }
    }
}
