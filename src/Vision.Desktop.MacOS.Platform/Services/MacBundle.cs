namespace Vision.Desktop.MacOS.Platform.Services;

public static class MacBundle
{
    /// <summary>CFBundleIdentifier of Vision.app. Placeholder until the final identifier is chosen.</summary>
    public const string Identifier = "io.github.th4uan.vision";

    /// <summary>
    /// The <c>.app</c> directory when <paramref name="executablePath"/> is its main executable
    /// (<c>Vision.app/Contents/MacOS/Vision</c>); otherwise null.
    /// </summary>
    public static string? FindContainingBundle(string executablePath)
    {
        var macOsDirectory = Path.GetDirectoryName(executablePath);
        var contentsDirectory = Path.GetDirectoryName(macOsDirectory);
        var bundle = Path.GetDirectoryName(contentsDirectory);

        bool isBundled =
            Path.GetFileName(macOsDirectory) == "MacOS" &&
            Path.GetFileName(contentsDirectory) == "Contents" &&
            bundle is not null &&
            bundle.EndsWith(".app", StringComparison.OrdinalIgnoreCase);

        return isBundled ? bundle : null;
    }
}
