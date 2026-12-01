using UnityEngine;
using UnityEngine.UI;

/// <summary>把首页卷轴的矩形位置同步给草地和鱼塘精灵。</summary>
[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(ScrollRect))]
public sealed class MainMenuScenery : MonoBehaviour
{
    internal const float PondSize = 600f;
    internal const float PondTop = 460f;
    internal const float PondGap = 32f;
    internal const float PondScaleX = 1.6f;
    internal const float PondScaleY = 1.5f;

    internal static Vector3 GetPondSpriteScale(Vector2 frameSize, Vector2 spriteSize)
    {
        float fit = Mathf.Min(frameSize.x / spriteSize.x, frameSize.y / spriteSize.y);
        return new Vector3(fit * PondScaleX, fit * PondScaleY, 1f);
    }

    private RectTransform content;
    private RectTransform viewport;
    private Canvas canvas;
    private SpriteRenderer[] sprites;
    private float scrollRange;
    private RectTransform firstGrass;
    private RectTransform lastGrass;

    private void OnEnable()
    {
#if UNITY_EDITOR
        if (UnityEditor.SceneManagement.PrefabStageUtility.GetPrefabStage(gameObject) != null)
            return;
#endif

        ScrollRect scroll = GetComponent<ScrollRect>();
        content = scroll.content;
        viewport = scroll.viewport;
        canvas = GetComponentInParent<Canvas>()?.rootCanvas;
        if (content == null || viewport == null || canvas == null) return;

        sprites = content.GetComponentsInChildren<SpriteRenderer>();
        RectTransform first = content.Find("PondGroup/Group_1") as RectTransform;
        RectTransform last = content.Find("PondGroup/Group_" + ProvincePondBoard.GroupCount) as RectTransform;
        scrollRange = first != null && last != null ? first.anchoredPosition.y - last.anchoredPosition.y : 0f;
        firstGrass = null;
        lastGrass = null;
        foreach (SpriteRenderer renderer in sprites)
        {
            if (!(renderer.transform.parent is RectTransform frame) || frame.parent != content) continue;
            if (firstGrass == null) firstGrass = frame;
            lastGrass = frame;
        }
        Canvas.willRenderCanvases += FitScenery;
    }

    private void OnDisable()
    {
        Canvas.willRenderCanvases -= FitScenery;
    }

    private void FitScenery()
    {
        if (canvas == null || content == null || viewport == null) return;

        Camera camera = canvas.worldCamera;
        RectTransform canvasRect = (RectTransform)canvas.transform;
        if (camera == null || canvasRect.rect.width <= 0f || viewport.rect.height <= 0f)
            return;

        // 让最后一个鱼塘能滑到第一个鱼塘的起始位置。
        Vector2 contentSize = content.sizeDelta;
        float height = viewport.rect.height + scrollRange;
        if (!Mathf.Approximately(contentSize.y, height))
            content.sizeDelta = new Vector2(contentSize.x, height);

        // 根 Canvas 覆盖相机视口，和滚动区使用同一套坐标，也适用于模拟器的预览比例。
        Vector3 bottomLeft = viewport.InverseTransformPoint(canvasRect.TransformPoint(canvasRect.rect.min));
        Vector3 topRight = viewport.InverseTransformPoint(canvasRect.TransformPoint(canvasRect.rect.max));
        float grassWidth = topRight.x - bottomLeft.x;
        float topInset = Mathf.Max(0f, topRight.y - viewport.rect.yMax);
        float bottomInset = Mathf.Max(0f, viewport.rect.yMin - bottomLeft.y);
        float centerShift = (bottomLeft.x + topRight.x) * .5f - viewport.rect.center.x;

        foreach (SpriteRenderer renderer in sprites)
        {
            if (renderer == null || renderer.sprite == null || !(renderer.transform.parent is RectTransform frame))
                continue;

            Vector2 size = frame.rect.size;
            Vector2 spriteSize = renderer.sprite.bounds.size;
            Vector3 center = frame.TransformPoint(frame.rect.center);
            Vector3 spriteScale;
            if (frame.parent == content)
            {
                // 草地延伸到安全区外，让刘海两侧也铺满。
                size.x = grassWidth;
                center += frame.TransformVector(Vector3.right * centerShift);
                float extraTop = frame == firstGrass ? topInset : 0f;
                float extraBottom = frame == lastGrass
                    ? Mathf.Max(0f, height + bottomInset + frame.anchoredPosition.y - size.y * .5f)
                    : 0f;
                size.y += extraTop + extraBottom;
                center += frame.TransformVector(Vector3.up * ((extraTop - extraBottom) * .5f));
                spriteScale = new Vector3(size.x / spriteSize.x, size.y / spriteSize.y, 1f);
            }
            else
            {
                spriteScale = GetPondSpriteScale(size, spriteSize);
            }

            Transform sprite = renderer.transform;
            Vector3 position = center + camera.transform.forward * .1f;
            if (sprite.position != position) sprite.position = position;
            if (sprite.localScale != spriteScale) sprite.localScale = spriteScale;
        }
    }
}
