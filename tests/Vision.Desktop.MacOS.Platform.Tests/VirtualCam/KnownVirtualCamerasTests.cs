using System.Text.Json;

using Vision.Desktop.MacOS.Platform.VirtualCam;

namespace Vision.Desktop.MacOS.Platform.Tests.VirtualCam;

public sealed class KnownVirtualCamerasTests
{
    [MacFact]
    public void Preference_PutsVisionFirstAndObsLast()
    {
        // OBS is last: when nothing is installed its MissingDevice error tells the user to install OBS Studio.
        Assert.Equal([KnownVirtualCameras.Vision, KnownVirtualCameras.Obs], KnownVirtualCameras.Preference);
    }

    [MacFact]
    public void SelectInstalled_ReturnsAPreferredTarget()
    {
        Assert.Contains(KnownVirtualCameras.SelectInstalled(), KnownVirtualCameras.Preference);
    }

    [MacFact]
    public void Vision_MatchesTheCameraExtensionContract()
    {
        string contractPath = Path.Combine(FindRepositoryRoot(), "native", "macos", "VisionCameraExtension", "contract.json");
        using var contract = JsonDocument.Parse(File.ReadAllText(contractPath));

        Assert.Equal(contract.RootElement.GetProperty("deviceName").GetString(), KnownVirtualCameras.Vision.Name);
        Assert.Equal(contract.RootElement.GetProperty("deviceUID").GetString(), KnownVirtualCameras.Vision.DeviceUid);
    }

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Vision.MacOS.slnx")))
                return directory.FullName;
        }

        throw new DirectoryNotFoundException($"Vision.MacOS.slnx not found above {AppContext.BaseDirectory}.");
    }
}
