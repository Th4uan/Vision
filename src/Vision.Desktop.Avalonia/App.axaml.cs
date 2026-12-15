using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

using Vision.Desktop.Avalonia.Views;
using Vision.Desktop.Core.Localization;
using Vision.Desktop.Core.Settings;

namespace Vision.Desktop.Avalonia;

public partial class App(DesktopHost host) : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        Loc.Initialize(AppSettings.Load().Language);

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new MainWindow(host);

        base.OnFrameworkInitializationCompleted();
    }
}
