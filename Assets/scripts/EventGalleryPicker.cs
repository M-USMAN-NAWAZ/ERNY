using System.Collections;
using System.Collections.Generic;
using System;
using ImageCropperNamespace;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

public class EventGalleryPicker : MonoBehaviour
{
    public static EventGalleryPicker Instance { get; private set; }

    [SerializeField] private GameObject galleryPanel;

    private void Awake()
    {
        Instance = this;
    }

    [Header("Popup")]
    [SerializeField] private GameObject sourcePopup;
    [SerializeField] private Sprite packetFilesIcon;
    [SerializeField] private RuntimeAnimatorController packetPopupController;

    internal GameObject CreatePacketSourcePopup(Action<EventPacketPicker.Source> pick, Action close)
    {
        if (sourcePopup == null || packetFilesIcon == null) return null;
        var popup = Instantiate(sourcePopup, sourcePopup.transform.parent, false);
        popup.name = "Packet Upload Sources";
        if (packetPopupController != null && popup.transform.Find("Image") is RectTransform sheet)
        {
            // The Gallery clip animates Image to y = 0. Keep the Packet sheet's original resting position.
            var host = (RectTransform)new GameObject("Gallery popup animation", typeof(RectTransform)).transform;
            host.SetParent(popup.transform, false);
            host.anchorMin = Vector2.zero;
            host.anchorMax = Vector2.one;
            var position = sheet.anchoredPosition;
            host.offsetMin = host.offsetMax = Vector2.up * position.y;
            sheet.SetParent(host, false);
            sheet.anchoredPosition = new Vector2(position.x, 0f);
            host.gameObject.AddComponent<Animator>().runtimeAnimatorController = packetPopupController;
        }
        foreach (var button in popup.GetComponentsInChildren<Button>(true))
        {
            string action = button.onClick.GetPersistentEventCount() > 0
                ? button.onClick.GetPersistentMethodName(0) : null;
            button.onClick = new Button.ButtonClickedEvent();
            if (button.gameObject == popup)
            {
                button.onClick.AddListener(() => close());
                continue;
            }

            var source = action == nameof(CaptureFromCamera) ? EventPacketPicker.Source.Camera
                : action == nameof(PickFromGallery) ? EventPacketPicker.Source.Gallery
                : EventPacketPicker.Source.Files;
            button.name = source.ToString();
            if (source == EventPacketPicker.Source.Files)
            {
                button.image.sprite = packetFilesIcon;
                button.image.preserveAspect = true;
            }
            button.onClick.AddListener(() => pick(source));
        }
        popup.SetActive(false);
        return popup;
    }

    [Header("Image Row")]
    [SerializeField] private RectTransform imageRow;
    [SerializeField] private Button addImageButton;
    [SerializeField] private GalleryThumbnailItem thumbnailPrefab;
    internal Button DeleteButtonTemplate => thumbnailPrefab == null ? null : thumbnailPrefab.DeleteButton;

    [Header("Settings")]
    [SerializeField] private int maximumImages = 20;
    [SerializeField] private int maximumImageSize = 2048;
    [SerializeField] private bool ovalCrop;

    private readonly List<GalleryThumbnailItem> thumbnails =
        new List<GalleryThumbnailItem>();

    private readonly List<string> deletedUploadedUrls =
        new List<string>();

    private List<string> preparedUploadedUrls;
    private bool loadPreparedImages;
    private bool isImportingImages;
    private Text emptyGalleryMessage;
    private const int NormalTopPadding = 24;
    private const int EmptyTopPadding = 150;

    // New images that still need uploading.
    public List<Texture2D> SelectedImages
    {
        get
        {
            List<Texture2D> images = new List<Texture2D>();

            foreach (GalleryThumbnailItem thumbnail in thumbnails)
            {
                if (string.IsNullOrEmpty(thumbnail.UploadedUrl))
                    images.Add(thumbnail.Texture);
            }

            return images;
        }
    }

    public List<string> ExistingUploadedUrls
    {
        get
        {
            // Gallery was not opened, so return the saved event URLs.
            if (loadPreparedImages && preparedUploadedUrls != null)
                return new List<string>(preparedUploadedUrls);

            List<string> urls = new List<string>();

            foreach (GalleryThumbnailItem thumbnail in thumbnails)
            {
                if (!string.IsNullOrEmpty(thumbnail.UploadedUrl))
                    urls.Add(thumbnail.UploadedUrl);
            }

            return urls;
        }
    }

    // Previously uploaded images that were deleted or replaced.
    public List<string> DeletedUploadedUrls =>
        new List<string>(deletedUploadedUrls);

