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

    /// <summary>
    /// Whether the phone receiver moves to the next free TCP port when <see cref="Vision.Protocol.Ports.Frames"/>
    /// is taken (discovery then advertises the port in use). Off unless the platform opts in, so the receiver
    /// binds the standard port or fails.
    /// </summary>
    bool FallBackToFreeFramesPort => false;

    void Post(Action action);

    Task<IReadOnlyList<CameraInfo>> FindCamerasAsync();

    ICameraSource CreateCamera();

    IVirtualCamera CreateVirtualCamera();

    string DescribeVirtualCameraError(Exception error);

    object CreateColorBrush(byte red, byte green, byte blue);

    void SetStartupEnabled(bool enabled);
}
