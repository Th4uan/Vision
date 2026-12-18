using System.Runtime.InteropServices;

using OpenCvSharp;

using Vision.Desktop.Core.Video;
using Vision.Desktop.Core.Localization;

namespace Vision.Desktop.Core.Effects.Teleport.Styles;

public sealed class HologramTeleportStyle : ITeleportStyle
{
    private const double Duration = 1.8;
    private const double Tick = 0.05;
    private const float TurnLength = 0.3f;
    private const float UnstableFrom = 0.3f;
    private const float DerezFrom = 0.72f;
    private const float DerezLength = 0.25f;
    private const float Opacity = 0.65f;
    private const float ScanlineDepth = 0.4f;
    private const int ScanlinePeriod = 4;
    private const float ScrollSpeed = 60f;
    private const float FlickerChance = 0.3f;
    private const int MaxJitter = 3;
    private const float JitterShift = 18f;
    private const float EdgeGlow = 0.9f;
    private const float BarGlow = 0.5f;
    private const float BarFrom = 0.25f;
    private const float BarLength = 0.45f;
    private const float BarHeight = 0.08f;

    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;

    private static readonly Scalar Tint = new(255, 190, 60);

    private readonly Random _random = new();
    private readonly float[] _rowNoise = new float[H];
    private readonly float[] _rows = new float[H];
    private readonly float[] _bar = new float[H];
    private readonly Mat _rowMat = new(H, 1, MatType.CV_32FC1);
    private readonly Mat _rowMask = new();
    private readonly Mat _gray = new();
    private readonly Mat _shade = new();
    private readonly Mat _shade3 = new();
    private readonly Mat _holo = new();
    private readonly Mat _holo8 = new();
    private readonly Mat _band = new();
    private readonly Mat _mask = new();
    private readonly Mat _eroded = new();
    private readonly Mat _light = new();
    private readonly Mat _light3 = new();
    private readonly Mat _light8 = new();
    private readonly Mat _kernel = Cv2.GetStructuringElement(MorphShapes.Ellipse, new Size(7, 7));

    private volatile bool _needsMeasure = true;
    private bool _ready;
    private bool _hasMask;
    private int _seed;
    private PersonBounds _bounds = PersonBounds.Default;

    public string Id => "hologram";
    public string Name => Loc.T("Style.Hologram");
    public string Glyph => "🔷";
    public double DurationSeconds => Duration;

    public void Begin(bool appearing)
    {
        _needsMeasure = true;
        _seed = _random.Next();
    }

    public void Transform(Mat person, Mat weights, in TeleportFrame frame)
    {
        if (_needsMeasure)
        {
            _bounds = PersonBounds.Measure(weights);
            var noise = new Random(_seed);
            for (int y = 0; y < H; y += 2)
            {
                float value = (float)noise.NextDouble();
                _rowNoise[y] = value;
                if (y + 1 < H) _rowNoise[y + 1] = value;
            }
            _needsMeasure = false;
            _ready = true;
        }

        float p = frame.Progress;
        _hasMask = false;
        if (p <= 0.001f) return;

        float turn = Smooth(p / TurnLength);
        var rng = new Random(_seed + (int)(p * Duration / Tick));
        float unstable = Smooth((p - UnstableFrom) / (DerezFrom - UnstableFrom));

        Cv2.CvtColor(person, _gray, ColorConversionCodes.BGR2GRAY);
        _gray.ConvertTo(_shade, MatType.CV_32F, 0.9 / 255, 0.35);
        Cv2.CvtColor(_shade, _shade3, ColorConversionCodes.GRAY2BGR);
        Cv2.Multiply(_shade3, Tint, _holo);
        _holo.ConvertTo(_holo8, MatType.CV_8UC3);
        Cv2.AddWeighted(_holo8, turn, person, 1 - turn, 0, person);

        if (unstable > 0)
        {
            int jitters = rng.NextDouble() < 0.6 * unstable ? rng.Next(1, MaxJitter + 1) : 0;
            for (int i = 0; i < jitters; i++)
            {
                int h = rng.Next(6, 30);
                int y = Math.Clamp((int)_bounds.Top + rng.Next(Math.Max(1, (int)_bounds.Height)), 0, H - 1);
                int dx = (int)((rng.NextDouble() * 2 - 1) * JitterShift);
                ShiftBand(person, y, h, dx);
                ShiftBand(weights, y, h, dx);
            }
        }

        int scroll = (int)(p * Duration * ScrollSpeed);
        float derez = Smooth((p - DerezFrom) / DerezLength);
        for (int y = 0; y < H; y++)
        {
            float line = (y + scroll) % ScanlinePeriod < ScanlinePeriod / 2 ? 1f - ScanlineDepth * turn : 1f;
            float keep = _rowNoise[y] >= derez ? 1f : 0f;
            _rows[y] = line * keep;
        }
        Marshal.Copy(_rows, 0, _rowMat.Data, H);
        Cv2.Repeat(_rowMat, 1, W, _rowMask);
        Cv2.Multiply(weights, _rowMask, weights);

        float opacity = 1f - (1f - Opacity) * turn;
        if (rng.NextDouble() < FlickerChance * unstable)
            opacity *= 0.55f;
        Cv2.Multiply(weights, Scalar.All(opacity), weights);

        Cv2.Threshold(weights, _mask, 0.15, 1, ThresholdTypes.Binary);
        _hasMask = turn > 0.01f;
    }

