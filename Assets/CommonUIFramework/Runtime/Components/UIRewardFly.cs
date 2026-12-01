using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CommonUI
{
    /// <summary>
    /// 金币 / 兑换票 / 体力这类资源的「爆开 + 飞进顶栏」动画。
    ///
    /// 和具体业务无关：给一张图标 Sprite、一个起点、一个终点、飞出几张，播完回调一次。
    /// 自己建一块 sortingOrder = 25000 的全屏 Canvas（压在窗口层之上、Toast 之下），
    /// 所有飞行图标 <c>raycastTarget = false</c>，不吃点击；播完自动回收复用，不反复 new。
    ///
    /// 用法：
    /// <code>
    /// UIRewardFly.Play(coinSprite, sourceRect, hudCoinPill, 6, () => punch.Punch());
    /// </code>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UIRewardFly : MonoBehaviour
    {
        /// <summary>压在 Dialog(20) / Toast(30) 之上，但低于遮挡区叠加层(32000)。</summary>
        private const int SortingOrder = 25000;

        private const float BurstDuration = 0.16f;
        private const float BurstDistance = 120f;
        private const float FlyDuration = 0.52f;
        private const float Stagger = 0.028f;
        private const float ItemSize = 56f;

        private static UIRewardFly _instance;

        private RectTransform _layer;
        private readonly List<Image> _pool = new List<Image>();
        private readonly List<Item> _active = new List<Item>();
        private readonly List<Action> _completed = new List<Action>();

        /// <summary>播放一次。起点或终点为空时退化成屏幕中心，<paramref name="onArrive"/> 一定会被调用一次。</summary>
        public static void Play(Sprite icon, RectTransform from, RectTransform to, int count, Action onArrive)
        {
            Ensure();
            if (_instance == null || icon == null)
            {
                if (onArrive != null) onArrive();
                return;
            }

            _instance.PlayInternal(icon, from, to, count, onArrive);
        }

        private static void Ensure()
        {
            if (_instance != null) return;

            GameObject host = new GameObject("[UIRewardFly]");
            DontDestroyOnLoad(host);
            _instance = host.AddComponent<UIRewardFly>();

            GameObject layer = new GameObject("Layer", typeof(RectTransform), typeof(Canvas));
            layer.transform.SetParent(host.transform, false);

            Canvas canvas = layer.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = SortingOrder;

            RectTransform rect = (RectTransform)layer.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            _instance._layer = rect;
        }

        private void PlayInternal(Sprite icon, RectTransform from, RectTransform to, int count, Action onArrive)
        {
            if (!TryGetLocalPoint(from, out Vector2 start) || !TryGetLocalPoint(to, out Vector2 target))
            {
                if (onArrive != null) onArrive();
                return;
            }

            count = Mathf.Clamp(count, 1, 16);
            Arrival arrival = new Arrival(onArrive);

            for (int i = 0; i < count; i++)
            {
                float angle = i / (float)count * Mathf.PI * 2f + UnityEngine.Random.Range(-0.4f, 0.4f);
                Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 burst = start + direction * BurstDistance * UnityEngine.Random.Range(0.65f, 1.2f);

                Vector2 flight = target - burst;
                Vector2 side = new Vector2(-flight.y, flight.x).normalized;
                Vector2 control = (burst + target) * 0.5f + side * UnityEngine.Random.Range(-70f, 70f);

                Image image = Rent(icon);
                image.rectTransform.localPosition = start;
                image.rectTransform.localScale = Vector3.zero;
                image.gameObject.SetActive(true);

                arrival.Register();
                _active.Add(new Item(image, start, burst, control, target, i * Stagger, arrival));
            }
        }

        /// <summary>把某个 RectTransform 的中心换算成飞行层的局部坐标。</summary>
        private bool TryGetLocalPoint(RectTransform source, out Vector2 local)
        {
            if (_layer == null)
            {
                local = Vector2.zero;
                return false;
            }

            Vector2 screen = source != null
                ? RectTransformUtility.WorldToScreenPoint(null, source.TransformPoint(source.rect.center))
                : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

            return RectTransformUtility.ScreenPointToLocalPointInRectangle(_layer, screen, null, out local);
        }

        private Image Rent(Sprite icon)
        {
            Image image;
            if (_pool.Count > 0)
            {
                image = _pool[_pool.Count - 1];
                _pool.RemoveAt(_pool.Count - 1);
            }
            else
            {
                GameObject go = new GameObject("FlyItem", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                go.transform.SetParent(_layer, false);

                image = go.GetComponent<Image>();
                image.raycastTarget = false;
                image.preserveAspect = true;

                RectTransform rect = image.rectTransform;
                rect.anchorMin = Vector2.one * 0.5f;
                rect.anchorMax = Vector2.one * 0.5f;
                rect.pivot = Vector2.one * 0.5f;
                rect.sizeDelta = Vector2.one * ItemSize;
            }

            image.sprite = icon;
            image.color = Color.white;
            return image;
        }

        private void Return(Image image)
        {
            if (image == null) return;
            image.gameObject.SetActive(false);
            _pool.Add(image);
        }

        private void Update()
        {
            if (_active.Count == 0) return;

            float deltaTime = Time.unscaledDeltaTime;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                Item item = _active[i];
                if (item.Advance(deltaTime))
                {
                    _active.RemoveAt(i);
                    Return(item.Image);
                    if (item.Arrival.Complete()) _completed.Add(item.Arrival.Callback);
                }
            }

            if (_completed.Count == 0) return;

            for (int i = 0; i < _completed.Count; i++)
            {
                Action callback = _completed[i];
                if (callback == null) continue;
                try { callback(); }
                catch (Exception exception) { Debug.LogException(exception, this); }
            }
            _completed.Clear();
        }

        /// <summary>单个飞行图标的状态：先向外爆开，再沿二次贝塞尔飞向终点。</summary>
        private sealed class Item
        {
            private readonly Vector2 _start;
            private readonly Vector2 _burst;
            private readonly Vector2 _control;
            private readonly Vector2 _target;
            private readonly float _delay;
            private float _elapsed;

            public Item(Image image, Vector2 start, Vector2 burst, Vector2 control, Vector2 target,
                float delay, Arrival arrival)
            {
                Image = image;
                _start = start;
                _burst = burst;
                _control = control;
                _target = target;
                _delay = delay;
                Arrival = arrival;
                _elapsed = -delay;
            }

            public Image Image { get; }
            public Arrival Arrival { get; }

            /// <summary>返回 true 表示这张已经落地，可以回收。</summary>
            public bool Advance(float deltaTime)
            {
                _elapsed += deltaTime;
                if (_elapsed < 0f) return false;

                RectTransform rect = Image.rectTransform;

                if (_elapsed < BurstDuration)
                {
                    float t = _elapsed / BurstDuration;
                    float eased = 1f - (1f - t) * (1f - t) * (1f - t);
                    rect.localPosition = Vector2.Lerp(_start, _burst, eased);
                    rect.localScale = Vector3.one * Mathf.Lerp(0.35f, 1.1f, eased);
                    return false;
                }

                float flightTime = _elapsed - BurstDuration;
                if (flightTime >= FlyDuration)
                {
                    rect.localPosition = _target;
                    return true;
                }

                float p = flightTime / FlyDuration;
                float q = p * p;
                float r = 1f - q;
                rect.localPosition = r * r * _burst + 2f * r * q * _control + q * q * _target;
                rect.localScale = Vector3.one * (p < 0.8f
                    ? Mathf.Lerp(1.1f, 0.95f, p / 0.8f)
                    : Mathf.Lerp(0.95f, 0.42f, (p - 0.8f) / 0.2f));
                return false;
            }
        }

        /// <summary>一批飞行共用的到齐计数，最后一张落地时回调一次。</summary>
        private sealed class Arrival
        {
            private int _remaining;
            private bool _done;

            public Arrival(Action callback)
            {
                Callback = callback;
            }

            public Action Callback { get; }

            public void Register()
            {
                _remaining++;
            }

            /// <summary>返回 true 表示这一批刚好全部到齐。</summary>
            public bool Complete()
            {
                if (_done) return false;
                _remaining--;
                if (_remaining > 0) return false;
                _done = true;
                return true;
            }
        }
    }
}
