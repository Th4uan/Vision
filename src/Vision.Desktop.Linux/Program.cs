using Avalonia;
using Avalonia.Media;

using Vision.Desktop.Avalonia;
using Vision.Desktop.Core.Diagnostics;
using Vision.Desktop.Linux.Platform;
using Vision.Desktop.Linux.Services;

if (HeadlessVerifyCommand.IsRequested(args))
    return await HeadlessVerifyCommand.RunAsync(args);

BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
return 0;

static DesktopHost CreateHost() => new(
    (filePicker, previewUpdated) => new LinuxPlatform(filePicker, previewUpdated),
    () => new X11GlobalHotkey(),
    new PlatformHelpKeys(
        VirtualCamPick: "Help.LinuxVirtualCamPick",
        LocalCameraPrivacy: "Help.LinuxLocalCameraPrivacy",
        PhonePorts: "Help.PhonePorts"));

static AppBuilder BuildAvaloniaApp() =>
    AppBuilder.Configure(() => new App(CreateHost()))
        .UsePlatformDetect()
        .WithInterFont()
        .With(new FontManagerOptions
        {
            FontFallbacks =
            [
                new FontFallback { FontFamily = new FontFamily("Noto Color Emoji") },
                new FontFallback { FontFamily = new FontFamily("Noto Sans Symbols2") },
                new FontFallback { FontFamily = new FontFamily("DejaVu Sans") },
            ],
        })
        .LogToTrace();
