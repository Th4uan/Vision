using Vision.Desktop.Core.VirtualCam;
using Vision.Desktop.MacOS.Platform.VirtualCam;

namespace Vision.Desktop.MacOS.Platform.Tests.VirtualCam;

public sealed class CmioDeviceLocatorTests
{
    private const uint Sink = 0;
    private const uint Source = 1;

    private static readonly VirtualCameraTarget Target = KnownVirtualCameras.Obs;

    private static readonly CmioDeviceInfo FaceTime =
        new(34, "FDF90FEB-59E5-4FCF-AABD-DA03C4E19BFB", "FaceTime HD Camera", [new(35, Source)]);

    [MacFact]
    public void FindEndpoint_FindsDeviceByUidIgnoringCase()
    {
        CmioDeviceInfo[] devices = [FaceTime, Extension(37, Target.DeviceUid.ToLowerInvariant(), "Renamed Camera")];

        Assert.Equal(new CmioSinkEndpoint(37, 39), CmioDeviceLocator.FindEndpoint(devices, Target));
    }

    [MacFact]
    public void FindEndpoint_PrefersUidOverAnEarlierDeviceWithTheSameName()
    {
        CmioDeviceInfo[] devices = [Extension(10, "SOME-OTHER-UID", Target.Name), Extension(37, Target.DeviceUid, Target.Name)];

        Assert.Equal(37u, CmioDeviceLocator.FindEndpoint(devices, Target)?.DeviceId);
    }

    [MacFact]
    public void FindEndpoint_FallsBackToNameWhenUidIsUnknown()
    {
        CmioDeviceInfo[] devices = [FaceTime, Extension(52, "NEW-UID", " obs virtual camera ")];

        Assert.Equal(52u, CmioDeviceLocator.FindEndpoint(devices, Target)?.DeviceId);
    }

    [MacFact]
    public void FindEndpoint_IgnoresSameNamedDeviceWithoutSinkStream()
    {
        CmioDeviceInfo[] devices = [new(60, "SOME-CAMERA", Target.Name, [new(61, Source)])];

        Assert.Null(CmioDeviceLocator.FindEndpoint(devices, Target));
    }

    [MacFact]
    public void FindEndpoint_ReturnsNullWhenNothingMatches()
    {
        Assert.Null(CmioDeviceLocator.FindEndpoint([FaceTime], Target));
        Assert.Null(CmioDeviceLocator.FindEndpoint([], Target));
    }

    [MacFact]
    public void SinkStreamId_PicksTheOutputDirectionStream()
    {
        var device = new CmioDeviceInfo(37, "UID", "Camera", [new(38, Source), new(39, Sink)]);

        Assert.Equal(39u, device.SinkStreamId);
        Assert.Null(FaceTime.SinkStreamId);
    }

    [MacFact]
    public void Resolve_PicksTheFirstOpenableTargetInPreferenceOrder()
    {
        CmioDeviceInfo[] devices =
        [
            Extension(37, KnownVirtualCameras.Obs.DeviceUid, KnownVirtualCameras.Obs.Name),
            Extension(40, KnownVirtualCameras.Vision.DeviceUid, KnownVirtualCameras.Vision.Name),
        ];

        var (target, endpoint) = CmioDeviceLocator.Resolve(devices, KnownVirtualCameras.Preference);

        Assert.Same(KnownVirtualCameras.Vision, target);
        Assert.Equal(new CmioSinkEndpoint(40, 42), endpoint);
    }

    [MacFact]
    public void Resolve_FallsBackToObsWhenAnotherCameraIsNamedVision()
    {
        // A source-only camera that happens to be called "Vision" (e.g. a phone webcam app) must not shadow OBS.
        CmioDeviceInfo[] devices =
        [
            new(20, "SOME-PHONE-CAMERA", KnownVirtualCameras.Vision.Name, [new(21, Source)]),
            Extension(37, KnownVirtualCameras.Obs.DeviceUid, KnownVirtualCameras.Obs.Name),
        ];

        var (target, endpoint) = CmioDeviceLocator.Resolve(devices, KnownVirtualCameras.Preference);

        Assert.Same(KnownVirtualCameras.Obs, target);
        Assert.Equal(37u, endpoint.DeviceId);
    }

    [MacFact]
    public void Resolve_ReportsMissingFallbackWhenNothingIsInstalled()
    {
        var exception = Assert.Throws<VirtualCameraException>(() => CmioDeviceLocator.Resolve([FaceTime], KnownVirtualCameras.Preference));

        Assert.Equal(VirtualCameraError.MissingDevice, exception.Error);
        Assert.Contains(KnownVirtualCameras.Obs.Name, exception.Message);
    }

    [MacFact]
    public void Resolve_ReportsUnsupportedWhenTheFallbackHasNoSinkStream()
    {
        CmioDeviceInfo[] devices = [new(37, Target.DeviceUid, Target.Name, [new(38, Source)])];

        var exception = Assert.Throws<VirtualCameraException>(() => CmioDeviceLocator.Resolve(devices, [Target]));

        Assert.Equal(VirtualCameraError.UnsupportedDevice, exception.Error);
    }

    [MacFact]
    public void TryResolve_ReturnsNullWhenNoTargetCanBeOpened()
    {
        Assert.Null(CmioDeviceLocator.TryResolve([FaceTime], KnownVirtualCameras.Preference));
    }

    [MacFact]
    public void KnownTargets_HaveDistinctUids()
    {
        Assert.NotEqual(KnownVirtualCameras.Obs.DeviceUid, KnownVirtualCameras.Vision.DeviceUid, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>A camera extension device: source stream at <c>id + 1</c>, sink stream at <c>id + 2</c>.</summary>
    private static CmioDeviceInfo Extension(uint id, string uid, string name) =>
        new(id, uid, name, [new(id + 1, Source), new(id + 2, Sink)]);
}
