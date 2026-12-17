using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

using OpenCvSharp;

using Vision.Desktop.Core.Backgrounds;
using Vision.Desktop.Core.Effects.Teleport;
using Vision.Desktop.Core.Networking;
using Vision.Desktop.Core.Rooms;
using Vision.Desktop.Core.Segmentation;
using Vision.Desktop.Core.Video;
using Vision.Protocol.Frames;

namespace Vision.Desktop.Core.Diagnostics;

/// <param name="IdleFrame">A frame composed before the teleport starts.</param>
/// <param name="Frame">A frame halfway through vanishing (or the hidden frame if none was captured).</param>
/// <param name="HiddenFrame">A frame composed while the person is gone.</param>
/// <param name="BackgroundFrame">What is shown where the person was: the background image, or the empty room.</param>
/// <param name="MattedWhileIdle">Whether the matting model ran before the teleport started.</param>
public sealed record HeadlessVerificationResult(
    byte[] IdleFrame,
    byte[] Frame,
    byte[] HiddenFrame,
    byte[] BackgroundFrame,
    bool MattedWhileIdle,
    string Provider,
    string TeleportStyleId,
    int FramesSent);

public static class HeadlessPipelineVerifier
{
    private const int IdleFrames = 5;

    /// <param name="backgroundPath">The background image, or <c>null</c> for No background.</param>
    /// <param name="roomPath">
    /// An image of the empty room, fitted to the output like a background; teleport shows it where the person was
    /// when there is no background image.
    /// </param>
    public static async Task<HeadlessVerificationResult> RunAsync(
        byte[] jpeg,
        string modelPath,
        string? backgroundPath,
        string teleportStyleId = "blink",
        bool useGpu = false,
        string? roomPath = null,
        CancellationToken ct = default)
    {
        if (jpeg.Length == 0)
            throw new ArgumentException("JPEG input is empty.", nameof(jpeg));
        if (!File.Exists(modelPath))
            throw new FileNotFoundException("Matting model not found.", modelPath);
        if (backgroundPath is not null && !File.Exists(backgroundPath))
            throw new FileNotFoundException("Background image not found.", backgroundPath);
        if (backgroundPath is null && roomPath is null)
            throw new ArgumentException("Without a background image, teleport needs an empty room image.", nameof(roomPath));
        if (roomPath is not null && !File.Exists(roomPath))
            throw new FileNotFoundException("Empty room image not found.", roomPath);

        int port;
        using (var probe = new TcpListener(IPAddress.Loopback, 0))
        {
            probe.Start();
            port = ((IPEndPoint)probe.LocalEndpoint).Port;
        }

        using var receiver = new FrameReceiver(port);
        using var pipeline = new FramePipeline();
        var matter = new BackgroundMatter(modelPath, useGpu);
        var compositor = new BackgroundCompositor(matter);
        if (roomPath is not null)
        {
            var room = new StaticBackground(roomPath).CurrentFrame!;
            pipeline.SetRoom(new RoomSnapshot(room, RoomView.Of(0, false, pipeline.Cropper)));
        }

        byte[] backgroundFrame;
        if (backgroundPath is null)
        {
            backgroundFrame = pipeline.Room!.Frame;
        }
        else
        {
            var background = new StaticBackground(backgroundPath);
            backgroundFrame = background.CurrentFrame?.ToArray()
                ?? throw new InvalidOperationException("Background did not produce a frame.");
            compositor.ReplaceBackground(background);
        }
        pipeline.SetBackgroundCompositor(compositor);

        var style = pipeline.Teleport.Styles.FirstOrDefault(s =>
            string.Equals(s.Id, teleportStyleId, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"Unknown teleport style: {teleportStyleId}", nameof(teleportStyleId));
        pipeline.Teleport.Style = style;

        var hiddenTcs = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        byte[]? idleFrame = null;
        byte[]? effectFrame = null;
        bool mattedWhileIdle = false;
        int idleCount = 0;
        string? stageFailure = null;
        var captureLock = new Lock();
        var toggleClock = new Stopwatch();

        int framesSent = 0;

        try
        {
            pipeline.StageFailed += message => stageFailure ??= message;
            receiver.FrameReceived += (payload, rotation) => pipeline.Submit(payload, rotation);
            pipeline.FrameReady += frame =>
            {
                lock (captureLock)
                {
                    if (idleFrame is null)
                    {
                        if (++idleCount < IdleFrames) return;
                        idleFrame = frame.ToArray();
                        mattedWhileIdle = compositor.MattingMs > 0;
                        pipeline.Teleport.Toggle();
                        toggleClock.Start();
                        return;
                    }

                    var state = pipeline.Teleport.Current;
                    if (state == TeleportEffect.State.Vanishing && effectFrame is null &&
                        toggleClock.Elapsed.TotalSeconds >= style.DurationSeconds / 2)
                        effectFrame = frame.ToArray();
                    if (state == TeleportEffect.State.Gone && !hiddenTcs.Task.IsCompleted)
                        hiddenTcs.TrySetResult(frame.ToArray());
                }
            };

            receiver.Start();

            using var client = new TcpClient();
            await client.ConnectAsync(IPAddress.Loopback, receiver.Port, ct);
            await using var stream = client.GetStream();

            uint number = 0;
            var timeout = TimeSpan.FromSeconds(Math.Max(15, style.DurationSeconds * 6));
            var clock = Stopwatch.StartNew();
            while (!hiddenTcs.Task.IsCompleted && clock.Elapsed < timeout)
            {
                await FrameWriter.WriteFrameAsync(stream, number++, jpeg, 0, ct);
                framesSent++;
                await Task.Delay(50, ct);
            }

            if (!hiddenTcs.Task.IsCompleted && stageFailure is not null)
                throw new InvalidOperationException(stageFailure);

            if (!hiddenTcs.Task.IsCompleted)
                throw new TimeoutException($"Teleport style '{style.Id}' did not reach the hidden state.");

            var hiddenFrame = await hiddenTcs.Task.WaitAsync(ct);
            string provider = compositor.Provider;

            byte[] frame = effectFrame ?? hiddenFrame;
            if (frame.Length != OutputFormat.BufferSize)
                throw new InvalidDataException($"Expected {OutputFormat.BufferSize} bytes, got {frame.Length}.");
            if (hiddenFrame.Length != OutputFormat.BufferSize)
                throw new InvalidDataException($"Expected {OutputFormat.BufferSize} bytes, got {hiddenFrame.Length}.");

            return new HeadlessVerificationResult(
                idleFrame!, frame, hiddenFrame, backgroundFrame, mattedWhileIdle, provider, style.Id, framesSent);
        }
        finally
        {
            pipeline.SetBackgroundCompositor(null);
            compositor.Dispose();
        }
    }

    public static void SavePng(byte[] bgrFrame, string path)
    {
        if (bgrFrame.Length != OutputFormat.BufferSize)
            throw new ArgumentException($"Expected {OutputFormat.BufferSize} bytes.", nameof(bgrFrame));

        using var mat = Mat.FromPixelData(OutputFormat.Height, OutputFormat.Width, MatType.CV_8UC3, bgrFrame);
        var directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);
        if (!Cv2.ImWrite(path, mat))
            throw new IOException($"Couldn't write PNG: {path}");
    }
}
