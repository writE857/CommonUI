using CommonUI;
using UnityEditor;
using UnityEngine;

namespace CommonUIFramework.Editor
{
    /// <summary>
    /// 抖音 / 微信小游戏的「系统遮挡区」调试窗口 —— 把状态栏、右上胶囊按钮、底部手势条
    /// 按 1080 宽的设计像素画出来，排版时对着它摆，**不用往场景里塞任何物体**。
    ///
    /// 打开方式：菜单 <c>Tools/Common UI/小游戏遮挡区预览</c>，可以跟 Game 视图并排停靠。
    /// 预览区按当前 Game 视图的宽高比缩放，横向 1 单位 = 1 设计像素（1080 宽），
    /// 所以窗口里看到的相对位置就是真机上的相对位置。
    /// </summary>
    public sealed class MiniGameOverlayWindow : EditorWindow
    {
        // 全部取自 MiniGameNavBarGuide 的默认值，和运行时叠加层、预制体组件共用同一份数字。
        private const float DesignWidth = MiniGameNavBarGuide.DesignWidth;
        private const float StatusBarHeight = MiniGameNavBarGuide.DefaultStatusBarHeight;
        private static readonly Vector2 CapsuleSize = MiniGameNavBarGuide.DefaultCapsuleSize;
        private const float CapsuleRight = MiniGameNavBarGuide.DefaultCapsuleRight;
        private const float CapsuleTopOffset = MiniGameNavBarGuide.DefaultCapsuleTopOffset;
        private static readonly Vector2 HomeIndicatorSize = MiniGameNavBarGuide.DefaultHomeIndicatorSize;
        private const float HomeIndicatorBottom = MiniGameNavBarGuide.DefaultHomeIndicatorBottom;

        /// <summary>胶囊底边 —— 顶栏内容落在它下面才算完全避开。</summary>
        private static readonly float CapsuleBottom = MiniGameNavBarGuide.DefaultCapsuleBottom;

        private const string HudPrefabPath = "Assets/CommonUIFramework/Samples/Prefabs/HudWindow.prefab";
        private const string GuidePrefabPath = "Assets/CommonUIFramework/Samples/Prefabs/MiniGameNavBarGuide.prefab";

        private static readonly Color StatusBarColor = new Color(1f, 0.78f, 0.20f, 0.30f);
        private static readonly Color CapsuleColor = new Color(1f, 0.24f, 0.18f, 0.50f);
        private static readonly Color HomeIndicatorColor = new Color(0.22f, 0.62f, 1f, 0.40f);
        private static readonly Color GameAreaColor = new Color(0.14f, 0.14f, 0.16f, 1f);
        private static readonly Color BorderColor = new Color(1f, 1f, 1f, 0.30f);
        private static readonly Color ReserveLineColor = new Color(0.35f, 0.9f, 0.45f, 1f);

        private bool _showStatusBar = true;
        private bool _showCapsule = true;
        private bool _showHomeIndicator = true;
        private bool _showReserveLine = true;
        private bool _showLabels = true;

        private GUIStyle _labelStyle;

        [MenuItem("Tools/Common UI/小游戏遮挡区预览", false, 20)]
        private static void Open()
        {
            MiniGameOverlayWindow window = GetWindow<MiniGameOverlayWindow>("遮挡区");
            window.minSize = new Vector2(320f, 640f);
            window.Show();
        }

        private void EnsureStyle()
        {
            if (_labelStyle != null) return;
            _labelStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                normal = { textColor = new Color(1f, 1f, 1f, 0.92f) },
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Clip,
            };
        }

        private void OnGUI()
        {
            EnsureStyle();
            DrawToolbar();
            DrawPreview();
            DrawFooter();
        }

