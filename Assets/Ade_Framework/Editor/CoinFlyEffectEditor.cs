using UnityEditor;
using UnityEngine;

/// <summary>
/// 在检视面板中直接使用中文标签绘制金币飞行动画的配置字段。
/// </summary>
[CustomEditor(typeof(CoinFlyEffect))]
[CanEditMultipleObjects]
public sealed class CoinFlyEffectEditor : Editor
{
    /// <summary>
    /// 绘制中文配置界面，并通过序列化属性保留撤销、多对象编辑和预制体覆盖功能。
    /// </summary>
    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        using (new EditorGUI.DisabledScope(true))
        {
            DrawProperty("m_Script", "脚本");
        }

        DrawProperty("coinSprite", "金币图片");
        DrawProperty("ticketSprite", "票券图片");
        DrawProperty("defaultCoinCount", "默认显示数量");
        DrawProperty("defaultExplosionDuration", "默认爆散时长（秒）");
        DrawProperty("defaultExplosionSpeed", "默认爆散速度");
        DrawProperty("defaultFlyDuration", "默认飞行时长（秒）");
        DrawProperty("coinSize", "图片尺寸");
        DrawProperty("maximumCoinCount", "单批最大显示数量");

        serializedObject.ApplyModifiedProperties();
    }

    /// <summary>
    /// 使用直接可见的中文标签绘制指定字段，并保留字段的补充说明。
    /// </summary>
    /// <param name="propertyName">组件中原有的序列化字段名称。</param>
    /// <param name="label">直接显示在输入控件左侧的中文名称。</param>
    private void DrawProperty(string propertyName, string label)
    {
        SerializedProperty property = serializedObject.FindProperty(propertyName);
        EditorGUILayout.PropertyField(property, new GUIContent(label, property.tooltip), true);
    }
}
