using System.Runtime.InteropServices;

using OpenCvSharp;

using Vision.Desktop.Core.Video;
using Vision.Desktop.Core.Localization;

namespace Vision.Desktop.Core.Effects.Teleport.Styles;

public sealed class QuantumBeamTeleportStyle : ITeleportStyle
{
    private const double Duration = 2.2;
    private const double Tick = 0.04;
    private const float ScanLength = 0.35f;
    private const float GlowFrom = 0.25f;
    private const float GlowLength = 0.3f;
    private const float DissolveFrom = 0.35f;
    private const float DissolveLength = 0.4f;
    private const float DissolveSoftness = 0.05f;
    private const float Brighten = 0.7f;
    private const float SparkDensity = 0.92f;
    private const float SparkStrength = 1.6f;
    private const int RingCount = 3;
    private const float RingSpacing = 0.12f;
    private const int RingThickness = 3;
    private const float ColumnGlow = 0.35f;

    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;
    private const int SparkScale = 2;

    private static readonly Scalar Light = new(235, 245, 170);
    private static readonly Scalar Spark = new(255, 170, 220);
    private static readonly Scalar Ring = new(230, 240, 120);

    private readonly Random _random = new();
    private readonly Mat _grain = new(H, W, MatType.CV_32FC1);
    private readonly Mat _alive = new();
    private readonly Mat _shimmer = new();
    private readonly Mat _rowMat = new(H, 1, MatType.CV_32FC1);
    private readonly Mat _rows = new();
    private readonly Mat _light = new(H, W, MatType.CV_8UC3, Light);
    private readonly Mat _tint = new();
    private readonly Mat _inverse = new();
    private readonly Mat _mask = new();
    private readonly Mat _maskSmall = new();
    private readonly Mat _sparkSmall = new(H / SparkScale, W / SparkScale, MatType.CV_32FC1);
    private readonly Mat _spark = new();
    private readonly Mat _spark3 = new();
    private readonly Mat _spark8 = new();
    private readonly Mat _rings = new(H, W, MatType.CV_8UC3);
    private readonly Mat _ringGlow = new();
    private readonly float[] _rowValues = new float[H];

    private volatile bool _needsMeasure = true;
    private bool _ready;
    private bool _hasMask;
    private int _seed;
    private PersonBounds _bounds = PersonBounds.Default;

