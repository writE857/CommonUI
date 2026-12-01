using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 世界空间里的鱼点击接收器。
/// 点击由鱼身轮廓的 PolygonCollider2D 和 Physics2DRaycaster 命中。
/// 只需要把索引回传给 PondSpriteLayer 即可，业务逻辑仍在 GameplayPageView。
/// </summary>
[RequireComponent(typeof(PolygonCollider2D))]
public sealed class PondFishButton : MonoBehaviour, IPointerClickHandler, IPointerDownHandler, IPointerUpHandler
{
    public int Index;
    public Action<int> Clicked;

    private HashSet<int> _heldPointers;
    internal bool IsHeld => _heldPointers != null && _heldPointers.Count > 0;

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;
        if (_heldPointers == null) _heldPointers = new HashSet<int>();
        _heldPointers.Add(eventData.pointerId);
    }

    public void OnPointerUp(PointerEventData eventData) => _heldPointers?.Remove(eventData.pointerId);

    private void OnDisable() => _heldPointers?.Clear();

    public void OnPointerClick(PointerEventData eventData)
    {
        Clicked?.Invoke(Index);
    }
}
