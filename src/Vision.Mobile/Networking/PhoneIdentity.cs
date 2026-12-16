namespace Vision.Mobile.Networking;

public static class PhoneIdentity
{
    private const string IdKey = "phone_id";

    public static string Id
    {
        get
        {
            var id = Preferences.Default.Get(IdKey, string.Empty);
            if (id.Length > 0) return id;

            id = Guid.NewGuid().ToString("N");
            Preferences.Default.Set(IdKey, id);
            return id;
        }
    }

    public static string Name
    {
        get
        {
            var name = DeviceInfo.Current.Name;
            return string.IsNullOrWhiteSpace(name)
                ? $"{DeviceInfo.Current.Manufacturer} {DeviceInfo.Current.Model}".Trim()
                : name;
        }
    }
}
