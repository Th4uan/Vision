using OpenCvSharp;

using Vision.Desktop.Core.Video;
using Vision.Desktop.Core.Localization;

namespace Vision.Desktop.Core.Effects.Teleport.Styles;

public sealed class SmokeBurstTeleportStyle : IColoredTeleportStyle
{
    private const double Duration = 1.2;
    private const float SwapAt = 0.1f;
    private const float EmergeLength = 0.12f;
    private const float Darken = 0.75f;
    private const float Squeeze = 0.12f;
    private const float PuffGrow = 0.07f;
    private const int PuffCount = 28;
    private const int SplashCount = 12;
    private const float Drag = 5f;
    private const float Buoyancy = 120f;
    private const float Swell = 1.3f;
    private const float HeightScale = 40f;
    private const float Thickness = 2.2f;
    private const float Curl = 8f;
    private const float CurlGrowth = 50f;
    private const float Relief = 6f;
    private const float DissolveFrom = 0.25f;
    private const float Softness = 0.45f;
    private const float EndFadeFrom = 0.85f;
    private const float MaxOpacity = 0.95f;
    private const float FlashAt = 0.06f;
    private const float FlashLength = 0.05f;
    private const float FlashStrength = 0.6f;

    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;
    private const int SmokeScale = 2;
    private const int SmallW = W / SmokeScale;
    private const int SmallH = H / SmokeScale;
    private const int Margin = 200;
    private const int SphereSize = 64;

    public static IReadOnlyList<BeamColor> Palette { get; } =
    [
        new("purple", "Color.Purple", new Scalar(140, 50, 120)),
        new("red", "Color.Red", new Scalar(40, 40, 200)),
        new("black", "Color.Black", new Scalar(30, 30, 30)),
        new("blue", "Color.Blue", new Scalar(200, 100, 30)),
        new("green", "Color.Green", new Scalar(50, 170, 40)),
        new("white", "Color.White", new Scalar(235, 235, 240)),
    ];

    private static readonly Dictionary<string, SmokeTone> Tones = new()
    {
        ["purple"] = new(new Scalar(34, 10, 24), new Scalar(120, 70, 110), new Scalar(230, 90, 210)),
        ["red"] = new(new Scalar(10, 6, 40), new Scalar(60, 50, 170), new Scalar(40, 120, 255)),
        ["black"] = new(new Scalar(12, 12, 14), new Scalar(70, 70, 76), new Scalar(120, 120, 140)),
        ["blue"] = new(new Scalar(40, 16, 6), new Scalar(170, 100, 50), new Scalar(255, 170, 60)),
        ["green"] = new(new Scalar(10, 30, 8), new Scalar(70, 150, 60), new Scalar(100, 255, 120)),
        ["white"] = new(new Scalar(120, 120, 126), new Scalar(245, 245, 250), new Scalar(255, 255, 255)),
    };

    private readonly Random _random = new();
    private readonly Mat _textureA;
    private readonly Mat _textureB;
    private readonly Mat _dissolve;
    private readonly Mat _curlX;
    private readonly Mat _curlY;
    private readonly Mat _gridX = new();
    private readonly Mat _gridY = new();
    private readonly Mat _sphere;
    private readonly Mat _patch = new();
    private readonly Mat _height = new(SmallH, SmallW, MatType.CV_32FC1);
    private readonly Mat _mapX = new();
    private readonly Mat _mapY = new();
    private readonly Mat _warped = new();
    private readonly Mat _mask = new();
    private readonly Mat _texture = new();
    private readonly Mat _slope = new(SmallH, SmallW, MatType.CV_32FC1);
    private readonly Mat _light = new();
    private readonly Mat _density = new();
    private readonly Mat _work = new();
    private readonly Mat _alpha = new();
    private readonly Mat _light3 = new();
    private readonly Mat _glow3 = new();
    private readonly Mat _color = new();
    private readonly Mat _color8 = new();
    private readonly Mat _colorFull = new();
    private readonly Mat _alphaFull = new();
    private readonly Mat _inverse = new();
    private readonly Mat _shaded = new();
    private readonly Mat _squeezed = new();

    private Puff[] _puffs = [];
    private volatile BeamColor _selected = Palette[0];
    private volatile bool _needsMeasure = true;
    private bool _ready;
    private PersonBounds _bounds = PersonBounds.Default;

