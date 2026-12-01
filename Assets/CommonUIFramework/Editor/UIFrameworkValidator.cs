using System.Collections.Generic;
using CommonUI;
using CommonUI.Samples;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CommonUIFramework.Editor
{
    /// <summary>离线自检：不进 Play 也能确认预制体、清单、场景的引用完整性。</summary>
    public static class UIFrameworkValidator
    {
        [MenuItem("Tools/Common UI/Validate Framework Assets")]
        public static void ValidateAll()
        {
            int failures = 0;

            UIWindowCatalog catalog = AssetDatabase.LoadAssetAtPath<UIWindowCatalog>(
                "Assets/CommonUIFramework/Resources/UIWindowCatalog.asset");
            if (catalog == null)
            {
                Debug.LogError("[CommonUI][Validate] catalog missing");
                return;
            }

            HashSet<string> keys = new HashSet<string>();
            for (int i = 0; i < catalog.entries.Count; i++)
            {
                UIWindowCatalog.Entry entry = catalog.entries[i];
                if (entry == null || string.IsNullOrEmpty(entry.key)) { failures++; continue; }
                if (!keys.Add(entry.key))
                {
                    Debug.LogError("[CommonUI][Validate] duplicate key: " + entry.key);
                    failures++;
                }
                if (entry.prefab == null)
                {
                    Debug.LogError("[CommonUI][Validate] missing prefab: " + entry.key);
                    failures++;
                    continue;
                }

                GameObject prefab = entry.prefab;
                UIWindow window = prefab.GetComponent<UIWindow>();
                if (window == null || window.Key != entry.key)
                {
                    Debug.LogError("[CommonUI][Validate] window/key mismatch: " + entry.key);
                    failures++;
                }
                if (window != null && window.Layer != entry.layer)
                {
                    Debug.LogError("[CommonUI][Validate] layer mismatch: " + entry.key);
                    failures++;
                }

                Canvas canvas = prefab.GetComponent<Canvas>();
                if (canvas == null || canvas.sortingOrder != (int)entry.layer)
                {
                    Debug.LogError("[CommonUI][Validate] canvas sorting order wrong: " + entry.key);
                    failures++;
                }

                Transform safe = prefab.transform.Find("SafeArea");
                Transform panel = safe != null ? safe.Find("Panel") : null;
                if (safe == null || safe.GetComponent<UISafeArea>() == null || panel == null)
                {
                    Debug.LogError("[CommonUI][Validate] missing SafeArea/Panel: " + entry.key);
                    failures++;
                }

                int missingScripts = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(prefab);
                if (missingScripts > 0)
                {
                    Debug.LogError("[CommonUI][Validate] missing scripts in " + entry.key + ": " + missingScripts);
                    failures++;
                }

                int bindings = 0;
                UIButtonBinding[] buttons = prefab.GetComponentsInChildren<UIButtonBinding>(true);
                for (int b = 0; b < buttons.Length; b++)
                {
                    bindings++;
                    if (buttons[b].Click.GetPersistentEventCount() == 0)
                    {
                        Debug.LogError("[CommonUI][Validate] empty click binding in " + entry.key);
                        failures++;
                    }
                    Button button = buttons[b].GetComponent<Button>();
                    if (button == null || button.targetGraphic == null || !button.targetGraphic.raycastTarget)
                    {
                        Debug.LogError("[CommonUI][Validate] button not clickable in " + entry.key);
                        failures++;
                    }
                }
                Debug.Log("[CommonUI][Validate] " + entry.key + " layer=" + entry.layer +
                          " bindings=" + bindings + " missingScripts=" + missingScripts);
            }

            Scene scene = EditorSceneManager.OpenScene("Assets/CommonUIFramework/Samples/Scenes/FrameworkDemo.unity",
                OpenSceneMode.Single);

            // UIManager 不再摆在场景里（RuntimeInitializeOnLoadMethod 自动补），
            // 所以只检查场景里有没有烘焙好的窗口实例。
            var baked = Object.FindObjectsOfType<UIWindow>(true);
            if (baked == null || baked.Length == 0)
            {
                Debug.LogError("[CommonUI][Validate] scene has no baked UIWindow");
                failures++;
            }
            else
            {
                for (int i = 0; i < baked.Length; i++)
                {
                    if (baked[i] == null) continue;
                    Debug.Log("[CommonUI][Validate] scene window: " + baked[i].Key +
                              " layer=" + baked[i].Layer + " active=" + baked[i].gameObject.activeSelf);
                }
            }

            if (failures > 0)
                Debug.LogError("[CommonUI][Validate] FAILED with " + failures + " issue(s)");
            else
                Debug.Log("[CommonUI][Validate] PASSED: " + catalog.entries.Count + " windows, scene OK");
        }
    }
}
