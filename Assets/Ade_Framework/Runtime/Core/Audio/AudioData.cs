using UnityEngine;
using UnityEngine.Audio;
using Ade_Framework;
using System.Collections.Generic;
using System;

[CreateAssetMenu(fileName = "New AudioData", menuName = "MyTools/AudioData")]
public class AudioData : ScriptableObject
{
    public List<AudioClip> carss;
    public bool istest;
    public bool IsClose;
    private void OnValidate()
    {
        if (IsClose)
        {
            IsClose = false;
            foreach (var item in sounds)
            {
                item.clip = null;
            }
        }

        if (!istest || carss == null || carss.Count == 0) return;

        sounds = new List<Sound>();

        foreach (var item in carss)
        {
            sounds.Add(new Sound()
            {
                name = item.name,
            });
        }

        istest = false;
        carss.Clear();
    }
    public List<Sound> sounds;
}

[System.Serializable]
public class Sound
{

    public string name;

    public AudioClip clip;

    [Range(0f, 1f)]
    public float volume = 1f;
    [Range(0f, 1f)]
    public float volumeVariance = .1f;

    [Range(.1f, 3f)]
    public float pitch = 1f;
    [Range(0f, 1f)]
    public float pitchVariance = .1f;

    public bool loop = false;

    public AudioType type = AudioType.Audio;

    public AudioMixerGroup mixerGroup;

    [HideInInspector]
    public AudioSource source;

}

public enum AudioType
{
    BGM,
    Audio
}