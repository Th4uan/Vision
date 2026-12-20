using System.Runtime.InteropServices;

using OpenCvSharp;

namespace Vision.Desktop.Core.Video;

public sealed class ImageAdjuster : IDisposable
{
    private const int AutoInterval = 10;
    private const double AutoSmoothing = 0.15;

    private readonly Mat _lut = new(1, 256, MatType.CV_8UC3);
    private readonly Mat _small = new();
    private readonly Mat _gray = new();
    private readonly byte[] _table = new byte[256 * 3];
    private readonly byte[] _grayPixels = new byte[160 * 90];
    private volatile int _brightness;
    private volatile int _contrast;
    private volatile int _whiteBalance;
    private volatile bool _auto;
    private bool _adjusted;
    private int _frame;
    private double _autoBlue = 1, _autoGreen = 1, _autoRed = 1, _autoScale = 1, _autoOffset;

    public int Brightness
    {
        get => _brightness;
        set => _brightness = Math.Clamp(value, -100, 100);
    }

    public int Contrast
    {
        get => _contrast;
        set => _contrast = Math.Clamp(value, -100, 100);
    }

    public int WhiteBalance
    {
        get => _whiteBalance;
        set => _whiteBalance = Math.Clamp(value, -100, 100);
    }

    public bool Auto
    {
        get => _auto;
        set
        {
            _auto = value;
            if (value) return;
            _autoBlue = _autoGreen = _autoRed = _autoScale = 1;
            _autoOffset = 0;
        }
    }

    public void Apply(Mat frame)
    {
        bool auto = _auto;
        int brightness = _brightness, contrast = _contrast, whiteBalance = _whiteBalance;
        _adjusted = auto || brightness != 0 || contrast != 0 || whiteBalance != 0;
        if (!_adjusted) return;

        if (auto && _frame++ % AutoInterval == 0)
            MeasureAuto(frame);

        double temperature = whiteBalance / 100.0;
        double redGain = (auto ? _autoRed : 1) * (1 + 0.25 * temperature);
        double greenGain = auto ? _autoGreen : 1;
        double blueGain = (auto ? _autoBlue : 1) * (1 - 0.25 * temperature);
        double scale = auto ? _autoScale : 1;
        double offset = auto ? _autoOffset : 0;
        double contrastFactor = contrast >= 0 ? 1 + contrast / 50.0 : 1 + contrast / 125.0;
        double brightnessShift = brightness * 1.28;

        for (int v = 0; v < 256; v++)
        {
            _table[v * 3] = Map(v, blueGain);
            _table[v * 3 + 1] = Map(v, greenGain);
            _table[v * 3 + 2] = Map(v, redGain);
        }

        Marshal.Copy(_table, 0, _lut.Data, _table.Length);
        Cv2.LUT(frame, _lut, frame);

        byte Map(int value, double gain)
        {
            double x = value * gain * scale + offset;
            x = (x - 128) * contrastFactor + 128 + brightnessShift;
            return (byte)Math.Clamp(Math.Round(x), 0, 255);
        }
    }

    /// <summary>Adjusts <paramref name="frame"/> exactly like the last frame, without measuring it.</summary>
    public void Repeat(Mat frame)
    {
        if (_adjusted)
            Cv2.LUT(frame, _lut, frame);
    }

    private void MeasureAuto(Mat frame)
    {
        Cv2.Resize(frame, _small, new Size(160, 90), 0, 0, InterpolationFlags.Area);
        var mean = Cv2.Mean(_small);
        double gray = (mean.Val0 + mean.Val1 + mean.Val2) / 3;
        if (gray < 1) return;

        double blue = Math.Clamp(gray / Math.Max(mean.Val0, 1), 0.75, 1.35);
        double green = Math.Clamp(gray / Math.Max(mean.Val1, 1), 0.75, 1.35);
        double red = Math.Clamp(gray / Math.Max(mean.Val2, 1), 0.75, 1.35);

        Cv2.CvtColor(_small, _gray, ColorConversionCodes.BGR2GRAY);
        Marshal.Copy(_gray.Data, _grayPixels, 0, _grayPixels.Length);
        var (low, high) = Percentiles(_grayPixels, 0.02, 0.98);
        double range = Math.Max(high - low, 1);
        double scale = Math.Clamp(219.0 / range, 0.85, 1.8);
        double offset = Math.Clamp(16 - low * scale, -60, 60);

        _autoBlue += (blue - _autoBlue) * AutoSmoothing;
        _autoGreen += (green - _autoGreen) * AutoSmoothing;
        _autoRed += (red - _autoRed) * AutoSmoothing;
        _autoScale += (scale - _autoScale) * AutoSmoothing;
        _autoOffset += (offset - _autoOffset) * AutoSmoothing;
    }

    private static (int Low, int High) Percentiles(byte[] pixels, double lowFraction, double highFraction)
    {
        var histogram = new int[256];
        foreach (var p in pixels)
            histogram[p]++;

        int total = pixels.Length, low = 0, high = 255, sum = 0;
        for (int i = 0; i < 256; i++)
        {
            sum += histogram[i];
            if (sum >= total * lowFraction) { low = i; break; }
        }
        sum = 0;
        for (int i = 255; i >= 0; i--)
        {
            sum += histogram[i];
            if (sum >= total * (1 - highFraction)) { high = i; break; }
        }
        return (low, high);
    }

    public void Dispose()
    {
        _lut.Dispose();
        _small.Dispose();
        _gray.Dispose();
    }
}
