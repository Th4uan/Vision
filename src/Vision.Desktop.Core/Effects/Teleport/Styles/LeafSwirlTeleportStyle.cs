using OpenCvSharp;

using Vision.Desktop.Core.Effects.Teleport.Leaves;
using Vision.Desktop.Core.Localization;
using Vision.Desktop.Core.Video;

namespace Vision.Desktop.Core.Effects.Teleport.Styles;

public sealed class LeafSwirlTeleportStyle : ITeleportStyle
{
    private const double Duration = 1.7;
    private const int LeafCount = 520;
    private const float SpawnUntil = 0.3f;
    private const float FlyIn = 0.22f;
    private const float FlyInDistance = 1.8f;
    private const float CoverFrom = 0.12f;
    private const float CoverGain = 1.3f;
    private const float HideFrom = 0.42f;
    private const float HideLength = 0.16f;
    private const float ScatterFrom = 0.62f;
    private const float FadeOutFrom = 0.8f;
    private const float Climb = 0.35f;
    private const float MinSize = 28f;
    private const float InnerShare = 0.25f;

    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;
    private const int CoverScale = 4;

    private readonly ProceduralLeafSprites _sprites = new();
    private readonly Random _random = new();
    private readonly List<Placed> _placed = [];
    private readonly Mat _cover = new(H / CoverScale, W / CoverScale, MatType.CV_32FC1);
    private readonly Mat _hidden = new(H / CoverScale, W / CoverScale, MatType.CV_32FC1);
    private readonly Mat _hide = new();
    private readonly Mat _hideFull = new();
    private Leaf[] _leaves = [];
    private volatile bool _needsMeasure = true;
    private bool _ready;
    private PersonBounds _bounds = PersonBounds.Default;

    public string Id => "leaves";
    public string Name => Loc.T("Style.Leaves");
    public string Glyph => "🍃";
    public double DurationSeconds => Duration;
    public bool WarpsBackground => true;

    public void Begin(bool appearing) => _needsMeasure = true;

    public void Transform(Mat person, Mat weights, in TeleportFrame frame)
    {
        if (_needsMeasure)
        {
            _bounds = PersonBounds.Measure(weights);
            Spawn();
            _hidden.SetTo(Scalar.All(0));
            _needsMeasure = false;
            _ready = true;
        }

        float p = frame.Progress;
        Place(p);

        _cover.SetTo(Scalar.All(0));
        foreach (var leaf in _placed)
        {
            if (leaf.Depth < 0) continue;
            var center = new Point2f(leaf.Position.X / CoverScale, leaf.Position.Y / CoverScale);
            var axes = new Size2f(leaf.Size * 0.85f / CoverScale, leaf.Size * 0.4f / CoverScale);
            Cv2.Ellipse(_cover, new RotatedRect(center, axes, -leaf.Rotation), Scalar.All(leaf.Opacity), -1, LineTypes.AntiAlias);
        }
        Cv2.GaussianBlur(_cover, _cover, new Size(0, 0), 1.5);
        _cover.ConvertTo(_cover, MatType.CV_32F, CoverGain);
        Cv2.Threshold(_cover, _cover, 1, 1, ThresholdTypes.Trunc);

        float global = Easing.Smooth((p - HideFrom) / HideLength);
        if (frame.IsAppearing)
        {
            Cv2.Max(_cover, global, _hide);
        }
        else
        {
            if (p >= CoverFrom)
                Cv2.Max(_hidden, _cover, _hidden);
            Cv2.Max(_hidden, global, _hide);
        }

        Cv2.Resize(_hide, _hideFull, new Size(W, H), 0, 0, InterpolationFlags.Linear);
        _hideFull.ConvertTo(_hideFull, MatType.CV_32F, -1.0, 1.0);
        Cv2.Multiply(weights, _hideFull, weights);
    }

    public void TransformBackground(Mat background, in TeleportFrame frame)
    {
        if (!_ready) return;
        Draw(background, back: true);
    }

    public void Overlay(Mat output, in TeleportFrame frame)
    {
        if (frame.IsHidden || !_ready) return;
        Draw(output, back: false);
    }

    private void Draw(Mat target, bool back)
    {
        foreach (var leaf in _placed)
        {
            if (back != leaf.Depth < 0) continue;
            var sprite = _sprites.Sprites[leaf.Variant];
            SpriteBlender.Draw(target, sprite.Color, sprite.Alpha, leaf.Position, leaf.Size, leaf.Rotation, leaf.Opacity);
        }
    }

    private void Place(float p)
    {
        _placed.Clear();
        float scatter = Math.Max(0f, p - ScatterFrom);
        float fadeOut = 1f - Easing.Smooth((p - FadeOutFrom) / (1f - FadeOutFrom));
        if (fadeOut <= 0.01f) return;

        float width = Math.Max(160f, _bounds.Width);
        float height = Math.Max(160f, _bounds.Height);

        foreach (var leaf in _leaves)
        {
            if (p < leaf.Start) continue;
            float t = p - leaf.Start;
            float angle = leaf.Angle + leaf.Orbit * t;
            float approach = 1f + FlyInDistance * (1f - Easing.Out(t / FlyIn));
            float expand = 1f + scatter * 3f * leaf.Outward / 700f;
            float radius = leaf.Radius * width * approach * expand;
            float depth = MathF.Sin(angle);
            float x = _bounds.CenterX + radius * MathF.Cos(angle);
            float y = _bounds.Top + height * (leaf.Height - Climb * t) - scatter * leaf.Rise;
            float opacity = Math.Min(1f, t / 0.04f) * fadeOut;
            float size = Math.Max(MinSize, leaf.Size * width) * (1f + 0.25f * depth);
            _placed.Add(new Placed(new Point2f(x, y), size, leaf.Spin * t, opacity, depth, leaf.Variant));
        }

        _placed.Sort((a, b) => a.Depth.CompareTo(b.Depth));
    }

    private void Spawn()
    {
        _leaves = new Leaf[LeafCount];
        for (int i = 0; i < LeafCount; i++)
        {
            _leaves[i] = new Leaf(
                Next(0f, MathF.Tau),
                Next(0.0f, 1.15f),
                _random.NextDouble() < InnerShare ? Next(0.15f, 0.45f) : Next(0.45f, 0.8f),
                Next(6f, 10f),
                Next(0f, SpawnUntil),
                Next(0.1f, 0.17f),
                Next(-700f, 700f),
                _random.Next(_sprites.Sprites.Count),
                Next(500f, 900f),
                Next(150f, 400f));
        }
    }

    private float Next(float min, float max) => min + (float)_random.NextDouble() * (max - min);

    public void Dispose()
    {
        _sprites.Dispose();
        foreach (var mat in new[] { _cover, _hidden, _hide, _hideFull })
            mat.Dispose();
    }

    private readonly record struct Leaf(
        float Angle, float Height, float Radius, float Orbit, float Start, float Size, float Spin, int Variant, float Outward, float Rise);

    private readonly record struct Placed(Point2f Position, float Size, float Rotation, float Opacity, float Depth, int Variant);
}
