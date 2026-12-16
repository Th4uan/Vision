#if ANDROID
using Android.Content;
using AndroidSettings = Android.Provider.Settings;
#endif

namespace Vision.Mobile.Services;

public static class DeveloperSettings
{
    public static bool IsDeveloperModeOn => Read(Global.DevelopmentSettingsEnabled);

    public static bool IsUsbDebuggingOn => Read(Global.AdbEnabled);

    public static void Open()
    {
#if ANDROID
        var context = Platform.AppContext;
        foreach (var action in new[]
        {
            IsDeveloperModeOn ? AndroidSettings.ActionApplicationDevelopmentSettings : AndroidSettings.ActionDeviceInfoSettings,
            AndroidSettings.ActionSettings,
        })
        {
            try
            {
                var intent = new Intent(action);
                intent.AddFlags(ActivityFlags.NewTask);
                context.StartActivity(intent);
                return;
            }
            catch (ActivityNotFoundException)
            {
            }
        }
#endif
    }

    private static bool Read(string? name)
    {
#if ANDROID
        try
        {
            return AndroidSettings.Global.GetInt(Platform.AppContext.ContentResolver, name, 0) == 1;
        }
        catch (Exception)
        {
            return false;
        }
#else
        return false;
#endif
    }

#if ANDROID
    private static class Global
    {
        public static string? DevelopmentSettingsEnabled => AndroidSettings.Global.DevelopmentSettingsEnabled;
        public static string? AdbEnabled => AndroidSettings.Global.AdbEnabled;
    }
#else
    private static class Global
    {
        public static string? DevelopmentSettingsEnabled => null;
        public static string? AdbEnabled => null;
    }
#endif
}
