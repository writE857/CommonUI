using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public class AdeRectTrmAdaptive : MonoBehaviour
{
    public enum AdaptiveMode
    {
        Resize,
        Scale
    }

    [Header("适配方式")]
    public AdaptiveMode adaptiveMode = AdaptiveMode.Resize;

    [Header("无图片时默认像素尺寸")]
    public Vector2 defaultSize = new Vector2(1080f, 1920f);

    [Header("图片引用（可不填，默认获取同物体组件）")]
    [SerializeField] private Image targetImage;
    [SerializeField] private RawImage targetRawImage;

    private RectTransform rectTransform;
    private int lastScreenWidth = -1;
    private int lastScreenHeight = -1;

    private void Awake()
    {
        CacheComponents();
    }

    private void OnEnable()
    {
        RefreshAdaptive();
    }

    private void Update()
    {
        // Do not recalculate every frame. Recalculate only after the device resolution changes.
        if (Screen.width != lastScreenWidth || Screen.height != lastScreenHeight)
        {
            RefreshAdaptive();
        }
    }

    /// <summary>
    /// Refresh after assigning a Sprite or Texture at runtime.
    /// </summary>
    public void RefreshAdaptive()
    {
        CacheComponents();

        Vector2 imageSize = GetImageSize();
        if (imageSize.x <= 0f || imageSize.y <= 0f || Screen.width <= 0 || Screen.height <= 0)
        {
            return;
        }

        float scale = Mathf.Max(Screen.width / imageSize.x, Screen.height / imageSize.y);
        ApplyLayout(imageSize, scale);

        lastScreenWidth = Screen.width;
        lastScreenHeight = Screen.height;
    }

    private void CacheComponents()
    {
        if (rectTransform == null)
        {
            rectTransform = GetComponent<RectTransform>();
        }

        if (targetImage == null)
        {
            targetImage = GetComponent<Image>();
        }

        if (targetRawImage == null)
        {
            targetRawImage = GetComponent<RawImage>();
        }
    }

    private Vector2 GetImageSize()
    {
        if (targetImage != null && targetImage.sprite != null)
        {
            return targetImage.sprite.rect.size;
        }

        if (targetRawImage != null && targetRawImage.texture != null)
        {
            return new Vector2(targetRawImage.texture.width, targetRawImage.texture.height);
        }

        return defaultSize;
    }

    private void ApplyLayout(Vector2 imageSize, float scale)
    {
        // Make the result independent of the RectTransform values authored in the editor.
        rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        rectTransform.pivot = new Vector2(0.5f, 0.5f);
        rectTransform.anchoredPosition = Vector2.zero;

        if (adaptiveMode == AdaptiveMode.Resize)
        {
            rectTransform.localScale = Vector3.one;
            rectTransform.sizeDelta = imageSize * scale;
            return;
        }

        rectTransform.sizeDelta = imageSize;
        rectTransform.localScale = new Vector3(scale, scale, 1f);
    }
}
