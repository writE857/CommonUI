using UnityEditor;

/// <summary>Shared asset paths for framework maintenance and generated content.</summary>
public static class AdeFrameworkEditorPaths
{
    public const string Root = "Assets/Ade_Framework";
    public const string Resources = Root + "/Resources";
    public const string ScriptableObjects = Resources + "/ScriptableObject";
    public const string Samples = Root + "/Samples";
    public const string SampleResources = Samples + "/Resources";
    public const string Config = Root + "/Config";
    public const string Generated = Root + "/Runtime/Generated";
    public const string Documentation = Root + "/Documentation";

    public static void EnsureFolder(string path)
    {
        string[] parts = path.Split('/');
        string current = parts[0];
        for (int index = 1; index < parts.Length; index++)
        {
            string next = current + "/" + parts[index];
            if (!AssetDatabase.IsValidFolder(next))
                AssetDatabase.CreateFolder(current, parts[index]);
            current = next;
        }
    }
}
