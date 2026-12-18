using Avalonia.Media;
using Avalonia.Threading;

using Vision.Desktop.Avalonia.Mac;
using Vision.Desktop.Core.Localization;
using Vision.Desktop.Core.Platform;
using Vision.Desktop.Core.Settings;
using Vision.Desktop.Core.Services;
using Vision.Desktop.Core.Sources;
using Vision.Desktop.Core.VirtualCam;

namespace Vision.Desktop.Avalonia.Platform;

public sealed class MacPlatform(IFilePickerService filePicker, Action previewUpdated) : IDesktopPlatform
{
    public IReadOnlyList<int> FramePorts { get; } = [5002, 5003, 0];

    public bool RetryVirtualCamera => true;

    public IPreviewSurface Preview { get; } = new AvaloniaPreviewSurface(previewUpdated);

    public IFilePickerService FilePicker => filePicker;

    public bool IsStartupEnabled => MacLoginItem.IsEnabled;

    public string TeleportHotkeyText => "Ctrl+Option+Shift+T";

    public void Post(Action action) => Dispatcher.UIThread.Post(action);

    public Task<IReadOnlyList<CameraInfo>> FindCamerasAsync() => Task.Run(MacCamera.FindAll);

    public ICameraSource CreateCamera() => new MacCamera();

    public IVirtualCamera CreateVirtualCamera() => new ObsVirtualCamera();

    public ISecretStore Secrets { get; } = new CommandSecretStore();

    public bool SupportsSpout => false;

    public IFrameSender CreateSpoutSender() => throw new PlatformNotSupportedException();

    public string DescribeVirtualCameraError(Exception error) => error switch
    {
        VirtualCameraException { Error: VirtualCameraError.MissingDevice } => Loc.T("VirtualCam.Missing"),
        VirtualCameraException { Error: VirtualCameraError.SetupFailed } =>
            Loc.T("VirtualCam.Error", Loc.T("VirtualCam.CreateFailed")),
        _ => Loc.T("VirtualCam.Error", error.Message),
    };

    public object CreateColorBrush(byte red, byte green, byte blue) =>
        new SolidColorBrush(Color.FromRgb(red, green, blue));

    public void SetStartupEnabled(bool enabled) => MacLoginItem.SetEnabled(enabled);

    public void ApplyTheme(AppTheme mode) => ThemeSwitcher.Apply(mode);

    public bool IsDarkTheme => ThemeSwitcher.IsDark;

    public event Action? ThemeChanged
    {
        add => ThemeSwitcher.Changed += value;
        remove => ThemeSwitcher.Changed -= value;
    }
}
