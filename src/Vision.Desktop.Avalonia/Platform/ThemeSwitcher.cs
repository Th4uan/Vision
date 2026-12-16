using Avalonia;
using Avalonia.Styling;

using Vision.Desktop.Core.Platform;

namespace Vision.Desktop.Avalonia.Platform;

public static class ThemeSwitcher
{
    private static bool _listening;

    public static bool IsDark => Application.Current?.ActualThemeVariant != ThemeVariant.Light;

    public static event Action? Changed;

    public static void Apply(AppTheme mode)
    {
        if (Application.Current is not { } app) return;

        if (!_listening)
        {
            _listening = true;
            app.ActualThemeVariantChanged += (_, _) => Changed?.Invoke();
        }

        app.RequestedThemeVariant = mode switch
        {
            AppTheme.Light => ThemeVariant.Light,
            AppTheme.Dark => ThemeVariant.Dark,
            _ => ThemeVariant.Default,
        };
    }
}
