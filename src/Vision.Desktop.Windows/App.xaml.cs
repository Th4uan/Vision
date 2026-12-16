using System.Windows;

using Vision.Desktop.Core.Localization;
using Vision.Desktop.Windows.Localization;
using Vision.Desktop.Core.Settings;
using Vision.Desktop.Core.Services;
using Vision.Desktop.Core.Platform;
using Vision.Desktop.Windows.Services;

namespace Vision.Desktop.Windows;

public partial class App : Application
{
    private SingleInstance? _instance;

    protected override void OnStartup(StartupEventArgs e)
    {
        _instance = SingleInstance.TryAcquire();
        if (_instance is null)
        {
            Environment.Exit(0);
            return;
        }
        _instance.ActivationRequested += () => Dispatcher.BeginInvoke(() => (MainWindow as Views.MainWindow)?.ShowFromTray());

        var settings = AppSettings.Load();
        Loc.Initialize(settings.Language);
        ThemeManager.Apply((AppTheme)settings.Theme);
        base.OnStartup(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _instance?.Dispose();
        base.OnExit(e);
    }
}
