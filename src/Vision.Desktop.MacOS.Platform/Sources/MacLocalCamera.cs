using OpenCvSharp;

using Vision.Desktop.Core.Localization;
using Vision.Desktop.Core.Sources;

namespace Vision.Desktop.MacOS.Platform.Sources;

/// <summary>
/// AVFoundation camera via OpenCV. Asks for camera access before opening: OpenCV itself only fails
/// when access isn't granted yet, without waiting for the user's answer.
/// </summary>
public sealed class MacLocalCamera() : OpenCvLocalCamera(VideoCaptureAPIs.AVFOUNDATION)
{
    protected override async Task<int> ResolveCaptureIndexAsync(string deviceId)
    {
        if (!await MacCameraPermission.EnsureAccessAsync())
            throw new InvalidOperationException(Loc.T("Camera.AccessDenied"));

        return MacCameraEnumerator.ResolveOpenCvIndex(deviceId);
    }
}
