namespace Vision.Mobile.Services;

public static class ScreenDimmer
{
    public static void Set(bool dim)
    {
#if ANDROID
        try
        {
            var window = Platform.CurrentActivity?.Window;
            var attributes = window?.Attributes;
            if (window is null || attributes is null) return;

            attributes.ScreenBrightness = dim ? 0.01f : -1f;
            window.Attributes = attributes;
        }
        catch (Exception)
        {
        }
#endif
    }
}
