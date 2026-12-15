using Vision.Desktop.MacOS.Platform.VirtualCam;

namespace Vision.Desktop.MacOS.Platform.Tests.VirtualCam;

public sealed class CmioDeviceLocatorTests
{
    private static readonly VirtualCameraTarget Target = KnownVirtualCameras.Obs;

    [MacFact]
    public void Match_FindsDeviceByUidIgnoringCase()
    {
        CmioDeviceInfo[] devices =
        [
            new(34, "FDF90FEB-59E5-4FCF-AABD-DA03C4E19BFB", "FaceTime HD Camera"),
            new(37, Target.DeviceUid.ToLowerInvariant(), "Renamed Camera"),
        ];

        Assert.Equal(37u, CmioDeviceLocator.Match(devices, Target)?.Id);
    }

    [MacFact]
    public void Match_PrefersUidOverAnEarlierDeviceWithTheSameName()
    {
        CmioDeviceInfo[] devices =
        [
            new(10, "SOME-OTHER-UID", Target.Name),
            new(37, Target.DeviceUid, Target.Name),
        ];

        Assert.Equal(37u, CmioDeviceLocator.Match(devices, Target)?.Id);
    }

    [MacFact]
    public void Match_FallsBackToNameWhenUidIsUnknown()
    {
        CmioDeviceInfo[] devices =
        [
            new(34, "FDF90FEB-59E5-4FCF-AABD-DA03C4E19BFB", "FaceTime HD Camera"),
            new(52, "NEW-UID", " obs virtual camera "),
        ];

        Assert.Equal(52u, CmioDeviceLocator.Match(devices, Target)?.Id);
    }

    [MacFact]
    public void Match_ReturnsNullWhenNothingMatches()
    {
        CmioDeviceInfo[] devices = [new(34, "FDF90FEB-59E5-4FCF-AABD-DA03C4E19BFB", "FaceTime HD Camera")];

        Assert.Null(CmioDeviceLocator.Match(devices, Target));
        Assert.Null(CmioDeviceLocator.Match([], Target));
    }

    [MacFact]
    public void FindSinkStream_PicksTheOutputDirectionStream()
    {
        CmioStreamInfo[] streams = [new(38, Direction: 1), new(39, Direction: 0)];

        Assert.Equal(39u, CmioDeviceLocator.FindSinkStream(streams));
    }

    [MacFact]
    public void FindSinkStream_ReturnsNullForSourceOnlyDevice()
    {
        CmioStreamInfo[] streams = [new(35, Direction: 1)];

        Assert.Null(CmioDeviceLocator.FindSinkStream(streams));
    }

    [MacFact]
    public void KnownTargets_HaveDistinctUids()
    {
        Assert.NotEqual(KnownVirtualCameras.Obs.DeviceUid, KnownVirtualCameras.Vision.DeviceUid, StringComparer.OrdinalIgnoreCase);
    }
}