    public void Overlay(Mat output, in TeleportFrame frame)
    {
        if (frame.IsHidden || !_ready || !_hasMask) return;

        float p = frame.Progress;
        float turn = Smooth(p / TurnLength) * (1f - Smooth((p - DerezFrom) / DerezLength));
        if (turn <= 0.01f) return;

        Cv2.Erode(_mask, _eroded, _kernel);
        Cv2.Subtract(_mask, _eroded, _light);
        Cv2.GaussianBlur(_light, _light, new Size(0, 0), 3);
        _light.ConvertTo(_light, MatType.CV_32F, EdgeGlow * turn);

        float barT = (p - BarFrom) / BarLength;
        if (barT > 0 && barT < 1)
        {
            float height = Math.Max(80f, _bounds.Height);
            float center = _bounds.Top + barT * height;
            float half = height * BarHeight;
            for (int y = 0; y < H; y++)
            {
                float d = (y - center) / half;
                _bar[y] = MathF.Exp(-d * d) * BarGlow * turn;
            }
            Marshal.Copy(_bar, 0, _rowMat.Data, H);
            Cv2.Repeat(_rowMat, 1, W, _rowMask);
            Cv2.Multiply(_rowMask, _mask, _rowMask);
            Cv2.Add(_light, _rowMask, _light);
        }

        Cv2.CvtColor(_light, _light3, ColorConversionCodes.GRAY2BGR);
        Cv2.Multiply(_light3, Tint, _light3);
        _light3.ConvertTo(_light8, MatType.CV_8UC3);
        Cv2.Add(output, _light8, output);
    }

    private void ShiftBand(Mat image, int y, int height, int dx)
    {
        if (dx == 0) return;
        height = Math.Min(height, H - y);
        int width = W - Math.Abs(dx);
        if (height <= 0 || width <= 0) return;

        using var band = new Mat(image, new Rect(0, y, W, height));
        band.CopyTo(_band);
        band.SetTo(Scalar.All(0));
        var from = dx > 0 ? new Rect(0, 0, width, height) : new Rect(-dx, 0, width, height);
        var to = dx > 0 ? new Rect(dx, 0, width, height) : new Rect(0, 0, width, height);
        using var source = new Mat(_band, from);
        using var target = new Mat(band, to);
        source.CopyTo(target);
    }

    private static float Smooth(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    public void Dispose()
    {
        foreach (var mat in new[] { _rowMat, _rowMask, _gray, _shade, _shade3, _holo, _holo8, _band, _mask, _eroded,
                                    _light, _light3, _light8, _kernel })
            mat.Dispose();
    }
}
