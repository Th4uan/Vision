using System.Runtime.InteropServices;

using OpenCvSharp;

using Vision.Desktop.Core.Localization;

namespace Vision.Desktop.Core.Sources;

/// <summary>
/// Local camera captured through OpenCV. Each platform picks the capture backend and maps its
/// <see cref="CameraInfo.Id"/> to the device index that backend opens.
/// </summary>
public abstract class OpenCvLocalCamera(VideoCaptureAPIs api) : ICameraSource
{
    private const int PreferredWidth = 1280;
    private const int PreferredHeight = 720;
    private const double PreferredFps = 30;

    private CancellationTokenSource? _cts;
    private Task? _loop;
    private byte[] _buffer = [];

    public CameraPixelFormat PixelFormat => CameraPixelFormat.Bgr24;

    public event Action<byte[], int, int>? FrameArrived;
    public event Action<string>? Failed;

    /// <summary>
    /// Returns the backend device index for <paramref name="deviceId"/>. Throws
    /// <see cref="InvalidOperationException"/> with a localized message when the camera can't be used.
    /// </summary>
    protected abstract Task<int> ResolveCaptureIndexAsync(string deviceId);

    public async Task StartAsync(string deviceId)
    {
        int index = await ResolveCaptureIndexAsync(deviceId);
        var capture = new VideoCapture(index, api);
        if (!capture.IsOpened())
        {
            capture.Dispose();
            throw new InvalidOperationException(Loc.T("Camera.OpenFailed"));
        }

        capture.Set(VideoCaptureProperties.FrameWidth, PreferredWidth);
        capture.Set(VideoCaptureProperties.FrameHeight, PreferredHeight);
        capture.Set(VideoCaptureProperties.Fps, PreferredFps);

        _cts = new CancellationTokenSource();
        _loop = Task.Run(() => CaptureLoop(capture, _cts.Token));
    }

    private void CaptureLoop(VideoCapture capture, CancellationToken ct)
    {
        using var ownedCapture = capture;
        using var frame = new Mat();
        using var converted = new Mat();
        int failures = 0;

        while (!ct.IsCancellationRequested)
        {
            try
            {
                if (!capture.Read(frame) || frame.Empty())
                {
                    if (++failures >= 10)
                    {
                        if (!ct.IsCancellationRequested)
                            Failed?.Invoke(Loc.T("Camera.Disconnected"));
                        break;
                    }
                    Thread.Sleep(30);
                    continue;
                }

                failures = 0;

                if (frame.Channels() == 4)
                {
                    Cv2.CvtColor(frame, converted, ColorConversionCodes.BGRA2BGR);
                    Publish(converted);
                }
                else if (frame.Channels() == 3)
                {
                    Publish(frame);
                }
                else if (frame.Channels() == 1)
                {
                    Cv2.CvtColor(frame, converted, ColorConversionCodes.GRAY2BGR);
                    Publish(converted);
                }
            }
            catch (Exception ex) when (ex is OpenCVException or ObjectDisposedException)
            {
                if (!ct.IsCancellationRequested)
                    Failed?.Invoke(ex.Message);
                break;
            }
        }
    }

    private void Publish(Mat frame)
    {
        int width = frame.Width;
        int height = frame.Height;
        int size = width * height * 3;
        if (_buffer.Length != size)
            _buffer = new byte[size];

        Marshal.Copy(frame.Data, _buffer, 0, size);
        FrameArrived?.Invoke(_buffer, width, height);
    }

    public async ValueTask DisposeAsync()
    {
        var cts = _cts;
        var loop = _loop;
        _cts = null;
        _loop = null;

        cts?.Cancel();
        if (loop is not null)
        {
            try
            {
                await loop.WaitAsync(TimeSpan.FromSeconds(1)).ConfigureAwait(false);
            }
            catch (TimeoutException)
            {
                return;
            }
        }

        cts?.Dispose();
    }
}
