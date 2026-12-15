using Vision.Desktop.Core.Video;
using Vision.Desktop.Core.VirtualCam;
using Vision.Desktop.MacOS.Platform.VirtualCam;

namespace Vision.Desktop.MacOS.Platform.Tests.VirtualCam;

public sealed class IdleFrameVirtualCameraTests
{
    private readonly ManualTimeProvider _time = new();
    private readonly RecordingCamera _inner = new();

    [MacFact]
    public void Send_ForwardsFramesImmediately()
    {
        using var camera = new IdleFrameVirtualCamera(_inner, _time);
        byte[] frame = Frame(7);

        camera.Send(frame);

        Assert.Equal([frame], _inner.Frames);
    }

    [MacFact]
    public void BeforeAnyFrame_RepeatsBlackOutputSizedFramesOnceIdle()
    {
        using var camera = new IdleFrameVirtualCamera(_inner, _time);

        _time.Advance(TimeSpan.FromMilliseconds(400));
        Assert.Empty(_inner.Frames);

        _time.Advance(TimeSpan.FromMilliseconds(200));
        var frame = Assert.Single(_inner.Frames);
        Assert.Equal(OutputFormat.BufferSize, frame.Length);
        Assert.True(frame.All(value => value == 0));
    }

    [MacFact]
    public void WhileIdle_RepeatsACopyOfTheLastFrameAtFiveFps()
    {
        using var camera = new IdleFrameVirtualCamera(_inner, _time);
        byte[] frame = Frame(42);
        camera.Send(frame);
        Array.Clear(frame); // the pipeline reuses its buffer

        _time.Advance(TimeSpan.FromSeconds(1.5));

        // Idle from 0.5 s: ticks at 0.6, 0.8, 1.0, 1.2 and 1.4 s.
        Assert.Equal(6, _inner.Frames.Count);
        Assert.All(_inner.Frames.Skip(1), repeated => Assert.Equal(Frame(42), repeated));
    }

    [MacFact]
    public void RealFrames_StopTheRepeats()
    {
        using var camera = new IdleFrameVirtualCamera(_inner, _time);
        _time.Advance(TimeSpan.FromSeconds(1));
        int repeats = _inner.Frames.Count;
        Assert.True(repeats > 0);

        for (int i = 0; i < 10; i++)
        {
            camera.Send(Frame(1));
            _time.Advance(TimeSpan.FromMilliseconds(100));
        }

        Assert.Equal(repeats + 10, _inner.Frames.Count);
    }

    [MacFact]
    public void FailedRepeat_IsSwallowedAndPausesUntilTheNextRealFrame()
    {
        using var camera = new IdleFrameVirtualCamera(_inner, _time);
        _inner.Fail = true;

        _time.Advance(TimeSpan.FromSeconds(2));
        Assert.Equal(1, _inner.Attempts);

        _inner.Fail = false;
        camera.Send(Frame(3));
        _time.Advance(TimeSpan.FromSeconds(1));

        Assert.True(_inner.Frames.Count > 1);
    }

    [MacFact]
    public void Send_PropagatesErrorsOfTheInnerCamera()
    {
        using var camera = new IdleFrameVirtualCamera(_inner, _time);
        _inner.Fail = true;

        Assert.Throws<VirtualCameraException>(() => camera.Send(Frame(1)));
    }

    [MacFact]
    public void IsInUse_DelegatesToTheInnerCamera()
    {
        using var camera = new IdleFrameVirtualCamera(_inner, _time);

        Assert.False(camera.IsInUse);
        _inner.InUse = true;
        Assert.True(camera.IsInUse);
    }

    [MacFact]
    public void Dispose_StopsTheTimerBeforeDisposingTheInnerCamera()
    {
        var camera = new IdleFrameVirtualCamera(_inner, _time);
        _inner.OnDispose = () => Assert.True(_time.Timer!.IsDisposed);

        camera.Dispose();
        camera.Dispose();
        camera.Send(Frame(1));
        _time.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal(1, _inner.DisposeCount);
        Assert.Empty(_inner.Frames);
    }

    private static byte[] Frame(byte value) => Enumerable.Repeat(value, OutputFormat.BufferSize).ToArray();

    private static byte[] Frame(int value) => Frame((byte)value);

    private sealed class RecordingCamera : IVirtualCamera
    {
        public List<byte[]> Frames { get; } = [];
        public int Attempts { get; private set; }
        public bool Fail { get; set; }
        public bool InUse { get; set; }
        public int DisposeCount { get; private set; }
        public Action? OnDispose { get; set; }

        public bool IsInUse => InUse;

        public void Send(byte[] frame)
        {
            Attempts++;
            if (Fail) throw new VirtualCameraException(VirtualCameraError.WriteFailed, "sink gone");
            Frames.Add(frame.ToArray());
        }

        public void Dispose()
        {
            OnDispose?.Invoke();
            DisposeCount++;
        }
    }

    /// <summary>A clock that only moves on <see cref="Advance"/>, firing due timer callbacks synchronously.</summary>
    private sealed class ManualTimeProvider : TimeProvider
    {
        private long _ticks;

        public ManualTimer? Timer { get; private set; }

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => _ticks;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
            Timer = new ManualTimer(callback, state, _ticks + dueTime.Ticks, period.Ticks);

        public void Advance(TimeSpan by)
        {
            long end = _ticks + by.Ticks;
            while (Timer is { IsDisposed: false, DueTicks: var due } timer && due <= end)
            {
                _ticks = due;
                timer.Fire();
            }
            _ticks = end;
        }
    }

    private sealed class ManualTimer(TimerCallback callback, object? state, long dueTicks, long periodTicks) : ITimer
    {
        public long DueTicks { get; private set; } = dueTicks;
        public bool IsDisposed { get; private set; }

        public void Fire()
        {
            DueTicks += periodTicks;
            callback(state);
        }

        public bool Change(TimeSpan dueTime, TimeSpan period) => throw new NotSupportedException();

        public void Dispose() => IsDisposed = true;

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
