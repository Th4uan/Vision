using System.Runtime.InteropServices;

namespace Vision.Desktop.Avalonia.Mac;

/// <summary>"Open at login" through the system's login items. Only works from inside an app bundle.</summary>
public static unsafe class MacLoginItem
{
    public static bool IsEnabled => NativeMethods.vm_login_item_enabled() != 0;

    /// <exception cref="IOException">macOS refused, for example because Vision is not running from an app.</exception>
    public static void SetEnabled(bool enabled)
    {
        byte* error = NativeMethods.vm_login_item_set(enabled ? 1 : 0);
        if (error is null) return;

        var message = Marshal.PtrToStringUTF8((nint)error);
        NativeMemory.Free(error);
        throw new IOException(message);
    }
}
