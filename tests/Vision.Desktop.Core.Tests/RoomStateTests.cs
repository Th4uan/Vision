using Vision.Desktop.Core.Backgrounds;
using Vision.Desktop.Core.Rooms;
using Vision.Desktop.Core.Video;
using Vision.Desktop.Core.ViewModels;

namespace Vision.Desktop.Core.Tests;

public sealed class RoomStateTests : IDisposable
{
    private const int Width = 640;
    private const int Height = 480;

    private static readonly RoomView DefaultView = new(0, Mirror: false, AutoFrame: false, Zoom: 100, PanX: 0, PanY: 0);

    private readonly FramePipeline _pipeline = new();
    private readonly byte[] _camera = new byte[Width * Height * 3];

    public RoomStateTests() => new Random(5).NextBytes(_camera);

    public void Dispose() => _pipeline.Dispose();

    [Fact]
    public void Pipeline_WithoutRoom_IsMissing() =>
        Assert.Equal(RoomState.Missing, _pipeline.RoomState);

    [Fact]
    public async Task Pipeline_RoomOfTheSameView_IsValid()
    {
        _pipeline.SetRoom(new RoomSnapshot(new byte[OutputFormat.BufferSize], DefaultView));
        await SubmitAsync();

        Assert.Equal(RoomState.Valid, _pipeline.RoomState);
    }

    [Fact]
    public async Task Pipeline_RoomTakenInAnotherView_IsStaleUntilTheViewIsBack()
    {
        int changes = 0;
        _pipeline.RoomStateChanged += () => Interlocked.Increment(ref changes);
        _pipeline.SetRoom(new RoomSnapshot(new byte[OutputFormat.BufferSize], DefaultView));
        await SubmitAsync();

        _pipeline.ToggleMirror();
        await SubmitAsync();
        Assert.Equal(RoomState.Stale, _pipeline.RoomState);

        _pipeline.Cropper.Zoom = 150;
        _pipeline.ToggleMirror();
        await SubmitAsync();
        Assert.Equal(RoomState.Stale, _pipeline.RoomState);

        _pipeline.Cropper.Zoom = 100;
        await SubmitAsync();
        Assert.Equal(RoomState.Valid, _pipeline.RoomState);

        _pipeline.SetRoom(null);
        Assert.Equal(RoomState.Missing, _pipeline.RoomState);
        Assert.Equal(4, changes);
    }

    [Fact]
    public async Task Pipeline_CapturesTheNextFrameBeforeTheBackgroundStageWithItsView()
    {
        _pipeline.RotateClockwise();
        _pipeline.Cropper.Zoom = 120;
        var capture = _pipeline.CaptureRoomAsync();

        var output = await SubmitAsync();
        var room = await capture.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(output, room.Frame);
        Assert.Equal(DefaultView with { Rotation = 90, Zoom = 120 }, room.View);
    }

    [Fact]
    public void RoomView_IgnoresZoomAndPositionWhileAutoFraming()
    {
        using var cropper = new FrameCropper { Zoom = 200, PanX = 50, AutoFrame = true };

        Assert.Equal(new RoomView(0, false, true, 100, 0, 0), RoomView.Of(0, false, cropper));
    }

    [Theory]
    [InlineData("image", false, RoomState.Missing, TeleportAvailability.LoadingModel)]
    [InlineData("image", true, RoomState.Missing, TeleportAvailability.Ready)]
    [InlineData("image", true, RoomState.Stale, TeleportAvailability.Ready)]
    [InlineData("none", true, RoomState.Missing, TeleportAvailability.NeedsRoom)]
    [InlineData("none", false, RoomState.Missing, TeleportAvailability.NeedsRoom)]
    [InlineData("none", true, RoomState.Stale, TeleportAvailability.RoomChanged)]
    [InlineData("none", false, RoomState.Valid, TeleportAvailability.LoadingModel)]
    [InlineData("none", true, RoomState.Valid, TeleportAvailability.Ready)]
    [InlineData("blur", true, RoomState.Missing, TeleportAvailability.NeedsRoom)]
    [InlineData("blur", true, RoomState.Stale, TeleportAvailability.RoomChanged)]
    [InlineData("blur", true, RoomState.Valid, TeleportAvailability.Ready)]
    public void Teleport_NeedsTheModelAndAnImageVideoOrValidRoom(
        string background, bool modelRunning, RoomState room, TeleportAvailability expected)
    {
        var selected = background switch
        {
            "image" => new BackgroundItem { Name = "Beach", FilePath = "beach.jpg" },
            "blur" => BackgroundItem.Blur,
            _ => BackgroundItem.None,
        };

        Assert.Equal(expected, BackgroundsViewModel.Availability(selected, modelRunning, room));
    }

    private async Task<byte[]> SubmitAsync()
    {
        var done = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnFrame(byte[] frame) => done.TrySetResult(frame.ToArray());
        _pipeline.FrameReady += OnFrame;
        try
        {
            // A frame still finishing makes the pipeline drop new ones, so keep offering until one goes through.
            var timeout = Task.Delay(TimeSpan.FromSeconds(5));
            while (!done.Task.IsCompleted && !timeout.IsCompleted)
            {
                _pipeline.SubmitBgr(_camera, Width, Height);
                await Task.WhenAny(done.Task, Task.Delay(20));
            }

            return await done.Task.WaitAsync(TimeSpan.Zero);
        }
        finally
        {
            _pipeline.FrameReady -= OnFrame;
        }
    }
}
