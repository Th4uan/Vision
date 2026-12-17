using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;

using Microsoft.ML.OnnxRuntime;

using OpenCvSharp;

using Vision.Desktop.Core.Effects.Teleport;
using Vision.Desktop.Core.Localization;
using Vision.Desktop.Core.Rooms;

namespace Vision.Desktop.Core.Video;

public sealed class FramePipeline : IDisposable
{
    private readonly Lock _stageLock = new();
    private readonly Lock _roomLock = new();
    private readonly FrameComposer _composer = new(); 
    public TeleportEffect Teleport { get; } = new(TeleportStyleCatalog.CreateAll());

    public ImageAdjuster Adjuster { get; } = new();

    public FrameCropper Cropper { get; } = new();
    private BackgroundCompositor? _compositor;
    private readonly byte[] _output = new byte[OutputFormat.BufferSize];
    private readonly Mat _raw = new();
    private RoomSnapshot? _room;
    private RoomView? _view;
    private RoomState _roomState;
    private TaskCompletionSource<RoomSnapshot>? _roomCapture;
    private int _busy;
    private int _userRotation;
    private volatile bool _mirror;
    public double ProcessingMs { get; private set; }
    public double MattingMs => _compositor?.MattingMs ?? 0;
    public event Action<byte[]>? PreBackgroundFrame;

    public event Action<byte[]>? FrameReady;

    public event Action<string>? StageFailed;

    /// <summary>Raised, from any thread, when <see cref="RoomState"/> changes.</summary>
    public event Action? RoomStateChanged;

    /// <summary>The empty room of the current video source, or <c>null</c> when none was captured.</summary>
    public RoomSnapshot? Room
    {
        get { lock (_roomLock) return _room; }
    }

    public RoomState RoomState
    {
        get { lock (_roomLock) return _roomState; }
    }

    public void RotateClockwise() => Interlocked.Exchange(ref _userRotation, (_userRotation + 90) % 360);

    public void RotateCounterClockwise() => Interlocked.Exchange(ref _userRotation, (_userRotation + 270) % 360);

    public void ToggleMirror() => _mirror = !_mirror;

    public void SetMirror(bool mirror) => _mirror = mirror;

    public void ResetRotation() => Interlocked.Exchange(ref _userRotation, 0);

    public void Submit(byte[] jpeg, int deviceRotation)
    {
        if (Interlocked.Exchange(ref _busy, 1) == 1) return;

        Process(deviceRotation, (rotation, mirror) => _composer.Compose(jpeg, rotation, mirror, _output));
    }

    public void SubmitRaw(byte[] bgra, int width, int height)
    {
        if (Interlocked.Exchange(ref _busy, 1) == 1) return;

        try
        {
            using var source = Mat.FromPixelData(height, width, MatType.CV_8UC4, bgra);
            Cv2.CvtColor(source, _raw, ColorConversionCodes.BGRA2BGR);
        }
        catch
        {
            Interlocked.Exchange(ref _busy, 0);
            throw;
        }

        Process(0, (rotation, mirror) => _composer.Compose(_raw, rotation, mirror, _output));
    }

    public void SubmitBgr(byte[] bgr, int width, int height)
    {
        if (Interlocked.Exchange(ref _busy, 1) == 1) return;

        try
        {
            using var source = Mat.FromPixelData(height, width, MatType.CV_8UC3, bgr);
            source.CopyTo(_raw);
        }
        catch
        {
            Interlocked.Exchange(ref _busy, 0);
            throw;
        }

        Process(0, (rotation, mirror) => _composer.Compose(_raw, rotation, mirror, _output));
    }

    private void Process(int deviceRotation, Func<int, bool, bool> compose)
    {
        _ = Task.Run(() =>
        {
            try
            {
                var started = Stopwatch.GetTimestamp();
                var rotation = (deviceRotation + Volatile.Read(ref _userRotation)) % 360;

                var mirror = _mirror;
                if (compose(rotation, mirror))
                {
                    ApplyImageStages();
                    PreBackgroundFrame?.Invoke(_output);
                    var view = RoomView.Of(rotation, mirror, Cropper);
                    Interlocked.Exchange(ref _roomCapture, null)?.TrySetResult(new RoomSnapshot(_output.ToArray(), view));
                    ApplyBackground(UpdateRoomState(view));
                    ProcessingMs = ProcessingMs * 0.9 + Stopwatch.GetElapsedTime(started).TotalMilliseconds * 0.1;
                    FrameReady?.Invoke(_output);
                }
            }
            finally
            {
                Interlocked.Exchange(ref _busy, 0);
            }
        });
    }
    private void ApplyImageStages()
    {
        try
        {
            using var frame = Mat.FromPixelData(OutputFormat.Height, OutputFormat.Width, MatType.CV_8UC3, _output);
            Cropper.Apply(frame);
            Adjuster.Apply(frame);
        }
        catch (OpenCVException ex)
        {
            StageFailed?.Invoke(Loc.T("Pipeline.ImageFailed", ex.Message));
        }
    }

    private void ApplyBackground(byte[]? room)
    {
        lock (_stageLock)
        {
            if (_compositor is null) return;
            try
            {
                _compositor.Apply(_output, Teleport, room);
            }
            catch (Exception ex) when (ex is OnnxRuntimeException or OpenCVException)
            {
                _compositor = null;
                StageFailed?.Invoke(Loc.T("Pipeline.BackgroundFailed", ex.Message));
            }
        }
    }

    public bool HasBackgroundCompositor => Volatile.Read(ref _compositor) is not null;

    /// <summary>
    /// Uses <paramref name="room"/> as the empty room of the current video source. It counts as lining up until
    /// the next frame shows the view.
    /// </summary>
    public void SetRoom(RoomSnapshot? room)
    {
        lock (_roomLock) (_room, _view) = (room, null);
        UpdateRoomState(null);
    }

    /// <summary>
    /// The next frame as it reaches the background stage (turned, framed and adjusted, before any background or
    /// effect), with its view.
    /// </summary>
    public Task<RoomSnapshot> CaptureRoomAsync()
    {
        var capture = new TaskCompletionSource<RoomSnapshot>(TaskCreationOptions.RunContinuationsAsynchronously);
        Interlocked.Exchange(ref _roomCapture, capture)?.TrySetCanceled();
        return capture.Task;
    }

    /// <summary>
    /// Compares the empty room with the frames' <paramref name="view"/> (or the last one seen) and returns the
    /// room's frame when it lines up with them.
    /// </summary>
    private byte[]? UpdateRoomState(RoomView? view)
    {
        RoomSnapshot? room;
        bool changed;
        lock (_roomLock)
        {
            _view = view ?? _view;
            room = _room;
            var state = room is null ? RoomState.Missing
                : _view is null || room.View == _view ? RoomState.Valid
                : RoomState.Stale;
            changed = state != _roomState;
            _roomState = state;
            if (state != RoomState.Valid)
                room = null;
        }

        if (changed)
            RoomStateChanged?.Invoke();
        return room?.Frame;
    }

    public void SetBackgroundCompositor(BackgroundCompositor? compositor)
    {
        lock (_stageLock)
        {
            _compositor = compositor;
            if (compositor is null)
                Teleport.Reset();
        }
    }
    public void Dispose()
    {
        _composer.Dispose();
        _raw.Dispose();
        Teleport.Dispose();
        Cropper.Dispose();
        Adjuster.Dispose();
    }
}