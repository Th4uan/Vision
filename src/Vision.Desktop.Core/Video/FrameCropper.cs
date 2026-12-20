using OpenCvSharp;

namespace Vision.Desktop.Core.Video;

public sealed class FrameCropper : IDisposable
{
    private const double Smoothing = 0.08;
    private const double AspectRatio = (double)OutputFormat.Width / OutputFormat.Height;

    private readonly PersonTracker _tracker = new();
    private readonly Mat _scaled = new();
    private volatile int _zoom = 100;
    private volatile int _panX;
    private volatile int _panY;
    private volatile bool _autoFrame;
    private double _x, _y, _width = OutputFormat.Width, _height = OutputFormat.Height;
    private Rect? _crop;

    public event Action<string>? TrackerFailed
    {
        add => _tracker.LoadFailed += value;
        remove => _tracker.LoadFailed -= value;
    }

    public int Zoom
    {
        get => _zoom;
        set => _zoom = Math.Clamp(value, 100, 300);
    }

    public int PanX
    {
        get => _panX;
        set => _panX = Math.Clamp(value, -100, 100);
    }

    public int PanY
    {
        get => _panY;
        set => _panY = Math.Clamp(value, -100, 100);
    }

    public bool AutoFrame
    {
        get => _autoFrame;
        set => _autoFrame = value;
    }

    public bool UseGpu
    {
        get => _tracker.UseGpu;
        set => _tracker.UseGpu = value;
    }

    public void ReloadModel() => _tracker.Reload();

    public void Apply(Mat frame)
    {
        var (tx, ty, tw, th) = _autoFrame ? AutoTarget(frame) : ManualTarget();

        bool settled = Math.Abs(tw - _width) < 1 && Math.Abs(tx - _x) < 1 && Math.Abs(ty - _y) < 1;
        double k = settled ? 1 : Smoothing;
        _x += (tx - _x) * k;
        _y += (ty - _y) * k;
        _width += (tw - _width) * k;
        _height += (th - _height) * k;

        _crop = null;
        if (_width >= OutputFormat.Width - 1 && _height >= OutputFormat.Height - 1) return;

        var rect = new Rect(
            (int)Math.Round(Math.Clamp(_x, 0, OutputFormat.Width - _width)),
            (int)Math.Round(Math.Clamp(_y, 0, OutputFormat.Height - _height)),
            (int)Math.Round(_width),
            (int)Math.Round(_height));
        rect.Width = Math.Min(rect.Width, OutputFormat.Width - rect.X);
        rect.Height = Math.Min(rect.Height, OutputFormat.Height - rect.Y);
        if (rect.Width < 16 || rect.Height < 16) return;

        _crop = rect;
        using var roi = new Mat(frame, rect);
        Cv2.Resize(roi, _scaled, new Size(OutputFormat.Width, OutputFormat.Height), 0, 0, InterpolationFlags.Linear);
        _scaled.CopyTo(frame);
    }

    /// <summary>Frames <paramref name="source"/> into <paramref name="target"/> the way the last frame was framed.</summary>
    public void Repeat(Mat source, Mat target)
    {
        if (_crop is not { } rect)
        {
            source.CopyTo(target);
            return;
        }

        using var roi = new Mat(source, rect);
        Cv2.Resize(roi, target, new Size(OutputFormat.Width, OutputFormat.Height), 0, 0, InterpolationFlags.Linear);
    }

    private (double X, double Y, double Width, double Height) ManualTarget()
    {
        double zoom = _zoom / 100.0;
        double width = OutputFormat.Width / zoom;
        double height = OutputFormat.Height / zoom;
        double x = (OutputFormat.Width - width) / 2 * (1 + _panX / 100.0);
        double y = (OutputFormat.Height - height) / 2 * (1 + _panY / 100.0);
        return (x, y, width, height);
    }

    private (double X, double Y, double Width, double Height) AutoTarget(Mat frame)
    {
        _tracker.Submit(frame);
        if (_tracker.Person is not { } person)
            return (0, 0, OutputFormat.Width, OutputFormat.Height);

        double personTop = person.Y * OutputFormat.Height;
        double personHeight = person.Height * OutputFormat.Height;
        double centerX = (person.X + person.Width / 2) * OutputFormat.Width;

        double height = Math.Clamp(personHeight * 1.25, OutputFormat.Height * 0.45, OutputFormat.Height);
        double width = height * AspectRatio;
        double x = centerX - width / 2;
        double y = personTop - height * 0.12;

        return (Math.Clamp(x, 0, OutputFormat.Width - width), Math.Clamp(y, 0, OutputFormat.Height - height), width, height);
    }

    public void Dispose()
    {
        _tracker.Dispose();
        _scaled.Dispose();
    }
}
