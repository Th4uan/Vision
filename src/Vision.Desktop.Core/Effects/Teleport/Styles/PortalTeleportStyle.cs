using System.Collections.Concurrent;
using System.Diagnostics;

using OpenCvSharp;

using Vision.Desktop.Core.Effects.Teleport.Portal;
using Vision.Desktop.Core.Video;
using Vision.Desktop.Core.Localization;

namespace Vision.Desktop.Core.Effects.Teleport.Styles;

public sealed class PortalTeleportStyle : IColoredTeleportStyle
{
    private const double Duration = 2.8;
    private const float OpenLength = 0.4f;
    private const float ClipLength = 0.04f;
    private const float CloseFrom = 0.72f;
    private const float CloseLength = 0.25f;
    private const float AppearOpenLength = 0.45f;
    private const float SettleFrom = 0.5f;
    private const float SettleLength = 0.35f;
    private const float Spin = 5.0f;
    private const int SparkCount = 900;
    private const float WidthFactor = 0.8f;
    private const float HeightFactor = 0.64f;
    private const float MinWidth = 220f;
    private const int RingThickness = 4;
    private const float SparkTail = 12f;
    private const float SparkFall = 40f;
    private const float EdgeSoftness = 1.5f;

    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;
    private const int GlowScale = 4;
    private const int MaskScale = 4;

    public const string CustomId = "custom";

    private static readonly Scalar SparkColor = new(40, 150, 255);
    private static readonly Scalar RingColor = new(60, 170, 255);

    public static IReadOnlyList<BeamColor> Palette { get; } =
    [
        new("mountains", "Scene.Mountains", new Scalar(190, 150, 110)),
        new("desert", "Scene.Desert", new Scalar(80, 150, 230)),
        new("ocean", "Scene.Ocean", new Scalar(150, 100, 60)),
        new("city", "Scene.City", new Scalar(90, 40, 20)),
        new("space", "Scene.Space", new Scalar(120, 40, 90)),
        new(CustomId, "Scene.Custom", new Scalar(128, 128, 128)),
    ];

    private readonly ConcurrentDictionary<string, Lazy<Mat>> _scenes = new();
    private readonly Random _random = new();
    private readonly Stopwatch _clock = new();
    private readonly Mat _sparks = new(H, W, MatType.CV_8UC3);
    private readonly Mat _glowSmall = new();
    private readonly Mat _glow = new();
    private readonly Mat _maskSmall = new(H / MaskScale, W / MaskScale, MatType.CV_32FC1);
    private readonly Mat _mask = new();
    private readonly Mat _blend = new();
    private readonly Mat _inverse = new();
    private readonly Mat _person = new();
    private readonly Spark[] _particles = new Spark[SparkCount];

    private volatile BeamColor _scene = Palette[0];
    private volatile string? _customImage;
    private volatile bool _needsMeasure = true;
    private bool _ready;
    private bool _hasPerson;
    private PersonBounds _bounds = PersonBounds.Default;

    public PortalTeleportStyle()
    {
        for (int i = 0; i < SparkCount; i++)
        {
            _particles[i] = new Spark(
                Next(0f, MathF.Tau),
                Next(0f, 1f),
                Next(1.2f, 2.5f),
                Next(30f, 110f),
                Next(-0.2f, 0.6f),
                Gaussian());
        }
    }

    public string Id => "portal";
    public string Name => Loc.T("Style.Portal");
    public string Glyph => "⭕";
    public double DurationSeconds => Duration;
    public string ColorTitleKey => "Ui.PortalScene";
    public IReadOnlyList<BeamColor> Colors => Palette;
    public bool WarpsBackground => true;

    public BeamColor Color
    {
        get => _scene;
        set
        {
            _scene = value;
            Task.Run(() => SceneFor(value.Id));
        }
    }

    public string? CustomImage
    {
        get => _customImage;
        set
        {
            _customImage = value;
            if (_scenes.TryRemove(CustomId, out var old) && old.IsValueCreated)
                old.Value.Dispose();
            if (_scene.Id == CustomId)
                Task.Run(() => SceneFor(CustomId));
        }
    }

