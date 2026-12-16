using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;

using Vision.Desktop.Core.Localization;
using Vision.Desktop.Avalonia.Localization;
using Vision.Desktop.Core.Settings;
using Vision.Desktop.Core.Services;
using Vision.Desktop.Core.Platform;
using Vision.Desktop.Avalonia.Platform;
using Vision.Desktop.Avalonia.Views;

namespace Vision.Desktop.Avalonia;

public partial class App : Application
{
    public static SingleInstance? Instance { get; set; }

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        var settings = AppSettings.Load();
        Loc.Initialize(settings.Language);
        ThemeSwitcher.Apply((AppTheme)settings.Theme);

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new MainWindow();
            desktop.MainWindow = window;
            if (Instance is { } instance)
                instance.ActivationRequested += () => Dispatcher.UIThread.Post(window.ShowFromTray);
        }

        base.OnFrameworkInitializationCompleted();
    }
}
