#if ANDROID
using AndroidX.Core.View;
#endif

namespace Vision.Mobile.Services;

public sealed class ThemeColors : ResourceDictionary
{
    public ThemeColors(bool dark)
    {
        Add("PageBackground", dark ? "#0E0E12" : "#F4F4F7");
        Add("Surface", dark ? "#1A1A22" : "#FFFFFF");
        Add("Card", dark ? "#24242E" : "#ECECF1");
        Add("Hairline", dark ? "#3A3A48" : "#D5D5DD");
        Add("Handle", dark ? "#5A5A6A" : "#B8B8C4");
        Add("TextPrimary", dark ? "#FFFFFF" : "#17171C");
        Add("TextSecondary", dark ? "#C8C8D4" : "#4A4A55");
        Add("TextMuted", dark ? "#9A9AA8" : "#6B6B78");
        Add("AccentText", dark ? "#8B6CF0" : "#512BD4");
        Add("Danger", dark ? "#FF8A80" : "#C62828");
        Add("OptionSelected", dark ? "#512BD4" : "#DED5FF");
        Add("OptionSelectedStroke", dark ? "#8B6CF0" : "#512BD4");
    }

    private void Add(string key, string color) => this[key] = Color.FromArgb(color);
}

public static class ThemeService
{
    public const string PreferenceKey = "theme";

    public static void Apply(int mode)
    {
        if (Application.Current is not { } app) return;

        app.UserAppTheme = mode switch
        {
            1 => AppTheme.Light,
            2 => AppTheme.Dark,
            _ => AppTheme.Unspecified,
        };
        Refresh();
    }

    public static void Refresh()
    {
        if (Application.Current is not { } app) return;

        bool dark = app.RequestedTheme != AppTheme.Light;
        var dictionaries = app.Resources.MergedDictionaries;
        foreach (var old in dictionaries.OfType<ThemeColors>().ToList())
            dictionaries.Remove(old);
        dictionaries.Add(new ThemeColors(dark));
        UpdateSystemBars(dark);
    }

    private static void UpdateSystemBars(bool dark)
    {
#if ANDROID
        try
        {
            var window = Platform.CurrentActivity?.Window;
            if (window?.DecorView is not { } decor) return;

            var controller = WindowCompat.GetInsetsController(window, decor);
            controller.AppearanceLightStatusBars = !dark;
            controller.AppearanceLightNavigationBars = !dark;
        }
        catch (Exception)
        {
        }
#endif
    }
}
