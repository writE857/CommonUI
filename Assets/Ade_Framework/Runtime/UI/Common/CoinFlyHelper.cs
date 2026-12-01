using Ade_Framework;
using Ade_Framework.Integration;
using UnityEngine;

/// <summary>
/// 从任意 UI 控件播放一次「金币飞向主界面金币栏」的动画。
/// 建筑气泡（世界空间）和主界面按钮（UI 空间）都能直接用，坐标会先统一到金币特效画布。
/// </summary>
public static class CoinFlyHelper
{
    /// <summary>领取前保存屏幕起点，弹窗关闭或奖励控件回收后仍能正常播放。</summary>
    public static Vector2 GetScreenPosition(Transform source)
    {
        if (source == null)
            return new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

        Canvas canvas = source.GetComponentInParent<Canvas>();
        Camera camera = canvas != null && canvas.renderMode == RenderMode.ScreenSpaceOverlay
            ? null
            : canvas != null && canvas.worldCamera != null ? canvas.worldCamera : Camera.main;
        Vector3 position = source is RectTransform rect
            ? rect.TransformPoint(rect.rect.center) : source.position;
        return RectTransformUtility.WorldToScreenPoint(camera, position);
    }

    /// <summary>复用金币爆散、飞行动画，换成兑换票图片并飞向当前界面的兑换票栏。</summary>
    public static bool PlayTickets(Vector2 screenPosition, int ticketCount = -1)
    {
        CoinFlyEffect effect = CoinFlyEffect.Instance;
        if (effect == null || !effect.IsReady() || effect.TicketSprite == null)
            return false;

        Transform target = ResolveTicketTarget();
        if (target == null)
            return false;

        int count = ticketCount > 0 ? Mathf.Clamp(ticketCount, 1, 12) : ticketCount;
        return effect.PlayFromScreen(screenPosition, GetScreenPosition(target), count, effect.TicketSprite);
    }

    private static Transform ResolveTicketTarget()
    {
        Transform target = AdeOperationsServices.Instance.TicketTarget;
        return target != null && target.gameObject.activeInHierarchy ? target : null;
    }

    /// <summary>
    /// 从 <paramref name="source"/> 的中心播放金币飞行。
    /// </summary>
    /// <param name="source">发车控件，通常是刚点过的按钮或图标。</param>
    /// <param name="coinCount">金币数量，小于等于 0 时用特效的默认数量。</param>
    /// <returns>成功开始播放返回 true。</returns>
    public static bool Play(RectTransform source, int coinCount = -1)
    {
        if (source == null)
            return false;

        CoinFlyEffect effect = CoinFlyEffect.Instance;
        if (effect == null || !effect.IsReady())
            return false;

        Transform target = ResolveTarget();
        if (target == null)
            return false;

        Canvas sourceCanvas = source.GetComponentInParent<Canvas>();
        Camera sourceCamera = sourceCanvas != null && sourceCanvas.renderMode == RenderMode.ScreenSpaceOverlay
            ? null
            : sourceCanvas != null && sourceCanvas.worldCamera != null
                ? sourceCanvas.worldCamera
                : Camera.main;
        Vector3 sourceWorldPosition = source.TransformPoint(source.rect.center);
        if (sourceCamera != null && sourceCamera.WorldToScreenPoint(sourceWorldPosition).z <= 0f)
            return false;
        Vector2 screenPosition = RectTransformUtility.WorldToScreenPoint(sourceCamera, sourceWorldPosition);
        return effect.PlayFromScreen(screenPosition, GetScreenPosition(target), coinCount);
    }

    /// <summary>使用新项目登记的金币落点，取不到就放弃播放。</summary>
    private static Transform ResolveTarget()
    {
        Transform target = AdeOperationsServices.Instance.CoinTarget;
        return target != null && target.gameObject.activeInHierarchy ? target : null;
    }
}