        private void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                _showStatusBar = GUILayout.Toggle(_showStatusBar, "状态栏", EditorStyles.toolbarButton, GUILayout.Width(58f));
                _showCapsule = GUILayout.Toggle(_showCapsule, "胶囊", EditorStyles.toolbarButton, GUILayout.Width(48f));
                _showHomeIndicator = GUILayout.Toggle(_showHomeIndicator, "手势条", EditorStyles.toolbarButton, GUILayout.Width(58f));
                _showReserveLine = GUILayout.Toggle(_showReserveLine, "让位线", EditorStyles.toolbarButton, GUILayout.Width(58f));
                GUILayout.FlexibleSpace();
                _showLabels = GUILayout.Toggle(_showLabels, "标注", EditorStyles.toolbarButton, GUILayout.Width(48f));
            }
        }

        private void DrawPreview()
        {
            Rect area = GUILayoutUtility.GetRect(GUIContent.none, GUIStyle.none,
                GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            area = new Rect(area.x + 8f, area.y + 8f, area.width - 16f, area.height - 16f);
            if (area.width < 40f || area.height < 40f) return;
            if (Event.current.type != EventType.Repaint) return;

            Rect canvas = FitCanvas(area);
            float scale = canvas.width / DesignWidth;

            EditorGUI.DrawRect(canvas, GameAreaColor);

            if (_showStatusBar)
            {
                Rect band = new Rect(canvas.x, canvas.y, canvas.width, StatusBarHeight * scale);
                EditorGUI.DrawRect(band, StatusBarColor);
                if (_showLabels) DrawLabel(band, "状态栏 " + StatusBarHeight.ToString("0"));
            }

            if (_showHomeIndicator)
            {
                float w = HomeIndicatorSize.x * scale;
                float h = Mathf.Max(2f, HomeIndicatorSize.y * scale);
                Rect band = new Rect(canvas.center.x - w * 0.5f,
                    canvas.yMax - HomeIndicatorBottom * scale - h, w, h);
                EditorGUI.DrawRect(band, HomeIndicatorColor);
                if (_showLabels) DrawLabel(new Rect(canvas.x, band.y - 18f, canvas.width, 18f), "手势条");
            }

            if (_showCapsule)
            {
                float w = CapsuleSize.x * scale;
                float h = CapsuleSize.y * scale;
                Rect capsule = new Rect(canvas.xMax - CapsuleRight * scale - w,
                    canvas.y + CapsuleTopOffset * scale, w, h);
                EditorGUI.DrawRect(capsule, CapsuleColor);
                if (_showLabels) DrawLabel(capsule, "胶囊");
            }

            float reserve = ReadTopReserve();
            if (_showReserveLine && reserve > 0f)
            {
                float y = canvas.y + reserve * scale;
                EditorGUI.DrawRect(new Rect(canvas.x, y - 1f, canvas.width, 2f), ReserveLineColor);
                if (_showLabels)
                    DrawLabel(new Rect(canvas.x + 4f, y + 2f, canvas.width - 8f, 18f), "顶栏让位 " + reserve.ToString("0"));
            }

            // 画布边框（用四条细矩形，别用 Handles —— 在 EditorWindow 里不稳）
            EditorGUI.DrawRect(new Rect(canvas.x, canvas.y, canvas.width, 1f), BorderColor);
            EditorGUI.DrawRect(new Rect(canvas.x, canvas.yMax - 1f, canvas.width, 1f), BorderColor);
            EditorGUI.DrawRect(new Rect(canvas.x, canvas.y, 1f, canvas.height), BorderColor);
            EditorGUI.DrawRect(new Rect(canvas.xMax - 1f, canvas.y, 1f, canvas.height), BorderColor);
        }

        /// <summary>按当前 Game 视图的宽高比，在可用区域里等比放一块「手机屏幕」。</summary>
        private static Rect FitCanvas(Rect area)
        {
            float screenWidth = Mathf.Max(1f, Screen.width);
            float screenHeight = Mathf.Max(1f, Screen.height);
            float aspect = screenHeight / screenWidth;
            if (aspect < 1.4f || aspect > 2.8f) aspect = 1920f / 1080f; // 拿不到合理比例时退回参考分辨率

            float width = area.width;
            float height = width * aspect;
            if (height > area.height)
            {
                height = area.height;
                width = height / aspect;
            }

            return new Rect(area.x + (area.width - width) * 0.5f, area.y, width, height);
        }

        private void DrawLabel(Rect rect, string text)
        {
            GUI.Label(rect, text, _labelStyle);
        }

        private void DrawFooter()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                float reserve = ReadTopReserve();
                string verdict = reserve >= CapsuleBottom
                    ? "已避开胶囊（" + reserve.ToString("0") + " ≥ " + CapsuleBottom.ToString("0") + "）"
                    : "顶栏压在胶囊那条带上（" + reserve.ToString("0") + " < " + CapsuleBottom.ToString("0") + "）";
                EditorGUILayout.LabelField("HudWindow 顶栏让位：" + verdict, EditorStyles.miniLabel);

                EditorGUILayout.LabelField(
                    "设计像素（1080 宽）：状态栏 " + StatusBarHeight.ToString("0") +
                    "｜胶囊 " + CapsuleSize.x.ToString("0") + "×" + CapsuleSize.y.ToString("0") +
                    "，右边距 " + CapsuleRight.ToString("0") +
                    "，顶边 " + CapsuleTopOffset.ToString("0") + "（底边 " + CapsuleBottom.ToString("0") + "）" +
                    "｜手势条 " + HomeIndicatorSize.x.ToString("0") + "×" + HomeIndicatorSize.y.ToString("0") +
                    "，底距 " + HomeIndicatorBottom.ToString("0"),
                    EditorStyles.wordWrappedMiniLabel);

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("顶栏让位 = 0（跟真机一致）")) WriteTopReserve(0f);
                    if (GUILayout.Button("让位 = " + CapsuleBottom.ToString("0") + "（避开胶囊）")) WriteTopReserve(CapsuleBottom);
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("在当前场景放一条辅助线")) AddGuideToScene();
                    if (GUILayout.Button("移除场景里的辅助线")) RemoveGuideFromScene();
                }

                EditorGUILayout.LabelField(
                    "运行时叠加层：编辑器 / 开发包默认显示，键盘 F1 或触屏三指同点切换；" +
                    "真机上胶囊位置取 tt.getMenuButtonBoundingClientRect() 的真实值。",
                    EditorStyles.wordWrappedMiniLabel);

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("运行时叠加层：显示")) MiniGameDebugOverlay.Visible = true;
                    if (GUILayout.Button("隐藏")) MiniGameDebugOverlay.Visible = false;
                }
            }
        }

        // ------------------------------------------------------------ 读写预制体

        private static float ReadTopReserve()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefabPath);
            if (prefab == null) return 0f;

            UISafeArea safeArea = prefab.GetComponentInChildren<UISafeArea>(true);
            if (safeArea == null) return 0f;

            SerializedProperty property = new SerializedObject(safeArea).FindProperty("editorTopReserve");
            return property != null ? property.floatValue : 0f;
        }

        private static void WriteTopReserve(float value)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(HudPrefabPath);
            if (root == null) return;

            try
            {
                UISafeArea safeArea = root.GetComponentInChildren<UISafeArea>(true);
                if (safeArea == null) return;

                SerializedObject serialized = new SerializedObject(safeArea);
                SerializedProperty property = serialized.FindProperty("editorTopReserve");
                if (property == null) return;

                property.floatValue = value;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, HudPrefabPath);
                Debug.Log("[CommonUI] HudWindow 顶栏让位已改为 " + value.ToString("0") + " 设计像素");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // ------------------------------------------------------------ 场景辅助线

        private static void AddGuideToScene()
        {
            if (Object.FindObjectOfType<MiniGameNavBarGuide>(true) != null)
            {
                Debug.Log("[CommonUI] 场景里已经有辅助线了。");
                return;
            }

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GuidePrefabPath);
            if (prefab == null)
            {
                Debug.LogWarning("[CommonUI] 没找到 " + GuidePrefabPath + "，先跑一次 Rebuild Framework Assets。");
                return;
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            Undo.RegisterCreatedObjectUndo(instance, "Add MiniGame Nav Bar Guide");
            Selection.activeGameObject = instance;
        }

        private static void RemoveGuideFromScene()
        {
            MiniGameNavBarGuide[] guides = Object.FindObjectsOfType<MiniGameNavBarGuide>(true);
            if (guides.Length == 0)
            {
                Debug.Log("[CommonUI] 场景里没有辅助线。");
                return;
            }

            foreach (MiniGameNavBarGuide guide in guides)
                Undo.DestroyObjectImmediate(guide.gameObject);
        }
    }
}
