using Avalonia;
using Avalonia.Media;

using Vision.Desktop.Avalonia;
using Vision.Desktop.Core.Diagnostics;
using Vision.Desktop.MacOS;
using Vision.Desktop.MacOS.Platform.Services;

if (HeadlessVerifyCommand.IsRequested(args))
    return await HeadlessVerifyCommand.RunAsync(args);

BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
return 0;

static DesktopHost CreateHost() => new(
    (filePicker, previewUpdated) => new MacPlatform(filePicker, previewUpdated),
    () => new CarbonGlobalHotkey(),
    new PlatformHelpKeys(
        VirtualCamPick: "Help.MacVirtualCamPick",
        LocalCameraPrivacy: "Help.MacLocalCameraPrivacy"));

static AppBuilder BuildAvaloniaApp() =>
    // Name is what macOS shows in the menu bar and in the About/Hide/Quit items when run outside Vision.app.
    AppBuilder.Configure(() => new App(CreateHost()) { Name = "Vision" })
        .UsePlatformDetect()
        .WithInterFont()
        .With(new FontManagerOptions
        {
            FontFallbacks =
            [
                new FontFallback { FontFamily = new FontFamily("Apple Color Emoji") },
                new FontFallback { FontFamily = new FontFamily("Apple Symbols") },
                new FontFallback { FontFamily = new FontFamily("PingFang SC") },
                new FontFallback { FontFamily = new FontFamily("Hiragino Sans") },
            ],
        })
        .LogToTrace();
