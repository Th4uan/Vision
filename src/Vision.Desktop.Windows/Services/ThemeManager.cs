using System.Windows;

using Microsoft.Win32;

using Vision.Desktop.Core.Platform;

namespace Vision.Desktop.Windows.Services;

public static class ThemeManager
{
    private static AppTheme _mode;
    private static bool _listening;
    private static bool? _dark;

    public static bool IsDark => _dark ?? true;

    public static event Action? Changed;

    public static void Apply(AppTheme mode)
    {
        _mode = mode;
        if (!_listening)
        {
            _listening = true;
            SystemEvents.UserPreferenceChanged += (_, e) =>
            {
                if (e.Category == UserPreferenceCategory.General && _mode == AppTheme.System)
                    Application.Current?.Dispatcher.BeginInvoke(Refresh);
            };
        }
        Refresh();
    }

    private static void Refresh()
    {
        bool dark = _mode switch
        {
            AppTheme.Light => false,
            AppTheme.Dark => true,
            _ => SystemUsesDarkTheme(),
        };
        if (_dark == dark || Application.Current is not { } app) return;
        _dark = dark;

        var theme = new ResourceDictionary
        {
            Source = new Uri($"pack://application:,,,/Vision;component/Themes/{(dark ? "Dark" : "Light")}.xaml"),
        };
        var dictionaries = app.Resources.MergedDictionaries;
        if (dictionaries.Count > 0)
            dictionaries[0] = theme;
        else
            dictionaries.Add(theme);
        Changed?.Invoke();
    }

    private static bool SystemUsesDarkTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is not int light || light == 0;
        }
        catch (Exception)
        {
            return true;
        }
    }
}
