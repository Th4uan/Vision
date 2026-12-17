using System.Runtime.InteropServices;

using Vision.Desktop.Core.Sources;

using static Vision.Desktop.MacOS.Platform.Interop.ObjectiveC;

namespace Vision.Desktop.MacOS.Platform.Sources;

/// <summary><c>AVCaptureDevice</c> class methods used for camera listing and permission.</summary>
internal static class AVCaptureDevices
{
    private static readonly nint Framework =
        NativeLibrary.Load("/System/Library/Frameworks/AVFoundation.framework/AVFoundation");

    private static readonly nint DeviceClass = GetClass("AVCaptureDevice");
    private static readonly nint MediaTypeVideo = GetObjectConstant(Framework, "AVMediaTypeVideo");
    private static readonly nint MediaTypeMuxed = GetObjectConstant(Framework, "AVMediaTypeMuxed");

    private static readonly nint DevicesWithMediaType = Selector("devicesWithMediaType:");
    private static readonly nint AuthorizationStatusForMediaType = Selector("authorizationStatusForMediaType:");
    private static readonly nint RequestAccessForMediaType = Selector("requestAccessForMediaType:completionHandler:");
    private static readonly nint Count = Selector("count");
    private static readonly nint ObjectAtIndex = Selector("objectAtIndex:");
    private static readonly nint UniqueId = Selector("uniqueID");
    private static readonly nint LocalizedName = Selector("localizedName");
    private static readonly nint Compare = Selector("compare:");

    /// <summary>
    /// Every capture device, in the order OpenCV's AVFoundation backend indexes them, with
    /// <see cref="CameraInfo.Id"/> set to the device <c>uniqueID</c>.
    /// </summary>
    /// <remarks>
    /// Must stay in sync with OpenCV 4.14.0 <c>CvCaptureCAM::startCaptureDevice</c>
    /// (modules/videoio/src/cap_avfoundation_mac.mm), which builds
    /// <c>devicesWithMediaType:AVMediaTypeVideo</c> + <c>devicesWithMediaType:AVMediaTypeMuxed</c>,
    /// sorts by <c>[d1.uniqueID compare:d2.uniqueID]</c> and opens <c>devices[index]</c>.
    /// Sorting with the same native <c>compare:</c> keeps the comparison identical.
    /// </remarks>
    public static IReadOnlyList<CameraInfo> ListInOpenCvOrder()
    {
        using var pool = new AutoreleasePool();

        var devices = new List<(nint UniqueId, string Name)>();
        AppendDevices(devices, MediaTypeVideo);
        AppendDevices(devices, MediaTypeMuxed);
        devices.Sort((a, b) => (int)SendInt(a.UniqueId, Compare, b.UniqueId));

        return devices.Select(d => new CameraInfo(ToManagedString(d.UniqueId) ?? string.Empty, d.Name)).ToList();
    }

    /// <summary><c>AVAuthorizationStatus</c> for video capture.</summary>
    public static CameraAuthorizationStatus GetAuthorizationStatus() =>
        (CameraAuthorizationStatus)SendInt(DeviceClass, AuthorizationStatusForMediaType, MediaTypeVideo);

    /// <summary>
    /// Calls <c>requestAccessForMediaType:completionHandler:</c>; the block is invoked later on an arbitrary queue.
    /// </summary>
    public static void RequestAccess(nint completionBlock) =>
        SendVoid(DeviceClass, RequestAccessForMediaType, MediaTypeVideo, completionBlock);

    private static void AppendDevices(List<(nint UniqueId, string Name)> devices, nint mediaType)
    {
        nint array = SendObject(DeviceClass, DevicesWithMediaType, mediaType);
        nuint count = array == 0 ? 0 : SendUInt(array, Count);
        for (nuint i = 0; i < count; i++)
        {
            nint device = SendObject(array, ObjectAtIndex, i);
            devices.Add((SendObject(device, UniqueId), ToManagedString(SendObject(device, LocalizedName)) ?? string.Empty));
        }
    }
}
