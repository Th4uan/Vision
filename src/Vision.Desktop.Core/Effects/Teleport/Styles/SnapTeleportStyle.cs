using System.Runtime.InteropServices;

using OpenCvSharp;

using Vision.Desktop.Core.Video;
using Vision.Desktop.Core.Localization;

namespace Vision.Desktop.Core.Effects.Teleport.Styles;

public sealed class SnapTeleportStyle : ITeleportStyle
{
    private const double Duration = 3.0;
    private const float FrontFrom = 0.03f;
    private const float FrontLength = 0.57f;
    private const float FrontSoftness = 0.03f;
    private const float AshBand = 0.12f;
    private const float AshStrength = 0.6f;
    private const float SideWeight = 0.6f;
    private const float NoiseWeight = 0.4f;
    private const float HeadStart = 0.1f;
    private const int Step = 3;
    private const float MinLife = 0.8f;
    private const float MaxLife = 1.3f;
    private const float BigFor = 0.35f;
    private const float EndFadeFrom = 0.9f;

    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;
    private const int MapScale = 4;

    private static readonly Scalar Ash = new(78, 88, 98);
    private static readonly float[] AshColor = [78, 88, 98];

    private readonly Random _random = new();
    private readonly Mat _order = new();
    private readonly Mat _alive = new();
    private readonly Mat _tint = new();
    private readonly Mat _inverse = new();
    private readonly Mat _ash = new(H, W, MatType.CV_8UC3, Ash);
    private readonly Mat _dustColor = new(H, W, MatType.CV_32FC3);
    private readonly Mat _dustColor8 = new();
    private readonly Mat _dustAlpha = new(H, W, MatType.CV_32FC1);
    private readonly float[] _colorBuffer = new float[W * H * 3];
    private readonly float[] _alphaBuffer = new float[W * H];
    private readonly byte[] _pixels = new byte[W * H * 3];
    private readonly float[] _weights = new float[W * H];
    private readonly float[] _orderValues = new float[W * H];

    private Particle[] _particles = [];
    private volatile bool _needsMeasure = true;
    private bool _ready;
    private float _windX = 1f;

    public string Id => "snap";
    public string Name => Loc.T("Style.Snap");
    public string Glyph => "🧤";
    public double DurationSeconds => Duration;

    public void Begin(bool appearing) => _needsMeasure = true;

    public void Transform(Mat person, Mat weights, in TeleportFrame frame)
    {
        if (_needsMeasure)
        {
            Measure(person, weights);
            _needsMeasure = false;
            _ready = true;
        }

        float s = Front(frame.Progress);

        _order.ConvertTo(_alive, MatType.CV_32F, 1.0 / FrontSoftness, -s / FrontSoftness);
        Cv2.Threshold(_alive, _alive, 0, 0, ThresholdTypes.Tozero);
        Cv2.Threshold(_alive, _alive, 1, 1, ThresholdTypes.Trunc);
        Cv2.Multiply(weights, _alive, weights);

        _order.ConvertTo(_tint, MatType.CV_32F, -AshStrength / AshBand, AshStrength * (1 + s / AshBand));
        Cv2.Threshold(_tint, _tint, 0, 0, ThresholdTypes.Tozero);
        Cv2.Threshold(_tint, _tint, AshStrength, AshStrength, ThresholdTypes.Trunc);
        _tint.ConvertTo(_inverse, MatType.CV_32F, -1.0, 1.0);
        Cv2.BlendLinear(_ash, person, _tint, _inverse, person);
    }

