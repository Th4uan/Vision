using Vision.Desktop.Core.Video;
using Vision.Desktop.Core.VirtualCam;
using Vision.Desktop.MacOS.Platform.Interop;

namespace Vision.Desktop.MacOS.Platform.VirtualCam;

/// <summary>
/// Pushes Vision's BGR24 output into the sink stream of a CoreMediaIO camera extension (Vision's own or the
/// OBS Virtual Camera), which republishes the frames on its source stream to every camera consumer.
/// </summary>
public sealed class CmioSinkVirtualCamera : IVirtualCamera
{
    private readonly Lock _sync = new();
    private readonly CmioSinkStream _stream;
    private readonly BgraSampleBufferFactory _sampleBuffers;
    private long _droppedFrames;
    private bool _disposed;

    /// <param name="target">
    /// The camera to feed; null opens the first of <see cref="KnownVirtualCameras.Preference"/> that is installed.
    /// </param>
    public CmioSinkVirtualCamera(
        VirtualCameraTarget? target = null,
        int width = OutputFormat.Width,
        int height = OutputFormat.Height)
    {
        if (width <= 0 || height <= 0)
            throw new ArgumentException("Virtual camera dimensions must be positive.");

        (Target, var endpoint) = CmioDeviceLocator.Locate(target is null ? KnownVirtualCameras.Preference : [target]);
        _sampleBuffers = new BgraSampleBufferFactory(width, height);
        try
        {
            _stream = new CmioSinkStream(endpoint, Target.Name);
        }
        catch
        {
            _sampleBuffers.Dispose();
            throw;
        }
    }

    public VirtualCameraTarget Target { get; }

    /// <summary>Frames skipped because the extension had not yet consumed the previous ones.</summary>
    public long DroppedFrames => Interlocked.Read(ref _droppedFrames);

    /// <summary>
    /// Always false: CoreMediaIO offers no way to tell consumers apart from this sink client. Starting the sink
    /// stream already sets <c>kCMIODevicePropertyDeviceIsRunningSomewhere</c> (in every scope), and the OBS
    /// extension drains the sink queue whether or not an app is watching, so neither signal reflects real usage.
    /// </summary>
    public bool IsInUse => false;

    public void Send(byte[] frame)
    {
        ArgumentNullException.ThrowIfNull(frame);

        lock (_sync)
        {
            if (_disposed) return;

            var presentationTime = CoreMedia.CMClockGetTime(CoreMedia.CMClockGetHostTimeClock());
            nint sampleBuffer = _sampleBuffers.Create(frame, presentationTime);
            bool queued = false;
            try
            {
                queued = _stream.TryEnqueue(sampleBuffer);
            }
            finally
            {
                if (!queued) CoreFoundation.CFRelease(sampleBuffer);
            }

            if (!queued) Interlocked.Increment(ref _droppedFrames);
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed) return;
            _disposed = true;
            _stream.Dispose();
            _sampleBuffers.Dispose();
        }
    }
}
