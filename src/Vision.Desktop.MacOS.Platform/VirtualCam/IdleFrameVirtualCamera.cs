using System.Diagnostics;

using Vision.Desktop.Core.Video;
using Vision.Desktop.Core.VirtualCam;

namespace Vision.Desktop.MacOS.Platform.VirtualCam;

/// <summary>
/// Keeps the virtual camera's consumers fed while Vision has nothing new to show (no source selected, a phone
/// reconnecting): once <see cref="Send"/> has not been called for <see cref="IdleThreshold"/>, the last frame (black
/// before the first one) is repeated every <see cref="RepeatInterval"/> until real frames resume. Without this, the
/// camera extension falls back to its own placeholder and some apps treat the stalled camera as disconnected.
/// </summary>
public sealed class IdleFrameVirtualCamera : IVirtualCamera
{
    public static readonly TimeSpan IdleThreshold = TimeSpan.FromMilliseconds(500);

    /// <summary>5 fps: enough to keep consumers alive at a fraction of the real frame rate's cost.</summary>
    public static readonly TimeSpan RepeatInterval = TimeSpan.FromMilliseconds(200);

    private readonly Lock _sync = new();
    private readonly IVirtualCamera _inner;
    private readonly TimeProvider _time;
    private readonly ITimer _timer;
    private byte[] _lastFrame = new byte[OutputFormat.BufferSize];
    private long _lastSendTimestamp;
    private bool _repeatFailed;
    private bool _disposed;

    public IdleFrameVirtualCamera(IVirtualCamera inner) : this(inner, TimeProvider.System)
    {
    }

    /// <param name="inner">The camera to feed; disposed with this one.</param>
    /// <param name="time">Clock and timer source; tests pass a manually advanced one.</param>
    public IdleFrameVirtualCamera(IVirtualCamera inner, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(inner);
        ArgumentNullException.ThrowIfNull(time);

        _inner = inner;
        _time = time;
        _lastSendTimestamp = time.GetTimestamp();
        _timer = time.CreateTimer(_ => RepeatIfIdle(), null, RepeatInterval, RepeatInterval);
    }

    public bool IsInUse => _inner.IsInUse;

    /// <summary>Forwards <paramref name="frame"/> and keeps a copy to repeat: the caller reuses its buffer.</summary>
    public void Send(byte[] frame)
    {
        ArgumentNullException.ThrowIfNull(frame);

        lock (_sync)
        {
            if (_disposed) return;

            _inner.Send(frame);

            if (_lastFrame.Length != frame.Length)
                _lastFrame = new byte[frame.Length];
            frame.CopyTo(_lastFrame, 0);
            _lastSendTimestamp = _time.GetTimestamp();
            _repeatFailed = false;
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed) return;
            _disposed = true;

            // Timer.Dispose doesn't wait for a running callback; one that is waiting for the lock sees _disposed.
            _timer.Dispose();
            _inner.Dispose();
        }
    }

    private void RepeatIfIdle()
    {
        lock (_sync)
        {
            if (_disposed || _repeatFailed || _time.GetElapsedTime(_lastSendTimestamp) < IdleThreshold)
                return;

            try
            {
                _inner.Send(_lastFrame);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // Runs on a timer thread, so the error must not escape. The next real frame reports it to the
                // pipeline; until then stop repeating instead of failing five times a second.
                _repeatFailed = true;
                Trace.TraceWarning($"Virtual camera idle frame failed: {ex.Message}");
            }
        }
    }
}
