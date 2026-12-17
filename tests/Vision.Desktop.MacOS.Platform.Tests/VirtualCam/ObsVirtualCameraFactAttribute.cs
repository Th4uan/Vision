using Vision.Desktop.MacOS.Platform.VirtualCam;

namespace Vision.Desktop.MacOS.Platform.Tests.VirtualCam;

/// <summary>Runs only on macOS with the OBS Virtual Camera extension installed and enabled.</summary>
public sealed class ObsVirtualCameraFactAttribute : FactAttribute
{
    public ObsVirtualCameraFactAttribute() => Skip = SkipReason;

    internal static string? SkipReason =>
        MacOnly.SkipReason ??
        (CmioDeviceLocator.IsPresent(KnownVirtualCameras.Obs) ? null : "OBS Virtual Camera extension is not installed or not enabled.");
}

/// <summary>
/// Like <see cref="ObsVirtualCameraFactAttribute"/>, and opt-in through <see cref="OptInVariable"/>=1: reading a camera
/// back needs the macOS Camera permission for the terminal that runs the tests.
/// </summary>
public sealed class ObsVirtualCameraReadbackFactAttribute : FactAttribute
{
    public const string OptInVariable = "VISION_VIRTUALCAM_READBACK";

    public ObsVirtualCameraReadbackFactAttribute() =>
        Skip = Environment.GetEnvironmentVariable(OptInVariable) == "1"
            ? ObsVirtualCameraFactAttribute.SkipReason
            : $"Set {OptInVariable}=1 to read the virtual camera back (needs Camera permission).";
}

/// <summary>Tests that open the OBS sink must not overlap: the extension serves one sink client at a time.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class ObsVirtualCameraCollection
{
    public const string Name = "OBS Virtual Camera";
}
