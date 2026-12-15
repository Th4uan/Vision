using System.Runtime.InteropServices;
using Vision.Desktop.Avalonia.Services;

namespace Vision.Desktop.Avalonia.Mac;

/// <summary>Ctrl+Option+Shift+T through Carbon's hotkey API, which needs no accessibility permission.</summary>
public sealed unsafe class MacGlobalHotkey : IGlobalHotkey
{
    private const int KeyCodeT = 0x11; // kVK_ANSI_T, the key's position rather than its character

    private GCHandle _self;
    private nint _handle;

    public event Action? Pressed;

    public bool TrySetEnabled(bool enabled)
    {
        if (!enabled)
        {
            Release();
            return true;
        }

        if (_handle != 0) return true;

        _self = GCHandle.Alloc(this);
        _handle = NativeMethods.vm_hotkey_register(KeyCodeT, &OnPressed, GCHandle.ToIntPtr(_self));
        if (_handle != 0) return true;

        _self.Free();
        return false;
    }

    public void Dispose() => Release();

    private void Release()
    {
        if (_handle == 0) return;

        NativeMethods.vm_hotkey_unregister(_handle);
        _handle = 0;
        _self.Free();
    }

    [UnmanagedCallersOnly]
    private static void OnPressed(nint context) =>
        ((MacGlobalHotkey)GCHandle.FromIntPtr(context).Target!).Pressed?.Invoke();
}
