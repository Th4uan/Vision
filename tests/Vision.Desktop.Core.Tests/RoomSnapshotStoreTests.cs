using Vision.Desktop.Core.Rooms;
using Vision.Desktop.Core.Video;

namespace Vision.Desktop.Core.Tests;

public sealed class RoomSnapshotStoreTests : IDisposable
{
    private static readonly RoomView View = new(90, Mirror: true, PictureWidth: 405, PictureHeight: 720);

    private readonly string _root = Path.Combine(Path.GetTempPath(), "vision-rooms-" + Guid.NewGuid().ToString("N"));
    private readonly RoomSnapshotStore _store;

    public RoomSnapshotStoreTests() => _store = new RoomSnapshotStore(_root);

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    [Fact]
    public void Load_ReturnsTheRoomSavedForTheSourceWithItsView()
    {
        var frame = Frame(seed: 1);
        _store.Save("phone", new RoomSnapshot(frame, View));

        var loaded = _store.Load("phone");

        Assert.NotNull(loaded);
        Assert.Equal(frame, loaded.Frame);
        Assert.Equal(View, loaded.View);
        Assert.True(File.Exists(Path.Combine(_root, "phone.png")));
        Assert.True(File.Exists(Path.Combine(_root, "phone.json")));
    }

    [Fact]
    public void Load_KeepsEachSourceApartAndReturnsNullForOneWithoutARoom()
    {
        _store.Save("phone", new RoomSnapshot(Frame(seed: 1), View));
        _store.Save("0x1420000005ac8600", new RoomSnapshot(Frame(seed: 2), View with { Mirror = false }));

        Assert.Equal(Frame(seed: 1), _store.Load("phone")!.Frame);
        Assert.Equal(Frame(seed: 2), _store.Load("0x1420000005ac8600")!.Frame);
        Assert.False(_store.Load("0x1420000005ac8600")!.View.Mirror);
        Assert.Null(_store.Load("/dev/video0"));
    }

    [Fact]
    public void Save_AgainReplacesTheRoomAndItsView()
    {
        _store.Save("phone", new RoomSnapshot(Frame(seed: 1), View));
        _store.Save("phone", new RoomSnapshot(Frame(seed: 3), View with { Rotation = 0, PictureWidth = 1280 }));

        var loaded = _store.Load("phone")!;

        Assert.Equal(Frame(seed: 3), loaded.Frame);
        Assert.Equal(View with { Rotation = 0, PictureWidth = 1280 }, loaded.View);
    }

    [Fact]
    public void Load_ReturnsNullForADamagedRoom()
    {
        _store.Save("phone", new RoomSnapshot(Frame(seed: 1), View));
        File.WriteAllText(Path.Combine(_root, "phone.json"), "{ not json");

        Assert.Null(_store.Load("phone"));
    }

    [Theory]
    [InlineData("phone", "phone")]
    [InlineData("0x1420000005ac8600", "0x1420000005ac8600")]
    [InlineData("USB_Camera-2.0", "USB_Camera-2.0")]
    public void FileName_KeepsSafeIds(string id, string expected) =>
        Assert.Equal(expected, RoomSnapshotStore.FileName(id));

    [Theory]
    [InlineData("/dev/video0", "_dev_video0-")]
    [InlineData(@"\\?\usb#vid_046d&pid_085e#{65e8773d}\global", "____usb_vid_046d_pid_085e__65e8773d__global-")]
    [InlineData("../../settings", "_.._settings-")]
    [InlineData("", "-")]
    public void FileName_CleansUpOtherIdsAndAddsAHash(string id, string prefix)
    {
        string name = RoomSnapshotStore.FileName(id);

        Assert.StartsWith(prefix, name);
        Assert.Equal(prefix.Length + 8, name.Length);
        Assert.Matches("^[A-Za-z0-9._-]+$", name);
    }

    [Fact]
    public void FileName_NeverSharesAFileBetweenIdsThatCleanUpAlike()
    {
        Assert.NotEqual(RoomSnapshotStore.FileName("usb#1"), RoomSnapshotStore.FileName("usb_1"));
        Assert.NotEqual(RoomSnapshotStore.FileName("usb#1"), RoomSnapshotStore.FileName("usb/1"));
    }

    [Fact]
    public void FileName_ShortensLongIds()
    {
        string name = RoomSnapshotStore.FileName(new string('a', 300));

        Assert.Equal(64 + 1 + 8, name.Length);
    }

    private static byte[] Frame(int seed)
    {
        var frame = new byte[OutputFormat.BufferSize];
        new Random(seed).NextBytes(frame);
        return frame;
    }
}
