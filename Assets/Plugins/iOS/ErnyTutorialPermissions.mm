#import <AVFoundation/AVFoundation.h>
typedef void (*ErnyTutorialPermissionCallback)(int);

static int ErnyMediaResult(AVAuthorizationStatus status)
{
    switch (status) {
        case AVAuthorizationStatusAuthorized: return 1;
        case AVAuthorizationStatusDenied: return 2;
        case AVAuthorizationStatusRestricted: return 3;
        default: return 0;
    }
}

extern "C" void ErnyRequestTutorialPermission(int permission, ErnyTutorialPermissionCallback callback)
{
    // Keep these values aligned with permissionM's PermissionKind and PermissionResult enums.
    AVMediaType type = permission == 0 ? AVMediaTypeVideo : AVMediaTypeAudio;
    AVAuthorizationStatus status = [AVCaptureDevice authorizationStatusForMediaType:type];
    if (status != AVAuthorizationStatusNotDetermined) {
        callback(ErnyMediaResult(status));
        return;
    }
    [AVCaptureDevice requestAccessForMediaType:type completionHandler:^(BOOL granted) {
        int result = ErnyMediaResult([AVCaptureDevice authorizationStatusForMediaType:type]);
        dispatch_async(dispatch_get_main_queue(), ^{ callback(result); });
    }];
}
