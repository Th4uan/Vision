using Avalonia.Media;
using Avalonia.Threading;

using Vision.Desktop.Avalonia.Platform;
using Vision.Desktop.Core.Localization;
using Vision.Desktop.Core.Platform;
using Vision.Desktop.Core.Services;
using Vision.Desktop.Core.Sources;
using Vision.Desktop.Core.VirtualCam;
using Vision.Desktop.MacOS.Platform.Services;
using Vision.Desktop.MacOS.Platform.Sources;
using Vision.Desktop.MacOS.Platform.VirtualCam;

namespace Vision.Desktop.MacOS;

/// <summary>
/// Composition root of the macOS head. Lives in the root namespace because
/// <c>Vision.Desktop.MacOS.Platform</c> is the infrastructure library it wires together.
/// </summary>
public sealed class MacPlatform(IFilePickerService filePicker, Action previewUpdated) : IDesktopPlatform
{
    private static string ExecutablePath => Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "Vision");

    public IPreviewSurface Preview { get; } = new AvaloniaPreviewSurface(previewUpdated);

    public IFilePickerService FilePicker => filePicker;

    public bool IsStartupEnabled => MacLaunchAgent.IsEnabled(ExecutablePath);

    public string TeleportHotkeyText => CarbonGlobalHotkey.ShortcutText;

    // The AirPlay Receiver holds TCP 5000 on macOS; the phone learns the port in use from discovery.
    public bool FallBackToFreeFramesPort => true;

    public void Post(Action action) => Dispatcher.UIThread.Post(action);

    public Task<IReadOnlyList<CameraInfo>> FindCamerasAsync() => MacCameraEnumerator.FindAllAsync();

    public ICameraSource CreateCamera() => new MacLocalCamera();

    // The idle wrapper keeps meeting apps from freezing on the last frame while no source is sending.
    public IVirtualCamera CreateVirtualCamera() => new IdleFrameVirtualCamera(new CmioSinkVirtualCamera());

    public string DescribeVirtualCameraError(Exception error) =>
        error is VirtualCameraException { Error: VirtualCameraError.MissingDevice }
            ? Loc.T("VirtualCam.MacMissing")
            : Loc.T("VirtualCam.Error", error.Message);

    public object CreateColorBrush(byte red, byte green, byte blue) =>
        new SolidColorBrush(Color.FromRgb(red, green, blue));

    public void SetStartupEnabled(bool enabled) => MacLaunchAgent.SetEnabled(enabled, ExecutablePath);
}
