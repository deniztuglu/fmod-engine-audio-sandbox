using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>A UI area that reports presses, holds and drags for each finger on it. Used by <see cref="TouchControls"/>.</summary>
public class TouchPad : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IInitializePotentialDragHandler, IDragHandler
{
    public Action Pressed;
    public Action Released;

    /// <summary>Called on press and on every move, with the finger position in this area's local space.</summary>
    public Action<Vector2> Held;

    /// <summary>Called on every move, with all fingers on this area, the one that moved, and how far it moved in pixels.</summary>
    public Action<IReadOnlyDictionary<int, Vector2>, int, Vector2> Moved;

    private readonly Dictionary<int, Vector2> _fingers = new Dictionary<int, Vector2>();

    public void OnPointerDown(PointerEventData eventData)
    {
        _fingers[eventData.pointerId] = eventData.position;
        Pressed?.Invoke();
        ReportHeld(eventData);
    }

    public void OnInitializePotentialDrag(PointerEventData eventData) => eventData.useDragThreshold = false;

    public void OnDrag(PointerEventData eventData)
    {
        _fingers[eventData.pointerId] = eventData.position;
        Moved?.Invoke(_fingers, eventData.pointerId, eventData.delta);
        ReportHeld(eventData);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        _fingers.Remove(eventData.pointerId);
        if (_fingers.Count == 0) Released?.Invoke();
    }

    void OnDisable()
    {
        if (_fingers.Count == 0) return;
        _fingers.Clear();
        Released?.Invoke();
    }

    private void ReportHeld(PointerEventData eventData)
    {
        if (Held != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(
                (RectTransform)transform, eventData.position, eventData.pressEventCamera, out Vector2 local))
            Held(local);
    }
}
