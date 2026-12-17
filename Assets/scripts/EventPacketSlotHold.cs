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
    private RectTransform deleteOverlay;
    private float hideDeleteAt;

    internal void Bind(Func<bool> available, Action held)
    {
        canHold = available;
        onHold = held;
    }

    internal void BindLinkDelete(RectTransform icon, Func<bool> available, Action delete)
    {
        Bind(available, () =>
        {
            if (deleteOverlay == null)
            {
                deleteOverlay = EventPacketPanel.CreateDeleteOverlay(icon, "Delete Link", () =>
                {
                    HideDelete();
                    if (available()) delete();
                });
            }

            if (deleteOverlay == null) return;
            hideDeleteAt = Time.unscaledTime + GalleryThumbnailItem.DeleteRevealSeconds;
            deleteOverlay.SetAsLastSibling();
            deleteOverlay.gameObject.SetActive(true);
        });
    }

    internal void HideDelete()
    {
        if (deleteOverlay != null)
            deleteOverlay.gameObject.SetActive(false);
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
    private void OnDisable()
    {
        pointer = null;
        HideDelete();
    }

    private void Update()
    {
        if (deleteOverlay != null && deleteOverlay.gameObject.activeSelf &&
            (Time.unscaledTime >= hideDeleteAt || canHold?.Invoke() != true))
            HideDelete();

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
