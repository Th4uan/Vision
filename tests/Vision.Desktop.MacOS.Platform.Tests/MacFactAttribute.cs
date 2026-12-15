namespace Vision.Desktop.MacOS.Platform.Tests;

public sealed class MacFactAttribute : FactAttribute
{
    public MacFactAttribute()
    {
        if (!OperatingSystem.IsMacOS())
            Skip = "Requires macOS.";
    }
}
