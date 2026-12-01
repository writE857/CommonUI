using System.Collections.Generic;
using UnityEngine;

namespace CommonUI
{
    /// <summary>
    /// 只做三件事：按 key 找预制体、实例化并缓存、按层级/栈管理开关。
    /// 不含任何具体业务的 Action 注册代码。
    /// </summary>
    public sealed class UIManager : MonoBehaviour
    {
        private static UIManager _instance;
        public static UIManager Instance
        {
            get { return Ensure(); }
        }

        /// <summary>
        /// 场景里不放 UIManager 也能用 —— 进场景后自动补一个，
        /// 由它接管 <see cref="AdoptSceneWindows"/> 里烘焙好的窗口。
        /// 如果场景里手动摆了一个，这里会直接复用，不会多建。
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            Ensure();
        }

        private static UIManager Ensure()
        {
            if (_instance == null)
            {
                _instance = FindObjectOfType<UIManager>();
                if (_instance == null)
                {
                    GameObject host = new GameObject("UIManager");
                    _instance = host.AddComponent<UIManager>();
                }
            }
            return _instance;
        }

        [SerializeField] private UIWindowCatalog catalog;
        [SerializeField] private RectTransform layerRoot;
        [SerializeField] private bool escapeGoesBack = true;

        private readonly Dictionary<string, UIWindow> _windows = new Dictionary<string, UIWindow>();
        private readonly List<UIWindow> _dialogStack = new List<UIWindow>();

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            EnsureLayerRoot();
            AdoptSceneWindows();
        }

        /// <summary>
        /// 场景里已烘焙的窗口实例直接接管，避免运行时再实例化一份造成重复。
        /// 接管时按场景里保存的 active 状态决定开关，场景即事实来源。
        /// </summary>
        private void AdoptSceneWindows()
        {
            UIWindow[] baked = FindObjectsOfType<UIWindow>(true);
            for (int i = 0; i < baked.Length; i++)
            {
                UIWindow window = baked[i];
                if (window == null || _windows.ContainsKey(window.Key)) continue;
                window.AdoptFromScene();
                _windows.Add(window.Key, window);
            }
        }

        private void Update()
        {
            if (escapeGoesBack && Input.GetKeyDown(KeyCode.Escape)) Back();
        }

        public void SetCatalog(UIWindowCatalog value)
        {
            catalog = value;
        }

        public UIWindow Open(string key, object payload = null)
        {
            UIWindow window = GetOrCreate(key);
            if (window == null) return null;

            if (window.ExclusiveLayer)
            {
                foreach (KeyValuePair<string, UIWindow> pair in _windows)
                {
                    UIWindow other = pair.Value;
                    if (other != null && other != window && other.IsOpen && other.Layer == window.Layer)
                        other.Close();
                }
            }

            if ((window.Layer == UILayer.Dialog || window.Layer == UILayer.System) && !_dialogStack.Contains(window))
                _dialogStack.Add(window);

            window.Open(payload);
            window.transform.SetAsLastSibling();
            return window;
        }

        public T Open<T>(object payload = null) where T : UIWindow
        {
            return Open(typeof(T).Name, payload) as T;
        }

        public T Get<T>() where T : UIWindow
        {
            foreach (KeyValuePair<string, UIWindow> pair in _windows)
                if (pair.Value is T typed) return typed;
            return null;
        }

        public UIWindow Get(string key)
        {
            UIWindow window;
            return _windows.TryGetValue(key, out window) ? window : null;
        }

        public bool IsOpen(string key)
        {
            UIWindow window = Get(key);
            return window != null && window.IsOpen;
        }

        public void Close(string key)
        {
            UIWindow window = Get(key);
            if (window == null) return;
            window.Close();
            _dialogStack.Remove(window);
        }

        public void Close<T>() where T : UIWindow
        {
            Close(typeof(T).Name);
        }

        /// <summary>平台返回键 / Escape：只关最上层弹窗，页面不参与。</summary>
        public void Back()
        {
            if (_dialogStack.Count == 0) return;
            UIWindow top = _dialogStack[_dialogStack.Count - 1];
            _dialogStack.RemoveAt(_dialogStack.Count - 1);
            if (top != null) top.Close();
        }

        public void CloseAll()
        {
            foreach (KeyValuePair<string, UIWindow> pair in _windows)
                if (pair.Value != null) pair.Value.Close();
            _dialogStack.Clear();
        }

        private UIWindow GetOrCreate(string key)
        {
            UIWindow existing;
            if (_windows.TryGetValue(key, out existing)) return existing;

            if (catalog == null) catalog = Resources.Load<UIWindowCatalog>("UIWindowCatalog");
            UIWindowCatalog.Entry entry = catalog != null ? catalog.Find(key) : null;
            if (entry == null || entry.prefab == null)
            {
                Debug.LogError("[CommonUI] window not registered in catalog: " + key);
                return null;
            }

            GameObject instance = Instantiate(entry.prefab, LayerRootFor(entry.layer), false);
            instance.name = key;
            UIWindow window = instance.GetComponent<UIWindow>();
            if (window == null)
            {
                Debug.LogError("[CommonUI] prefab missing UIWindow component: " + key);
                Destroy(instance);
                return null;
            }

            window.Prepare();
            _windows.Add(key, window);
            return window;
        }

        private void EnsureLayerRoot()
        {
            if (layerRoot != null) return;
            GameObject host = new GameObject("LayerRoot", typeof(RectTransform));
            host.transform.SetParent(transform, false);
            layerRoot = (RectTransform)host.transform;
            layerRoot.anchorMin = Vector2.zero;
            layerRoot.anchorMax = Vector2.one;
            layerRoot.offsetMin = Vector2.zero;
            layerRoot.offsetMax = Vector2.zero;
        }

        private RectTransform LayerRootFor(UILayer layer)
        {
            EnsureLayerRoot();
            string name = layer.ToString();
            Transform child = layerRoot.Find(name);
            if (child == null)
            {
                GameObject layerObject = new GameObject(name, typeof(RectTransform));
                child = layerObject.transform;
                child.SetParent(layerRoot, false);
                RectTransform rect = (RectTransform)child;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
            }
            return (RectTransform)child;
        }
    }
}
