using Vision.Desktop.Core.Sources;
using Vision.Desktop.MacOS.Platform.Sources;

using Xunit.Abstractions;

namespace Vision.Desktop.MacOS.Platform.Tests.Sources;

public sealed class MacCameraEnumeratorTests(ITestOutputHelper output)
{
    [MacTheory]
    [InlineData("OBS Virtual Camera", true)]
    [InlineData("obs virtual camera", true)]
    [InlineData("Vision", true)]
    [InlineData("Vision Camera", true)]
    [InlineData("FaceTime HD Camera", false)]
    [InlineData("Visionary Cam", false)]
    [InlineData("iPhone Camera", false)]
    public void IsVirtualCamera_MatchesVirtualOutputs(string name, bool expected)
    {
        Assert.Equal(expected, MacCameraEnumerator.IsVirtualCamera(name));
    }

    [MacFact]
    public void ExcludeVirtualCameras_KeepsRealCamerasInOrder()
    {
        CameraInfo[] devices =
        [
            new("A", "FaceTime HD Camera"),
            new("B", "OBS Virtual Camera"),
            new("C", "iPhone Camera"),
            new("D", "Vision"),
        ];

        var cameras = MacCameraEnumerator.ExcludeVirtualCameras(devices);

        Assert.Equal([devices[0], devices[2]], cameras);
    }

    [MacFact]
    public void IndexOf_CountsVirtualCamerasLikeOpenCv()
    {
        CameraInfo[] openCvOrder =
        [
            new("1111", "OBS Virtual Camera"),
            new("2222", "FaceTime HD Camera"),
            new("3333", "iPhone Camera"),
        ];

        Assert.Equal(1, MacCameraEnumerator.IndexOf(openCvOrder, "2222"));
        Assert.Equal(2, MacCameraEnumerator.IndexOf(openCvOrder, "3333"));
        Assert.Equal(-1, MacCameraEnumerator.IndexOf(openCvOrder, "4444"));
    }

    [MacFact]
    public void FindAll_ListsRealCamerasWithResolvableIds()
    {
        var all = AVCaptureDevices.ListInOpenCvOrder();
        foreach (var (device, index) in all.Select((device, index) => (device, index)))
            output.WriteLine($"OpenCV index {index}: {device.Name} [{device.Id}]");

        var cameras = MacCameraEnumerator.FindAll();

        Assert.All(cameras, camera =>
        {
            Assert.False(string.IsNullOrEmpty(camera.Id));
            Assert.False(string.IsNullOrEmpty(camera.Name));
            Assert.False(MacCameraEnumerator.IsVirtualCamera(camera.Name));
            Assert.Equal(camera.Id, all[MacCameraEnumerator.ResolveOpenCvIndex(camera.Id)].Id);
        });
        Assert.Equal(all.Count(device => !MacCameraEnumerator.IsVirtualCamera(device.Name)), cameras.Count);
    }

    [MacFact]
    public void ListInOpenCvOrder_IsSortedByUniqueId()
    {
        var ids = AVCaptureDevices.ListInOpenCvOrder().Select(device => device.Id).ToList();

        Assert.Equal(ids.Order(StringComparer.Ordinal), ids);
    }

    [MacFact]
    public void ResolveOpenCvIndex_ThrowsForUnknownDevice()
    {
        Assert.Throws<InvalidOperationException>(() => MacCameraEnumerator.ResolveOpenCvIndex("not-a-device"));
    }
}
