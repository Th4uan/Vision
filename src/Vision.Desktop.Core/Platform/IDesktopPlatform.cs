using Vision.Desktop.Core.Services;
using Vision.Desktop.Core.Settings;
using Vision.Desktop.Core.Sources;
using Vision.Desktop.Core.VirtualCam;

namespace Vision.Desktop.Core.Platform;

public interface IDesktopPlatform
{
    IPreviewSurface Preview { get; }

    IFilePickerService FilePicker { get; }

    ISecretStore Secrets { get; }

    bool IsStartupEnabled { get; }

    string TeleportHotkeyText { get; }

    IReadOnlyList<int> FramePorts { get; }

    bool RetryVirtualCamera { get; }

    void Post(Action action);

    Task<IReadOnlyList<CameraInfo>> FindCamerasAsync();

    ICameraSource CreateCamera();

    IVirtualCamera CreateVirtualCamera();

    bool SupportsSpout { get; }

    IFrameSender CreateSpoutSender();

    string DescribeVirtualCameraError(Exception error);

    object CreateColorBrush(byte red, byte green, byte blue);

    void ApplyTheme(AppTheme mode);

    bool IsDarkTheme { get; }

    event Action? ThemeChanged;

    void SetStartupEnabled(bool enabled);
}
