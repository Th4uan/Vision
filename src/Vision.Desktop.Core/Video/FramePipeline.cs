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
    private readonly byte[] _roomBackdrop = new byte[OutputFormat.BufferSize];
    private readonly Func<byte[]?> _renderRoom;
    private RoomSnapshot? _room;
    private RoomView? _view;
    private RoomState _roomState;
    private TaskCompletionSource<RoomSnapshot>? _roomCapture;

    public FramePipeline() => _renderRoom = RenderRoom;

    public TeleportEffect Teleport { get; } = new(TeleportStyleCatalog.CreateAll());

    public ImageAdjuster Adjuster { get; } = new();

    public FrameCropper Cropper { get; } = new();
    private BackgroundCompositor? _compositor;
    private readonly byte[] _output = new byte[OutputFormat.BufferSize];
    private readonly Mat _raw = new();
    private int _busy;
    private int _userRotation;
    private volatile bool _mirror;
    public double ProcessingMs { get; private set; }
    public double MattingMs => _compositor?.MattingMs ?? 0;
    public byte[]? CurrentAlpha { get; private set; }

    public byte[]? CurrentAlphaColor { get; private set; }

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

    public bool HasBackgroundCompositor => Volatile.Read(ref _compositor) is not null;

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
                    var view = new RoomView(rotation, mirror, _composer.PictureSize.Width, _composer.PictureSize.Height);
                    Interlocked.Exchange(ref _roomCapture, null)?.TrySetResult(new RoomSnapshot(_output.ToArray(), view));
                    UpdateRoomState(view);
                    ApplyImageStages();
                    PreBackgroundFrame?.Invoke(_output);
                    ApplyBackground();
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

    private void ApplyBackground()
    {
        lock (_stageLock)
        {
            CurrentAlpha = null;
            CurrentAlphaColor = null;
            if (_compositor is null) return;
            try
            {
                _compositor.Apply(_output, Teleport, _renderRoom);
                if (_compositor.HasAlpha)
                {
                    CurrentAlpha = _compositor.Alpha;
                    CurrentAlphaColor = _compositor.AlphaColor;
                }
            }
            catch (Exception ex) when (ex is OnnxRuntimeException or OpenCVException)
            {
                _compositor = null;
                StageFailed?.Invoke(Loc.T("Pipeline.BackgroundFailed", ex.Message));
            }
        }
    }

    /// <summary>
    /// Uses <paramref name="room"/> as the empty room of the current video source. It counts as lining up until
    /// the next frame shows otherwise.
    /// </summary>
    public void SetRoom(RoomSnapshot? room)
    {
        lock (_roomLock) (_room, _view) = (room, null);
        UpdateRoomState(null);
    }

    /// <summary>
    /// The next frame as the camera picture reaches the output (turned, mirrored and fitted, before framing, image
    /// adjustments, background or effects), with its view.
    /// </summary>
    public Task<RoomSnapshot> CaptureRoomAsync()
    {
        var capture = new TaskCompletionSource<RoomSnapshot>(TaskCreationOptions.RunContinuationsAsynchronously);
        Interlocked.Exchange(ref _roomCapture, capture)?.TrySetCanceled();
        return capture.Task;
    }

    /// <summary>Compares the empty room with the frames' <paramref name="view"/>, or the last one seen.</summary>
    private void UpdateRoomState(RoomView? view)
    {
        bool changed;
        lock (_roomLock)
        {
            _view = view ?? _view;
            var state = _room is null ? RoomState.Missing
                : _view is null || _room.View == _view ? RoomState.Valid
                : RoomState.Stale;
            changed = state != _roomState;
            _roomState = state;
        }

        if (changed)
            RoomStateChanged?.Invoke();
    }

    /// <summary>The empty room framed and adjusted like the current frame, or <c>null</c> when none lines up.</summary>
    private byte[]? RenderRoom()
    {
        RoomSnapshot? room;
        lock (_roomLock)
            room = _roomState == RoomState.Valid ? _room : null;
        if (room is null) return null;

        using var source = Mat.FromPixelData(OutputFormat.Height, OutputFormat.Width, MatType.CV_8UC3, room.Frame);
        using var backdrop = Mat.FromPixelData(OutputFormat.Height, OutputFormat.Width, MatType.CV_8UC3, _roomBackdrop);
        Cropper.Repeat(source, backdrop);
        Adjuster.Repeat(backdrop);
        return _roomBackdrop;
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