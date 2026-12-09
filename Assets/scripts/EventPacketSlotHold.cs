using System;
using UnityEngine;
using UnityEngine.EventSystems;

internal sealed class EventPacketSlotHold : MonoBehaviour,
    IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    private const float HoldSeconds = .5f;
    private Func<bool> canHold;
    private Action onHold;
    private PointerEventData pointer;
    private float deadline, moveLimitSquared;

    internal void Bind(Func<bool> available, Action held)
    {
        canHold = available;
        onHold = held;
    }

    public void OnPointerDown(PointerEventData data)
    {
        if (pointer != null || data.button != PointerEventData.InputButton.Left || canHold?.Invoke() != true)
            return;
        pointer = data;
        deadline = Time.unscaledTime + HoldSeconds;
        float limit = Mathf.Max(1, EventSystem.current?.pixelDragThreshold ?? 10);
        moveLimitSquared = limit * limit;
    }

    public void OnPointerUp(PointerEventData data) { if (pointer == data) pointer = null; }
    public void OnPointerExit(PointerEventData data) { if (pointer == data) pointer = null; }
    private void OnDisable() => pointer = null;

    private void Update()
    {
        if (pointer == null) return;
        if (!pointer.eligibleForClick || pointer.dragging || canHold?.Invoke() != true ||
            (pointer.position - pointer.pressPosition).sqrMagnitude > moveLimitSquared)
        {
            pointer = null;
            return;
        }

        if (Time.unscaledTime < deadline) return;
        // A held press must not also open the document when released.
        pointer.eligibleForClick = false;
        pointer = null;
        onHold?.Invoke();
    }
}