    public string Id => "beamout";
    public string Name => Loc.T("Style.QuantumBeam");
    public string Glyph => "💠";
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
            Cv2.Randu(_grain, Scalar.All(0), Scalar.All(1));
            Cv2.GaussianBlur(_grain, _grain, new Size(0, 0), 1.2);
            Cv2.Normalize(_grain, _grain, 0, 1, NormTypes.MinMax);
            _needsMeasure = false;
            _ready = true;
        }

        float p = frame.Progress;
        _hasMask = false;
        if (p <= 0.001f) return;

        Cv2.Threshold(weights, _mask, 0.3, 1, ThresholdTypes.Binary);
        _hasMask = true;

        float scan = ScanFront(p);
        for (int y = 0; y < H; y++)
            _rowValues[y] = Math.Clamp((scan - y) / 40f, 0f, 1f);
        Marshal.Copy(_rowValues, 0, _rowMat.Data, H);
        Cv2.Repeat(_rowMat, 1, W, _rows);

        float glow = Smooth((p - GlowFrom) / GlowLength) * Brighten;
        _rows.ConvertTo(_tint, MatType.CV_32F, 0.25 + glow * 0.75, glow * 0.25);
        Cv2.Threshold(_tint, _tint, Brighten, Brighten, ThresholdTypes.Trunc);
        _tint.ConvertTo(_inverse, MatType.CV_32F, -1.0, 1.0);
        Cv2.BlendLinear(_light, person, _tint, _inverse, person);

        float dissolve = Smooth((p - DissolveFrom) / DissolveLength);
        if (dissolve > 0)
        {
            float d = -DissolveSoftness + dissolve * (1f + 2f * DissolveSoftness);
            _grain.ConvertTo(_alive, MatType.CV_32F, 1.0 / DissolveSoftness, -d / DissolveSoftness);
            Cv2.Threshold(_alive, _alive, 0, 0, ThresholdTypes.Tozero);
            Cv2.Threshold(_alive, _alive, 1, 1, ThresholdTypes.Trunc);
            Cv2.Multiply(weights, _alive, weights);
        }
    }

    public void Overlay(Mat output, in TeleportFrame frame)
    {
        if (frame.IsHidden || !_ready || !_hasMask) return;

        float p = frame.Progress;
        float life = 1f - Smooth((p - 0.8f) / 0.2f);
        if (life <= 0.01f) return;

        var rng = new Random(_seed + (int)(p * Duration / Tick));
        var noise = new float[(H / SparkScale) * (W / SparkScale)];
        for (int i = 0; i < noise.Length; i++)
            noise[i] = (float)rng.NextDouble();
        Marshal.Copy(noise, 0, _sparkSmall.Data, noise.Length);
        Cv2.Threshold(_sparkSmall, _sparkSmall, SparkDensity, 1, ThresholdTypes.Binary);
        Cv2.Resize(_mask, _maskSmall, _sparkSmall.Size(), 0, 0, InterpolationFlags.Area);
        Cv2.Multiply(_sparkSmall, _maskSmall, _sparkSmall);
        Cv2.Resize(_sparkSmall, _spark, new Size(W, H), 0, 0, InterpolationFlags.Linear);
        Cv2.GaussianBlur(_spark, _spark, new Size(0, 0), 1.2);
        Cv2.Multiply(_spark, _rows, _spark);

        float strength = SparkStrength * Smooth(p / 0.15f) * life;
        _mask.ConvertTo(_shimmer, MatType.CV_32F, ColumnGlow * Smooth((p - GlowFrom) / GlowLength) * life);
        Cv2.GaussianBlur(_shimmer, _shimmer, new Size(0, 0), 8);
        Cv2.ScaleAdd(_spark, strength, _shimmer, _spark);

        Cv2.CvtColor(_spark, _spark3, ColorConversionCodes.GRAY2BGR);
        Cv2.Multiply(_spark3, Spark, _spark3);
        _spark3.ConvertTo(_spark8, MatType.CV_8UC3);
        Cv2.Add(output, _spark8, output);

        DrawRings(output, p, life);
    }

    private void DrawRings(Mat output, float p, float life)
    {
        float fade = (1f - Smooth((p - ScanLength) / 0.15f)) * life;
        if (fade <= 0.01f) return;

        _rings.SetTo(Scalar.All(0));
        float height = Math.Max(80f, _bounds.Height);
        int radiusX = (int)(Math.Max(120f, _bounds.Width) * 0.6f);
        int radiusY = Math.Max(4, radiusX / 8);
        var color = new Scalar(Ring.Val0 * fade, Ring.Val1 * fade, Ring.Val2 * fade);

        for (int i = 0; i < RingCount; i++)
        {
            float y = ScanFront(p) - i * RingSpacing * height;
            if (y < _bounds.Top - radiusY || y > H + radiusY) continue;
            Cv2.Ellipse(_rings, new Point((int)_bounds.CenterX, (int)y), new Size(radiusX, radiusY), 0, 0, 360, color, RingThickness, LineTypes.AntiAlias);
        }

        Cv2.GaussianBlur(_rings, _ringGlow, new Size(0, 0), 6);
        Cv2.Add(output, _rings, output);
        Cv2.Add(output, _ringGlow, output);
        Cv2.Add(output, _ringGlow, output);
    }

    private float ScanFront(float p)
    {
        float height = Math.Max(80f, _bounds.Height);
        return _bounds.Top - 0.05f * height + Smooth(p / ScanLength) * (height * (1.1f + RingSpacing * (RingCount - 1)));
    }

    private static float Smooth(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    public void Dispose()
    {
        foreach (var mat in new[] { _grain, _alive, _shimmer, _rowMat, _rows, _light, _tint, _inverse, _mask, _maskSmall, _sparkSmall,
                                    _spark, _spark3, _spark8, _rings, _ringGlow })
            mat.Dispose();
    }
}
