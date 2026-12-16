using System.Runtime.InteropServices;

namespace Vision.Desktop.Avalonia.Mac;

public static unsafe class MacLoginItem
{
    public static bool IsEnabled => NativeMethods.vm_login_item_enabled() != 0;

    public static void SetEnabled(bool enabled)
    {
        byte* error = NativeMethods.vm_login_item_set(enabled ? 1 : 0);
        if (error is null) return;

        var message = Marshal.PtrToStringUTF8((nint)error);
        NativeMemory.Free(error);
        throw new IOException(message);
    }
}