    public void OpenPopup()
    {
        if (isImportingImages)
            return;

        BindImageRow(ExpandOnClick.LastExpandedWindow);

        if (thumbnails.Count >= maximumImages)
        {
            ShowImageLimitPopup();
            return;
        }

        sourcePopup.SetActive(true);
    }

    private void ShowImageLimitPopup()
    {
        if (pops.instance == null)
        {
            Debug.LogWarning("Gallery image limit reached, but the Pops component is unavailable.");
            return;
        }

        pops.instance.popbox.SetActive(true);
        pops.instance.header.text = "Uh oh!";
        pops.instance.description.text =
            $"You have exceeded the {maximumImages} photo limit. Kindly remove some photo selections.";

        if (eventgetter.instance != null && eventgetter.instance.UpgradeBtn != null)
            eventgetter.instance.UpgradeBtn.SetActive(false);

        pops.instance.pp.Play("popp");
    }

    public void ClosePopup()
    {
        //imageBeingUpdated = null;
        sourcePopup.SetActive(false);
    }

    // public void PickFromGallery()
    // {
    //     BindImageRow(ExpandOnClick.LastExpandedWindow);
    //     sourcePopup.SetActive(false);

    //     if (NativeGallery.IsMediaPickerBusy())
    //         return;

    //     NativeGallery.GetImageFromGallery(path =>
    //     {
    //         if (string.IsNullOrEmpty(path))
    //             return;

    //         Texture2D image = NativeGallery.LoadImageAtPath(
    //             path,
    //             maximumImageSize,
    //             false);

    //         if (image == null)
    //         {
    //             Debug.LogError("Could not load gallery image: " + path);
    //             return;
    //         }

    //         OpenCropper(image);

    //     }, "Select an image", "image/*");
    // }


    public void PickFromGallery()
    {
        BindImageRow(ExpandOnClick.LastExpandedWindow);
        sourcePopup.SetActive(false);

        if (NativeGallery.IsMediaPickerBusy())
            return;

        if (thumbnails.Count >= maximumImages)
        {
            ShowImageLimitPopup();
            return;
        }

        if (NativeGallery.CanSelectMultipleFilesFromGallery())
        {
            int remainingSlots = maximumImages - thumbnails.Count;

            NativeGallery.GetImagesFromGallery(
                AddSelectedImages,
                remainingSlots,
                "Select images",
                "image/*");
        }
        else
        {
            // Unity Editor and devices without multi-select support.
            NativeGallery.GetImageFromGallery(path =>
            {
                if (!string.IsNullOrEmpty(path))
                    AddSelectedImages(new[] { path });
            }, "Select an image", "image/*");
        }
    }

    private void AddSelectedImages(string[] paths)
    {
        if (paths == null || isImportingImages)
            return;

        StartCoroutine(AddSelectedImagesSequentially(paths));
    }

    private IEnumerator AddSelectedImagesSequentially(string[] paths)
    {
        isImportingImages = true;

        bool exceededLimit =
            paths.Length > maximumImages - thumbnails.Count;

        foreach (string path in paths)
        {
            if (thumbnails.Count >= maximumImages)
                break;

            if (string.IsNullOrEmpty(path))
                continue;

            Texture2D image = NativeGallery.LoadImageAtPath(
                path,
                maximumImageSize,
                false);

            if (image != null)
            {
                AddImage(image);
            }
            else
            {
                Debug.LogError("Could not load gallery image: " + path);
            }

            yield return null;
        }

        if (exceededLimit)
            ShowImageLimitPopup();

        isImportingImages = false;
    }

    public void CaptureFromCamera()
    {
        BindImageRow(ExpandOnClick.LastExpandedWindow);
        sourcePopup.SetActive(false);

        if (thumbnails.Count >= maximumImages)
        {
            ShowImageLimitPopup();
            return;
        }

        if (NativeCamera.IsCameraBusy())
            return;

        NativeCamera.TakePicture(path =>
        {
            if (string.IsNullOrEmpty(path))
                return;

            Texture2D image = NativeCamera.LoadImageAtPath(
                path,
                maximumImageSize,
                false);

            if (image == null)
            {
                Debug.LogError("Could not load captured image: " + path);
                return;
            }

            //OpenCropper(image);
            AddImage(image);

        }, maximumImageSize, true, NativeCamera.PreferredCamera.Default);
    }

    private void OpenCropper(Texture2D sourceImage)
    {
        ImageCropper.Instance.Show(
            sourceImage,
            (result, originalImage, croppedImage) =>
            {
                if (result && croppedImage != null)
                    AddImage(croppedImage);

                if (originalImage != null && originalImage != croppedImage)
                    Destroy(originalImage);
            },
            new ImageCropper.Settings
            {
                markTextureNonReadable = false,
                ovalSelection = ovalCrop,
                autoZoomEnabled = true,
                imageBackground = Color.clear,
                selectionMinAspectRatio = 1f,
                selectionMaxAspectRatio = 1f
            },
            LimitCroppedImageSize);
    }

