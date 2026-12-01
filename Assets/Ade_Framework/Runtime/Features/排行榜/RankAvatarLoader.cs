using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

/// <summary>
/// 排行榜头像加载与缓存。条目失活时中止请求，复用时立即恢复占位头像。
/// </summary>
public sealed class RankAvatarLoader : MonoBehaviour
{
    private const int CacheLimit = 64;

    private sealed class CachedAvatar
    {
        public Texture2D texture;
        public Sprite sprite;
        public int references;
        public long lastUsed;
    }

    private static readonly Dictionary<string, CachedAvatar> cache =
        new Dictionary<string, CachedAvatar>(StringComparer.Ordinal);
    private static long accessOrder;

    private Image target;
    private Sprite defaultSprite;
    private string requestedUrl;
    private CachedAvatar currentAvatar;
    private Coroutine loading;
    private UnityWebRequest activeRequest;
    private int requestVersion;

    public void SetAvatar(Image image, string url)
    {
        image = GetOrCreateAvatarImage(image);
        if (target == image && string.Equals(requestedUrl, url, StringComparison.Ordinal)
            && (loading != null || currentAvatar != null))
            return;

        CancelLoading();
        ReleaseAvatar();
        RestoreDefault();
        if (target != image)
        {
            target = image;
            defaultSprite = target == null ? null : target.sprite;
        }
        requestedUrl = url;
        RestoreDefault();
        TryLoad();
    }

    private static Image GetOrCreateAvatarImage(Image icon)
    {
        if (icon == null)
            return null;

        // Icon 保留底图和遮罩，玩家头像统一显示在其 Image 子物体上。
        Transform child = icon.transform.Find("Image");
        Image image = child == null ? null : child.GetComponent<Image>();
        if (image != null)
            return image;

        if (child == null)
        {
            GameObject avatar = new GameObject("Image", typeof(RectTransform), typeof(CanvasRenderer));
            avatar.layer = icon.gameObject.layer;
            child = avatar.transform;
            child.SetParent(icon.transform, false);
        }

        image = child.gameObject.AddComponent<Image>();
        RectTransform rect = image.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        image.sprite = icon.sprite;
        image.color = icon.color;
        image.preserveAspect = icon.preserveAspect;
        image.raycastTarget = false;
        return image;
    }

    private void OnEnable()
    {
        TryLoad();
    }

    private void OnDisable()
    {
        CancelLoading();
        ReleaseAvatar();
        RestoreDefault();
    }

    private void OnDestroy()
    {
        CancelLoading();
        ReleaseAvatar();
    }

    private void TryLoad()
    {
        if (!isActiveAndEnabled || target == null || loading != null || currentAvatar != null)
            return;

        Uri uri;
        if (string.IsNullOrWhiteSpace(requestedUrl)
            || !Uri.TryCreate(requestedUrl, UriKind.Absolute, out uri)
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            return;

        CachedAvatar found;
        if (cache.TryGetValue(requestedUrl, out found))
        {
            UseAvatar(found);
            return;
        }
        loading = StartCoroutine(LoadAvatar(requestedUrl, ++requestVersion));
    }

    private IEnumerator LoadAvatar(string url, int version)
    {
        UnityWebRequest request = UnityWebRequestTexture.GetTexture(url, true);
        request.timeout = 12;
        activeRequest = request;
        yield return request.SendWebRequest();

        if (version != requestVersion)
            yield break;

        activeRequest = null;
        loading = null;
        if (request.result != UnityWebRequest.Result.Success)
        {
            request.Dispose();
            yield break;
        }

        Texture2D texture = DownloadHandlerTexture.GetContent(request);
        request.Dispose();
        if (texture == null)
            yield break;

        // 同一地址可能由几个条目同时请求；只保留一份下载结果。
        CachedAvatar avatar;
        if (cache.TryGetValue(url, out avatar))
        {
            Destroy(texture);
        }
        else
        {
            avatar = new CachedAvatar
            {
                texture = texture,
                sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                    new Vector2(0.5f, 0.5f))
            };
            cache.Add(url, avatar);
        }

        if (version == requestVersion && target != null && isActiveAndEnabled)
            UseAvatar(avatar);
        TrimCache(CacheLimit);
    }

    private void UseAvatar(CachedAvatar avatar)
    {
        avatar.references++;
        avatar.lastUsed = ++accessOrder;
        currentAvatar = avatar;
        target.sprite = avatar.sprite;
    }

    private void CancelLoading()
    {
        requestVersion++;
        if (loading != null)
        {
            StopCoroutine(loading);
            loading = null;
        }
        if (activeRequest != null)
        {
            activeRequest.Abort();
            activeRequest.Dispose();
            activeRequest = null;
        }
    }

    private void ReleaseAvatar()
    {
        if (currentAvatar == null)
            return;
        currentAvatar.references = Mathf.Max(0, currentAvatar.references - 1);
        currentAvatar.lastUsed = ++accessOrder;
        currentAvatar = null;
        // 尚在显示的 Sprite 不会被缓存淘汰。
        TrimCache(CacheLimit);
    }

    private void RestoreDefault()
    {
        if (target != null)
            target.sprite = defaultSprite;
    }

    /// <summary>界面不再使用头像时可回收所有未被引用的贴图。</summary>
    public static void ClearUnusedCache()
    {
        TrimCache(0);
    }

    private static void TrimCache(int limit)
    {
        while (cache.Count > limit)
        {
            string oldestUrl = null;
            CachedAvatar oldest = null;
            foreach (KeyValuePair<string, CachedAvatar> pair in cache)
            {
                if (pair.Value.references > 0)
                    continue;
                if (oldest == null || pair.Value.lastUsed < oldest.lastUsed)
                {
                    oldestUrl = pair.Key;
                    oldest = pair.Value;
                }
            }
            if (oldest == null)
                return;
            cache.Remove(oldestUrl);
            if (oldest.sprite != null)
                Destroy(oldest.sprite);
            if (oldest.texture != null)
                Destroy(oldest.texture);
        }
    }
}
