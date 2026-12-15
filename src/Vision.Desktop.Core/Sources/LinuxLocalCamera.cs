using OpenCvSharp;

namespace Vision.Desktop.Core.Sources;

public sealed class LinuxLocalCamera() : OpenCvLocalCamera(VideoCaptureAPIs.V4L2)
{
    protected override Task<int> ResolveCaptureIndexAsync(string deviceId) =>
        Task.FromResult(LinuxCameraEnumerator.ParseDeviceIndex(deviceId));
}
