#if ANDROID
using Android.Content;
using Android.OS;
#endif

using Vision.Protocol.Session;

namespace Vision.Mobile.Services;

public static class DeviceStatus
{
    private static readonly PhoneStatus Unknown = new(-1, false, null);

    public static PhoneStatus Read()
    {
#if ANDROID
        try
        {
            using var filter = new IntentFilter(Intent.ActionBatteryChanged);
            using var intent = Android.App.Application.Context.RegisterReceiver(null, filter);
            if (intent is null) return Unknown;

            int level = intent.GetIntExtra(BatteryManager.ExtraLevel, -1);
            int scale = intent.GetIntExtra(BatteryManager.ExtraScale, -1);
            int status = intent.GetIntExtra(BatteryManager.ExtraStatus, -1);
            int temperature = intent.GetIntExtra(BatteryManager.ExtraTemperature, int.MinValue);

            int percent = level >= 0 && scale > 0 ? (int)Math.Round(level * 100.0 / scale) : -1;
            bool charging = status == (int)BatteryStatus.Charging || status == (int)BatteryStatus.Full;
            double? celsius = temperature == int.MinValue ? null : temperature / 10.0;
            return new PhoneStatus(percent, charging, celsius);
        }
        catch (Exception)
        {
            return Unknown;
        }
#else
        return Unknown;
#endif
    }
}
