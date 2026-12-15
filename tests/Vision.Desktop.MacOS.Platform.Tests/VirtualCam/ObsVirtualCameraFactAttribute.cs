using Vision.Desktop.MacOS.Platform.VirtualCam;

namespace Vision.Desktop.MacOS.Platform.Tests.VirtualCam;

/// <summary>Runs only on macOS with the OBS Virtual Camera extension installed and enabled.</summary>
public sealed class ObsVirtualCameraFactAttribute : FactAttribute
{
    public ObsVirtualCameraFactAttribute()
    {
        if (!OperatingSystem.IsMacOS())
            Skip = "Requires macOS.";
        else if (!CmioDeviceLocator.IsPresent(KnownVirtualCameras.Obs))
            Skip = "OBS Virtual Camera extension is not installed or not enabled.";
    }
}

/// <summary>Tests that open the OBS sink must not overlap: the extension serves one sink client at a time.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class ObsVirtualCameraCollection
{
    public const string Name = "OBS Virtual Camera";
}