    public SmokeBurstTeleportStyle()
    {
        int tw = SmallW + Margin, th = SmallH + Margin;
        _textureA = Mix(Noise(tw / 14, th / 14, tw, th), 0.55, Noise(tw / 5, th / 5, tw, th), 0.45);
        _textureB = Mix(Noise(tw / 10, th / 10, tw, th), 0.6, Noise(tw / 4, th / 4, tw, th), 0.4);
        _dissolve = Mix(Noise(SmallW / 24, SmallH / 24, SmallW, SmallH), 0.7, Noise(SmallW / 8, SmallH / 8, SmallW, SmallH), 0.3);
        _curlX = Noise(SmallW / 40, SmallH / 40, SmallW, SmallH);
        _curlY = Noise(SmallW / 40, SmallH / 40, SmallW, SmallH);
        _curlX.ConvertTo(_curlX, MatType.CV_32F, 2.0, -1.0);
        _curlY.ConvertTo(_curlY, MatType.CV_32F, 2.0, -1.0);

        var xs = new float[SmallW * SmallH];
        var ys = new float[SmallW * SmallH];
        for (int y = 0; y < SmallH; y++)
            for (int x = 0; x < SmallW; x++)
            {
                xs[y * SmallW + x] = x;
                ys[y * SmallW + x] = y;
            }
        using (var gx = Mat.FromPixelData(SmallH, SmallW, MatType.CV_32FC1, xs)) gx.CopyTo(_gridX);
        using (var gy = Mat.FromPixelData(SmallH, SmallW, MatType.CV_32FC1, ys)) gy.CopyTo(_gridY);

        var sphere = new float[SphereSize * SphereSize];
        for (int y = 0; y < SphereSize; y++)
            for (int x = 0; x < SphereSize; x++)
            {
                float dx = (x + 0.5f - SphereSize / 2f) / (SphereSize / 2f);
                float dy = (y + 0.5f - SphereSize / 2f) / (SphereSize / 2f);
                sphere[y * SphereSize + x] = MathF.Sqrt(Math.Max(0f, 1f - dx * dx - dy * dy));
            }
        using (var s = Mat.FromPixelData(SphereSize, SphereSize, MatType.CV_32FC1, sphere)) _sphere = s.Clone();
    }

    public string Id => "bamf";
    public string Name => Loc.T("Style.SmokeBurst");
    public string Glyph => "🌫";
    public double DurationSeconds => Duration;
    public string ColorTitleKey => "Ui.SmokeColor";
    public IReadOnlyList<BeamColor> Colors => Palette;

    public BeamColor Color
    {
        get => _selected;
        set => _selected = value;
    }

    public void Begin(bool appearing) => _needsMeasure = true;

    public void Transform(Mat person, Mat weights, in TeleportFrame frame)
    {
        if (_needsMeasure)
        {
            _bounds = PersonBounds.Measure(weights);
            Spawn();
            _needsMeasure = false;
            _ready = true;
        }

        float t = Elapsed(frame);
        bool personVisible = frame.IsAppearing ? t >= SwapAt : t < SwapAt;
        if (!personVisible)
        {
            weights.SetTo(Scalar.All(0));
            return;
        }

        float d = frame.IsAppearing ? 1f - Math.Clamp((t - SwapAt) / EmergeLength, 0f, 1f) : Math.Clamp(t / SwapAt, 0f, 1f);
        d = Smooth(d);
        if (d <= 0.001f) return;

        var tone = Tone();
        person.ConvertTo(_shaded, MatType.CV_8UC3, 1.0 - Darken * d);
        Cv2.Add(_shaded, Scale(tone.Base, Darken * d), person);

        float scale = 1f - Squeeze * d;
        var center = new Point2f(_bounds.CenterX, _bounds.Top + _bounds.Height * 0.5f);
        using var matrix = Cv2.GetRotationMatrix2D(center, 0, scale);
        Cv2.WarpAffine(person, _squeezed, matrix, person.Size(), InterpolationFlags.Linear, BorderTypes.Constant, Scalar.All(0));
        _squeezed.CopyTo(person);
        Cv2.WarpAffine(weights, _squeezed, matrix, weights.Size(), InterpolationFlags.Linear, BorderTypes.Constant, Scalar.All(0));
        _squeezed.CopyTo(weights);
    }

