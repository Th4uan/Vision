using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

using Vision.Desktop.Core.Localization;
using Vision.Desktop.Avalonia.Localization;
using Vision.Desktop.Core.Settings;
using Vision.Desktop.Avalonia.Views;

namespace Vision.Desktop.Avalonia;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        Loc.Initialize(AppSettings.Load().Language);

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new MainWindow();

        base.OnFrameworkInitializationCompleted();
    }
}
