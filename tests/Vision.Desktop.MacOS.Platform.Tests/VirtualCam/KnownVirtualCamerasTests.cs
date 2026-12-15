using Vision.Desktop.MacOS.Platform.VirtualCam;

namespace Vision.Desktop.MacOS.Platform.Tests.VirtualCam;

public sealed class KnownVirtualCamerasTests
{
    [MacFact]
    public void SelectPreferred_PicksVisionWhenItsExtensionIsPresent()
    {
        var target = KnownVirtualCameras.SelectPreferred(_ => true);

        Assert.Same(KnownVirtualCameras.Vision, target);
    }

    [MacFact]
    public void SelectPreferred_FallsBackToObsWhenVisionIsMissing()
    {
        var target = KnownVirtualCameras.SelectPreferred(candidate => candidate == KnownVirtualCameras.Obs);

        Assert.Same(KnownVirtualCameras.Obs, target);
    }

    [MacFact]
    public void SelectPreferred_ReturnsObsWhenNothingIsInstalled()
    {
        // CmioSinkVirtualCamera then reports MissingDevice for OBS, which tells the user to install OBS Studio.
        var target = KnownVirtualCameras.SelectPreferred(_ => false);

        Assert.Same(KnownVirtualCameras.Obs, target);
    }
}
