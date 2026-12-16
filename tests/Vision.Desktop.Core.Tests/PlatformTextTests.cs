using Vision.Desktop.Core.Localization;

namespace Vision.Desktop.Core.Tests;

// Loc keeps the language in static state, so tests that change it must not run in parallel.
[Collection("Localization")]
public class PlatformTextTests
{
    private static readonly string[] MacKeys =
    [
        "VirtualCam.Missing.Mac",
        "VirtualCam.CreateFailed.Mac",
        "Camera.AccessDenied.Mac",
        "Help.VirtualCamSetup.Mac",
        "Help.VirtualCamPick.Mac",
        "Help.LocalCameraPrivacy.Mac",
        "Help.PhonePorts.Mac",
    ];

    [Fact]
    public void AllLanguages_ContainTheMacTexts()
    {
        string original = Loc.Culture.Name;
        try
        {
            foreach (var language in Loc.Languages)
            {
                Loc.SetLanguage(language.Code);
                foreach (var key in MacKeys)
                {
                    string text = Loc.T(key);
                    Assert.False(string.IsNullOrWhiteSpace(text), $"{language.Code}: empty {key}");
                    Assert.NotEqual(key, text);
                }
            }
        }
        finally
        {
            Loc.SetLanguage(original);
        }
    }

    // A plain key shows its ".Mac" / ".Linux" version on that platform and the plain text elsewhere.
    [Fact]
    public void PlainKey_ResolvesToThePlatformVersion()
    {
        string original = Loc.Culture.Name;
        try
        {
            Loc.SetLanguage("en");

            string plain = Loc.T("Help.VirtualCamPick");
            if (OperatingSystem.IsMacOS())
                Assert.Equal(Loc.T("Help.VirtualCamPick.Mac"), plain);
            else if (OperatingSystem.IsLinux())
                Assert.Equal(Loc.T("Help.VirtualCamPick.Linux"), plain);
            else
                Assert.Contains("DirectShow Softcam", plain);
        }
        finally
        {
            Loc.SetLanguage(original);
        }
    }

    [Fact]
    public void KeyWithoutPlatformVersion_UsesThePlainText()
    {
        string original = Loc.Culture.Name;
        try
        {
            Loc.SetLanguage("en");

            Assert.Equal("Virtual camera ready", Loc.T("VirtualCam.Active"));
        }
        finally
        {
            Loc.SetLanguage(original);
        }
    }
}