    private static void LimitCroppedImageSize(ref int width, ref int height)
    {
        const int maxDimension = 2048;
        int largest = Mathf.Max(width, height);
        if (largest <= maxDimension)
            return;

        float scale = maxDimension / (float)largest;
        width = Mathf.Max(1, Mathf.RoundToInt(width * scale));
        height = Mathf.Max(1, Mathf.RoundToInt(height * scale));
    }

    private void AddImage(Texture2D image)
    {
        BindImageRow(ExpandOnClick.LastExpandedWindow);

        if (thumbnails.Count >= maximumImages)
        {
            Destroy(image);
            ShowImageLimitPopup();
            return;
        }

        if (imageRow == null || addImageButton == null)
        {
            Debug.LogError("No editable GalleryOpen image row is active.");
            Destroy(image);
            return;
        }

        GalleryThumbnailItem thumbnail =
            Instantiate(thumbnailPrefab, imageRow);

        thumbnail.Initialize(
            image,
            null,
            DeleteImage);

        KeepAddButtonAtTopLeft();

        thumbnails.Add(thumbnail);
        UpdateEmptyGalleryState();
        ExpandOnClick.RefreshGalleryHeight(imageRow);

        addImageButton.interactable = true;
    }

    private void DeleteImage(GalleryThumbnailItem thumbnail)
    {
        RememberDeletedUrl(thumbnail.UploadedUrl);
        thumbnails.Remove(thumbnail);

        if (thumbnail.Texture != null)
            Destroy(thumbnail.Texture);

        thumbnail.transform.SetParent(null, false);
        Destroy(thumbnail.gameObject);
        KeepAddButtonAtTopLeft();
        UpdateEmptyGalleryState();
        ExpandOnClick.RefreshGalleryHeight(imageRow);

        addImageButton.interactable = true;
    }

    private void RememberDeletedUrl(string url)
    {
        if (string.IsNullOrEmpty(url))
            return;

        if (!deletedUploadedUrls.Contains(url))
            deletedUploadedUrls.Add(url);
    }

    public void LoadUploadedImages(List<string> urls)
    {
        ResetImages();

        if (urls == null)
            return;

        foreach (string url in urls)
        {
            if (string.IsNullOrWhiteSpace(url))
                continue;

            GalleryThumbnailItem thumbnail =
                Instantiate(thumbnailPrefab, imageRow);
            thumbnail.Initialize(null, url, DeleteImage);
            thumbnails.Add(thumbnail);
        }

        KeepAddButtonAtTopLeft();
        UpdateEmptyGalleryState();
        ExpandOnClick.RefreshGalleryHeight(imageRow);
        addImageButton.interactable = true;

        foreach (GalleryThumbnailItem thumbnail in thumbnails)
            StartCoroutine(DownloadUploadedImage(thumbnail));
    }

    public void PrepareForUpdate(List<string> urls)
    {
        ResetImages();
        preparedUploadedUrls = urls != null
            ? new List<string>(urls)
            : new List<string>();
        loadPreparedImages = true;
    }

    public void BindImageRow(RectTransform row)
    {
        if (row == null || row.name != "GalleryOpen")
            return;

        Button rowAddButton = FindAddImageButton(row);

        // The read-only event gallery has no visible add button.
        if (rowAddButton == null || !rowAddButton.gameObject.activeSelf)
            return;

        if (imageRow != row)
        {
            ResetImages();
            imageRow = row;
            addImageButton = rowAddButton;
            emptyGalleryMessage = null;
        }
        else
        {
            addImageButton = rowAddButton;
        }

        ConfigureImageRow();

        if (!loadPreparedImages)
        {
            ExpandOnClick.RefreshGalleryHeight(imageRow);
            return;
        }

        List<string> urls = preparedUploadedUrls;
        preparedUploadedUrls = null;
        loadPreparedImages = false;
        LoadUploadedImages(urls);
    }

    private Button FindAddImageButton(RectTransform row)
    {
        foreach (Transform child in row)
        {
            Button button = child.GetComponent<Button>();

            if (button != null &&
                child.GetComponent<GalleryThumbnailItem>() == null)
                return button;
        }

        return null;
    }

