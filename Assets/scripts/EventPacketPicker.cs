using System;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

public sealed class EventPacketPicker : MonoBehaviour
{
    internal enum Source { Files, Gallery, Camera }
    private const string Receiver = "Erny Packet Picker";
    private const string PhotoFolderPrefix = "erny-packet-photo-";
    private const int PhotoSize = 2048;
    private static EventPacketPicker instance;
    private Action<string, string> complete;

#if UNITY_IOS && !UNITY_EDITOR
    [DllImport("__Internal")] private static extern void ErnyPickPacketFile();
#endif

    internal static void Pick(Source source, Action<string, string> callback)
    {
        if (instance == null)
        {
            instance = new GameObject(Receiver).AddComponent<EventPacketPicker>();
            DontDestroyOnLoad(instance.gameObject);
        }
        if (instance.complete != null) { callback(null, "A file picker is already open."); return; }
        instance.complete = callback;
        try
        {
            switch (source)
            {
                case Source.Gallery:
                    if (NativeGallery.IsMediaPickerBusy())
                        instance.PickFailed("The photo library is already open.");
                    else if (NativeGallery.GetImageFromGallery(path => instance.PickedPhoto(path, source),
                        "Select a document photo") != NativeGallery.Permission.Granted)
                        instance.PickFailed("Allow photo access in Settings or choose Files.");
                    return;
                case Source.Camera:
                    if (NativeCamera.IsCameraBusy())
                        instance.PickFailed("The camera is already open.");
                    else if (NativeCamera.TakePicture(path => instance.PickedPhoto(path, source), PhotoSize)
                        != NativeCamera.Permission.Granted)
                        instance.PickFailed("Allow camera access in Settings or choose Files.");
                    return;
            }
#if UNITY_EDITOR
            string path = UnityEditor.EditorUtility.OpenFilePanelWithFilters("Choose a race document", "",
                new[] { "PDF and images", "pdf,jpg,jpeg,png" });
            instance.Picked(path);
#elif UNITY_ANDROID
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            using var picker = new AndroidJavaClass("com.blingar.ErnyPacketPicker");
            picker.CallStatic("open", activity);
#elif UNITY_IOS
            ErnyPickPacketFile();
#else
            instance.PickFailed("File picking is not available on this platform.");
#endif
        }
        catch (Exception) { instance.PickFailed($"Couldn't open {source}."); }
    }

    private void PickedPhoto(string path, Source source)
    {
        if (string.IsNullOrEmpty(path)) { Finish(null, null); return; }
        Texture2D photo = null;
        string attachment = null;
        try
        {
            photo = source == Source.Camera
                ? NativeCamera.LoadImageAtPath(path, PhotoSize, false, false)
                : NativeGallery.LoadImageAtPath(path, PhotoSize, false, false);
            if (photo == null) { PickFailed("Couldn't read this photo."); return; }

            // Native pickers can reuse their output path, so each Packet photo needs its own copy.
            var folder = Path.Combine(Application.temporaryCachePath, PhotoFolderPrefix + Guid.NewGuid().ToString("N"));
            attachment = Path.Combine(folder, Path.GetFileNameWithoutExtension(path) + ".jpg");
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(attachment, photo.EncodeToJPG(90));
        }
        catch (Exception)
        {
            Release(attachment);
            PickFailed("Couldn't prepare this photo for the Packet.");
            return;
        }
        finally
        {
            if (photo != null) Destroy(photo);
        }
        Picked(attachment);
    }

    [UnityEngine.Scripting.Preserve]
    public void Picked(string path)
    {
        if (string.IsNullOrEmpty(path)) { Finish(null, null); return; }
        var file = new FileInfo(path);
        if (!file.Exists || file.Length == 0 || file.Length > EventPacketApi.MaxBytes || EventPacketApi.Mime(path) == null)
        {
            Release(path);
            Finish(null, "Choose a PDF, JPG or PNG up to 25 MB.");
            return;
        }
        Finish(path, null);
    }

    [UnityEngine.Scripting.Preserve]
    public void PickFailed(string message) => Finish(null, message);

    private void Finish(string path, string message)
    {
        var callback = complete;
        complete = null;
        callback?.Invoke(path, message);
    }

    internal static void Release(string path)
    {
        if (string.IsNullOrEmpty(path)) return;
        try
        {
            var folder = Path.GetDirectoryName(path);
            if (folder == null || !Path.GetFileName(folder).StartsWith("erny-packet-", StringComparison.Ordinal)) return;
#if UNITY_EDITOR
            if (!Path.GetFileName(folder).StartsWith(PhotoFolderPrefix, StringComparison.Ordinal) ||
                !string.Equals(Path.GetFullPath(Path.GetDirectoryName(folder)),
                    Path.GetFullPath(Application.temporaryCachePath), StringComparison.OrdinalIgnoreCase)) return;
#endif
            File.Delete(path);
            Directory.Delete(folder);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
