using System.Runtime.InteropServices;

using OpenCvSharp;

using Vision.Desktop.Core.Video;
using Vision.Desktop.Core.Localization;

namespace Vision.Desktop.Core.Effects.Teleport.Styles;

public sealed class SandTeleportStyle : ITeleportStyle
{
    private const double Duration = 2.8;
    private const float CoatLength = 0.4f;
    private const float CoatSoftness = 10f;
    private const float WaveHeight = 0.06f;
    private const float CollapseFrom = 0.5f;
    private const float CollapseLength = 0.35f;
    private const float CollapseSoftness = 0.03f;
    private const float CollapseNoise = 0.15f;
    private const float PileSinkFrom = 0.85f;
    private const float Gravity = 1400f;
    private const int Step = 3;
    private const int StreamCount = 700;
    private const float StreamLife = 0.25f;

    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;
    private const int MapScale = 4;

    private static readonly Scalar SandBase = new(92, 162, 205);
    private static readonly float[] SandColor = [92, 162, 205];

    private readonly Random _random = new();
    private readonly Mat _gridY = new(H, W, MatType.CV_32FC1);
    private readonly Mat _grain = new(H, W, MatType.CV_32FC1);
    private readonly Mat _order = new();
    private readonly Mat _line = new(1, W, MatType.CV_32FC1);
    private readonly Mat _lineRows = new();
    private readonly Mat _coat = new();
    private readonly Mat _alive = new();
    private readonly Mat _gray = new();
    private readonly Mat _shade = new();
    private readonly Mat _shade3 = new();
    private readonly Mat _sand = new();
    private readonly Mat _sand8 = new();
    private readonly Mat _inverse = new();
    private readonly Mat _dustColor = new(H, W, MatType.CV_32FC3);
    private readonly Mat _dustColor8 = new();
    private readonly Mat _dustAlpha = new(H, W, MatType.CV_32FC1);
    private readonly float[] _lineValues = new float[W];
    private readonly float[] _colorBuffer = new float[W * H * 3];
    private readonly float[] _alphaBuffer = new float[W * H];
    private readonly float[] _weights = new float[W * H];
    private readonly float[] _orderValues = new float[W * H];

    private Grain[] _grains = [];
    private SandStream[] _streams = [];
    private Fbm _wave = new(6, 4, 3, 1);
    private PersonBounds _bounds = PersonBounds.Default;
    private float _ground = H;
    private volatile bool _needsMeasure = true;
    private bool _ready;

