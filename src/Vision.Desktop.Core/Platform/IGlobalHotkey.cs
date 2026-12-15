namespace Vision.Desktop.Core.Platform;

/// <summary>
/// A system-wide keyboard shortcut that triggers the teleport effect while the app is in the background.
/// </summary>
public interface IGlobalHotkey : IDisposable
{
    /// <summary>Human-readable shortcut shown in the UI, e.g. "Ctrl+Alt+Shift+T".</summary>
    string Text { get; }

    /// <summary>Raised on an arbitrary thread when the shortcut is pressed.</summary>
    event Action? Pressed;

    /// <summary>Registers or unregisters the shortcut. Returns false when registration failed.</summary>
    bool TrySetEnabled(bool enabled);
}
