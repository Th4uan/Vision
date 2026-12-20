using System.Diagnostics;

using OpenCvSharp;

using Vision.Desktop.Core.Backgrounds;
using Vision.Desktop.Core.Effects.Teleport;
using Vision.Desktop.Core.Rooms;
using Vision.Desktop.Core.Segmentation;
using Vision.Desktop.Core.Video;
using Vision.Desktop.Core.ViewModels;

namespace Vision.Desktop.Core.Tests;

public sealed class FramePipelineRoomTests : IDisposable
{
    private const int Width = 640;
    private const int Height = 480;

    /// <summary>A 640x480 camera picture fitted into the 1280x720 output.</summary>
    private static readonly RoomView CameraView = new(0, Mirror: false, PictureWidth: 960, PictureHeight: 720);

    private readonly FramePipeline _pipeline = new();
    private readonly byte[] _camera = new byte[Width * Height * 3];

    public FramePipelineRoomTests() => new Random(5).NextBytes(_camera);

    public void Dispose() => _pipeline.Dispose();

    [Fact]
    public void WithoutRoom_IsMissing() =>
        Assert.Equal(RoomState.Missing, _pipeline.RoomState);

    [Fact]
    public async Task RoomOfTheSameView_IsValid()
    {
        _pipeline.SetRoom(new RoomSnapshot(new byte[OutputFormat.BufferSize], CameraView));
        await SubmitAsync(_camera, Width, Height);

        Assert.Equal(RoomState.Valid, _pipeline.RoomState);
    }

    [Fact]
    public async Task RoomTakenInAnotherView_IsStaleUntilTheViewIsBack()
    {
        int changes = 0;
        _pipeline.RoomStateChanged += () => Interlocked.Increment(ref changes);
        _pipeline.SetRoom(new RoomSnapshot(new byte[OutputFormat.BufferSize], CameraView));
        await SubmitAsync(_camera, Width, Height);

        _pipeline.ToggleMirror();
        await SubmitAsync(_camera, Width, Height);
        Assert.Equal(RoomState.Stale, _pipeline.RoomState);

        _pipeline.ToggleMirror();
        _pipeline.Cropper.Zoom = 150;
        _pipeline.Adjuster.Brightness = 40;
        await SubmitAsync(_camera, Width, Height);
        Assert.Equal(RoomState.Valid, _pipeline.RoomState);

        await SubmitAsync(new byte[1280 * 720 * 3], 1280, 720);
        Assert.Equal(RoomState.Stale, _pipeline.RoomState);

        _pipeline.SetRoom(null);
        Assert.Equal(RoomState.Missing, _pipeline.RoomState);
        Assert.Equal(5, changes);
    }

    [Fact]
    public async Task CapturesTheNextFramePlacedInTheOutputBeforeFramingWithItsView()
    {
        _pipeline.RotateClockwise();
        _pipeline.Cropper.Zoom = 120;
        var capture = _pipeline.CaptureRoomAsync();

        var output = await SubmitAsync(_camera, Width, Height);
        var room = await capture.WaitAsync(TimeSpan.FromSeconds(5));

        var placed = new byte[OutputFormat.BufferSize];
        using var composer = new FrameComposer();
        using (var camera = Mat.FromPixelData(Height, Width, MatType.CV_8UC3, _camera))
            Assert.True(composer.Compose(camera, 90, false, placed));
        Assert.Equal(placed, room.Frame);
        Assert.NotEqual(output, room.Frame);
        Assert.Equal(new RoomView(90, false, 540, 720), room.View);
    }

