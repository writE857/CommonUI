using System;

/// <summary>
/// 平台服务装饰器：给 IAdService / IShareService 套一层埋点，广告位与分享场景的
/// 全部调用点自动被记录，业务侧（CommonUIRoot.Actions）一行都不用改。
/// </summary>
public sealed class TrackedAdService : IAdService
{
    private readonly IAdService _inner;

    public TrackedAdService(IAdService inner)
    {
        _inner = inner;
    }

    public void Play(string placement, Action<bool> onCompleted)
    {
        GameAnalytics.Track(GameAnalytics.Event.AdPlay, "placement", placement ?? "unknown");
        if (_inner == null)
        {
            onCompleted?.Invoke(false);
            return;
        }
        _inner.Play(placement, success =>
        {
            GameAnalytics.Track(GameAnalytics.Event.AdComplete,
                "placement", placement ?? "unknown", "success", success ? "1" : "0");
            onCompleted?.Invoke(success);
        });
    }
}

/// <summary>分享服务装饰器：记录每次分享发起与完成，覆盖体力/复活/双倍等全部分享位。</summary>
public sealed class TrackedShareService : IShareService
{
    private readonly IShareService _inner;

    public TrackedShareService(IShareService inner)
    {
        _inner = inner;
    }

    public void Open(string scene, Action<bool> onCompleted)
    {
        GameAnalytics.Track(GameAnalytics.Event.ShareStart, "scene", scene ?? "unknown");
        if (_inner == null)
        {
            onCompleted?.Invoke(false);
            return;
        }
        _inner.Open(scene, success =>
        {
            GameAnalytics.Track(GameAnalytics.Event.ShareComplete,
                "scene", scene ?? "unknown", "success", success ? "1" : "0");
            onCompleted?.Invoke(success);
        });
    }
}
