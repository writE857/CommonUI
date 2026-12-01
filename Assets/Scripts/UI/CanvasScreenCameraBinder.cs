using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 把 Canvas 从 Screen Space - Overlay 切到 Screen Space - Camera，并绑定主相机。
///
/// 为什么必须切：Overlay 模式的 Canvas 永远渲染在所有 SpriteRenderer 之上，
/// 且不参与 sortingLayer / sortingOrder 排序。玩法页的鱼塘物件层改用 SpriteRenderer 后，
/// 必须让 Canvas 进入同一套排序系统，才能做到「鱼压在鱼塘底图之上、被订单卡和 HUD 压住」。
///
/// planeDistance 取 1：Canvas 贴在相机前方 1 单位处（z ≈ -9），比世界原点上的 Sprite 更靠近相机。
/// 这样 EventSystem 射线检测时 UI 永远优先命中，点击 HUD 不会被鱼塘的 Collider2D 抢走。
/// </summary>
[RequireComponent(typeof(Canvas))]
public sealed class CanvasScreenCameraBinder : MonoBehaviour
{
    [Tooltip("Canvas 距离相机的深度。取小值让 UI 在射线检测里优先于世界空间的 Sprite。")]
    public float planeDistance = 1f;

    [Tooltip("Canvas 的排序序号。必须大于物件层的 sortingOrder，才能在视觉上压住鱼。")]
    public int sortingOrder = 100;

    private void OnEnable()
    {
        Apply();
    }

    /// <summary>重新绑定相机与排序参数；相机重建或场景切换后可再次调用。</summary>
    public void Apply()
    {
        Canvas canvas = GetComponent<Canvas>();
        if (canvas == null) return;

        Camera cam = Camera.main;
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        canvas.planeDistance = planeDistance;
        canvas.sortingOrder = sortingOrder;

        EnsurePhysicsRaycaster(cam);
    }

    /// <summary>
    /// 物件层用 Collider2D 接点击，相机上必须有 Physics2DRaycaster。
    /// 它和 GraphicRaycaster 并行工作，EventSystem 会按命中距离合并两条射线结果。
    /// </summary>
    public static void EnsurePhysicsRaycaster(Camera cam)
    {
        if (cam == null) return;
        if (cam.GetComponent<Physics2DRaycaster>() == null)
            cam.gameObject.AddComponent<Physics2DRaycaster>();
    }
}
