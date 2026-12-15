using Vision.Desktop.MacOS.Platform.Services;

namespace Vision.Desktop.MacOS.Platform.Tests.Services;

public sealed class MacBundleTests
{
    [MacTheory]
    [InlineData("/Applications/Vision.app/Contents/MacOS/Vision", "/Applications/Vision.app")]
    [InlineData("/Users/me/My Apps/Vision Beta.app/Contents/MacOS/Vision", "/Users/me/My Apps/Vision Beta.app")]
    [InlineData("/Users/me/src/Vision/bin/Debug/net10.0/Vision", null)]
    [InlineData("/Applications/Vision.app/Contents/Resources/Vision", null)]
    [InlineData("/Vision", null)]
    public void FindContainingBundle_RecognisesAppBundleExecutable(string executable, string? expected)
    {
        Assert.Equal(expected, MacBundle.FindContainingBundle(executable));
    }
}