    public void Overlay(Mat output, in TeleportFrame frame)
    {
        if (frame.IsHidden || !_ready) return;

        float p = frame.Progress;
        float endFade = 1f - Smooth((p - EndFadeFrom) / (1f - EndFadeFrom));
        if (endFade <= 0.01f) return;

        Array.Clear(_colorBuffer);
        Array.Clear(_alphaBuffer);
        bool any = false;

        foreach (var particle in _particles)
        {
            float released = FrontFrom + particle.Order * FrontLength;
            float age = (p - released) * (float)Duration;
            if (age <= 0 || age >= particle.Life) continue;

            float x = particle.X + _windX * particle.Speed * age + particle.Curl * MathF.Sin(age * particle.Wobble + particle.Phase);
            float y = particle.Y - particle.Lift * age - 25f * age * age + particle.Curl * 0.6f * MathF.Cos(age * particle.Wobble * 1.3f + particle.Phase);
            float alpha = (1f - age / particle.Life) * endFade;
            float ash = Math.Min(1f, 0.6f + age * 1.5f);
            int size = age < BigFor ? 2 : 1;

            int px = (int)x, py = (int)y;
            for (int dy = 0; dy < size; dy++)
                for (int dx = 0; dx < size; dx++)
                {
                    int xx = px + dx, yy = py + dy;
                    if (xx < 0 || yy < 0 || xx >= W || yy >= H) continue;
                    int i = yy * W + xx;
                    if (_alphaBuffer[i] >= alpha) continue;
                    _alphaBuffer[i] = alpha;
                    _colorBuffer[i * 3] = particle.B * (1 - ash) + AshColor[0] * ash;
                    _colorBuffer[i * 3 + 1] = particle.G * (1 - ash) + AshColor[1] * ash;
                    _colorBuffer[i * 3 + 2] = particle.R * (1 - ash) + AshColor[2] * ash;
                    any = true;
                }
        }

        if (!any) return;

        Marshal.Copy(_colorBuffer, 0, _dustColor.Data, _colorBuffer.Length);
        Marshal.Copy(_alphaBuffer, 0, _dustAlpha.Data, _alphaBuffer.Length);
        _dustColor.ConvertTo(_dustColor8, MatType.CV_8UC3);
        _dustAlpha.ConvertTo(_inverse, MatType.CV_32F, -1.0, 1.0);
        Cv2.BlendLinear(_dustColor8, output, _dustAlpha, _inverse, output);
    }

    private void Measure(Mat person, Mat weights)
    {
        var bounds = PersonBounds.Measure(weights);
        bool fromLeft = _random.NextDouble() < 0.5;
        _windX = fromLeft ? 1f : -1f;

        int w = W / MapScale, h = H / MapScale;
        var noise = new Fbm(4, 3, 3, _random.Next(1, 1_000_000));
        var order = new float[w * h];
        float left = bounds.CenterX - bounds.Width / 2f;
        float width = Math.Max(1f, bounds.Width);
        float height = Math.Max(1f, bounds.Height);
        float min = float.MaxValue, max = float.MinValue;

        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float side = Math.Clamp((x * MapScale - left) / width, 0f, 1f);
                if (!fromLeft) side = 1f - side;
                float up = Math.Clamp((y * MapScale - bounds.Top) / height, 0f, 1f);
                float value = SideWeight * side + NoiseWeight * noise.At((float)x / w, (float)y / h) + HeadStart * up;
                order[y * w + x] = value;
                if (y * MapScale >= bounds.Top && y * MapScale <= bounds.Bottom && x * MapScale >= left && x * MapScale <= left + width)
                {
                    min = Math.Min(min, value);
                    max = Math.Max(max, value);
                }
            }

        if (max <= min) { min = 0; max = 1; }
        for (int i = 0; i < order.Length; i++)
            order[i] = (order[i] - min) / (max - min);

        using (var small = Mat.FromPixelData(h, w, MatType.CV_32FC1, order))
            Cv2.Resize(small, _order, new Size(W, H), 0, 0, InterpolationFlags.Linear);

        Marshal.Copy(_order.Data, _orderValues, 0, _orderValues.Length);
        Marshal.Copy(person.Data, _pixels, 0, _pixels.Length);
        Marshal.Copy(weights.Data, _weights, 0, _weights.Length);

        var particles = new List<Particle>();
        for (int y = 0; y < H; y += Step)
            for (int x = 0; x < W; x += Step)
            {
                int i = y * W + x;
                if (_weights[i] < 0.5f) continue;
                particles.Add(new Particle(
                    x + Next(0, Step), y + Next(0, Step),
                    _pixels[i * 3], _pixels[i * 3 + 1], _pixels[i * 3 + 2],
                    Math.Clamp(_orderValues[i] + Next(-0.02f, 0.02f), 0f, 1f),
                    Next(MinLife, MaxLife),
                    Next(140f, 320f),
                    Next(40f, 140f),
                    Next(4f, 18f),
                    Next(3f, 8f),
                    Next(0f, MathF.Tau)));
            }

        _particles = [.. particles];
    }

    private static float Front(float progress) => -FrontSoftness + (progress - FrontFrom) / FrontLength * (1f + 2f * FrontSoftness);

    private float Next(float min, float max) => min + (float)_random.NextDouble() * (max - min);

    private static float Smooth(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    public void Dispose()
    {
        foreach (var mat in new[] { _order, _alive, _tint, _inverse, _ash, _dustColor, _dustColor8, _dustAlpha })
            mat.Dispose();
    }

    private readonly record struct Particle(
        float X, float Y, byte B, byte G, byte R, float Order, float Life, float Speed, float Lift, float Curl, float Wobble, float Phase);
}
