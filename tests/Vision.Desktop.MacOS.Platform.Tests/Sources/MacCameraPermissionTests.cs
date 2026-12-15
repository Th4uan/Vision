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
    [CameraAccessDecidedFact]
    public async Task RequestAccessAsync_ReportsStoredDecision()
    {
        var status = MacCameraPermission.Status;

        bool granted = await MacCameraPermission.RequestAccessAsync().WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(status == CameraAuthorizationStatus.Authorized, granted);
    }
}

/// <summary>Runs only on macOS once the Camera permission was granted or denied, so the TCC prompt never appears.</summary>
public sealed class CameraAccessDecidedFactAttribute : FactAttribute
{
    public CameraAccessDecidedFactAttribute() =>
        Skip = MacOnly.SkipReason ??
            (MacCameraPermission.Status == CameraAuthorizationStatus.NotDetermined
                ? "Camera permission not decided yet for the process running the tests."
                : null);
}
