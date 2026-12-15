using System.Diagnostics;

using Vision.Desktop.MacOS.Platform.Services;

namespace Vision.Desktop.MacOS.Platform.Tests.Services;

public sealed class MacLaunchAgentTests : IDisposable
{
    private const string BundledExecutable = "/Applications/Vision.app/Contents/MacOS/Vision";
    private const string TranslocatedExecutable =
        "/private/var/folders/x1/abc/T/AppTranslocation/5F1C2B7E-0D4A-4E7B-9C1D-2A3B4C5D6E7F/d/Vision.app/Contents/MacOS/Vision";

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "vision-launchagents-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_directory, recursive: true); } catch { }
    }

    [MacFact]
    public void BuildProgramArguments_OpensBundleOrRunsLooseExecutable()
    {
        Assert.Equal(["/usr/bin/open", "-a", "/Applications/Vision.app"], MacLaunchAgent.BuildProgramArguments(BundledExecutable));
        Assert.Equal(["/opt/vision/Vision"], MacLaunchAgent.BuildProgramArguments("/opt/vision/Vision"));
    }

    [MacFact]
    public void BuildPlist_WritesLaunchAgentWithEscapedPath()
    {
        string plist = MacLaunchAgent.BuildPlist("/Users/me/R&D <test>/Vision");

        Assert.StartsWith("<?xml version=\"1.0\" encoding=\"utf-8\"?>", plist, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("<!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" \"http://www.apple.com/DTDs/PropertyList-1.0.dtd\">", plist);
        Assert.Contains($"<key>Label</key>\n    <string>{MacBundle.Identifier}</string>", plist);
        Assert.Contains($"<key>AssociatedBundleIdentifiers</key>\n    <array>\n      <string>{MacBundle.Identifier}</string>\n    </array>", plist);
        Assert.Contains("<string>/Users/me/R&amp;D &lt;test&gt;/Vision</string>", plist);
        Assert.Contains("<key>RunAtLoad</key>", plist);
        Assert.Contains("<true />", plist);
    }

    [MacFact]
    public void SetEnabled_CreatesAndRemovesLaunchAgent()
    {
        string path = Path.Combine(_directory, MacBundle.Identifier + ".plist");
        Assert.Equal(path, MacLaunchAgent.GetPlistPath(_directory));
        Assert.False(MacLaunchAgent.IsEnabled(BundledExecutable, _directory));

        Assert.True(MacLaunchAgent.SetEnabled(true, BundledExecutable, _directory));

        Assert.True(File.Exists(path));
        Assert.True(MacLaunchAgent.IsEnabled(BundledExecutable, _directory));
        Assert.False(MacLaunchAgent.IsEnabled("/Applications/Other.app/Contents/MacOS/Vision", _directory));

        Assert.True(MacLaunchAgent.SetEnabled(false, BundledExecutable, _directory));

        Assert.False(File.Exists(path));
        Assert.False(MacLaunchAgent.IsEnabled(BundledExecutable, _directory));
    }

    [MacTheory]
    [InlineData(TranslocatedExecutable, true)]
    [InlineData(BundledExecutable, false)]
    [InlineData("/Users/me/AppTranslocationTools/Vision", false)]
    public void IsTranslocated_DetectsGatekeeperCopies(string executable, bool expected)
    {
        Assert.Equal(expected, MacLaunchAgent.IsTranslocated(executable));
    }

    [MacFact]
    public void SetEnabled_RefusesTranslocatedCopyAndKeepsExistingAgent()
    {
        string path = MacLaunchAgent.GetPlistPath(_directory);

        Assert.False(MacLaunchAgent.SetEnabled(true, TranslocatedExecutable, _directory));
        Assert.False(File.Exists(path));

        MacLaunchAgent.SetEnabled(true, BundledExecutable, _directory);
        Assert.False(MacLaunchAgent.SetEnabled(true, TranslocatedExecutable, _directory));
        Assert.True(MacLaunchAgent.IsEnabled(BundledExecutable, _directory));
        Assert.False(MacLaunchAgent.IsEnabled(TranslocatedExecutable, _directory));

        Assert.True(MacLaunchAgent.SetEnabled(false, TranslocatedExecutable, _directory));
        Assert.False(File.Exists(path));
    }

    [MacFact]
    public void IsEnabled_ReturnsFalseForMalformedPlist()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(MacLaunchAgent.GetPlistPath(_directory), "<plist><dict>");

        Assert.False(MacLaunchAgent.IsEnabled(BundledExecutable, _directory));
    }

    [MacFact]
    public void SetEnabled_WritesPlistAcceptedByPlutil()
    {
        MacLaunchAgent.SetEnabled(true, "/Users/me/R&D <test>/Vision", _directory);

        using var plutil = Process.Start(new ProcessStartInfo("/usr/bin/plutil", ["-lint", MacLaunchAgent.GetPlistPath(_directory)])
        {
            RedirectStandardOutput = true,
        })!;
        plutil.WaitForExit();

        Assert.Equal(0, plutil.ExitCode);
    }
}
