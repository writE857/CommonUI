using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(AdeRectTrmAdaptive))]
[CanEditMultipleObjects]
public class AdeRectTrmAdaptiveEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        EditorGUILayout.Space();
        if (!GUILayout.Button("刷新适配", GUILayout.Height(28f))) return;

        foreach (Object selectedTarget in targets)
        {
            AdeRectTrmAdaptive adaptive = (AdeRectTrmAdaptive)selectedTarget;
            RectTransform rectTransform = adaptive.GetComponent<RectTransform>();
            Undo.RecordObject(rectTransform, "刷新图片适配");
            adaptive.RefreshAdaptive();
            EditorUtility.SetDirty(rectTransform);
        }
    }
}