    public void Overlay(Mat output, in TeleportFrame frame)
    {
        if (frame.IsHidden || !_ready) return;

        float t = Elapsed(frame);
        float dissolve = Smooth((t - DissolveFrom) / (1f - DissolveFrom));
        if (dissolve >= 0.999f) return;

        if (!DrawPuffs(t)) return;

        float curl = Curl + CurlGrowth * t;
        Cv2.ScaleAdd(_curlX, curl, _gridX, _mapX);
        Cv2.ScaleAdd(_curlY, curl, _gridY, _mapY);
        Cv2.Remap(_height, _warped, _mapX, _mapY, InterpolationFlags.Linear, BorderTypes.Constant, Scalar.All(0));
        Cv2.GaussianBlur(_warped, _warped, new Size(0, 0), 2.5);

        _warped.ConvertTo(_mask, MatType.CV_32F, Thickness);
        Cv2.Threshold(_mask, _mask, 1, 1, ThresholdTypes.Trunc);
        Cv2.GaussianBlur(_mask, _mask, new Size(0, 0), 5);

        using (var a = new Mat(_textureA, new Rect((int)(30 + t * 40), (int)(120 - t * 100), SmallW, SmallH)))
        using (var b = new Mat(_textureB, new Rect((int)(150 - t * 60), (int)(130 - t * 80), SmallW, SmallH)))
            Cv2.AddWeighted(a, 0.55, b, 0.45, 0, _texture);

        _slope.SetTo(Scalar.All(0));
        using (var upper = new Mat(_warped, new Rect(0, 0, SmallW - 2, SmallH - 2)))
        using (var lower = new Mat(_warped, new Rect(2, 2, SmallW - 2, SmallH - 2)))
        using (var inner = new Mat(_slope, new Rect(1, 1, SmallW - 2, SmallH - 2)))
            Cv2.Subtract(upper, lower, inner);

        Cv2.AddWeighted(_slope, Relief, _texture, 0.45, 0.125, _light);
        Cv2.Threshold(_light, _light, 1, 1, ThresholdTypes.Trunc);
        Cv2.Threshold(_light, _light, 0, 0, ThresholdTypes.Tozero);

        _texture.ConvertTo(_work, MatType.CV_32F, 0.7, 0.45);
        Cv2.Multiply(_mask, _work, _density);
        _dissolve.ConvertTo(_work, MatType.CV_32F, 0.9 * dissolve, 0.5 * dissolve);
        Cv2.Subtract(_density, _work, _alpha);
        _alpha.ConvertTo(_alpha, MatType.CV_32F, 1.0 / Softness);
        Cv2.Threshold(_alpha, _alpha, 0, 0, ThresholdTypes.Tozero);
        Cv2.Threshold(_alpha, _alpha, 1, 1, ThresholdTypes.Trunc);
        float fade = 1f - Smooth((t - EndFadeFrom) / (1f - EndFadeFrom));
        _alpha.ConvertTo(_alpha, MatType.CV_32F, MaxOpacity * (1f - 0.5f * dissolve) * fade);

        var tone = Tone();
        Cv2.CvtColor(_light, _light3, ColorConversionCodes.GRAY2BGR);
        Cv2.Multiply(_light3, Difference(tone.Highlight, tone.Base), _color);
        Cv2.Add(_color, tone.Base, _color);

        float flash = MathF.Exp(-Sq((t - FlashAt) / FlashLength)) * FlashStrength;
        if (flash > 0.01f)
        {
            _texture.ConvertTo(_work, MatType.CV_32F, 0.6 * flash, 0.4 * flash);
            Cv2.Multiply(_work, _mask, _work);
            Cv2.CvtColor(_work, _glow3, ColorConversionCodes.GRAY2BGR);
            Cv2.Multiply(_glow3, tone.Ember, _glow3);
            Cv2.Add(_color, _glow3, _color);
        }

        _color.ConvertTo(_color8, MatType.CV_8UC3);
        Cv2.Resize(_color8, _colorFull, output.Size(), 0, 0, InterpolationFlags.Linear);
        Cv2.Resize(_alpha, _alphaFull, output.Size(), 0, 0, InterpolationFlags.Linear);
        _alphaFull.ConvertTo(_inverse, MatType.CV_32F, -1.0, 1.0);
        Cv2.BlendLinear(_colorFull, output, _alphaFull, _inverse, output);
    }

