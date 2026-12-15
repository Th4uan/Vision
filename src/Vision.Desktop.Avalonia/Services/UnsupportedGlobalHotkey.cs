namespace Vision.Desktop.Avalonia.Services;

/// <summary>Used on platforms without a global shortcut: it can be turned off but never on.</summary>
public sealed class UnsupportedGlobalHotkey : IGlobalHotkey
{
    public event Action? Pressed
    {
        add { }
        remove { }
    }

    public bool TrySetEnabled(bool enabled) => !enabled;

    public void Dispose()
    {
    }
}
