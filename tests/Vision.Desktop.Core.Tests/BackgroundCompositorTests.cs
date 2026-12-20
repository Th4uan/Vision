using System.Diagnostics;
using System.Runtime.InteropServices;

using OpenCvSharp;

using Vision.Desktop.Core.Backgrounds;
using Vision.Desktop.Core.Effects.Teleport;
using Vision.Desktop.Core.Segmentation;
using Vision.Desktop.Core.Video;

namespace Vision.Desktop.Core.Tests;

public sealed class BackgroundCompositorTests : IDisposable
{
    private static readonly string Model = Path.Combine(AppContext.BaseDirectory, "Assets", "Models", "rvm_mobilenetv3_fp32.onnx");

    private readonly BackgroundCompositor _compositor = new(new BackgroundMatter(Model, useGpu: false));
    private readonly TeleportEffect _teleport = new(TeleportStyleCatalog.CreateAll());
    private readonly byte[] _room;
    private readonly byte[] _camera;

    public BackgroundCompositorTests()
    {
        _teleport.Style = _teleport.Styles.First(s => s.Id == "blink");
        _room = RoomFrame();
        _camera = CameraFrame(_room);
    }

    public void Dispose()
    {
        _compositor.Dispose();
        _teleport.Dispose();
    }

    [Fact]
    public void NoBackground_Idle_PassesTheFrameThroughWithoutMatting()
    {
        for (int i = 0; i < 5; i++)
            Assert.Equal(_camera, Apply(_room));

        Assert.Equal(0, _compositor.MattingMs);
    }

    [Fact]
    public void NoBackground_AfterTeleporting_StopsMattingAgain()
    {
        RunUntil(TeleportEffect.State.Gone);
        _teleport.Toggle();
        RunUntil(TeleportEffect.State.Visible);
        double mattingMs = _compositor.MattingMs;
        Assert.True(mattingMs > 0);

        for (int i = 0; i < 5; i++)
            Assert.Equal(_camera, Apply(_room));

        Assert.Equal(mattingMs, _compositor.MattingMs);
    }

    [Fact]
    public void NoBackground_WhileVanishing_BlendsThePersonIntoTheRoom()
    {
        _teleport.Toggle();
        var vanishing = Apply(_room);

        Assert.Equal(TeleportEffect.State.Vanishing, _teleport.Current);
        Assert.True(_compositor.MattingMs > 0);
        Assert.NotEqual(_camera, vanishing);
        Assert.NotEqual(_room, vanishing);
    }

    [Fact]
    public void NoBackground_Hidden_ShowsTheRoom()
    {
        RunUntil(TeleportEffect.State.Gone);

        Assert.Equal(_room, Apply(_room));
    }

    [Fact]
    public void NoBackground_WithoutRoom_CancelsTheTeleport()
    {
        _teleport.Toggle();

        Assert.Equal(_camera, Apply(room: null));
        Assert.Equal(TeleportEffect.State.Visible, _teleport.Current);
        Assert.Equal(0, _compositor.MattingMs);
    }

    [Fact]
    public void Blur_Idle_StillMattesEveryFrame()
    {
        _compositor.BlurStrength = 60;

        var blurred = Apply(_room);

        Assert.NotEqual(_camera, blurred);
        Assert.True(_compositor.MattingMs > 0);
    }

    [Fact]
    public void Blur_Hidden_ShowsTheBlurredRoom()
    {
        _compositor.BlurStrength = 60;
        RunUntil(TeleportEffect.State.Gone);

        Assert.Equal(Blurred(_room, 60), Apply(_room));
    }

    [Fact]
    public void NoBackground_StyleThatWarpsTheBackground_WarpsTheRoomAndLeavesItIntact()
    {
        var room = _room.ToArray();
        _teleport.Style = _teleport.Styles.First(s => s.WarpsBackground);
        _teleport.Toggle();

        var clock = Stopwatch.StartNew();
        while (_teleport.Current == TeleportEffect.State.Vanishing)
        {
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(20), "Teleport did not finish vanishing.");
            Assert.NotEqual(_camera, Apply(room));
        }

        Assert.Equal(_room, room);
    }

    [Fact]
    public void SolidColor_Hidden_ShowsTheColorNotTheRoom()
    {
        using var color = new SolidColorBackground(KeyColor.Default);
        _compositor.ReplaceBackground(new SolidColorBackground(KeyColor.Default));
        RunUntil(TeleportEffect.State.Gone);

        Assert.Equal(color.CurrentFrame, Apply(_room));
    }

    [Fact]
    public void AfterPassingFramesThrough_MattesAfresh()
    {
        _compositor.EdgeSmoothing = 100;
        _compositor.BlurStrength = 60;
        var first = Apply(_room);

        _compositor.BlurStrength = 0;
        for (int i = 0; i < 5; i++)
            Assert.Equal(_camera, Apply(_room));
        _compositor.BlurStrength = 60;

        Assert.Equal(first, Apply(_room));
    }

    private void RunUntil(TeleportEffect.State state)
    {
        if (_teleport.Current == TeleportEffect.State.Visible)
            _teleport.Toggle();

        var clock = Stopwatch.StartNew();
        while (_teleport.Current != state)
        {
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10), $"Teleport did not reach {state}.");
            Apply(_room);
        }
    }

    private byte[] Apply(byte[]? room)
    {
        var frame = _camera.ToArray();
        _compositor.Apply(frame, _teleport, () => room);
        return frame;
    }

    /// <summary>The blur Blur mode applies behind the person.</summary>
    private static byte[] Blurred(byte[] frame, int strength)
    {
        using var source = Mat.FromPixelData(OutputFormat.Height, OutputFormat.Width, MatType.CV_8UC3, frame);
        using var small = new Mat();
        using var blurred = new Mat();
        Cv2.Resize(source, small, new Size(OutputFormat.Width / 4, OutputFormat.Height / 4), 0, 0, InterpolationFlags.Area);
        Cv2.GaussianBlur(small, small, new Size(0, 0), 1 + strength * 0.12);
        Cv2.Resize(small, blurred, new Size(OutputFormat.Width, OutputFormat.Height), 0, 0, InterpolationFlags.Linear);
        return Bytes(blurred);
    }

    /// <summary>A textured empty room.</summary>
    private static byte[] RoomFrame()
    {
        using var image = new Mat(OutputFormat.Height, OutputFormat.Width, MatType.CV_8UC3);
        Cv2.Randu(image, Scalar.All(60), Scalar.All(200));
        Cv2.GaussianBlur(image, image, new Size(0, 0), 3);
        return Bytes(image);
    }

    /// <summary>The room with a person-like silhouette in front of it.</summary>
    private static byte[] CameraFrame(byte[] room)
    {
        var frame = room.ToArray();
        using var image = Mat.FromPixelData(OutputFormat.Height, OutputFormat.Width, MatType.CV_8UC3, frame);
        Cv2.Ellipse(image, new Point(640, 260), new Size(90, 115), 0, 0, 360, new Scalar(90, 140, 210), -1);
        Cv2.Rectangle(image, new Rect(480, 360, 320, 360), new Scalar(70, 50, 40), -1);
        return frame;
    }

    private static byte[] Bytes(Mat image)
    {
        var bytes = new byte[OutputFormat.BufferSize];
        Marshal.Copy(image.Data, bytes, 0, bytes.Length);
        return bytes;
    }
}
