using System.Globalization;
using System.Resources;

using Vision.Desktop.Core.Localization;
using Vision.Desktop.Core.Rooms;
using Vision.Desktop.Core.Video;
using Vision.Desktop.Core.ViewModels;

namespace Vision.Desktop.Core.Tests;

[Collection("Localization")]
public sealed class RoomViewModelTests : IDisposable
{
    private const int Width = 640;
    private const int Height = 360;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "vision-room-vm-" + Guid.NewGuid().ToString("N"));
    private readonly FramePipeline _pipeline = new();
    private readonly RoomSnapshotStore _store;
    private readonly RoomViewModel _room;

    public RoomViewModelTests()
    {
        _store = new RoomSnapshotStore(_root);
        _room = new RoomViewModel(_pipeline, _store);
    }

    public void Dispose()
    {
        _pipeline.Dispose();
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    [Fact]
    public void Capture_NeedsAVideoSource()
    {
        Assert.False(_room.CaptureCommand.CanExecute(null));

        _room.Load("phone");

        Assert.True(_room.CaptureCommand.CanExecute(null));
    }

    [Fact]
    public void Load_UsesTheRoomStoredForTheSource()
    {
        var view = new RoomView(0, false, 1280, 720);
        _store.Save("cam-1", new RoomSnapshot(new byte[OutputFormat.BufferSize], view));

        _room.Load("cam-1");
        Assert.Equal(view, _pipeline.Room?.View);
        Assert.Equal(RoomState.Valid, _pipeline.RoomState);

        _room.Load("cam-2");
        Assert.Null(_pipeline.Room);
        Assert.Equal(RoomState.Missing, _pipeline.RoomState);
    }

    [Fact]
    public async Task Capture_CountsDownThenKeepsAndStoresTheNextFrame()
    {
        var statuses = new List<string>();
        _room.StatusChanged += statuses.Add;
        _room.Load("phone");

        var capture = _room.CaptureCommand.ExecuteAsync(null);
        Assert.Equal(Loc.T("Room.Countdown", 3), _room.CaptureLabel);
        Assert.False(_room.CaptureCommand.CanExecute(null));

        var camera = new byte[Width * Height * 3];
        new Random(3).NextBytes(camera);
        var feeding = Task.Run(async () =>
        {
            while (!capture.IsCompleted)
            {
                _pipeline.SubmitBgr(camera, Width, Height);
                await Task.Delay(33);
            }
        });
        await capture.WaitAsync(TimeSpan.FromSeconds(10));
        await feeding;

        Assert.Equal(
            [Loc.T("Room.Countdown", 3), Loc.T("Room.Countdown", 2), Loc.T("Room.Countdown", 1), Loc.T("Room.Captured")],
            statuses);
        Assert.Equal(Loc.T("Room.Capture"), _room.CaptureLabel);
        Assert.NotNull(_pipeline.Room);
        Assert.Equal(RoomState.Valid, _pipeline.RoomState);
        Assert.Equal(_pipeline.Room.Frame, _store.Load("phone")?.Frame);
    }

    [Fact]
    public async Task Capture_WithoutFrames_ReportsNoPicture()
    {
        var statuses = new List<string>();
        _room.StatusChanged += statuses.Add;
        _room.Load("phone");

        await _room.CaptureCommand.ExecuteAsync(null);

        Assert.Equal(Loc.T("Room.NoPicture"), statuses[^1]);
        Assert.Null(_pipeline.Room);
    }

    [Fact]
    public async Task Load_DuringTheCountdown_CancelsTheCapture()
    {
        var statuses = new List<string>();
        _room.StatusChanged += statuses.Add;
        _room.Load("phone");

        var capture = _room.CaptureCommand.ExecuteAsync(null);
        _room.Load("cam-1");
        await capture.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal([Loc.T("Room.Countdown", 3)], statuses);
        Assert.Null(_store.Load("phone"));
        Assert.Equal(Loc.T("Room.Capture"), _room.CaptureLabel);
    }

    [Theory]
    [InlineData("Room.Capture")]
    [InlineData("Room.Countdown")]
    [InlineData("Room.Captured")]
    [InlineData("Room.NoPicture")]
    [InlineData("Room.SaveFailed")]
    [InlineData("Teleport.HintNeedsBackground")]
    [InlineData("Teleport.HintRecapture")]
    [InlineData("Ui.TeleportInfo")]
    public void Strings_AreTranslatedInEveryLanguage(string key)
    {
        var resources = new ResourceManager("Vision.Desktop.Core.Localization.Strings", typeof(Loc).Assembly);
        string english = resources.GetString(key, CultureInfo.InvariantCulture)!;

        Assert.False(string.IsNullOrWhiteSpace(english));
        foreach (var language in Loc.Languages.Where(l => l.Code != Loc.English))
        {
            string text = resources.GetString(key, CultureInfo.GetCultureInfo(language.Code))!;
            Assert.NotEqual(english, text);
            Assert.Equal(english.Contains("{0}"), text.Contains("{0}"));
        }
    }
}
