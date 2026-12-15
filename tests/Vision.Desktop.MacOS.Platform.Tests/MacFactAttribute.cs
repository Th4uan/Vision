namespace Vision.Desktop.MacOS.Platform.Tests;

/// <summary>
/// Every test in this project is macOS-only: it either calls macOS frameworks or compares '/'-separated paths,
/// which <see cref="Path"/> treats differently on Windows. Elsewhere the tests report Skipped.
/// </summary>
internal static class MacOnly
{
    public static string? SkipReason => OperatingSystem.IsMacOS() ? null : "Requires macOS.";
}

public sealed class MacFactAttribute : FactAttribute
{
    public MacFactAttribute() => Skip = MacOnly.SkipReason;
}

public sealed class MacTheoryAttribute : TheoryAttribute
{
    public MacTheoryAttribute() => Skip = MacOnly.SkipReason;
}
