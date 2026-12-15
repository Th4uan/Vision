namespace Vision.Desktop.Core.Tests;

public class AppPathsTests
{
    // .NET maps SpecialFolder.ApplicationData to ~/Library/Application Support on macOS, so settings and
    // user backgrounds follow the platform convention without any macOS-specific code in AppPaths.
    [MacFact]
    public void UserData_OnMacOS_IsInLibraryApplicationSupport()
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        Assert.Equal(Path.Combine(home, "Library", "Application Support", "Vision"), AppPaths.UserData);
        Assert.Equal(Path.Combine(AppPaths.UserData, "settings.json"), AppPaths.SettingsFile);
    }
}
