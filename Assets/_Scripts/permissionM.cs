using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using Firebase.Messaging;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
using Unity.Notifications.iOS;
#elif UNITY_ANDROID && !UNITY_EDITOR
using System;
using UnityEngine.Android;
#endif

public class permissionM : MonoBehaviour
{
    public Image mic, camera, gallery, NOTIFICATION;
    public Sprite grantedcam, grantedmic, grantedgallery, grantednotification;
    public GameObject permissionpanel, legendpanel, screenLoader;
    public Sprite rejectedcam, rejectedmic, rejectedgallery, rejectednotification;
    public int checknotify;

    private enum PermissionKind { Camera, Microphone, Gallery, Notifications }
    private enum PermissionResult { Unanswered, Granted, Denied, Restricted }
    private Sprite neutralCamera, neutralMic, neutralGallery, neutralNotification;
    private PermissionKind requestedPermission;
    private bool requestPending, advancing;

    private void Awake()
    {
        neutralCamera = camera?.sprite;
        neutralMic = mic?.sprite;
        neutralGallery = gallery?.sprite;
        neutralNotification = NOTIFICATION?.sprite;
    }

    private void Start()
    {
        checknotify = 0;
        SplashLoad.camera = SplashLoad.gallery = SplashLoad.microphone = 0;
    }

    public void askforcamerapermission() => RequestPermission(PermissionKind.Camera);
    public void askformicrophoepermission() => RequestPermission(PermissionKind.Microphone);
    public void askforgallerymission() => RequestPermission(PermissionKind.Gallery);

    private bool BeginRequest(PermissionKind kind)
    {
        if (requestPending || advancing) return false;
        requestedPermission = kind;
        requestPending = true;
        SetButton(kind, PermissionResult.Unanswered);
        return true;
    }

    private void RequestPermission(PermissionKind kind)
    {
#if UNITY_IOS && !UNITY_EDITOR
        if (!ReferenceEquals(iosRequestOwner, null) || !BeginRequest(kind)) return;
        if (kind == PermissionKind.Gallery)
        {
            // NativeGallery uses the system picker and requests add-only access for saves.
            NativeGallery.RequestPermission(NativeGallery.PermissionType.Read, NativeGallery.MediaType.Image);
            NativeGallery.RequestPermissionAsync(result =>
            {
                CompleteRequest(result == NativeGallery.Permission.Granted ? PermissionResult.Granted :
                    result == NativeGallery.Permission.ShouldAsk ? PermissionResult.Unanswered : PermissionResult.Denied);
            }, NativeGallery.PermissionType.Write, NativeGallery.MediaType.Image);
            return;
        }
        iosRequestOwner = this;
        ErnyRequestTutorialPermission((int)kind, IosPermissionCompleted);
#elif UNITY_ANDROID && !UNITY_EDITOR
        if (!BeginRequest(kind)) return;
        switch (kind)
        {
            case PermissionKind.Camera:
                RequestAndroidPermission(Permission.Camera, CompleteRequest);
                break;
            case PermissionKind.Microphone:
                RequestAndroidPermission(Permission.Microphone, CompleteRequest);
                break;
            case PermissionKind.Gallery:
                RequestAndroidGalleryPermission();
                break;
        }
#endif
    }

    private void CompleteRequest(PermissionResult result)
    {
        if (this == null || !requestPending) return;
        requestPending = false;
        SetButton(requestedPermission, result);

        // Preserve the onboarding values: 0 unanswered, 1 granted, 2 unavailable.
        int state = result == PermissionResult.Granted ? 1 : result == PermissionResult.Unanswered ? 0 : 2;
        switch (requestedPermission)
        {
            case PermissionKind.Camera:
                SplashLoad.camera = state;
                PlayerPrefs.SetInt("camera", state);
                break;
            case PermissionKind.Microphone:
                SplashLoad.microphone = state;
                PlayerPrefs.SetInt("mic", state);
                break;
            case PermissionKind.Gallery:
                SplashLoad.gallery = state;
                PlayerPrefs.SetInt("gallery", state);
                break;
            case PermissionKind.Notifications:
                if (result != PermissionResult.Unanswered) baselink.firebaseioscheck = 1;
                return;
        }
        PlayerPrefs.Save();
    }

    private void SetButton(PermissionKind kind, PermissionResult result)
    {
        switch (kind)
        {
            case PermissionKind.Camera:
                SetSprite(camera, neutralCamera, grantedcam, rejectedcam, result);
                break;
            case PermissionKind.Microphone:
                SetSprite(mic, neutralMic, grantedmic, rejectedmic, result);
                break;
            case PermissionKind.Gallery:
                SetSprite(gallery, neutralGallery, grantedgallery, rejectedgallery, result);
                break;
            case PermissionKind.Notifications:
                SetSprite(NOTIFICATION, neutralNotification, grantednotification, rejectednotification, result);
                break;
        }
    }

