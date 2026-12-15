using System.Diagnostics;
using OpenCvSharp;
using Vision.Desktop.Core.Video;
using Vision.Desktop.MacOS.Platform.VirtualCam;
using Xunit.Abstractions;

namespace Vision.Desktop.MacOS.Platform.Tests.VirtualCam;

/// <summary>
/// End-to-end check: frames pushed into the OBS sink come back out of "OBS Virtual Camera" when read as an
/// ordinary AVFoundation consumer. Opt-in (VISION_VIRTUALCAM_READBACK=1) because reading a camera needs the
/// macOS Camera permission for the terminal that runs the tests.
/// </summary>
[Collection(ObsVirtualCameraCollection.Name)]
public sealed class ObsVirtualCameraReadbackTests(ITestOutputHelper output)
{
    private const string OptInVariable = "VISION_VIRTUALCAM_READBACK";
    private const int Tolerance = 6;

    private static readonly (string Name, Vec3b Bgr)[] Quadrants =
    [
        ("top-left", new Vec3b(200, 30, 30)),
        ("top-right", new Vec3b(30, 200, 30)),
        ("bottom-left", new Vec3b(30, 30, 200)),
        ("bottom-right", new Vec3b(220, 220, 40)),
    ];

    [ObsVirtualCameraFact]
    public void PushedQuadrantsAreReadBackByAConsumer()
    {
        if (Environment.GetEnvironmentVariable(OptInVariable) != "1")
        {
            output.WriteLine($"Skipped: set {OptInVariable}=1 to read the virtual camera back (needs Camera permission).");
            return;
        }

        byte[] frame = CreateQuadrantFrame();
        using var camera = new CmioSinkVirtualCamera(KnownVirtualCameras.Obs);
        using var stop = new CancellationTokenSource();
        var pusher = Task.Run(() =>
        {
            while (!stop.IsCancellationRequested)
            {
                camera.Send(frame);
                Thread.Sleep(TimeSpan.FromSeconds(1 / OutputFormat.FrameRate));
            }
        });

        try
        {
            int index = AvFoundationIndexOf(KnownVirtualCameras.Obs);
            using var capture = new VideoCapture(index, VideoCaptureAPIs.AVFOUNDATION);
            Assert.True(capture.IsOpened(), $"AVFoundation device #{index} did not open (Camera permission granted?).");

            using var image = ReadUntilMatch(capture, TimeSpan.FromSeconds(5));
            output.WriteLine($"Read back {image.Cols}x{image.Rows} from AVFoundation device #{index}.");
            Assert.Equal(OutputFormat.Width, image.Cols);
            Assert.Equal(OutputFormat.Height, image.Rows);

            foreach (var (name, expected, actual) in SampleQuadrants(image))
                output.WriteLine($"{name}: pushed BGR=({expected.Item0},{expected.Item1},{expected.Item2}) read BGR=({actual.Item0},{actual.Item1},{actual.Item2})");
            Assert.All(SampleQuadrants(image), sample => Assert.True(Close(sample.Expected, sample.Actual), sample.Name));
            output.WriteLine($"Frames dropped by the sink: {camera.DroppedFrames}");
        }
        finally
        {
            stop.Cancel();
            pusher.Wait();
        }
    }

    private static Mat ReadUntilMatch(VideoCapture capture, TimeSpan timeout)
    {
        // The extension shows its placeholder until the first sink frame reaches the consumer.
        var image = new Mat();
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed < timeout)
        {
            if (capture.Read(image) && !image.Empty() && SampleQuadrants(image).All(s => Close(s.Expected, s.Actual)))
                break;
        }
        return image;
    }

    private static IEnumerable<(string Name, Vec3b Expected, Vec3b Actual)> SampleQuadrants(Mat image)
    {
        for (int i = 0; i < Quadrants.Length; i++)
        {
            int x = image.Cols / 4 + (i % 2) * image.Cols / 2;
            int y = image.Rows / 4 + (i / 2) * image.Rows / 2;
            yield return (Quadrants[i].Name, Quadrants[i].Bgr, image.At<Vec3b>(y, x));
        }
    }

    private static byte[] CreateQuadrantFrame()
    {
        byte[] frame = new byte[OutputFormat.BufferSize];
        for (int y = 0; y < OutputFormat.Height; y++)
        {
            for (int x = 0; x < OutputFormat.Width; x++)
            {
                var color = Quadrants[(y >= OutputFormat.Height / 2 ? 2 : 0) + (x >= OutputFormat.Width / 2 ? 1 : 0)].Bgr;
                int offset = y * OutputFormat.Stride + x * 3;
                frame[offset] = color.Item0;
                frame[offset + 1] = color.Item1;
                frame[offset + 2] = color.Item2;
            }
        }
        return frame;
    }

    /// <summary>OpenCV numbers AVFoundation devices in uniqueID order; a CMIO device UID is its AVFoundation uniqueID.</summary>
    private static int AvFoundationIndexOf(VirtualCameraTarget target) =>
        CmioDeviceLocator.EnumerateDevices()
            .Where(device => CmioDeviceLocator.EnumerateStreams(device.Id).Any(stream => stream.Direction != 0))
            .Count(device => string.CompareOrdinal(device.Uid, target.DeviceUid) < 0);

    private static bool Close(Vec3b expected, Vec3b actual) =>
        Math.Abs(expected.Item0 - actual.Item0) <= Tolerance
        && Math.Abs(expected.Item1 - actual.Item1) <= Tolerance
        && Math.Abs(expected.Item2 - actual.Item2) <= Tolerance;
}
