using Vision.Desktop.Avalonia.Mac;
using Vision.Desktop.Avalonia.Services;
using Vision.Desktop.Core.Platform;
using Vision.Desktop.Core.Services;

namespace Vision.Desktop.Avalonia.Platform;

public static class HostPlatform
{
    public static IDesktopPlatform Create(IFilePickerService filePicker, Action previewUpdated) =>
        OperatingSystem.IsMacOS()
            ? new MacPlatform(filePicker, previewUpdated)
            : new LinuxPlatform(filePicker, previewUpdated);

    public static IGlobalHotkey CreateHotkey() =>
        OperatingSystem.IsMacOS() ? new MacGlobalHotkey() : new X11GlobalHotkey();
}
