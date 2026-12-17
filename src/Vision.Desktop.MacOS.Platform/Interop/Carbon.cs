using System.Runtime.InteropServices;

namespace Vision.Desktop.MacOS.Platform.Interop;

/// <summary>Carbon Event Manager (HIToolbox) subset for global hotkeys.</summary>
internal static unsafe partial class Carbon
{
    private const string Framework = "/System/Library/Frameworks/Carbon.framework/Carbon";

    public const int NoErr = 0;
    public const int EventNotHandledErr = -9874;

    public const uint EventClassKeyboard = 0x6B657962; // 'keyb'
    public const uint EventHotKeyPressed = 5;
    public const uint EventParamDirectObject = 0x2D2D2D2D; // '----'
    public const uint TypeEventHotKeyId = 0x686B6964; // 'hkid'

    // Events.h modifier masks.
    public const uint CmdKey = 1 << 8;
    public const uint ShiftKey = 1 << 9;
    public const uint OptionKey = 1 << 11;
    public const uint ControlKey = 1 << 12;

    /// <summary>kVK_ANSI_T: the physical key in the US-layout "T" position.</summary>
    public const uint VirtualKeyAnsiT = 0x11;

    public record struct EventTypeSpec(uint EventClass, uint EventKind);

    public record struct EventHotKeyId(uint Signature, uint Id);

    [LibraryImport(Framework)]
    public static partial nint GetApplicationEventTarget();

    [LibraryImport(Framework)]
    public static partial int InstallEventHandler(
        nint target,
        delegate* unmanaged<nint, nint, nint, int> handler,
        nuint numTypes,
        EventTypeSpec* list,
        nint userData,
        out nint handlerRef);

    [LibraryImport(Framework)]
    public static partial int RemoveEventHandler(nint handlerRef);

    [LibraryImport(Framework)]
    public static partial int RegisterEventHotKey(
        uint keyCode,
        uint modifiers,
        EventHotKeyId hotKeyId,
        nint target,
        uint options,
        out nint hotKeyRef);

    [LibraryImport(Framework)]
    public static partial int UnregisterEventHotKey(nint hotKeyRef);

    [LibraryImport(Framework)]
    public static partial int GetEventParameter(
        nint eventRef,
        uint name,
        uint desiredType,
        uint* actualType,
        nuint bufferSize,
        nuint* actualSize,
        void* data);
}
