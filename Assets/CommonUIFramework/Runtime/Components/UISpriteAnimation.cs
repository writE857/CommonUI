using System;
using UnityEngine;
using UnityEngine.UI;

namespace CommonUI
{
    /// <summary>
    /// 逐帧换图（水车、光效、跑马灯之类）。帧可以直接挂在预制体上，也可以给一个 Resources 路径自动加载。
    /// 放在模板里，任何 Image 加上就能动。
    /// </summary>
    [RequireComponent(typeof(Image))]
    [DisallowMultipleComponent]
    public sealed class UISpriteAnimation : MonoBehaviour
    {
        [Tooltip("帧序列；留空则按 Resource Path 从 Resources 加载")]
        [SerializeField] private Sprite[] frames = new Sprite[0];

        [Tooltip("Resources 下的目录，例如 LuckyWheel/WaterWheel（按文件名排序）")]
        [SerializeField] private string resourcePath = string.Empty;

        [Tooltip("帧率")]
        [SerializeField, Min(1f)] private float framesPerSecond = 12f;

        [Tooltip("是否循环；不循环则停在最后一帧")]
        [SerializeField] private bool loop = true;

        [Tooltip("随窗口打开自动播放")]
        [SerializeField] private bool playOnEnable = true;

        private Image _image;
        private int _index;
        private float _elapsed;
        private bool _playing;

        public bool IsPlaying => _playing;

        private void Awake()
        {
            _image = GetComponent<Image>();
            if ((frames == null || frames.Length == 0) && !string.IsNullOrEmpty(resourcePath))
            {
                frames = Resources.LoadAll<Sprite>(resourcePath);
                if (frames != null && frames.Length > 1)
                    Array.Sort(frames, (left, right) => string.CompareOrdinal(left.name, right.name));
            }
            if (frames != null && frames.Length > 0) _image.sprite = frames[0];
        }

        private void OnEnable()
        {
            if (!playOnEnable) return;
            Play();
        }

        public void Play()
        {
            if (frames == null || frames.Length < 2)
            {
                _playing = false;
                return;
            }
            _index = 0;
            _elapsed = 0f;
            _playing = true;
        }

        public void Stop()
        {
            _playing = false;
        }

        private void Update()
        {
            if (!_playing || _image == null || frames.Length < 2 || framesPerSecond <= 0f) return;

            float frameDuration = 1f / framesPerSecond;
            _elapsed += Time.unscaledDeltaTime;
            if (_elapsed < frameDuration) return;

            int advance = Mathf.FloorToInt(_elapsed / frameDuration);
            _elapsed -= advance * frameDuration;
            _index += advance;

            if (_index >= frames.Length)
            {
                if (loop) _index %= frames.Length;
                else
                {
                    _index = frames.Length - 1;
                    _playing = false;
                }
            }

            _image.sprite = frames[_index];
        }
    }
}
