using Vision.Desktop.Core.Services;
using Vision.Desktop.Core.Sources;
using Vision.Desktop.Core.VirtualCam;

namespace Vision.Desktop.Core.Platform;

public interface IDesktopPlatform
{
    IPreviewSurface Preview { get; }

    IFilePickerService FilePicker { get; }

    bool IsStartupEnabled { get; }

    string TeleportHotkeyText { get; }

    /// <summary>TCP ports to try for phone video, in order. The phone learns the chosen one from discovery.</summary>
    IReadOnlyList<int> FramePorts { get; }

    /// <summary>Whether the virtual camera can become available while the app is running (for example after
    /// the user finishes installing its driver), so that creating it is worth retrying.</summary>
    bool RetryVirtualCamera { get; }

    void Post(Action action);

    Task<IReadOnlyList<CameraInfo>> FindCamerasAsync();

    ICameraSource CreateCamera();

    IVirtualCamera CreateVirtualCamera();

    string DescribeVirtualCameraError(Exception error);

    object CreateColorBrush(byte red, byte green, byte blue);

    void SetStartupEnabled(bool enabled);
}
