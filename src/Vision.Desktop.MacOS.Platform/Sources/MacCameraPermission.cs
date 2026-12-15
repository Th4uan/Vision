using System.Runtime.InteropServices;

using Vision.Desktop.MacOS.Platform.Interop;

namespace Vision.Desktop.MacOS.Platform.Sources;

/// <summary>Mirrors <c>AVAuthorizationStatus</c>.</summary>
public enum CameraAuthorizationStatus
{
    NotDetermined = 0,
    Restricted = 1,
    Denied = 2,
    Authorized = 3,
}

/// <summary>
/// Camera access (TCC). The first request shows the system prompt, which needs
/// <c>NSCameraUsageDescription</c> in the app bundle's Info.plist; without it macOS terminates the app.
/// </summary>
public static unsafe class MacCameraPermission
{
    private static readonly Lock Gate = new();
    private static readonly Lazy<nint> CompletionBlock =
        new(() => ObjectiveC.CreateGlobalBlock((delegate* unmanaged<nint, byte, void>)&OnAccessResult));

    private static TaskCompletionSource<bool>? _pending;

    public static CameraAuthorizationStatus Status => AVCaptureDevices.GetAuthorizationStatus();

    /// <summary>
    /// True when access is granted, asking the user first if they haven't decided yet.
    /// Completes once the user answers the prompt.
    /// </summary>
    public static Task<bool> EnsureAccessAsync() => Status switch
    {
        CameraAuthorizationStatus.Authorized => Task.FromResult(true),
        CameraAuthorizationStatus.NotDetermined => RequestAccessAsync(),
        _ => Task.FromResult(false),
    };

    /// <summary>Requests access; resolves immediately with the stored answer if the user already decided.</summary>
    public static Task<bool> RequestAccessAsync()
    {
        TaskCompletionSource<bool> request;
        lock (Gate)
        {
            if (_pending is not null) return _pending.Task;
            request = _pending = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        AVCaptureDevices.RequestAccess(CompletionBlock.Value);
        return request.Task;
    }

    // void (^)(BOOL granted)
    [UnmanagedCallersOnly]
    private static void OnAccessResult(nint block, byte granted)
    {
        TaskCompletionSource<bool>? request;
        lock (Gate)
        {
            request = _pending;
            _pending = null;
        }

        request?.TrySetResult(granted != 0);
    }
}
