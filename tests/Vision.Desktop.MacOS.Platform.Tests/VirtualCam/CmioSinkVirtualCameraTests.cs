using System.Diagnostics;
using Vision.Desktop.Core.Video;
using Vision.Desktop.Core.VirtualCam;
using Vision.Desktop.MacOS.Platform.VirtualCam;
using Xunit.Abstractions;

namespace Vision.Desktop.MacOS.Platform.Tests.VirtualCam;

[Collection(ObsVirtualCameraCollection.Name)]
public sealed class CmioSinkVirtualCameraTests(ITestOutputHelper output)
{
    [MacFact]
    public void Constructor_UnknownTarget_ThrowsMissingDevice()
    {
        var target = new VirtualCameraTarget("No Such Camera", "00000000-0000-0000-0000-000000000000");

        var exception = Assert.Throws<VirtualCameraException>(() => new CmioSinkVirtualCamera(target));

        Assert.Equal(VirtualCameraError.MissingDevice, exception.Error);
        Assert.Contains("No Such Camera", exception.Message);
    }

    [ObsVirtualCameraFact]
    public void Locate_FindsObsSinkStream()
    {
        var (target, endpoint) = CmioDeviceLocator.Locate(KnownVirtualCameras.Obs);

        Assert.Same(KnownVirtualCameras.Obs, target);
        Assert.NotEqual(0u, endpoint.DeviceId);
        Assert.NotEqual(endpoint.DeviceId, endpoint.StreamId);
    }

    [ObsVirtualCameraFact]
    public void Constructor_WithoutTarget_OpensTheInstalledPreferredCamera()
    {
        using var camera = new CmioSinkVirtualCamera();

        Assert.Same(KnownVirtualCameras.SelectInstalled(), camera.Target);
        camera.Send(new byte[OutputFormat.BufferSize]);
    }

    [ObsVirtualCameraFact]
    public void Send_AtFrameRate_IsCheapAndDoesNotDrop()
    {
        using var camera = new CmioSinkVirtualCamera(KnownVirtualCameras.Obs);
        byte[] frame = new byte[OutputFormat.BufferSize];
        new Random(42).NextBytes(frame);
        var interval = TimeSpan.FromSeconds(1 / OutputFormat.FrameRate);
        var costs = new List<double>();

        for (int i = 0; i < 60; i++)
        {
            long start = Stopwatch.GetTimestamp();
            camera.Send(frame);
            var cost = Stopwatch.GetElapsedTime(start);
            costs.Add(cost.TotalMilliseconds);
            if (cost < interval) Thread.Sleep(interval - cost);
        }

        costs.Sort();
        output.WriteLine($"Send cost ms: avg={costs.Average():F3} p50={costs[costs.Count / 2]:F3} max={costs[^1]:F3}; dropped={camera.DroppedFrames}");
        Assert.InRange(camera.DroppedFrames, 0, 3);
        Assert.False(camera.IsInUse);
    }

    [ObsVirtualCameraFact]
    public void Send_RejectsShortFrame()
    {
        using var camera = new CmioSinkVirtualCamera(KnownVirtualCameras.Obs);

        Assert.Throws<ArgumentException>(() => camera.Send(new byte[OutputFormat.BufferSize - 1]));
    }

    [ObsVirtualCameraFact]
    public void Dispose_StopsSinkSoItCanBeReopened_AndIgnoresLateFrames()
    {
        byte[] frame = new byte[OutputFormat.BufferSize];
        var first = new CmioSinkVirtualCamera(KnownVirtualCameras.Obs);
        first.Send(frame);
        first.Dispose();
        first.Dispose();
        first.Send(frame);

        using var second = new CmioSinkVirtualCamera(KnownVirtualCameras.Obs);
        second.Send(frame);
        Assert.Equal(0, second.DroppedFrames);
    }
}