    public void Begin(bool appearing)
    {
        _needsMeasure = true;
        _clock.Restart();
    }

    public void Transform(Mat person, Mat weights, in TeleportFrame frame)
    {
        if (_needsMeasure)
        {
            _bounds = PersonBounds.Measure(weights);
            _needsMeasure = false;
            _ready = true;
        }

        var phase = Phase(frame);
        BuildMask(phase.Size);

        if (frame.IsAppearing)
        {
            if (phase.Settle < 1f)
            {
                Cv2.Max(_mask, phase.Settle, _blend);
                Cv2.Multiply(weights, _blend, weights);
            }
            _hasPerson = false;
            return;
        }

        if (phase.Clip > 0)
        {
            Cv2.Max(_mask, 1f - phase.Clip, _blend);
            Cv2.Multiply(weights, _blend, weights);
        }

        Cv2.Threshold(weights, _person, 0.5, 255, ThresholdTypes.Binary);
        _person.ConvertTo(_person, MatType.CV_8UC1);
        _hasPerson = true;
    }

    public void TransformBackground(Mat background, in TeleportFrame frame)
    {
        if (!_ready) return;

        var phase = Phase(frame);
        float amount = 1f - phase.Settle;
        if (phase.Size <= 0.01f || amount <= 0.01f) return;

        var scene = SceneFor(_scene.Id);
        _mask.ConvertTo(_blend, MatType.CV_32F, amount);
        _blend.ConvertTo(_inverse, MatType.CV_32F, -1.0, 1.0);
        Cv2.BlendLinear(scene, background, _blend, _inverse, background);
    }

    public void Overlay(Mat output, in TeleportFrame frame)
    {
        if (frame.IsHidden || !_ready) return;

        var phase = Phase(frame);
        float ring = 1f - phase.Settle;
        if (phase.Size <= 0.01f || ring <= 0.01f) return;

        float time = (float)_clock.Elapsed.TotalSeconds;
        var (center, radiusX, radiusY) = Ellipse(phase.Size);

        _sparks.SetTo(Scalar.All(0));
        float rotation = time * Spin;

        foreach (var spark in _particles)
        {
            float sparkPhase = (spark.Phase + time * spark.Rate) % 1f;
            float angle = spark.Angle + rotation;
            float rx = radiusX * (1f + 0.03f * spark.Jitter);
            float ry = radiusY * (1f + 0.03f * spark.Jitter);
            float cos = MathF.Cos(angle), sin = MathF.Sin(angle);

            var tangent = Normalize(new Point2f(-rx * sin, ry * cos));
            float travel = sparkPhase * spark.Length;
            float x = center.X + rx * cos + tangent.X * travel + cos * travel * spark.Outward;
            float y = center.Y + ry * sin + tangent.Y * travel + sin * travel * spark.Outward + sparkPhase * sparkPhase * SparkFall;

            float brightness = (1f - sparkPhase) * ring;
            var color = new Scalar(SparkColor.Val0 * brightness, SparkColor.Val1 * brightness, SparkColor.Val2 * brightness);
            Cv2.Line(_sparks, new Point((int)x, (int)y),
                new Point((int)(x + tangent.X * SparkTail), (int)(y + tangent.Y * SparkTail)), color, 2, LineTypes.AntiAlias);
        }

        var ringColor = new Scalar(RingColor.Val0 * ring, RingColor.Val1 * ring, RingColor.Val2 * ring);
        Cv2.Ellipse(_sparks, new Point((int)center.X, (int)center.Y), new Size((int)radiusX, (int)radiusY),
            0, 0, 360, ringColor, RingThickness, LineTypes.AntiAlias);

        if (_hasPerson)
            _sparks.SetTo(Scalar.All(0), _person);

        Cv2.Resize(_sparks, _glowSmall, new Size(W / GlowScale, H / GlowScale), 0, 0, InterpolationFlags.Area);
        Cv2.GaussianBlur(_glowSmall, _glowSmall, new Size(0, 0), 2);
        Cv2.Resize(_glowSmall, _glow, output.Size(), 0, 0, InterpolationFlags.Linear);

        Cv2.Add(output, _sparks, output);
        Cv2.Add(output, _glow, output);
        Cv2.Add(output, _glow, output);
    }

