namespace Vision.Desktop.MacOS.Platform.VirtualCam;

/// <summary>
/// A CoreMediaIO camera extension that exposes a sink stream Vision can push frames into.
/// The device is matched by <paramref name="DeviceUid"/> first and by <paramref name="Name"/> as a fallback;
/// either way it must expose a sink stream.
/// </summary>
public sealed record VirtualCameraTarget(string Name, string DeviceUid);

public static class KnownVirtualCameras
{
    /// <summary>
    /// OBS Studio's camera extension (com.obsproject.obs-studio.mac-camera-extension). The UID is the
    /// <c>OBSCameraDeviceUUID</c> from the extension's Info.plist, which OBS itself uses to find the device.
    /// </summary>
    public static VirtualCameraTarget Obs { get; } = new("OBS Virtual Camera", "7626645E-4425-469E-9D8B-97E0FA59AC75");

    /// <summary>
    /// Vision's own camera extension (native/macos/VisionCameraExtension, see its contract.json):
    /// 1280x720@30 BGRA, sink stream fed with host-clock timestamps.
    /// </summary>
    public static VirtualCameraTarget Vision { get; } = new("Vision", "27BE6D1F-1227-4A4B-9CD9-B3324810BAF7");

    /// <summary>
    /// Vision's own camera first, then OBS Virtual Camera. Vision's extension can only be activated by an app signed
    /// with a paid Apple Developer account, so most installs end up on OBS, the fallback whose missing-device error
    /// tells the user to install it.
    /// </summary>
    public static IReadOnlyList<VirtualCameraTarget> Preference { get; } = [Vision, Obs];

    /// <summary>
    /// The preferred camera among the extensions installed with a usable sink stream; OBS when there is none.
    /// <c>new CmioSinkVirtualCamera()</c> makes the same choice while opening it, with a single device enumeration.
    /// </summary>
    public static VirtualCameraTarget SelectInstalled() =>
        CmioDeviceLocator.TryResolve(CmioDeviceLocator.EnumerateDevices(), Preference)?.Target ?? Obs;
}
