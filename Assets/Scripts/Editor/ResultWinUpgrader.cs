using System;
using TMPro;
using UnityEditor;
using UnityEngine;
/// <summary>
/// 把「胜利结算界面」增量升级到**已生成**的 prefab 里。
///
/// 为什么不重新生成 prefab：两个场景已经把 UI prefab 实例烘焙进去了，
/// 删掉重建会换 GUID，场景里的实例会变成 missing。这里用 LoadPrefabContents
/// 打开原 prefab 就地改：页面根节点的 fileID 不变，场景引用不会断。
///
/// 一次性任务入口：CommonUI.EditorTools.ResultWinUpgrader.Upgrade
/// </summary>
public static class ResultWinUpgrader
{
    private const string ThemePath = "Assets/Settings/UI/UITheme.asset";
    private const string ResultPagePath = "Assets/Prefabs/UI/Parts/ResultPage.prefab";

    public static void Upgrade()
    {
        try
        {
            UITheme theme = AssetDatabase.LoadAssetAtPath<UITheme>(ThemePath);
            if (theme == null) throw new InvalidOperationException("UITheme.asset missing");
            TMP_FontAsset font = theme.ResolvedFont;
            Sprite sprite = theme.roundedSprite;

            UpgradeResultPage(theme, font, sprite);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[ResultWinUpgrader] win screen upgraded");
        }
        catch (Exception e)
        {
            Debug.LogError("[ResultWinUpgrader] failed: " + e);
            throw;
        }
    }

    /// <summary>结算页整体换成参考图结构：大标题 + 失败面板（复活）+ 胜利面板（获得奖励）。</summary>
    private static void UpgradeResultPage(UITheme theme, TMP_FontAsset font, Sprite sprite)
    {
        GameObject contents = PrefabUtility.LoadPrefabContents(ResultPagePath);
        try
        {
            ResultPageView view = contents.GetComponent<ResultPageView>();
            RectTransform root = contents.GetComponent<RectTransform>();
            if (view == null || root == null)
                throw new InvalidOperationException("ResultPage prefab shape unexpected");

            // 整棵内容重建（幂等）：只保留页面根节点，所以 fileID 和场景里的实例引用都不变。
            // 改了 BuildResultPageContent 的排版后重跑一次即可生效。
            for (int i = root.childCount - 1; i >= 0; i--)
                UnityEngine.Object.DestroyImmediate(root.GetChild(i).gameObject);

            UILayoutFactory.BuildResultPageContent(root, view, theme, font, sprite);
            PrefabUtility.SaveAsPrefabAsset(contents, ResultPagePath);
            Debug.Log("[ResultWinUpgrader] result page: rebuilt with fail/win panels");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }
}