    private PortalPhase Phase(in TeleportFrame frame)
    {
        if (frame.IsAppearing)
        {
            float t = 1f - frame.Progress;
            return new PortalPhase(EaseOut(t / AppearOpenLength), 0f, Smooth((t - SettleFrom) / SettleLength));
        }

        float p = frame.Progress;
        float size = EaseOut(p / OpenLength) * (1f - Smooth((p - CloseFrom) / CloseLength));
        return new PortalPhase(size, Smooth((p - CloseFrom) / ClipLength), 0f);
    }

    private (Point2f Center, float RadiusX, float RadiusY) Ellipse(float size)
    {
        float radiusX = Math.Max(_bounds.Width * WidthFactor, MinWidth) * size;
        float radiusY = _bounds.Height * HeightFactor * size;
        var center = new Point2f(_bounds.CenterX, _bounds.Top + _bounds.Height * 0.5f);
        return (center, radiusX, radiusY);
    }

    private void BuildMask(float size)
    {
        _maskSmall.SetTo(Scalar.All(0));
        var (center, radiusX, radiusY) = Ellipse(size);
        if (radiusX >= 1f && radiusY >= 1f)
        {
            Cv2.Ellipse(_maskSmall, new Point((int)(center.X / MaskScale), (int)(center.Y / MaskScale)),
                new Size((int)(radiusX / MaskScale), (int)(radiusY / MaskScale)), 0, 0, 360, Scalar.All(1), -1, LineTypes.AntiAlias);
            Cv2.GaussianBlur(_maskSmall, _maskSmall, new Size(0, 0), EdgeSoftness);
        }
        Cv2.Resize(_maskSmall, _mask, new Size(W, H), 0, 0, InterpolationFlags.Linear);
    }

    private Mat SceneFor(string id) => _scenes.GetOrAdd(id, key => new Lazy<Mat>(() => key == CustomId ? LoadCustom() : PortalScenes.Render(key))).Value;

    private Mat LoadCustom()
    {
        var path = _customImage;
        using var image = string.IsNullOrEmpty(path) || !File.Exists(path) ? new Mat() : Cv2.ImRead(path, ImreadModes.Color);
        if (image.Empty())
            return PortalScenes.Render(Palette[0].Id);

        double scale = Math.Max((double)W / image.Width, (double)H / image.Height);
        using var resized = new Mat();
        Cv2.Resize(image, resized, new Size((int)Math.Ceiling(image.Width * scale), (int)Math.Ceiling(image.Height * scale)), 0, 0, InterpolationFlags.Area);
        var crop = new Rect((resized.Width - W) / 2, (resized.Height - H) / 2, W, H);
        return new Mat(resized, crop).Clone();
    }

    private static Point2f Normalize(Point2f v)
    {
        float length = MathF.Sqrt(v.X * v.X + v.Y * v.Y) + 1e-6f;
        return new Point2f(v.X / length, v.Y / length);
    }

    private float Next(float min, float max) => min + (float)_random.NextDouble() * (max - min);

    private float Gaussian()
    {
        double u1 = 1.0 - _random.NextDouble(), u2 = _random.NextDouble();
        return (float)(Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2));
    }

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
        foreach (var mat in new[] { _sparks, _glowSmall, _glow, _maskSmall, _mask, _blend, _inverse, _person })
            mat.Dispose();
        foreach (var scene in _scenes.Values)
            if (scene.IsValueCreated)
                scene.Value.Dispose();
    }

    private readonly record struct PortalPhase(float Size, float Clip, float Settle);

    private readonly record struct Spark(float Angle, float Phase, float Rate, float Length, float Outward, float Jitter);
}
