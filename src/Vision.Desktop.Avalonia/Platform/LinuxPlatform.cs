using Avalonia.Media;
using Avalonia.Threading;

using Vision.Desktop.Core.Localization;
using Vision.Desktop.Avalonia.Localization;
using Vision.Desktop.Core.Services;
using Vision.Desktop.Avalonia.Services;
using Vision.Desktop.Core.Sources;
using Vision.Desktop.Core.VirtualCam;
using Vision.Desktop.Core.Platform;
using Vision.Desktop.Core.Settings;
using Vision.Protocol;

namespace Vision.Desktop.Avalonia.Platform;

public sealed class LinuxPlatform(IFilePickerService filePicker, Action previewUpdated) : IDesktopPlatform
{
    public IPreviewSurface Preview { get; } = new AvaloniaPreviewSurface(previewUpdated);

    public IFilePickerService FilePicker => filePicker;

    public bool IsStartupEnabled => StartupService.IsEnabled;

    public string TeleportHotkeyText => X11GlobalHotkey.Text;

    public IReadOnlyList<int> FramePorts { get; } = [Ports.Frames];

    public bool RetryVirtualCamera => false;

    public void Post(Action action) => Dispatcher.UIThread.Post(action);

    public Task<IReadOnlyList<CameraInfo>> FindCamerasAsync() => LinuxCameraEnumerator.FindAllAsync();

    public ICameraSource CreateCamera() => new LinuxLocalCamera();

    public IVirtualCamera CreateVirtualCamera() => new V4L2VirtualCamera();

    public ISecretStore Secrets { get; } = new CommandSecretStore();

    public bool SupportsSpout => false;

    public IFrameSender CreateSpoutSender() => throw new PlatformNotSupportedException();

    public string DescribeVirtualCameraError(Exception error) =>
        error is VirtualCameraException { Error: VirtualCameraError.MissingDevice }
            ? Loc.T("VirtualCam.Missing")
            : Loc.T("VirtualCam.Error", error.Message);

    public object CreateColorBrush(byte red, byte green, byte blue) =>
        new SolidColorBrush(Color.FromRgb(red, green, blue));

    public void SetStartupEnabled(bool enabled) => StartupService.SetEnabled(enabled);

    public void ApplyTheme(AppTheme mode) => ThemeSwitcher.Apply(mode);

    public bool IsDarkTheme => ThemeSwitcher.IsDark;

    public event Action? ThemeChanged
    {
        add => ThemeSwitcher.Changed += value;
        remove => ThemeSwitcher.Changed -= value;
    }
}