    private void ConfigureImageRow()
    {
        GridLayoutGroup grid = imageRow.GetComponent<GridLayoutGroup>();

        if (grid != null)
        {
            grid.startAxis = GridLayoutGroup.Axis.Horizontal;
            grid.childAlignment = TextAnchor.UpperLeft;
        }

        KeepAddButtonAtTopLeft();
        EnsureEmptyGalleryMessage();
        UpdateEmptyGalleryState();
    }

    private void KeepAddButtonAtTopLeft()
    {
        if (imageRow == null || addImageButton == null)
            return;

        addImageButton.transform.SetAsFirstSibling();
    }

    private void EnsureEmptyGalleryMessage()
    {
        Transform existing = imageRow.Find("EmptyGalleryMessage");

        if (existing != null)
        {
            emptyGalleryMessage = existing.GetComponent<Text>();
            return;
        }

        GameObject messageObject = new GameObject(
            "EmptyGalleryMessage",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Text),
            typeof(LayoutElement));

        messageObject.transform.SetParent(imageRow, false);

        RectTransform rect = messageObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -12f);
        rect.sizeDelta = new Vector2(-140f, 126f);

        LayoutElement layout = messageObject.GetComponent<LayoutElement>();
        layout.ignoreLayout = true;

        emptyGalleryMessage = messageObject.GetComponent<Text>();
        emptyGalleryMessage.text = "Add your favorite photos.";
        emptyGalleryMessage.font =
            Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        emptyGalleryMessage.fontSize = 64;
        emptyGalleryMessage.color = new Color32(41, 46, 67, 255);
        emptyGalleryMessage.alignment = TextAnchor.MiddleCenter;
        emptyGalleryMessage.raycastTarget = false;
    }

    private void UpdateEmptyGalleryState()
    {
        SetEmptyGalleryVisible(thumbnails.Count == 0);
    }

    private void SetEmptyGalleryVisible(bool visible)
    {
        if (imageRow == null)
            return;

        EnsureEmptyGalleryMessage();
        emptyGalleryMessage.gameObject.SetActive(visible);

        GridLayoutGroup grid = imageRow.GetComponent<GridLayoutGroup>();
        if (grid != null)
            grid.padding.top = visible ? EmptyTopPadding : NormalTopPadding;
    }

    private IEnumerator DownloadUploadedImage(GalleryThumbnailItem thumbnail)
    {
        string url = thumbnail.UploadedUrl;
        string requestUrl;

        try
        {
            requestUrl = new Uri(url).AbsoluteUri;
        }
        catch (UriFormatException exception)
        {
            Debug.LogError("Invalid gallery image URL: " + url +
                "\n" + exception.Message);
            yield break;
        }

        using (UnityWebRequest request =
               UnityWebRequestTexture.GetTexture(requestUrl, false))
        {
            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError("Could not load gallery image: " + url);
                yield break;
            }

            Texture2D texture = DownloadHandlerTexture.GetContent(request);
            if (thumbnail == null)
            {
                Destroy(texture);
                yield break;
            }

            thumbnail.SetImage(texture, url);
        }
    }

    // Call after upload when the API returns URLs in the same order.
    public void ApplyUploadedUrls(List<string> uploadedUrls)
    {
        List<GalleryThumbnailItem> pending =
            new List<GalleryThumbnailItem>();

        foreach (GalleryThumbnailItem thumbnail in thumbnails)
        {
            if (string.IsNullOrEmpty(thumbnail.UploadedUrl))
                pending.Add(thumbnail);
        }

        if (uploadedUrls == null ||
            uploadedUrls.Count != pending.Count)
        {
            Debug.LogError(
                "Uploaded URL count does not match pending images.");
            return;
        }

        for (int i = 0; i < pending.Count; i++)
        {
            pending[i].SetImage(
                pending[i].Texture,
                uploadedUrls[i]);
        }

        deletedUploadedUrls.Clear();
    }

    public void ResetImages()
    {
        StopAllCoroutines();
        isImportingImages = false;
        sourcePopup.SetActive(false);

        foreach (GalleryThumbnailItem thumbnail in thumbnails)
        {
            if (thumbnail.Texture != null)
                Destroy(thumbnail.Texture);

            thumbnail.transform.SetParent(null, false);
            Destroy(thumbnail.gameObject);
        }

        thumbnails.Clear();
        deletedUploadedUrls.Clear();
        UpdateEmptyGalleryState();
        ExpandOnClick.RefreshGalleryHeight(imageRow);
        if (addImageButton != null)
            addImageButton.interactable = true;
    }



    public void ShowUploadedImages(List<string> urls)
    {
        galleryPanel.SetActive(true);
        LoadUploadedImages(urls);
    }

    public void HideGallery()
    {
        ResetImages();
        galleryPanel.SetActive(false);
    }


}
