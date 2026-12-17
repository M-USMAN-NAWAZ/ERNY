using UnityEngine;
using UnityEngine.UI;

public class GalleryPreviewPanel : MonoBehaviour
{
    internal const float CloseButtonSize = 168f;
    private const float PhotoHeaderGap = 24f;

    [SerializeField] private Image previewImage;
    [SerializeField] private Sprite packetCloseIcon;
    internal Image PreviewImage => previewImage;

    private Sprite runtimeSprite;
    private RectTransform closeButton;
    private Canvas canvas;
    private Vector2 photoHeightAnchors;

    public void Show(Texture2D texture)
    {
        ClearSprite();

        if (texture == null)
            return;

        runtimeSprite = Sprite.Create(
            texture,
            new Rect(0f, 0f, texture.width, texture.height),
            new Vector2(0.5f, 0.5f),
            100f);

        previewImage.sprite = runtimeSprite;
        previewImage.preserveAspect = true;

        EnsureCloseButton();
        if (canvas != null)
        {
            if (transform.parent != canvas.transform)
                transform.SetParent(canvas.transform, false);
            transform.SetAsLastSibling();
        }

        // Keep the backdrop blocking taps to the screens beneath it.
        if (TryGetComponent(out Button backdropButton))
            backdropButton.enabled = false;

        UpdatePhotoHeight();
        gameObject.SetActive(true);
    }

    internal void EnsureCloseButton(Font font = null)
    {
        if (closeButton != null)
            return;

        // Packet previews clone this panel, including any close button already created for the gallery.
        closeButton = (RectTransform)transform.Find("Close Preview");
        if (closeButton == null)
            CreateCloseButton(font);

        var button = closeButton.GetComponent<Button>();
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(ClosePreview);
        closeButton.SetAsLastSibling();
        canvas = GetComponentInParent<Canvas>(true)?.rootCanvas;
        PositionCloseButton();
    }

    private void CreateCloseButton(Font font)
    {
        var close = new GameObject("Close Preview", typeof(RectTransform), typeof(Image), typeof(Button));
        close.layer = gameObject.layer;
        closeButton = (RectTransform)close.transform;
        closeButton.SetParent(transform, false);
        closeButton.anchorMin = closeButton.anchorMax = closeButton.pivot = Vector2.one;
        closeButton.anchoredPosition = Vector2.zero;
        closeButton.sizeDelta = new Vector2(CloseButtonSize, CloseButtonSize);
        close.GetComponent<Image>().color = Color.clear;

        if (packetCloseIcon != null)
        {
            var icon = new GameObject("Close Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            icon.gameObject.layer = gameObject.layer;
            icon.rectTransform.SetParent(closeButton, false);
            icon.rectTransform.anchorMin = new Vector2(.16f, .16f);
            icon.rectTransform.anchorMax = new Vector2(.84f, .84f);
            icon.rectTransform.offsetMin = icon.rectTransform.offsetMax = Vector2.zero;
            icon.sprite = packetCloseIcon;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            close.GetComponent<Button>().targetGraphic = icon;
            return;
        }

        var label = new GameObject("Close Label", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        label.gameObject.layer = gameObject.layer;
        label.rectTransform.SetParent(closeButton, false);
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
        label.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 16;
        label.resizeTextMaxSize = 72;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = Color.white;
        label.raycastTarget = false;
        label.text = "X";
    }

    private void LateUpdate()
    {
        if (runtimeSprite != null)
            UpdatePhotoHeight();
        if (closeButton != null)
            PositionCloseButton();
    }

    private void UpdatePhotoHeight()
    {
        Rect safeArea = Screen.safeArea;
        float screenHeight = Screen.height;
        var heightAnchors = new Vector2(safeArea.yMin / screenHeight, safeArea.yMax / screenHeight);
        if (heightAnchors == photoHeightAnchors)
            return;

        photoHeightAnchors = heightAnchors;
        RectTransform frame = previewImage.rectTransform;
        float leftOffset = frame.offsetMin.x;
        float rightOffset = frame.offsetMax.x;
        frame.anchorMin = new Vector2(frame.anchorMin.x, heightAnchors.x);
        frame.anchorMax = new Vector2(frame.anchorMax.x, heightAnchors.y);
        frame.offsetMin = new Vector2(leftOffset, 0f);
        frame.offsetMax = new Vector2(rightOffset, -(CloseButtonSize + PhotoHeaderGap));
    }

    private void PositionCloseButton()
    {
        var bounds = (RectTransform)transform;
        var camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(bounds, Screen.safeArea.max, camera, out var topRight))
            closeButton.anchoredPosition = topRight - bounds.rect.max;
    }

    public void ClosePreview()
    {
        gameObject.SetActive(false);
    }

    private void OnDisable()
    {
        ClearSprite();
    }

    private void ClearSprite()
    {
        if (previewImage != null)
            previewImage.sprite = null;

        if (runtimeSprite != null)
        {
            Destroy(runtimeSprite);
            runtimeSprite = null;
        }
    }
}
