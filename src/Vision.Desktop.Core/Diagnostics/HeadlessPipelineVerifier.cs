using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

using OpenCvSharp;

using Vision.Desktop.Core.Backgrounds;
using Vision.Desktop.Core.Effects.Teleport;
using Vision.Desktop.Core.Networking;
using Vision.Desktop.Core.Segmentation;
using Vision.Desktop.Core.Video;
using Vision.Protocol.Session;

namespace Vision.Desktop.Core.Diagnostics;

public sealed record HeadlessVerificationResult(
    byte[] Frame,
    byte[] HiddenFrame,
    byte[] BackgroundFrame,
    string Provider,
    string TeleportStyleId,
    int FramesSent);

public static class HeadlessPipelineVerifier
{
    public static async Task<HeadlessVerificationResult> RunAsync(
        byte[] jpeg,
        string modelPath,
        string backgroundPath,
        string teleportStyleId = "blink",
        bool useGpu = false,
        CancellationToken ct = default)
    {
        if (jpeg.Length == 0)
            throw new ArgumentException("JPEG input is empty.", nameof(jpeg));
        if (!File.Exists(modelPath))
            throw new FileNotFoundException("Matting model not found.", modelPath);
        if (!File.Exists(backgroundPath))
            throw new FileNotFoundException("Background image not found.", backgroundPath);

        int port;
        using (var probe = new TcpListener(IPAddress.Loopback, 0))
        {
            probe.Start();
            port = ((IPEndPoint)probe.LocalEndpoint).Port;
        }

        using var receiver = new FrameReceiver([port], new ServerIdentity("headless", "headless"), new LocalOnlyAuthenticator());
        using var pipeline = new FramePipeline();
        var matter = new BackgroundMatter(modelPath, useGpu);
        var compositor = new BackgroundCompositor(matter);
        var background = new StaticBackground(backgroundPath);
        var backgroundFrame = background.CurrentFrame?.ToArray()
            ?? throw new InvalidOperationException("Background did not produce a frame.");
        compositor.ReplaceBackground(background);
        pipeline.SetBackgroundCompositor(compositor);

        var style = pipeline.Teleport.Styles.FirstOrDefault(s =>
            string.Equals(s.Id, teleportStyleId, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"Unknown teleport style: {teleportStyleId}", nameof(teleportStyleId));
        pipeline.Teleport.Style = style;

        var hiddenTcs = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        byte[]? effectFrame = null;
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
                    var state = pipeline.Teleport.Current;
                    if (state == TeleportEffect.State.Vanishing && effectFrame is null && toggleClock.ElapsedMilliseconds >= 80)
                        effectFrame = frame.ToArray();
                    if (state == TeleportEffect.State.Gone && !hiddenTcs.Task.IsCompleted)
                        hiddenTcs.TrySetResult(frame.ToArray());
                }
            };

            pipeline.Teleport.Toggle();
            toggleClock.Start();
            receiver.Start();

            using var client = new TcpClient();
            await client.ConnectAsync(IPAddress.Loopback, port, ct);
            await using var stream = client.GetStream();
            using var session = await Handshake.ConnectAsync(
                stream, new ClientCredentials(HandshakeMode.Usb, "headless", "headless", _ => PairingSecrets.ForUsb()), ct);

            uint number = 0;
            var timeout = TimeSpan.FromSeconds(Math.Max(4, style.DurationSeconds * 6));
            var clock = Stopwatch.StartNew();
            while (!hiddenTcs.Task.IsCompleted && clock.Elapsed < timeout)
            {
                await session.Channel.SendAsync(MessageType.Frame, Messages.EncodeFrame(number++, 0, jpeg), ct);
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

            return new HeadlessVerificationResult(frame, hiddenFrame, backgroundFrame, provider, style.Id, framesSent);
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
