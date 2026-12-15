namespace Vision.Desktop.Core.Tests;

public sealed class MacFactAttribute : FactAttribute
{
    public MacFactAttribute()
    {
        if (!OperatingSystem.IsMacOS())
            Skip = "Requires macOS.";
    }
}
