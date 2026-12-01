using UnityEngine.Audio;
using System;
using UnityEngine;
using System.Collections.Generic;
using System.Collections;
using Ade_Framework;

namespace Ade_Framework
{
    public class AudioManager : SingleMono<AudioManager>
    {
        public AudioMixerGroup mixerGroup;
        public Sound[] sounds;
        private AudioSource _bgmSource;
        private int _sfxPoolSize = 5;
        private List<AudioSource> _sfxPool = new List<AudioSource>();
        public void InitAudio()
        {
            // 播放场景的 Main Camera 自带 AudioListener；本管理器 DontDestroyOnLoad 常驻，
            // 若在这里再挂一个，切场景时会与场景相机同时启用，触发 ByteREC「多个 AudioListener」异常。
            //（与 Lyrics_Connect 同框架保持一致）
            //bgm
            var bgmObj = new GameObject($"BGM_Channel");
            bgmObj.transform.SetParent(transform);
            _bgmSource = bgmObj.AddComponent<AudioSource>();
            _bgmSource.playOnAwake = false;
            InitializeSFXPool();
            sounds = ResourcesManager.Instance.LoadSync<AudioData>(PathDataNameClass.AudioData).sounds.ToArray();
        }

        private void InitializeSFXPool()
        {
            for (int i = 0; i < _sfxPoolSize; i++)
            {
                var sfxObj = new GameObject($"SFX_Channel_{i}");
                sfxObj.transform.SetParent(transform);
                var source = sfxObj.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                _sfxPool.Add(source);
            }
        }



        #region 音效控制

        /// <summary>
        /// 播放音效
        /// </summary>
        /// <param name="sound">音效的名字</param>
        public void PlaySFX(string sound)
        {
            if (!SoundState.sfxState || sounds == null || _sfxPool.Count == 0)
            {
                return;
            }
            Sound s = Array.Find(sounds, item => item.name == sound);
            if (s == null)
            {
                Debug.LogWarning("Sound: " + sound + " not found!");
                return;
            }
            if (s.clip == null)
            {
                s.clip = ResourcesManager.Instance.LoadSync<AudioClip>(s.name);
            }
            if (s.clip == null)
                return;
            AudioSource source = GetAvailableSFXSource();
            if (source.isPlaying)
            {
                return;
            }
            source.volume = Mathf.Clamp01(s.volume + UnityEngine.Random.Range(-s.volumeVariance, s.volumeVariance));
            source.pitch = Mathf.Clamp(s.pitch + UnityEngine.Random.Range(-s.pitchVariance, s.pitchVariance), 0.1f, 3f);
            source.outputAudioMixerGroup = s.mixerGroup != null ? s.mixerGroup : mixerGroup;
            source.PlayOneShot(s.clip);
        }
 
        public void StopAllSFX()
        {
            foreach (var source in _sfxPool) source.Stop();
        }


        private AudioSource GetAvailableSFXSource()
        {
            return _sfxPool.Find(source => !source.isPlaying) ?? _sfxPool[0];
        }


        // 协程监控播放状态
        private IEnumerator MonitorPlayback(PlayBack playback)
        {
            yield return new WaitWhile(() => playback.source.isPlaying);
            playback.finishFunc?.Invoke();
            StopCoroutine(nameof(MonitorPlayback));
        }
        #endregion


        #region 背景音乐控制
        /// <summary>
        /// 播放bgm
        /// </summary>
        /// <param name="bgm">bgm的名字</param>
        public void PlayBGM(string bgm)
        {
            //
            LogManager.Log("PlayBGM" + "|" + SoundState.musicState);
            SoundState.BackgroundBGM=bgm;
            if (!SoundState.musicState)
            {
                return;
            }
            Sound s = Array.Find(sounds, item => item.name == bgm);
            if (s == null)
            {
                Debug.LogWarning("Sound: " + name + " not found!");
                return;
            }
            if (_bgmSource.clip != null && _bgmSource.clip.name == bgm && _bgmSource.isPlaying)
            {
                return;
            }
            _bgmSource.volume = s.volume;
            _bgmSource.clip = s.clip;
            _bgmSource.loop = s.loop;
            _bgmSource.Play();
        }
        /// <summary>
        /// 停止背景音乐
        /// </summary>
        public void StopBGM() => _bgmSource.Stop();
        /// <summary>
        /// 暂停背景音乐
        /// </summary>
        public void PauseBGM() => _bgmSource.Pause();
        /// <summary>
        /// 取消暂停背景音乐
        /// </summary>
        public void ResumeBGM()
        {
            _bgmSource.UnPause();
        }

        #endregion

        class PlayBack
        {
            public AudioSource source;
            public Action finishFunc;
            public PlayBack(AudioSource source, Action finishFunc)
            {
                this.source = source;
                this.finishFunc = finishFunc;
            }
        }
    }

}
[System.Serializable]
public static class SoundState
{

    public static string BackgroundBGM;
    public static bool sfxState
    {
        get => PlayerPrefsManager.GetBool("SoundState", true);

        set
        {

            PlayerPrefsManager.SetBool("SoundState", value);
            if (!value)
            {
                AudioManager.Instance.StopAllSFX();
            }
        }
    }
    public static bool musicState
    {
        get => PlayerPrefsManager.GetBool("MusicState", true);

        set
        {
            PlayerPrefsManager.SetBool("MusicState", value);
            if (value)
            {
                AudioManager.Instance.PlayBGM(BackgroundBGM);
            }
            else
            {
                AudioManager.Instance.StopBGM();
            }
        }
    }
}