    private bool DrawPuffs(float t)
    {
        _height.SetTo(Scalar.All(0));
        bool any = false;
        float travel = (1f - MathF.Exp(-Drag * t)) / Drag;

        foreach (var puff in _puffs)
        {
            float grow = EaseOut((t - puff.Delay) / PuffGrow);
            if (grow <= 0) continue;

            float radius = puff.Radius * grow * (1f + Swell * t) / SmokeScale;
            float x = (puff.Origin.X + puff.Direction.X * puff.Speed * travel) / SmokeScale;
            float y = (puff.Origin.Y + puff.Direction.Y * puff.Speed * travel - Buoyancy * t * t) / SmokeScale;
            int size = Math.Max(2, (int)(radius * 2));
            int x0 = (int)(x - size / 2f), y0 = (int)(y - size / 2f);
            var target = new Rect(x0, y0, size, size) & new Rect(0, 0, SmallW, SmallH);
            if (target.Width <= 0 || target.Height <= 0) continue;

            Cv2.Resize(_sphere, _patch, new Size(size, size), 0, 0, InterpolationFlags.Linear);
            using var source = new Mat(_patch, new Rect(target.X - x0, target.Y - y0, target.Width, target.Height));
            using var scaled = new Mat();
            source.ConvertTo(scaled, MatType.CV_32F, radius / HeightScale);
            using var region = new Mat(_height, target);
            Cv2.Max(region, scaled, region);
            any = true;
        }

        return any;
    }

    private void Spawn()
    {
        float height = Math.Max(120f, _bounds.Height);
        _puffs = new Puff[PuffCount + SplashCount];
        for (int i = 0; i < _puffs.Length; i++)
        {
            bool splash = i >= PuffCount;
            double angle = _random.NextDouble() * Math.PI * 2;
            float distance = MathF.Pow((float)_random.NextDouble(), 0.6f);
            _puffs[i] = new Puff(
                new Point2f(
                    _bounds.CenterX + (float)Math.Cos(angle) * distance * _bounds.Width * 0.5f,
                    _bounds.Top + height * 0.5f + (float)Math.Sin(angle) * distance * height * 0.42f),
                new Point2f((float)Math.Cos(angle), (float)Math.Sin(angle) - 0.3f),
                (splash ? Next(0.05f, 0.09f) : Next(0.09f, 0.19f)) * height,
                splash ? Next(300f, 500f) : Next(100f, 320f),
                Next(0f, 0.05f));
        }
    }

    private SmokeTone Tone() => Tones.GetValueOrDefault(_selected.Id, Tones["purple"]);

    private static Mat Noise(int cellsX, int cellsY, int width, int height)
    {
        using var cells = new Mat(Math.Max(2, cellsY), Math.Max(2, cellsX), MatType.CV_32FC1);
        Cv2.Randu(cells, Scalar.All(0), Scalar.All(1));
        var result = new Mat();
        Cv2.Resize(cells, result, new Size(width, height), 0, 0, InterpolationFlags.Cubic);
        return result;
    }

    private static Mat Mix(Mat a, double weightA, Mat b, double weightB)
    {
        var result = new Mat();
        Cv2.AddWeighted(a, weightA, b, weightB, 0, result);
        a.Dispose();
        b.Dispose();
        return result;
    }

    private static float Elapsed(in TeleportFrame frame) => frame.IsAppearing ? 1f - frame.Progress : frame.Progress;

    private float Next(float min, float max) => min + (float)_random.NextDouble() * (max - min);

    private static float Sq(float v) => v * v;

    private static Scalar Scale(Scalar c, double k) => new(c.Val0 * k, c.Val1 * k, c.Val2 * k);

    private static Scalar Difference(Scalar a, Scalar b) => new(a.Val0 - b.Val0, a.Val1 - b.Val1, a.Val2 - b.Val2);

    private static float Smooth(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    private static float EaseOut(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        float u = 1f - t;
        return 1f - u * u * u;
    }

    public void Dispose()
    {
        foreach (var mat in new[] { _textureA, _textureB, _dissolve, _curlX, _curlY, _gridX, _gridY, _sphere, _patch, _height, _mapX, _mapY,
                                    _warped, _mask, _texture, _slope, _light, _density, _work, _alpha, _light3, _glow3, _color, _color8,
                                    _colorFull, _alphaFull, _inverse, _shaded, _squeezed })
            mat.Dispose();
    }

    private readonly record struct Puff(Point2f Origin, Point2f Direction, float Radius, float Speed, float Delay);

    private readonly record struct SmokeTone(Scalar Base, Scalar Highlight, Scalar Ember);
}
