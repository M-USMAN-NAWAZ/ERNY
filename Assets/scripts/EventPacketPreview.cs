using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

internal sealed class EventPacketPreview : MonoBehaviour
{
    private GalleryPreviewPanel preview;
    private UnityWebRequest download;
    private string workFolder, sourcePath;
    private const long PageCacheLimit = 64L * 1024 * 1024;
    private const float PageGap = 24f;
    private Text message, pageNumber;
    private int pageCount;
    private RectTransform viewport, content;
    private ScrollRect scroller;
    private float firstPageAspect, pageWidth;
    private float[] pageAspects, pageOffsets;
    private float zoom = 1f, appliedZoom;
    private float pinchDistance;
    private Camera touchCamera;
    private Vector2 viewportSize;
    private readonly Dictionary<int, RawImage> renderedPages = new Dictionary<int, RawImage>();
    private readonly HashSet<int> failedPages = new HashSet<int>();
    private readonly List<int> stalePages = new List<int>();
    private Task<int> render;
    private static EventPacketPreview current;

    internal static void Open(Uri address, Font font)
        => OpenViewer(address, null, font);

    internal static void OpenLocal(string path, Font font)
        => OpenViewer(null, path, font);

    private static void OpenViewer(Uri address, string localPath, Font font)
    {
        if (current != null) current.preview.ClosePreview();
        var gallery = FindObjectsByType<GalleryPreviewPanel>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(panel => panel.GetComponent<EventPacketPreview>() == null);
        if (gallery == null) return;

        var panel = Instantiate(gallery, gallery.transform.parent, false);
        panel.name = "Packet Document Preview";
        panel.transform.SetAsLastSibling();
        // The Gallery overlay extends past the screen; the document viewport must not.
        StretchWidth((RectTransform)panel.transform);
        var viewer = panel.gameObject.AddComponent<EventPacketPreview>();
        current = viewer;
        viewer.preview = panel;
        viewer.message = viewer.Label("Opening document...", font, .16f, .42f, .84f, .58f);
        viewer.pageNumber = viewer.Label("", font, .36f, .055f, .64f, .125f);
        viewer.pageNumber.gameObject.SetActive(false);
        panel.gameObject.SetActive(true);
        viewer.StartCoroutine(viewer.Load(address, localPath));
    }

