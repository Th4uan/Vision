using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace Vision.Desktop.MacOS.Platform.Services;

/// <summary>
/// Start-at-login through a per-user LaunchAgent (~/Library/LaunchAgents/&lt;bundle id&gt;.plist).
/// launchd picks the file up at the next login; nothing is loaded into the current session. The agent names
/// Vision's bundle identifier so System Settings > General > Login Items lists it as Vision.
/// </summary>
public static class MacLaunchAgent
{
    private const string OpenTool = "/usr/bin/open";
    private const string TranslocationDirectory = "/AppTranslocation/";

    public static string GetPlistPath(string? launchAgentsDirectory = null)
    {
        var directory = launchAgentsDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "LaunchAgents");
        return Path.Combine(directory, MacBundle.Identifier + ".plist");
    }

    /// <summary>
    /// Inside Vision.app the bundle is launched through LaunchServices (<c>open -a</c>), like a user-opened app;
    /// a loose executable (e.g. a development build) is started directly.
    /// </summary>
    public static IReadOnlyList<string> BuildProgramArguments(string executablePath) =>
        MacBundle.FindContainingBundle(executablePath) is { } bundle
            ? [OpenTool, "-a", bundle]
            : [executablePath];

    public static string BuildPlist(string executablePath)
    {
        var document = new XDocument(
            new XDocumentType("plist", "-//Apple//DTD PLIST 1.0//EN", "http://www.apple.com/DTDs/PropertyList-1.0.dtd", null),
            new XElement("plist", new XAttribute("version", "1.0"),
                new XElement("dict",
                    new XElement("key", "Label"),
                    new XElement("string", MacBundle.Identifier),
                    new XElement("key", "AssociatedBundleIdentifiers"),
                    new XElement("array", new XElement("string", MacBundle.Identifier)),
                    new XElement("key", "ProgramArguments"),
                    new XElement("array", BuildProgramArguments(executablePath).Select(argument => new XElement("string", argument))),
                    new XElement("key", "RunAtLoad"),
                    new XElement("true"),
                    new XElement("key", "LimitLoadToSessionType"),
                    new XElement("string", "Aqua"))));

        var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true, NewLineChars = "\n" };
        using var stream = new MemoryStream();
        using (var writer = XmlWriter.Create(stream, settings))
            document.Save(writer);
        return Encoding.UTF8.GetString(stream.ToArray()) + "\n";
    }

    /// <summary>True when the LaunchAgent exists and launches <paramref name="executablePath"/>.</summary>
    public static bool IsEnabled(string executablePath, string? launchAgentsDirectory = null)
    {
        try
        {
            var path = GetPlistPath(launchAgentsDirectory);
            return File.Exists(path) &&
                ReadProgramArguments(path).SequenceEqual(BuildProgramArguments(executablePath), StringComparer.Ordinal);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or XmlException)
        {
            return false;
        }
    }

    /// <summary>
    /// Gatekeeper runs a quarantined app that the user hasn't moved from a random read-only copy under
    /// <c>.../AppTranslocation/</c>, which is gone after the next reboot.
    /// </summary>
    public static bool IsTranslocated(string executablePath) =>
        executablePath.Contains(TranslocationDirectory, StringComparison.Ordinal);

    /// <summary>
    /// Writes or removes the LaunchAgent. Returns false, changing nothing, when asked to enable a translocated copy
    /// (see <see cref="IsTranslocated"/>): the agent would point at a path that won't exist at the next login.
    /// </summary>
    public static bool SetEnabled(bool enabled, string executablePath, string? launchAgentsDirectory = null)
    {
        var path = GetPlistPath(launchAgentsDirectory);
        if (!enabled)
        {
            if (File.Exists(path))
                File.Delete(path);
            return true;
        }

        if (IsTranslocated(executablePath))
            return false;

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, BuildPlist(executablePath));
        return true;
    }

    private static IReadOnlyList<string> ReadProgramArguments(string plistPath)
    {
        using var reader = XmlReader.Create(plistPath, new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore });
        var dict = XDocument.Load(reader).Root?.Element("dict");
        var array = dict?.Elements("key")
            .FirstOrDefault(key => key.Value == "ProgramArguments")?
            .ElementsAfterSelf()
            .FirstOrDefault();

        return array?.Name == "array" ? array.Elements("string").Select(element => element.Value).ToList() : [];
    }
}
