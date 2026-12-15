using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;

using Vision.Desktop.Avalonia;
using Vision.Desktop.Avalonia.Views;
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
        LocalCameraPrivacy: "Help.MacLocalCameraPrivacy",
        PhonePorts: "Help.MacPhonePorts"));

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
        .AfterSetup(builder => RestoreWindowOnDockClick(builder.Instance!))
        .LogToTrace();

// Clicking the Dock icon asks a running app to reopen; bring back the window that minimize-to-tray hid.
static void RestoreWindowOnDockClick(Application app)
{
    if (app.TryGetFeature<IActivatableLifetime>() is not { } lifetime) return;

    lifetime.Activated += (_, e) =>
    {
        if (e.Kind == ActivationKind.Reopen)
            Dispatcher.UIThread.Post(() =>
            {
                if (app.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { MainWindow: MainWindow window })
                    window.ShowFromTray();
            });
    };
}
