using Vision.Desktop.Core.Sources;

namespace Vision.Desktop.Core.Tests;

public class LinuxCameraEnumeratorTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "vision-cameras-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    private void AddNode(string node, string name, string? index)
    {
        var directory = Path.Combine(_root, "sys", node);
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "name"), name + "\n");
        if (index is not null)
            File.WriteAllText(Path.Combine(directory, "index"), index + "\n");
    }

    [Fact]
    public void FindAll_ParsesSysfs_ExcludesMetadataAndVirtualDevices()
    {
        AddNode("video0", "USB Camera: USB Camera", "0");
        AddNode("video1", "USB Camera: USB Camera", "1");
        AddNode("video2", "Vision", "0");
        AddNode("video3", "Softcam", "0");
        AddNode("video4", "Vision Virtual", "0");
        AddNode("video5", "Integrated Webcam", null);

        var cameras = LinuxCameraEnumerator.FindAll(Path.Combine(_root, "sys"), "/dev");

        Assert.Equal(2, cameras.Count);
        Assert.Equal(new CameraInfo("/dev/video0", "USB Camera: USB Camera"), cameras[0]);
        Assert.Equal(new CameraInfo("/dev/video5", "Integrated Webcam"), cameras[1]);
    }

    [LinuxFact]
    public void FindAll_SkipsNode_WhenIndexUnreadable()
    {
        AddNode("video0", "USB Camera", "0");
        AddNode("video1", "Integrated Webcam", "0");
        File.SetUnixFileMode(Path.Combine(_root, "sys", "video0", "index"), UnixFileMode.None);

        var cameras = LinuxCameraEnumerator.FindAll(Path.Combine(_root, "sys"), "/dev");

        Assert.Equal([new CameraInfo("/dev/video1", "Integrated Webcam")], cameras);
    }

    [Fact]
    public void FindAll_ReturnsEmpty_WhenSysfsMissing()
    {
        Assert.Empty(LinuxCameraEnumerator.FindAll(Path.Combine(_root, "missing"), "/dev"));
    }

    [Theory]
    [InlineData("/dev/video0", 0)]
    [InlineData("/dev/video7", 7)]
    [InlineData("video12", 12)]
    [InlineData("3", 3)]
    public void ParseDeviceIndex_AcceptsPathsAndNumbers(string id, int expected)
    {
        Assert.Equal(expected, LinuxCameraEnumerator.ParseDeviceIndex(id));
    }

    [Fact]
    public void ParseDeviceIndex_RejectsInvalidId()
    {
        Assert.Throws<ArgumentException>(() => LinuxCameraEnumerator.ParseDeviceIndex("/dev/videoX"));
    }

    [Fact]
    public async Task LinuxLocalCamera_StartAsync_RejectsInvalidIdBeforeOpening()
    {
        await using var camera = new LinuxLocalCamera();

        await Assert.ThrowsAsync<ArgumentException>(() => camera.StartAsync("/dev/videoX"));
    }
}
