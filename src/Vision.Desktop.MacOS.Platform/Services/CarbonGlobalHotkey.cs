using System.Diagnostics;
using System.Runtime.InteropServices;

using Vision.Desktop.Core.Platform;

using static Vision.Desktop.MacOS.Platform.Interop.Carbon;

namespace Vision.Desktop.MacOS.Platform.Services;

/// <summary>
/// ⌃⌥⇧T system-wide via Carbon <c>RegisterEventHotKey</c>, which needs no Accessibility permission.
/// Call <see cref="TrySetEnabled"/> and <see cref="Dispose"/> on the main (UI) thread: the Carbon event
/// APIs aren't thread-safe, and presses are delivered by the main run loop that the UI framework runs.
/// <see cref="Pressed"/> is raised on the main thread (narrower than <see cref="IGlobalHotkey"/> promises); an
/// exception thrown by a subscriber is traced and swallowed, since it can't unwind through the native callback.
/// </summary>
public sealed unsafe class CarbonGlobalHotkey : IGlobalHotkey
{
    /// <summary>The shortcut as macOS menus show it; the head reports it as the teleport hotkey text.</summary>
    public const string ShortcutText = "⌃⌥⇧T";

    private const uint Signature = 0x5649534E; // 'VISN'
    private const uint HotKeyNumber = 1;
    private const uint Modifiers = ControlKey | OptionKey | ShiftKey;

    private GCHandle _self;
    private nint _handler;
    private nint _hotKey;

    public event Action? Pressed;

    public bool TrySetEnabled(bool enabled)
    {
        if (!enabled)
        {
            Unregister();
            return true;
        }

        return _hotKey != 0 || Register();
    }

    public void Dispose() => Unregister();

    private bool Register()
    {
        _self = GCHandle.Alloc(this);
        nint target = GetApplicationEventTarget();
        var eventType = new EventTypeSpec(EventClassKeyboard, EventHotKeyPressed);

        bool registered =
            InstallEventHandler(target, &OnHotKeyEvent, 1, &eventType, GCHandle.ToIntPtr(_self), out _handler) == NoErr &&
            RegisterEventHotKey(VirtualKeyAnsiT, Modifiers, new EventHotKeyId(Signature, HotKeyNumber), target, 0, out _hotKey) == NoErr;

        if (!registered)
            Unregister();
        return registered;
    }

    private void Unregister()
    {
        if (_hotKey != 0)
        {
            UnregisterEventHotKey(_hotKey);
            _hotKey = 0;
        }

        if (_handler != 0)
        {
            RemoveEventHandler(_handler);
            _handler = 0;
        }

        if (_self.IsAllocated)
            _self.Free();
    }

    // OSStatus (*EventHandlerProcPtr)(EventHandlerCallRef, EventRef, void* userData)
    [UnmanagedCallersOnly]
    private static int OnHotKeyEvent(nint callRef, nint eventRef, nint userData)
    {
        EventHotKeyId id;
        int status = GetEventParameter(eventRef, EventParamDirectObject, TypeEventHotKeyId, null, (nuint)sizeof(EventHotKeyId), null, &id);
        if (status != NoErr || id != new EventHotKeyId(Signature, HotKeyNumber))
            return EventNotHandledErr;

        (GCHandle.FromIntPtr(userData).Target as CarbonGlobalHotkey)?.RaisePressed();
        return NoErr;
    }

    internal void RaisePressed()
    {
        try
        {
            Pressed?.Invoke();
        }
        catch (Exception ex)
        {
            // An exception escaping an [UnmanagedCallersOnly] method terminates the process.
            Trace.TraceError($"Global hotkey handler failed: {ex}");
        }
    }
}