    private static void SetSprite(Image image, Sprite neutral, Sprite granted, Sprite denied, PermissionResult result)
    {
        if (image == null) return;
        image.sprite = result == PermissionResult.Granted ? granted
            : result == PermissionResult.Denied ? denied : neutral;
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private void RequestAndroidGalleryPermission()
    {
        if (NativeGallery.CheckPermission(NativeGallery.PermissionType.Read, NativeGallery.MediaType.Image) ==
            NativeGallery.Permission.Granted)
            RequestAndroidGalleryWrite();
        else
            RequestAndroidPermission("android.permission.READ_EXTERNAL_STORAGE", result =>
            {
                if (this == null) return;
                if (result == PermissionResult.Granted) RequestAndroidGalleryWrite();
                else CompleteRequest(result);
            });
    }

    private void RequestAndroidGalleryWrite()
    {
        if (NativeGallery.CheckPermission(NativeGallery.PermissionType.Write, NativeGallery.MediaType.Image) ==
            NativeGallery.Permission.Granted)
            CompleteRequest(PermissionResult.Granted);
        else
            RequestAndroidPermission("android.permission.WRITE_EXTERNAL_STORAGE", CompleteRequest);
    }

    private static void RequestAndroidPermission(string permission, Action<PermissionResult> complete)
    {
        if (Permission.HasUserAuthorizedPermission(permission))
        {
            complete(PermissionResult.Granted);
            return;
        }

        void Finish(PermissionResult result)
        {
            var callback = complete;
            complete = null;
            callback?.Invoke(result);
        }

        var callbacks = new PermissionCallbacks();
        callbacks.PermissionGranted += _ => Finish(PermissionResult.Granted);
        callbacks.PermissionDenied += _ => Finish(PermissionResult.Denied);
        callbacks.PermissionDeniedAndDontAskAgain += _ => Finish(PermissionResult.Denied);
        callbacks.PermissionRequestDismissed += _ => Finish(PermissionResult.Unanswered);
        Permission.RequestUserPermission(permission, callbacks);
    }
#endif

    public void firebasecheck()
    {
#if UNITY_IOS && !UNITY_EDITOR
        if (!BeginRequest(PermissionKind.Notifications)) return;
        if (checknotify == 0)
        {
            checknotify = 1;
            FirebaseMessaging.TokenReceived += TokenRecieved;
            FirebaseMessaging.MessageReceived += MessageRecieved;
            FirebaseMessaging.SubscribeAsync("/topics/UsamaTKD");
        }
        StartCoroutine(RequestNotifications());
#endif
    }

    private void OnDestroy()
    {
        if (checknotify == 0) return;
        FirebaseMessaging.TokenReceived -= TokenRecieved;
        FirebaseMessaging.MessageReceived -= MessageRecieved;
    }

    private void MessageRecieved(object sender, MessageReceivedEventArgs e) =>
        Debug.Log("Notification received: " + e.Message);

    private void TokenRecieved(object sender, TokenReceivedEventArgs e) =>
        Debug.Log("Firebase notification token received.");

#if UNITY_IOS && !UNITY_EDITOR
    private delegate void IosPermissionCallback(int result);
    private static readonly IosPermissionCallback IosPermissionCompleted = OnIosPermissionResult;
    private static permissionM iosRequestOwner;

    [DllImport("__Internal")]
    private static extern void ErnyRequestTutorialPermission(int permission, IosPermissionCallback callback);

    [AOT.MonoPInvokeCallback(typeof(IosPermissionCallback))]
    private static void OnIosPermissionResult(int result)
    {
        var owner = iosRequestOwner;
        iosRequestOwner = null;
        if (owner != null) owner.CompleteRequest((PermissionResult)result);
    }

    private IEnumerator RequestNotifications()
    {
        using var request = new AuthorizationRequest(
            AuthorizationOption.ProvidesAppNotificationSettings | AuthorizationOption.Badge | AuthorizationOption.Alert, true);
        while (!request.IsFinished) yield return null;

        var result = request.Granted ? PermissionResult.Granted
            : string.IsNullOrEmpty(request.Error) ? PermissionResult.Denied : PermissionResult.Unanswered;
        if (result == PermissionResult.Unanswered && !string.IsNullOrEmpty(request.Error))
            Debug.LogWarning("Notification authorization could not be completed: " + request.Error);
        CompleteRequest(result);
    }
#endif

    private void Update()
    {
        if (advancing || requestPending || SplashLoad.camera == 0 || SplashLoad.gallery == 0 || SplashLoad.microphone == 0)
            return;
#if UNITY_IOS
        if (baselink.firebaseioscheck == 0) return;
#endif
        advancing = true;
        screenLoader.GetComponent<LevelManager>().loadLevelNow(2);
    }
}
