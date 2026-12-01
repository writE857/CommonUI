using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 把 URP 水体方案静态接入经典鱼塘场景：
/// 池图(PondArtwork 透明版) + 配对深度图 + 泡沫，铺在草地背景上的池塘区域。
/// 全部在 Editor 期烘焙到 prefab，运行时不改节点结构。
/// </summary>
public static class WaterPondBaker
{
    private const string WaterRoot = "Assets/Art/Water";
    private const string ScenePath = "Assets/Resources/PondPlay/ClassicPond.prefab";
    private const string GrassGuid = "498e6e3815a0c874783c179c3125e3d5";
    private const string WaterMatPath = WaterRoot + "/Materials/PondWater.mat";

    [MenuItem("Tools/RentPool/Water/Bake Classic Pond")]
    public static void Bake()
    {
        Material water = AssetDatabase.LoadAssetAtPath<Material>(WaterMatPath);
        if (water == null)
        {
            Debug.LogError("[WaterPondBaker] 水体材质缺失：" + WaterMatPath);
            return;
        }

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ScenePath);
        if (prefab == null)
        {
            Debug.LogError("[WaterPondBaker] 经典场景 prefab 缺失：" + ScenePath);
            return;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(ScenePath);
        try
        {
            // 1) 背景换成纯草地，池图由水体层单独绘制
            Transform bg = root.transform.Find("SceneBackground");
            SpriteRenderer bgSprite = bg != null ? bg.GetComponent<SpriteRenderer>() : null;
            if (bgSprite != null)
            {
                Sprite grass = LoadSpriteByGuid(GrassGuid);
                if (grass != null) bgSprite.sprite = grass;
                else Debug.LogWarning("[WaterPondBaker] 找不到草地精灵 " + GrassGuid + "，保留原背景");
            }

            // 2) 水面 Quad（幂等：已存在则复用）
            Transform waterNode = root.transform.Find("WaterSurface");
            GameObject waterGo;
            if (waterNode == null)
            {
                waterGo = new GameObject("WaterSurface");
                waterGo.transform.SetParent(root.transform, false);
            }
            else
            {
                waterGo = waterNode.gameObject;
            }

            MeshFilter filter = waterGo.GetComponent<MeshFilter>();
            if (filter == null) filter = waterGo.AddComponent<MeshFilter>();
            Mesh quad = EnsureQuadMesh();
            filter.sharedMesh = quad;

            MeshRenderer renderer = waterGo.GetComponent<MeshRenderer>();
            if (renderer == null) renderer = waterGo.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = water;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            // 背景在 -40，鱼在 10~45；水面排 -30，压住草地但不盖住鱼。
            renderer.sortingOrder = -30;
            renderer.sortingLayerName = "Default";

            // Quad 顶点在 z=0，略往前推避免与背景 z-fighting（URP 透明层按 sortingOrder 排）。
            Vector3 p = waterGo.transform.localPosition;
            waterGo.transform.localPosition = new Vector3(p.x, p.y, -0.01f);

            // 池图是 1:1 方图：静态就按 11×11（约 1100 px，铺满 1080 设计宽度），不做非等比拉伸。
            waterGo.transform.localRotation = Quaternion.identity;
            waterGo.transform.localScale = new Vector3(11f, 11f, 1f);

            // 3) 水位控制器（固定水位，关掉演示与调试 UI）
            PondWaterController controller = waterGo.GetComponent<PondWaterController>();
            if (controller == null) controller = waterGo.AddComponent<PondWaterController>();
            SerializedObject so = new SerializedObject(controller);
            so.FindProperty("initialWaterLevel").floatValue = 1f;
            so.FindProperty("transitionDuration").floatValue = 0.8f;
            so.FindProperty("autoDemo").boolValue = false;
            so.FindProperty("showDemoControls").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();

            // 4) 暴露给 PondSceneView，运行时按池塘锚点排版
            PondSceneView view = root.GetComponent<PondSceneView>();
            if (view != null)
            {
                SerializedObject vso = new SerializedObject(view);
                SerializedProperty prop = vso.FindProperty("waterSurface");
                if (prop != null)
                {
                    prop.objectReferenceValue = renderer;
                    vso.ApplyModifiedPropertiesWithoutUndo();
                }
                else
                {
                    Debug.LogWarning("[WaterPondBaker] PondSceneView 尚无 waterSurface 字段，请先补字段再烘焙");
                }
            }

            PrefabUtility.SaveAsPrefabAsset(root, ScenePath);
            Debug.Log("[WaterPondBaker] 经典场景水面已烘焙：" + ScenePath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    private const string QuadPath = WaterRoot + "/WaterQuad.asset";

    /// <summary>自造 1×1、UV 完整的 Quad 并落盘；不依赖 Unity 内置 mesh 名。</summary>
    private static Mesh EnsureQuadMesh()
    {
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(QuadPath);
        if (existing != null) return existing;

        Mesh mesh = new Mesh { name = "WaterQuad" };
        mesh.vertices = new[]
        {
            new Vector3(-0.5f, -0.5f, 0f),
            new Vector3( 0.5f, -0.5f, 0f),
            new Vector3( 0.5f,  0.5f, 0f),
            new Vector3(-0.5f,  0.5f, 0f),
        };
        mesh.uv = new[]
        {
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(1f, 1f),
            new Vector2(0f, 1f),
        };
        mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, QuadPath);
        return mesh;
    }

    private static Sprite LoadSpriteByGuid(string guid)
    {
        string path = AssetDatabase.GUIDToAssetPath(guid);
        if (string.IsNullOrEmpty(path)) return null;
        Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);
        foreach (Object o in assets)
            if (o is Sprite s) return s;
        return null;
    }
}
