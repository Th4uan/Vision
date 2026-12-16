namespace Vision.Desktop.Avalonia.Services;

public interface IGlobalHotkey : IDisposable
{
    event Action? Pressed;

    bool TrySetEnabled(bool enabled);
}