    private IEnumerator Load(Uri address, string localPath)
    {
        try
        {
            workFolder = Path.Combine(Application.temporaryCachePath, "erny-preview-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(workFolder);
            sourcePath = Path.Combine(workFolder, "document");
            if (localPath != null) File.Copy(localPath, sourcePath);
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
        {
            message.text = "Couldn't prepare the document preview.";
            yield break;
        }

        if (address != null)
        using (var request = new UnityWebRequest(address.AbsoluteUri, UnityWebRequest.kHttpVerbGET))
        {
            download = request;
            request.downloadHandler = new DownloadHandlerFile(sourcePath) { removeFileOnAbort = true };
            request.timeout = 60;
            request.redirectLimit = 0;
            var operation = request.SendWebRequest();
            while (!operation.isDone)
            {
                if (request.downloadedBytes > EventPacketApi.MaxBytes)
                {
                    request.Abort();
                    break;
                }
                yield return null;
            }
            download = null;
            if (request.result != UnityWebRequest.Result.Success || request.downloadedBytes > EventPacketApi.MaxBytes)
            {
                message.text = "Couldn't load this document.";
                yield break;
            }
        }

        bool pdf;
        try
        {
            using var stream = File.OpenRead(sourcePath);
            var header = new byte[5];
            pdf = stream.Read(header, 0, header.Length) == header.Length &&
                System.Text.Encoding.ASCII.GetString(header) == "%PDF-";
        }
        catch (IOException) { message.text = "Couldn't read this document."; yield break; }

        if (pdf) yield return ScrollPdf();
        else if (!ShowImage(sourcePath)) message.text = "Couldn't preview this image.";
    }

    private IEnumerator RenderPage(int page, Action<Texture2D> loaded)
    {
        string input = sourcePath, output = Path.Combine(workFolder, $"page-{page}.png");
        var cached = ReadCachedPage(output);
        if (cached != null)
        {
            loaded(cached);
            yield break;
        }
        string tools = Path.Combine(Application.dataPath, "../Tools", "RenderPacketPdf.ps1");
        render = Task.Run(() => RenderPdf(input, output, page, tools));
        while (!render.IsCompleted) yield return null;
        int pages = render.IsFaulted || render.IsCanceled ? 0 : render.Result;
        render = null;
        if (pages > 0)
        {
            pageCount = pages;
            TrimPageCache(workFolder, output);
        }
        loaded(pages > 0 ? ReadImage(output) : null);
    }

    private IEnumerator ScrollPdf()
    {
        message.text = "Opening PDF...";
        Texture2D firstPage = null;
        yield return RenderPage(0, image => firstPage = image);
        if (firstPage == null)
        {
            message.text = "Couldn't preview this PDF.";
            yield break;
        }
        ShowDocument(firstPage);

        while (true)
        {
            LayoutPages();
            float top = content.anchoredPosition.y;
            int first = PageAt(pageOffsets, top), last = PageAt(pageOffsets, top + viewport.rect.height);
            int nearFirst = Mathf.Max(0, first - 1), nearLast = Mathf.Min(pageCount - 1, last + 2);
            stalePages.Clear();
            foreach (var entry in renderedPages)
                if (entry.Key < nearFirst || entry.Key > nearLast) stalePages.Add(entry.Key);
            foreach (int page in stalePages)
            {
                Destroy(renderedPages[page].texture);
                Destroy(renderedPages[page].gameObject);
                renderedPages.Remove(page);
            }

            pageNumber.text = $"{first + 1} / {pageCount}";
            bool failed = failedPages.Contains(first);
            message.gameObject.SetActive(failed);
            if (failed) message.text = "Couldn't preview this page.";
            int nextPage = MissingPage(first, last);
            if (nextPage < 0) nextPage = MissingPage(nearFirst, nearLast);
            if (nextPage < 0) { yield return null; continue; }

            Texture2D image = null;
            yield return RenderPage(nextPage, page => image = page);
            if (image != null) AddPage(nextPage, image);
            else failedPages.Add(nextPage);
        }
    }

    private static Texture2D ReadCachedPage(string path)
    {
        if (!File.Exists(path)) return null;
        var image = ReadImage(path);
        if (image == null) return null;
        try { File.SetLastWriteTimeUtc(path, DateTime.UtcNow); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return image;
    }

    private static void TrimPageCache(string folder, string newest)
    {
        try
        {
            var pages = Directory.EnumerateFiles(folder, "page-*.png").Select(path => new FileInfo(path))
                .OrderBy(file => file.LastWriteTimeUtc).ToArray();
            long bytes = pages.Sum(file => file.Length);
            foreach (var page in pages)
            {
                if (bytes <= PageCacheLimit) break;
                if (page.FullName == newest) continue;
                long length = page.Length;
                page.Delete();
                bytes -= length;
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static int PageAt(float[] offsets, float y)
    {
        int index = Array.BinarySearch(offsets, y);
        return Mathf.Clamp(index < 0 ? ~index - 1 : index, 0, offsets.Length - 2);
    }

    private int MissingPage(int first, int last)
    {
        for (int i = first; i <= last; i++)
            if (!renderedPages.ContainsKey(i) && !failedPages.Contains(i)) return i;
        return -1;
    }

    private static void StretchWidth(RectTransform rect)
    {
        rect.anchorMin = new Vector2(0f, rect.anchorMin.y);
        rect.anchorMax = new Vector2(1f, rect.anchorMax.y);
        rect.offsetMin = new Vector2(0f, rect.offsetMin.y);
        rect.offsetMax = new Vector2(0f, rect.offsetMax.y);
    }

    private void BuildScroller()
    {
        var image = preview.PreviewImage;
        image.enabled = false;
        var frame = image.rectTransform;
        const float lowerBy = .04f;
        frame.anchorMin -= Vector2.up * lowerBy;
        frame.anchorMax -= Vector2.up * lowerBy;
        StretchWidth(frame);
        var area = new GameObject("Document Scroll Area", typeof(RectTransform), typeof(Image), typeof(RectMask2D),
            typeof(ScrollRect), typeof(Button));
        area.layer = gameObject.layer;
        viewport = (RectTransform)area.transform;
        viewport.SetParent(image.rectTransform, false);
        viewport.anchorMin = new Vector2(0f, pageCount > 1 ? .08f : 0f);
        viewport.anchorMax = Vector2.one;
        viewport.offsetMin = viewport.offsetMax = Vector2.zero;
        area.GetComponent<Image>().color = Color.clear;
        // Let the scroller consume clicks without invoking the Gallery backdrop's Close action.
        area.GetComponent<Button>().transition = Selectable.Transition.None;
        content = (RectTransform)new GameObject("Document Pages", typeof(RectTransform)).transform;
        content.SetParent(viewport, false);
        content.anchorMin = Vector2.up;
        content.anchorMax = Vector2.one;
        content.pivot = new Vector2(.5f, 1);
        content.anchoredPosition = Vector2.zero;
        scroller = area.GetComponent<ScrollRect>();
        scroller.viewport = viewport;
        scroller.content = content;
        scroller.movementType = ScrollRect.MovementType.Clamped;
        scroller.scrollSensitivity = 100;
        var canvas = viewport.GetComponentInParent<Canvas>().rootCanvas;
        touchCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        pageNumber.rectTransform.SetParent(frame, false);
        pageNumber.rectTransform.anchorMin = new Vector2(.38f, 0f);
        pageNumber.rectTransform.anchorMax = new Vector2(.62f, .08f);
        pageNumber.rectTransform.offsetMin = pageNumber.rectTransform.offsetMax = Vector2.zero;
        Canvas.ForceUpdateCanvases();
    }

    private void Update()
    {
        if (scroller == null) return;
        int touches = Input.touchCount;
        if (touches != 2)
        {
            pinchDistance = 0f;
            // Wait for a fresh drag rather than resuming the old one with stale pointer coordinates.
            if (touches == 0 && !scroller.enabled) scroller.enabled = true;
            return;
        }

        var first = Input.GetTouch(0);
        var second = Input.GetTouch(1);
        if (first.phase == TouchPhase.Ended || first.phase == TouchPhase.Canceled ||
            second.phase == TouchPhase.Ended || second.phase == TouchPhase.Canceled)
        {
            pinchDistance = 0f;
            return;
        }
        float distance = Vector2.Distance(first.position, second.position);
        if (pinchDistance <= 0f)
        {
            if (distance < 1f ||
                !RectTransformUtility.RectangleContainsScreenPoint(viewport, first.position, touchCamera) ||
                !RectTransformUtility.RectangleContainsScreenPoint(viewport, second.position, touchCamera)) return;
            scroller.StopMovement();
            scroller.enabled = false;
            pinchDistance = distance;
            return;
        }
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport,
            (first.position + second.position) * .5f, touchCamera, out var focus))
        {
            zoom = PinchZoom(zoom, pinchDistance, distance);
            LayoutPages(focus);
        }
        pinchDistance = Mathf.Max(1f, distance);
    }

    internal static float PinchZoom(float current, float previousDistance, float distance) =>
        Mathf.Clamp(current * Mathf.Max(1f, distance) / previousDistance, .5f, 2f);

    private void LayoutPages(Vector2? focus = null, bool reflow = false)
    {
        var frame = viewport.rect;
        var size = frame.size;
        if (!reflow && size == viewportSize && zoom == appliedZoom && pageWidth > 0f) return;
        float focusY = focus.HasValue ? frame.yMax - focus.Value.y : 0f;
        float focusX = focus.HasValue ? focus.Value.x - frame.center.x : 0f;
        var position = content.anchoredPosition;
        float oldWidth = pageWidth;
        float focusOffset = position.y + focusY;
        int anchorPage = oldWidth > 0f ? PageAt(pageOffsets, focusOffset) : 0;
        float withinPage = focusOffset - pageOffsets[anchorPage];
        pageWidth = Mathf.Max(1f, size.x * zoom);
        float scale = oldWidth > 0f ? pageWidth / oldWidth : 1f;
        pageOffsets[0] = pageCount == 1 ? Mathf.Max(0f, (size.y - pageWidth * PageAspect(0)) * .5f) : 0f;
        for (int i = 0; i < pageCount; i++)
            pageOffsets[i + 1] = pageOffsets[i] + pageWidth * PageAspect(i) + PageGap;

        float extraWidth = Mathf.Max(0f, pageWidth - size.x);
        float horizontal = Mathf.Clamp(focusX + (position.x - focusX) * scale,
            -extraWidth * .5f, extraWidth * .5f);
        viewportSize = size;
        appliedZoom = zoom;
        // Anchor to the current page when zooming or when a newly loaded page changes height.
        float scrollY = pageOffsets[anchorPage] + withinPage * scale - focusY;
        content.sizeDelta = new Vector2(extraWidth, Mathf.Max(size.y, pageOffsets[pageCount] - PageGap));
        float maxY = Mathf.Max(0, content.sizeDelta.y - size.y);
        content.anchoredPosition = new Vector2(horizontal, Mathf.Clamp(scrollY, 0f, maxY));
        scroller.horizontal = extraWidth > 0f;
        foreach (var entry in renderedPages) PlacePage(entry.Key, entry.Value);
    }

    private float PageAspect(int index) => pageAspects[index] > 0f ? pageAspects[index] : firstPageAspect;

    private void AddPage(int index, Texture2D image)
    {
        float aspect = image.height / (float)image.width;
        bool reflow = PageAspect(index) != aspect;
        pageAspects[index] = aspect;
        if (reflow) LayoutPages(reflow: true);

        var page = new GameObject($"Page {index + 1}", typeof(RectTransform), typeof(RawImage));
        page.layer = gameObject.layer;
        page.transform.SetParent(content, false);
        var raw = page.GetComponent<RawImage>();
        raw.texture = image;
        raw.raycastTarget = false;
        renderedPages.Add(index, raw);
        PlacePage(index, raw);
    }

    private void PlacePage(int index, RawImage image)
    {
        var rect = image.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, 1);
        rect.pivot = new Vector2(.5f, 1f);
        rect.anchoredPosition = Vector2.down * pageOffsets[index];
        rect.sizeDelta = new Vector2(pageWidth, pageWidth * PageAspect(index));
    }

    private static Texture2D ReadImage(string path)
    {
        var image = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            if (image.LoadImage(File.ReadAllBytes(path), markNonReadable: true)) return image;
        }
        catch (IOException) { }
        Destroy(image);
        return null;
    }

    private bool ShowImage(string path)
    {
        var image = ReadImage(path);
        if (image == null) return false;
        pageCount = 1;
        ShowDocument(image);
        return true;
    }

    private void ShowDocument(Texture2D firstPage)
    {
        firstPageAspect = firstPage.height / (float)firstPage.width;
        pageAspects = new float[pageCount];
        pageOffsets = new float[pageCount + 1];
        BuildScroller();
        LayoutPages();
        AddPage(0, firstPage);
        pageNumber.gameObject.SetActive(pageCount > 1);
        message.gameObject.SetActive(false);
    }

    private Text Label(string caption, Font font, float left, float bottom, float right, float top)
    {
        var label = new GameObject("Packet viewer " + caption, typeof(RectTransform), typeof(Text));
        label.layer = gameObject.layer;
        var rect = (RectTransform)label.transform;
        rect.SetParent(transform, false);
        rect.anchorMin = new Vector2(left, bottom);
        rect.anchorMax = new Vector2(right, top);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        var text = label.GetComponent<Text>();
        text.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = 16;
        text.resizeTextMaxSize = 72;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = Color.white;
        text.raycastTarget = false;
        text.text = caption;
        return text;
    }

    private void OnDisable()
    {
        if (current == this) current = null;
        var request = download;
        download = null;
        if (request != null) request.Abort();
        StopAllCoroutines();
        request?.Dispose();
        foreach (var page in renderedPages.Values) Destroy(page.texture);
        renderedPages.Clear();
        string folder = workFolder;
        if (render != null && !render.IsCompleted)
            _ = render.ContinueWith(_ => RemoveTemporaryFiles(folder));
        else RemoveTemporaryFiles(folder);
        Destroy(gameObject);
    }

    private static void RemoveTemporaryFiles(string folder)
    {
        if (folder == null) return;
        try
        {
            File.Delete(Path.Combine(folder, "document"));
            foreach (var page in Directory.EnumerateFiles(folder, "page-*.png"))
                File.Delete(page);
            Directory.Delete(folder);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

#if UNITY_IOS && !UNITY_EDITOR
    [DllImport("__Internal")] private static extern int ErnyRenderPacketPdf(string path, string output, int page);
#endif

    private static int RenderPdf(string source, string output, int page, string tool)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJNI.AttachCurrentThread();
        try
        {
            using var renderer = new AndroidJavaClass("com.blingar.ErnyPacketPdf");
            return renderer.CallStatic<int>("render", source, output, page);
        }
        finally { AndroidJNI.DetachCurrentThread(); }
#elif UNITY_IOS && !UNITY_EDITOR
        return ErnyRenderPacketPdf(source, output, page);
#elif UNITY_EDITOR_WIN
        static string Quote(string value) => "'" + value.Replace("'", "''") + "'";
        string script = $"$pdf={Quote(source)}; $png={Quote(output)}; $index={page};\n" + File.ReadAllText(tool);
        string encoded = Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(script));
        using var worker = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("powershell.exe",
            "-NoProfile -NonInteractive -EncodedCommand " + encoded)
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true });
        if (worker == null) return 0;
        var stdout = worker.StandardOutput.ReadToEndAsync();
        var stderr = worker.StandardError.ReadToEndAsync();
        if (!worker.WaitForExit(30000)) { worker.Kill(); worker.WaitForExit(); return 0; }
        return worker.ExitCode == 0 && int.TryParse(stdout.Result.Trim(), out int count) ? count : 0;
#else
        return 0;
#endif
    }
}
