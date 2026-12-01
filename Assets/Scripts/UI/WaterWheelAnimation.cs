using System;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Image))]
public sealed class WaterWheelAnimation : MonoBehaviour
{
    private const string FrameResourcesPath = "LuckyWheel/WaterWheel";

    [SerializeField, Min(1f)] private float framesPerSecond = 12f;

    private Image image;
    private Sprite[] frames = new Sprite[0];
    private int currentFrame;
    private float elapsed;

    private void Awake()
    {
        image = GetComponent<Image>();
        frames = Resources.LoadAll<Sprite>(FrameResourcesPath);
        Array.Sort(frames, (left, right) => StringComparer.Ordinal.Compare(left.name, right.name));

        if (frames.Length > 0)
            image.sprite = frames[0];
    }

    private void OnEnable()
    {
        elapsed = 0f;
        currentFrame = 0;
        if (image != null && frames.Length > 0)
            image.sprite = frames[0];
    }

    private void Update()
    {
        if (image == null || frames.Length < 2 || framesPerSecond <= 0f)
            return;

        float frameDuration = 1f / framesPerSecond;
        elapsed += Time.unscaledDeltaTime;
        if (elapsed < frameDuration)
            return;

        int framesToAdvance = Mathf.FloorToInt(elapsed / frameDuration);
        elapsed -= framesToAdvance * frameDuration;
        currentFrame = (currentFrame + framesToAdvance) % frames.Length;
        image.sprite = frames[currentFrame];
    }
}
