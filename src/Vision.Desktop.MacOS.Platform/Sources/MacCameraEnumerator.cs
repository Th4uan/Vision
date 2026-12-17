using Vision.Desktop.Core.Localization;
using Vision.Desktop.Core.Sources;

namespace Vision.Desktop.MacOS.Platform.Sources;

/// <summary>
/// Lists local cameras through AVFoundation. Ids are device <c>uniqueID</c>s, resolved to OpenCV's
/// AVFoundation index only when a camera is opened, so devices plugged in or out meanwhile don't shift them.
/// Listing devices doesn't require camera permission.
/// </summary>
public static class MacCameraEnumerator
{
    // Virtual cameras that publish processed video; capturing from them would loop the output back in.
    private static readonly string[] VirtualCameraNames = ["Vision", "OBS Virtual Camera"];

    public static Task<IReadOnlyList<CameraInfo>> FindAllAsync() => Task.Run(FindAll);

    public static IReadOnlyList<CameraInfo> FindAll() => ExcludeVirtualCameras(AVCaptureDevices.ListInOpenCvOrder());

    /// <summary>The <c>VideoCaptureAPIs.AVFOUNDATION</c> index of the camera with this <c>uniqueID</c>.</summary>
    /// <exception cref="InvalidOperationException">The camera is no longer connected.</exception>
    public static int ResolveOpenCvIndex(string uniqueId)
    {
        int index = IndexOf(AVCaptureDevices.ListInOpenCvOrder(), uniqueId);
        return index >= 0 ? index : throw new InvalidOperationException(Loc.T("Camera.Unavailable"));
    }

    public static bool IsVirtualCamera(string name) =>
        VirtualCameraNames.Any(virtualName =>
            name.Equals(virtualName, StringComparison.OrdinalIgnoreCase) ||
            name.StartsWith(virtualName + " ", StringComparison.OrdinalIgnoreCase));

    internal static IReadOnlyList<CameraInfo> ExcludeVirtualCameras(IEnumerable<CameraInfo> cameras) =>
        cameras.Where(camera => !IsVirtualCamera(camera.Name)).ToList();

    /// <param name="openCvOrder">All devices, virtual ones included, since OpenCV indexes them too.</param>
    internal static int IndexOf(IReadOnlyList<CameraInfo> openCvOrder, string uniqueId)
    {
        for (int i = 0; i < openCvOrder.Count; i++)
        {
            if (string.Equals(openCvOrder[i].Id, uniqueId, StringComparison.Ordinal))
                return i;
        }

        return -1;
    }
}
