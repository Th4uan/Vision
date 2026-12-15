using Vision.Desktop.MacOS.Platform.Services;

namespace Vision.Desktop.MacOS.Platform.Tests.Services;

public sealed class CarbonGlobalHotkeyTests
{
    [MacFact]
    public void Text_ShowsMacModifierSymbols()
    {
        using var hotkey = new CarbonGlobalHotkey();

        Assert.Equal("⌃⌥⇧T", hotkey.Text);
    }

    [MacFact]
    public void RaisePressed_SwallowsSubscriberExceptions()
    {
        using var hotkey = new CarbonGlobalHotkey();
        int presses = 0;
        hotkey.Pressed += () => presses++;
        hotkey.Pressed += () => throw new InvalidOperationException("handler bug");

        hotkey.RaisePressed();

        Assert.Equal(1, presses);
    }

    // Registration only; delivering presses needs the app's main run loop.
    [MacFact]
    public void TrySetEnabled_RegistersAndUnregisters()
    {
        using var hotkey = new CarbonGlobalHotkey();

        Assert.True(hotkey.TrySetEnabled(true));
        Assert.True(hotkey.TrySetEnabled(true));
        Assert.True(hotkey.TrySetEnabled(false));
        Assert.True(hotkey.TrySetEnabled(true));
    }
}
