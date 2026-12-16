namespace Vision.Desktop.Avalonia.Services;

/// <summary>A system-wide keyboard shortcut that works while another app has the focus.</summary>
public interface IGlobalHotkey : IDisposable
{
    event Action? Pressed;

    /// <summary>Registers or releases the shortcut. Returns false when it could not be registered.</summary>
    bool TrySetEnabled(bool enabled);
}