    public SandTeleportStyle()
    {
        var rows = new float[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
                rows[y * W + x] = y;
        Marshal.Copy(rows, 0, _gridY.Data, rows.Length);

        Cv2.Randu(_grain, Scalar.All(0), Scalar.All(1));
        Cv2.GaussianBlur(_grain, _grain, new Size(0, 0), 0.7);
        _grain.ConvertTo(_grain, MatType.CV_32F, 0.6, 0.7);
    }

    public string Id => "sand";
    public string Name => Loc.T("Style.Sand");
    public string Glyph => "⏳";
    public double DurationSeconds => Duration;

    public void Begin(bool appearing) => _needsMeasure = true;

    public void Transform(Mat person, Mat weights, in TeleportFrame frame)
    {
        if (_needsMeasure)
        {
            Measure(weights);
            _needsMeasure = false;
            _ready = true;
        }

        float p = frame.Progress;
        if (p <= 0.001f) return;

        float height = Math.Max(80f, _bounds.Bottom - _bounds.Top);
        float front = _bounds.Bottom + 0.05f * height - Smooth(p / CoatLength) * height * 1.2f;
        for (int x = 0; x < W; x++)
            _lineValues[x] = front + (_wave.At((float)x / W, p * 3f) - 0.5f) * 2f * WaveHeight * height;
        Marshal.Copy(_lineValues, 0, _line.Data, W);
        Cv2.Repeat(_line, H, 1, _lineRows);

        Cv2.Subtract(_gridY, _lineRows, _coat);
        _coat.ConvertTo(_coat, MatType.CV_32F, 1.0 / CoatSoftness, 0.5);
        Cv2.Threshold(_coat, _coat, 0, 0, ThresholdTypes.Tozero);
        Cv2.Threshold(_coat, _coat, 1, 1, ThresholdTypes.Trunc);

        Cv2.CvtColor(person, _gray, ColorConversionCodes.BGR2GRAY);
        _gray.ConvertTo(_shade, MatType.CV_32F, 0.7 / 255, 0.45);
        Cv2.Multiply(_shade, _grain, _shade);
        Cv2.CvtColor(_shade, _shade3, ColorConversionCodes.GRAY2BGR);
        Cv2.Multiply(_shade3, SandBase, _sand);
        _sand.ConvertTo(_sand8, MatType.CV_8UC3);
        _coat.ConvertTo(_inverse, MatType.CV_32F, -1.0, 1.0);
        Cv2.BlendLinear(_sand8, person, _coat, _inverse, person);

        float fall = Collapse(p);
        _order.ConvertTo(_alive, MatType.CV_32F, 1.0 / CollapseSoftness, -fall / CollapseSoftness);
        Cv2.Threshold(_alive, _alive, 0, 0, ThresholdTypes.Tozero);
        Cv2.Threshold(_alive, _alive, 1, 1, ThresholdTypes.Trunc);
        Cv2.Multiply(weights, _alive, weights);
    }

    public void Overlay(Mat output, in TeleportFrame frame)
    {
        if (frame.IsHidden || !_ready) return;

        float p = frame.Progress;
        DrawPile(output, p);

        Array.Clear(_colorBuffer);
        Array.Clear(_alphaBuffer);
        bool any = false;

        foreach (var grain in _grains)
        {
            float released = CollapseFrom + grain.Order * CollapseLength;
            float age = (p - released) * (float)Duration;
            if (age <= 0) continue;

            float y = grain.Y + 0.5f * Gravity * age * age;
            if (y >= _ground) continue;
            float x = grain.X + grain.Drift * age;
            any |= Plot(x, y, 2, 1f, grain.Tone);
        }

        float height = Math.Max(80f, _bounds.Bottom - _bounds.Top);
        float coatFade = 1f - Smooth((p - CoatLength) / 0.1f);
        if (coatFade > 0.01f)
        {
            foreach (var stream in _streams)
            {
                float age = p - stream.Start;
                if (age <= 0 || age >= StreamLife) continue;

                float t = age / StreamLife;
                float angle = stream.Angle + stream.Spin * t;
                float radius = stream.Radius * Math.Max(120f, _bounds.Width) * (1f - 0.4f * t);
                float x = _bounds.CenterX + radius * MathF.Cos(angle);
                float y = _ground - t * height * stream.Rise;
                float alpha = MathF.Sin(MathF.PI * t) * coatFade;
                any |= Plot(x, y, 2, alpha, stream.Tone);
            }
        }

        if (!any) return;

        Marshal.Copy(_colorBuffer, 0, _dustColor.Data, _colorBuffer.Length);
        Marshal.Copy(_alphaBuffer, 0, _dustAlpha.Data, _alphaBuffer.Length);
        _dustColor.ConvertTo(_dustColor8, MatType.CV_8UC3);
        _dustAlpha.ConvertTo(_inverse, MatType.CV_32F, -1.0, 1.0);
        Cv2.BlendLinear(_dustColor8, output, _dustAlpha, _inverse, output);
    }

    private bool Plot(float x, float y, int size, float alpha, float tone)
    {
        bool any = false;
        int px = (int)x, py = (int)y;
        for (int dy = 0; dy < size; dy++)
            for (int dx = 0; dx < size; dx++)
            {
                int xx = px + dx, yy = py + dy;
                if (xx < 0 || yy < 0 || xx >= W || yy >= H) continue;
                int i = yy * W + xx;
                if (_alphaBuffer[i] >= alpha) continue;
                _alphaBuffer[i] = alpha;
                for (int c = 0; c < 3; c++)
                    _colorBuffer[i * 3 + c] = SandColor[c] * tone;
                any = true;
            }
        return any;
    }

    private void DrawPile(Mat output, float p)
    {
        if (_ground >= H - 2) return;

        float amount = Smooth((p - CollapseFrom) / CollapseLength) * (1f - Smooth((p - PileSinkFrom) / (1f - PileSinkFrom)));
        if (amount <= 0.01f) return;

        float width = Math.Max(120f, _bounds.Width) * 0.55f;
        int pileHeight = (int)(Math.Max(80f, _bounds.Bottom - _bounds.Top) * 0.12f * amount);
        if (pileHeight < 2) return;

        var center = new Point((int)_bounds.CenterX, (int)_ground);
        var axes = new Size((int)(width * (0.6f + 0.4f * amount)), pileHeight);
        Cv2.Ellipse(output, center, axes, 0, 180, 360, new Scalar(SandColor[0] * 0.85, SandColor[1] * 0.85, SandColor[2] * 0.85), -1, LineTypes.AntiAlias);
        Cv2.Ellipse(output, new Point(center.X - axes.Width / 5, center.Y), new Size(axes.Width * 2 / 3, axes.Height * 4 / 5), 0, 180, 360,
            new Scalar(SandColor[0], SandColor[1], SandColor[2]), -1, LineTypes.AntiAlias);
    }

    private void Measure(Mat weights)
    {
        _bounds = PersonBounds.Measure(weights);
        _ground = Math.Min(H - 2, _bounds.Bottom);
        _wave = new Fbm(6, 4, 3, _random.Next(1, 1_000_000));

        int w = W / MapScale, h = H / MapScale;
        var noise = new Fbm(5, 3, 3, _random.Next(1, 1_000_000));
        var order = new float[w * h];
        float height = Math.Max(1f, _bounds.Bottom - _bounds.Top);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float down = (y * MapScale - _bounds.Top) / height;
                order[y * w + x] = Math.Clamp(down * (1f - CollapseNoise) + CollapseNoise * noise.At((float)x / w, (float)y / h), 0f, 1f);
            }

        using (var small = Mat.FromPixelData(h, w, MatType.CV_32FC1, order))
            Cv2.Resize(small, _order, new Size(W, H), 0, 0, InterpolationFlags.Linear);

        Marshal.Copy(_order.Data, _orderValues, 0, _orderValues.Length);
        Marshal.Copy(weights.Data, _weights, 0, _weights.Length);

        var grains = new List<Grain>();
        for (int y = 0; y < H; y += Step)
            for (int x = 0; x < W; x += Step)
            {
                int i = y * W + x;
                if (_weights[i] < 0.5f) continue;
                grains.Add(new Grain(x + Next(0, Step), y + Next(0, Step),
                    Math.Clamp(_orderValues[i] + Next(-0.02f, 0.02f), 0f, 1f), Next(-40f, 40f), Next(0.7f, 1.15f)));
            }
        _grains = [.. grains];

        _streams = new SandStream[StreamCount];
        for (int i = 0; i < StreamCount; i++)
            _streams[i] = new SandStream(Next(0f, MathF.Tau), Next(0.3f, 0.65f), Next(2f, 5f), Next(0f, CoatLength - StreamLife * 0.5f),
                Next(0.6f, 1.15f), Next(0.7f, 1.15f));
    }

    private static float Collapse(float progress) => -CollapseSoftness + (progress - CollapseFrom) / CollapseLength * (1f + 2f * CollapseSoftness);

    private float Next(float min, float max) => min + (float)_random.NextDouble() * (max - min);

    private static float Smooth(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    public void Dispose()
    {
        foreach (var mat in new[] { _gridY, _grain, _order, _line, _lineRows, _coat, _alive, _gray, _shade, _shade3, _sand, _sand8,
                                    _inverse, _dustColor, _dustColor8, _dustAlpha })
            mat.Dispose();
    }

    private readonly record struct Grain(float X, float Y, float Order, float Drift, float Tone);

    private readonly record struct SandStream(float Angle, float Radius, float Spin, float Start, float Rise, float Tone);
}
