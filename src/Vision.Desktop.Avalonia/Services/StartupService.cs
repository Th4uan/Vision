using Vision.Desktop.Core.Services;

namespace Vision.Desktop.Avalonia.Services;

public static class StartupService
{
    private static string Executable =>
        Environment.GetEnvironmentVariable("APPIMAGE") ?? Environment.ProcessPath ?? "vision";

    public static bool IsEnabled => LinuxAutostart.IsEnabled(Executable);

    public static void SetEnabled(bool enabled) => LinuxAutostart.SetEnabled(enabled, Executable);
}