    [Fact]
    public async Task WhileGone_ShowsTheRoomFramedAndAdjustedLikeTheFrames()
    {
        string model = Path.Combine(AppContext.BaseDirectory, "Assets", "Models", "rvm_mobilenetv3_fp32.onnx");
        using var compositor = new BackgroundCompositor(new BackgroundMatter(model, useGpu: false));
        _pipeline.SetBackgroundCompositor(compositor);
        _pipeline.Teleport.Style = _pipeline.Teleport.Styles.First(s => s.Id == "blink");
        _pipeline.Cropper.Zoom = 150;
        _pipeline.Adjuster.Brightness = 30;

        var room = new byte[OutputFormat.BufferSize];
        new Random(7).NextBytes(room);
        _pipeline.SetRoom(new RoomSnapshot(room, CameraView));

        // Let the framing settle on the zoom, as it does in a few seconds of video.
        for (int i = 0; i < 120; i++)
            await SubmitAsync(_camera, Width, Height);
        Assert.Equal(0, compositor.MattingMs);

        _pipeline.Teleport.Toggle();
        var clock = Stopwatch.StartNew();
        byte[] output;
        do
        {
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(20), "Teleport did not reach Gone.");
            output = await SubmitAsync(_camera, Width, Height);
        }
        while (_pipeline.Teleport.Current != TeleportEffect.State.Gone);
        output = await SubmitAsync(_camera, Width, Height);

        Assert.Equal(FramedAndAdjusted(room, zoom: 150, brightness: 30), output);
    }

    [Theory]
    [InlineData("image", false, RoomState.Missing, TeleportAvailability.LoadingModel)]
    [InlineData("image", true, RoomState.Missing, TeleportAvailability.Ready)]
    [InlineData("image", true, RoomState.Stale, TeleportAvailability.Ready)]
    [InlineData("color", false, RoomState.Missing, TeleportAvailability.LoadingModel)]
    [InlineData("color", true, RoomState.Missing, TeleportAvailability.Ready)]
    [InlineData("none", true, RoomState.Missing, TeleportAvailability.NeedsRoom)]
    [InlineData("none", false, RoomState.Missing, TeleportAvailability.NeedsRoom)]
    [InlineData("none", true, RoomState.Stale, TeleportAvailability.RoomChanged)]
    [InlineData("none", false, RoomState.Valid, TeleportAvailability.LoadingModel)]
    [InlineData("none", true, RoomState.Valid, TeleportAvailability.Ready)]
    [InlineData("blur", true, RoomState.Missing, TeleportAvailability.NeedsRoom)]
    [InlineData("blur", true, RoomState.Stale, TeleportAvailability.RoomChanged)]
    [InlineData("blur", true, RoomState.Valid, TeleportAvailability.Ready)]
    public void Teleport_NeedsTheModelAndAnImageVideoColorOrValidRoom(
        string background, bool modelRunning, RoomState room, TeleportAvailability expected)
    {
        var selected = background switch
        {
            "image" => new BackgroundItem { Name = "Beach", FilePath = "beach.jpg" },
            "color" => BackgroundItem.Color,
            "blur" => BackgroundItem.Blur,
            _ => BackgroundItem.None,
        };

        Assert.Equal(expected, BackgroundsViewModel.Availability(selected, modelRunning, room));
    }

    /// <summary>The frame as the pipeline frames and adjusts it once the framing has settled.</summary>
    private static byte[] FramedAndAdjusted(byte[] frame, int zoom, int brightness)
    {
        var result = frame.ToArray();
        using var cropper = new FrameCropper { Zoom = zoom };
        using var adjuster = new ImageAdjuster { Brightness = brightness };
        using var scratch = new Mat(OutputFormat.Height, OutputFormat.Width, MatType.CV_8UC3);
        for (int i = 0; i < 200; i++)
            cropper.Apply(scratch);

        using var image = Mat.FromPixelData(OutputFormat.Height, OutputFormat.Width, MatType.CV_8UC3, result);
        cropper.Apply(image);
        adjuster.Apply(image);
        return result;
    }

    private async Task<byte[]> SubmitAsync(byte[] camera, int width, int height)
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
                _pipeline.SubmitBgr(camera, width, height);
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
