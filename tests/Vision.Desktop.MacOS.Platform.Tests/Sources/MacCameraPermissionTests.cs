using Vision.Desktop.MacOS.Platform.Sources;

using Xunit.Abstractions;

namespace Vision.Desktop.MacOS.Platform.Tests.Sources;

public sealed class MacCameraPermissionTests(ITestOutputHelper output)
{
    [MacFact]
    public void Status_ReturnsKnownValue()
    {
        var status = MacCameraPermission.Status;
        output.WriteLine($"Camera authorization: {status}");

        Assert.True(Enum.IsDefined(status));
    }

    // Exercises the completion block. Only runs once the user has decided, so it never shows the TCC prompt.
    [MacFact]
    public async Task RequestAccessAsync_ReportsStoredDecision()
    {
        var status = MacCameraPermission.Status;
        if (status == CameraAuthorizationStatus.NotDetermined)
            return;

        bool granted = await MacCameraPermission.RequestAccessAsync().WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(status == CameraAuthorizationStatus.Authorized, granted);
    }
}
