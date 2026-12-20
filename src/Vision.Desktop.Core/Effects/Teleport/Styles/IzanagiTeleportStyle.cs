using OpenCvSharp;

using Vision.Desktop.Core.Video;
using Vision.Desktop.Core.Localization;

namespace Vision.Desktop.Core.Effects.Teleport.Styles;

/// <summary>
/// The person breaks like a pane of glass: cracks run out from the chest, then the shards drift apart, turn,
/// darken to red and black and fade. Appearing plays it backwards: the shards fly in, fuse and the cracks heal.
/// </summary>
public sealed class IzanagiTeleportStyle : ITeleportStyle
{
    private const double Duration = 1.5;
    private const float CrackLength = 0.25f;
    private const float ShatterFrom = 0.22f;
    private const float ShatterLength = 0.5f;
    private const float Stagger = 0.2f;
    private const float Travel = 0.42f;
    private const float Fall = 0.25f;
    private const float MaxSpin = 38f;
    private const float Shrink = 0.14f;
    private const float Redden = 0.7f;
    private const float GlintStrength = 100f;
    private const int Rings = 5;
    private const int FirstRingCount = 6;
    private const int RingStep = 4;
    private const float ShimmerStrength = 0.4f;
    private const float ShimmerWidth = 0.08f;
    private const float CrackSoft = 14f;
    private const float RedLight = 70f;

    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;
    private const int MeasureScale = 4;
    private const int Pad = 6 * MeasureScale;
    private const int NoShard = 255;
    private const int MaxShards = NoShard;

    private static readonly Scalar CrackShadow = new(25, 10, 120);
    private static readonly Scalar CrackLight = new(235, 240, 255);
    private static readonly Scalar ShimmerColor = new(8, 0, 95);

    private readonly Random _random;
    private readonly Mat _ids = new(H, W, MatType.CV_8UC1, Scalar.All(NoShard));
    private readonly Mat _mapX = new(H, W, MatType.CV_32FC1, Scalar.All(0));
    private readonly Mat _mapY = new(H, W, MatType.CV_32FC1, Scalar.All(0));
    private readonly Mat _fadeMap = new(H, W, MatType.CV_32FC1, Scalar.All(0));
    private readonly Mat _fadeSoft = new();
    private readonly Mat _crackColor = new(H, W, MatType.CV_8UC3, Scalar.All(0));
    private readonly Mat _crackAlpha = new(H, W, MatType.CV_32FC1, Scalar.All(0));
    private readonly Mat _crackDistance = new(H, W, MatType.CV_32FC1, Scalar.All(0));
    private readonly Mat _crackGate = new(H, W, MatType.CV_32FC1, Scalar.All(0));
    private readonly Mat _crackInverse = new(H, W, MatType.CV_32FC1, Scalar.All(0));
    private readonly Mat _glint3 = new(H, W, MatType.CV_8UC3, Scalar.All(0));
    private readonly Mat _warpColor = new(H, W, MatType.CV_8UC3, Scalar.All(0));
    private readonly Mat _warpAlpha = new(H, W, MatType.CV_32FC1, Scalar.All(0));
    private readonly Mat _vignette;
    private readonly Mat _shimmer = new();
    private readonly Mat _shimmerInverse = new();
    private readonly Mat _shimmerSolid = new(H, W, MatType.CV_8UC3, ShimmerColor);
    private readonly Mat _sample = new();

    private Shard[] _shards = [];
    private Crack[] _cracks = [];
    private Point2f[][] _moved = [];
    private Point[][] _points = [];
    private float[] _inverse = [];
    private float[] _fades = [];
    private byte[] _glints = [];
    private Rect _box;
    private volatile bool _needsMeasure = true;
    private bool _ready;
    private bool _appearing;
    private float _crackReach = 1f;
    private int _crackWidth = 2;

    public IzanagiTeleportStyle() : this(new Random())
    {
    }

    internal IzanagiTeleportStyle(Random random)
    {
        _random = random;

        // Shimmer weight: faint in the middle, strongest in the corners.
        const int scale = 4;
        int w = W / scale, h = H / scale;
        var values = new float[w * h];
        float cx = w / 2f, cy = h / 2f, reach = MathF.Sqrt(cx * cx + cy * cy);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float d = MathF.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / reach;
                values[y * w + x] = 0.35f + 0.65f * d * d;
            }

        _vignette = new Mat();
        using var small = Mat.FromPixelData(h, w, MatType.CV_32FC1, values);
        Cv2.Resize(small, _vignette, new Size(W, H), 0, 0, InterpolationFlags.Linear);
    }

    public string Id => "izanagi";
    public string Name => Loc.T("Style.Izanagi");
    public string Glyph => "💠";
    public double DurationSeconds => Duration;

    /// <summary>The shard outlines of the current teleport, in frame pixels.</summary>
    internal IReadOnlyList<Point2f[]> ShardOutlines => Array.ConvertAll(_shards, shard => shard.Outline);

    public void Begin(bool appearing)
    {
        _appearing = appearing;
        _needsMeasure = true;
    }

    public void Transform(Mat person, Mat weights, in TeleportFrame frame)
    {
        if (_needsMeasure)
        {
            Measure(weights);
            _needsMeasure = false;
            _ready = true;
        }

        float p = frame.Progress;
        if (p <= 0) return;

        if (_shards.Length == 0)
        {
            Cv2.Multiply(weights, Scalar.All(1 - Easing.Smooth((p - ShatterFrom) / ShatterLength)), weights);
            return;
        }

        // Cracks race out when breaking, and heal late and gently when fusing back.
        float crack = _appearing ? Easing.Smooth(p / CrackLength) : Easing.Out(p / CrackLength);
        DrawCracks(person, crack * _crackReach);
        if (p > ShatterFrom)
            Shatter(person, weights, p);
    }

    public void Overlay(Mat output, in TeleportFrame frame)
    {
        if (frame.IsHidden || !_ready) return;

        float k = ShimmerStrength * Easing.Pulse(frame.Progress, ShatterFrom + 0.04f, ShimmerWidth);
        if (k < 0.01f) return;

        _vignette.ConvertTo(_shimmer, MatType.CV_32F, k);
        _shimmer.ConvertTo(_shimmerInverse, MatType.CV_32F, -1.0, 1.0);
        Cv2.BlendLinear(_shimmerSolid, output, _shimmer, _shimmerInverse, output);
    }

    /// <summary>Lays the cracks within <paramref name="front"/> pixels of the impact over the person.</summary>
    private void DrawCracks(Mat person, float front)
    {
        if (front <= 0) return;

        using var color = new Mat(_crackColor, _box);
        using var cover = new Mat(_crackAlpha, _box);
        using var gate = new Mat(_crackGate, _box);
        using var inverse = new Mat(_crackInverse, _box);
        using var region = new Mat(person, _box);

        if (front < _crackReach)
        {
            using var distance = new Mat(_crackDistance, _box);
            distance.ConvertTo(gate, MatType.CV_32F, -1.0 / CrackSoft, front / CrackSoft);
            Cv2.Threshold(gate, gate, 0, 0, ThresholdTypes.Tozero);
            Cv2.Threshold(gate, gate, 1, 1, ThresholdTypes.Trunc);
            Cv2.Multiply(gate, cover, gate);
        }
        else
        {
            cover.CopyTo(gate);
        }

        gate.ConvertTo(inverse, MatType.CV_32F, -1.0, 1.0);
        Cv2.BlendLinear(color, region, gate, inverse, region);
    }

    /// <summary>Draws every crack once per teleport, with each pixel's distance from the impact for the crack front.</summary>
    private unsafe void PrepareCracks(Point2f impact)
    {
        using var color = new Mat(_crackColor, _box);
        using var cover = new Mat(_crackAlpha, _box);
        using var cover8 = new Mat(_box.Height, _box.Width, MatType.CV_8UC1, Scalar.All(0));
        color.SetTo(Scalar.All(0));

        var offset = new Point2f(_box.X, _box.Y);
        foreach (var crack in _cracks)
        {
            var a = new Point((int)(crack.From.X - offset.X), (int)(crack.From.Y - offset.Y));
            var b = new Point((int)(crack.To.X - offset.X), (int)(crack.To.Y - offset.Y));
            Cv2.Line(color, a, b, CrackShadow, _crackWidth + 2, LineTypes.AntiAlias);
            Cv2.Line(cover8, a, b, Scalar.All(255), _crackWidth + 2, LineTypes.AntiAlias);
        }
        foreach (var crack in _cracks)
        {
            var a = new Point((int)(crack.From.X - offset.X), (int)(crack.From.Y - offset.Y));
            var b = new Point((int)(crack.To.X - offset.X), (int)(crack.To.Y - offset.Y));
            Cv2.Line(color, a, b, CrackLight, Math.Max(1, _crackWidth - 1), LineTypes.AntiAlias);
        }
        cover8.ConvertTo(cover, MatType.CV_32F, 1.0 / 255);

        for (int row = 0; row < _box.Height; row++)
        {
            int y = _box.Y + row;
            float dy = y - impact.Y;
            float* distance = (float*)_crackDistance.Ptr(y) + _box.X;
            for (int col = 0; col < _box.Width; col++)
            {
                float dx = _box.X + col - impact.X;
                distance[col] = MathF.Sqrt(dx * dx + dy * dy);
            }
        }
    }

    /// <summary>
    /// Moves every shard at once: the moved outlines are filled into a map of shard ids, which turns into one
    /// remap of the person and its weights, so the cost follows the frame area rather than the shard count.
    /// </summary>
    private void Shatter(Mat person, Mat weights, float progress)
    {
        var union = _box;
        for (int i = 0; i < _shards.Length; i++)
        {
            var shard = _shards[i];
            float t = Math.Clamp((progress - ShatterFrom - shard.Delay) / ShatterLength, 0f, 1f);
            float fade = 1f - Easing.Smooth((t - 0.3f) / 0.7f);
            _fades[i] = fade;
            if (fade <= 0.01f) continue;

            float e = MathF.Pow(t, 1.6f);
            float angle = shard.Spin * e * MathF.PI / 180f;
            float scale = 1f - Shrink * e;
            float cos = MathF.Cos(angle), sin = MathF.Sin(angle);
            float sx = shard.Direction.X * shard.Distance * e;
            float sy = shard.Direction.Y * shard.Distance * e + Fall * shard.Distance * e * e;
            var c = shard.Center;

            // Forward x' = scale R (x - c) + c + s; the remap needs the inverse, x = R^T (x' - c - s) / scale + c.
            float ia = cos / scale, ib = sin / scale;
            int k = i * 6;
            _inverse[k] = ia;
            _inverse[k + 1] = ib;
            _inverse[k + 2] = c.X - (ia * (c.X + sx) + ib * (c.Y + sy));
            _inverse[k + 3] = -ib;
            _inverse[k + 4] = ia;
            _inverse[k + 5] = c.Y - (-ib * (c.X + sx) + ia * (c.Y + sy));

            float glint = GlintStrength * MathF.Pow(Math.Max(0f, MathF.Sin(angle * 4f + shard.Glint)), 4f) * MathF.Min(1f, t * 6f);
            _glints[i] = (byte)Math.Clamp(glint, 0f, 255f);

            var moved = _moved[i];
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            for (int j = 0; j < moved.Length; j++)
            {
                float rx = shard.Outline[j].X - c.X, ry = shard.Outline[j].Y - c.Y;
                float x = scale * (cos * rx - sin * ry) + c.X + sx;
                float y = scale * (sin * rx + cos * ry) + c.Y + sy;
                moved[j] = new Point2f(x, y);
                (minX, minY, maxX, maxY) = (Math.Min(minX, x), Math.Min(minY, y), Math.Max(maxX, x), Math.Max(maxY, y));
            }
            union |= new Rect((int)minX - 1, (int)minY - 1, (int)(maxX - minX) + 3, (int)(maxY - minY) + 3);
        }

        union &= new Rect(0, 0, W, H);
        if (union.Width <= 0 || union.Height <= 0) return;

        using (var ids = new Mat(_ids, union))
        {
            ids.SetTo(Scalar.All(NoShard));
            const int shift = 4;
            for (int i = 0; i < _shards.Length; i++)
            {
                if (_fades[i] <= 0.01f) continue;
                var moved = _moved[i];
                var points = _points[i];
                for (int j = 0; j < moved.Length; j++)
                    points[j] = new Point((int)((moved[j].X - union.X) * (1 << shift)), (int)((moved[j].Y - union.Y) * (1 << shift)));
                Cv2.FillConvexPoly(ids, points, Scalar.All(i), LineTypes.Link8, shift);
            }
        }

        float red = Redden * Easing.Smooth((progress - ShatterFrom) / (ShatterLength + Stagger));
        BuildMaps(union, (byte)(RedLight * red));

        using var mapX = new Mat(_mapX, union);
        using var mapY = new Mat(_mapY, union);
        using var fadeMap = new Mat(_fadeMap, union);
        using var color = new Mat(_warpColor, union);
        using var alpha = new Mat(_warpAlpha, union);
        using var glint3 = new Mat(_glint3, union);

        Cv2.Remap(person, color, mapX, mapY, InterpolationFlags.Linear, BorderTypes.Constant, Scalar.All(0));
        Cv2.Remap(weights, alpha, mapX, mapY, InterpolationFlags.Linear, BorderTypes.Constant, Scalar.All(0));
        // Into its own Mat: blurring a region of a larger Mat in place reads garbage with OpenCV's KleidiCV HAL on arm64.
        Cv2.Blur(fadeMap, _fadeSoft, new Size(3, 3));
        Cv2.Multiply(alpha, _fadeSoft, alpha);

        // Free shards darken toward red and black, and catch the light now and then as they turn.
        color.ConvertTo(color, -1, 1.0 - red, 0);
        Cv2.Add(color, glint3, color);

        weights.SetTo(Scalar.All(0));
        using (var into = new Mat(weights, union))
            alpha.CopyTo(into);
        using (var into = new Mat(person, union))
            color.CopyTo(into);
    }

    private unsafe void BuildMaps(Rect union, byte red)
    {
        fixed (float* inverse = _inverse)
        fixed (float* fades = _fades)
        fixed (byte* glints = _glints)
        {
            for (int row = 0; row < union.Height; row++)
            {
                int y = union.Y + row;
                byte* ids = (byte*)_ids.Ptr(y) + union.X;
                float* mapX = (float*)_mapX.Ptr(y) + union.X;
                float* mapY = (float*)_mapY.Ptr(y) + union.X;
                float* fade = (float*)_fadeMap.Ptr(y) + union.X;
                byte* light = (byte*)_glint3.Ptr(y) + union.X * 3;
                for (int col = 0; col < union.Width; col++)
                {
                    int id = ids[col];
                    if (id == NoShard)
                    {
                        mapX[col] = -10f;
                        mapY[col] = -10f;
                        fade[col] = 0f;
                        light[col * 3] = light[col * 3 + 1] = light[col * 3 + 2] = 0;
                        continue;
                    }

                    float x = union.X + col;
                    float* m = inverse + id * 6;
                    mapX[col] = m[0] * x + m[1] * y + m[2];
                    mapY[col] = m[3] * x + m[4] * y + m[5];
                    fade[col] = fades[id];
                    byte glint = glints[id];
                    light[col * 3] = glint;
                    light[col * 3 + 1] = glint;
                    light[col * 3 + 2] = (byte)Math.Min(255, glint + red);
                }
            }
        }
    }

    private void Measure(Mat weights)
    {
        _shards = [];
        _cracks = [];

        Cv2.Resize(weights, _sample, new Size(W / MeasureScale, H / MeasureScale), 0, 0, InterpolationFlags.Area);
        using var inside = new Mat();
        Cv2.Threshold(_sample, inside, 0.1, 255, ThresholdTypes.Binary);
        inside.ConvertTo(inside, MatType.CV_8UC1);

        var found = Cv2.BoundingRect(inside);
        if (found.Width < 2 || found.Height < 2) return;

        var head = new Rect(found.X, found.Y, found.Width, Math.Max(1, found.Height / 4));
        using var headPart = new Mat(inside, head);
        var moments = Cv2.Moments(headPart, true);
        float centerX = moments.M00 > 0 ? (float)(moments.M10 / moments.M00) + head.X : found.X + found.Width / 2f;

        var box = new Rect(found.X * MeasureScale - Pad, found.Y * MeasureScale - Pad,
            found.Width * MeasureScale + 2 * Pad, found.Height * MeasureScale + 2 * Pad) & new Rect(0, 0, W, H);
        var impact = new Point2f(centerX * MeasureScale, box.Top + box.Height * 0.3f);
        float reach = 0;
        foreach (var (x, y) in new[] { (box.Left, box.Top), (box.Right, box.Top), (box.Left, box.Bottom), (box.Right, box.Bottom) })
            reach = Math.Max(reach, Distance(impact, new Point2f(x, y)));

        var seeds = new List<Point2f> { impact };
        for (int ring = 0; ring < Rings; ring++)
        {
            float radius = reach * MathF.Pow((ring + 0.55f) / Rings, 1.15f);
            int count = FirstRingCount + ring * RingStep;
            float step = MathF.Tau / count;
            float start = Next(0f, MathF.Tau);
            for (int i = 0; i < count; i++)
            {
                float angle = start + i * step + Next(-0.35f, 0.35f) * step;
                float r = radius * Next(0.85f, 1.15f);
                var seed = new Point2f(impact.X + r * MathF.Cos(angle), impact.Y + r * MathF.Sin(angle));
                if (seed.X > box.Left + 1 && seed.X < box.Right - 1 && seed.Y > box.Top + 1 && seed.Y < box.Bottom - 1)
                    seeds.Add(seed);
            }
        }

        using var subdivision = new Subdiv2D(box);
        subdivision.Insert(seeds.ToArray());
        subdivision.GetVoronoiFacetList(null, out var facets, out _);

        float bodyHeight = box.Height;
        var shards = new List<Shard>();
        var cracks = new List<Crack>();
        foreach (var facet in facets)
        {
            if (shards.Count == MaxShards) break;

            var outline = Clip(facet, box);
            if (outline.Length < 3 || Area(outline) < 40) continue;

            var center = Centroid(outline);
            float distance = Distance(center, impact);
            var away = distance > 1f ? new Point2f((center.X - impact.X) / distance, (center.Y - impact.Y) / distance) : Direction(Next(0f, MathF.Tau));
            float turn = Next(-0.35f, 0.35f);
            var direction = new Point2f(away.X * MathF.Cos(turn) - away.Y * MathF.Sin(turn), away.X * MathF.Sin(turn) + away.Y * MathF.Cos(turn));

            shards.Add(new Shard(
                outline, center, direction,
                Travel * bodyHeight * Next(0.6f, 1.3f) * (0.45f + 0.55f * distance / reach),
                (_random.Next(2) == 0 ? -1 : 1) * Next(8f, MaxSpin),
                Stagger * distance / reach + Next(0f, 0.05f),
                Next(0f, MathF.Tau)));

            for (int i = 0; i < outline.Length; i++)
            {
                var a = outline[i];
                var b = outline[(i + 1) % outline.Length];
                if (OnBorder(a, b, box)) continue;
                cracks.Add(new Crack(a, b));
            }
        }

        _shards = [.. shards];
        _cracks = [.. cracks];
        _box = box;
        _moved = Array.ConvertAll(_shards, shard => new Point2f[shard.Outline.Length]);
        _points = Array.ConvertAll(_shards, shard => new Point[shard.Outline.Length]);
        _inverse = new float[_shards.Length * 6];
        _fades = new float[_shards.Length];
        _glints = new byte[_shards.Length];
        _crackReach = reach * 1.05f;
        _crackWidth = Math.Clamp((int)(bodyHeight / 260f), 1, 3) + 1;
        PrepareCracks(impact);

    }

    private static Point2f[] Clip(Point2f[] polygon, Rect box)
    {
        var points = new List<Point2f>(polygon);
        points = ClipEdge(points, p => p.X >= box.Left, (a, b) => Cross(a, b, (box.Left - a.X) / (b.X - a.X)));
        points = ClipEdge(points, p => p.X <= box.Right, (a, b) => Cross(a, b, (box.Right - a.X) / (b.X - a.X)));
        points = ClipEdge(points, p => p.Y >= box.Top, (a, b) => Cross(a, b, (box.Top - a.Y) / (b.Y - a.Y)));
        points = ClipEdge(points, p => p.Y <= box.Bottom, (a, b) => Cross(a, b, (box.Bottom - a.Y) / (b.Y - a.Y)));
        return [.. points];
    }

    private static List<Point2f> ClipEdge(List<Point2f> points, Func<Point2f, bool> inside, Func<Point2f, Point2f, Point2f> cross)
    {
        var result = new List<Point2f>(points.Count + 2);
        for (int i = 0; i < points.Count; i++)
        {
            var current = points[i];
            var previous = points[(i + points.Count - 1) % points.Count];
            bool currentIn = inside(current), previousIn = inside(previous);
            if (currentIn)
            {
                if (!previousIn) result.Add(cross(previous, current));
                result.Add(current);
            }
            else if (previousIn)
            {
                result.Add(cross(previous, current));
            }
        }
        return result;
    }

    private static Point2f Cross(Point2f a, Point2f b, float t) => new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);

    private static bool OnBorder(Point2f a, Point2f b, Rect box)
    {
        const float e = 0.5f;
        return (MathF.Abs(a.X - box.Left) < e && MathF.Abs(b.X - box.Left) < e) ||
               (MathF.Abs(a.X - box.Right) < e && MathF.Abs(b.X - box.Right) < e) ||
               (MathF.Abs(a.Y - box.Top) < e && MathF.Abs(b.Y - box.Top) < e) ||
               (MathF.Abs(a.Y - box.Bottom) < e && MathF.Abs(b.Y - box.Bottom) < e);
    }

    private static float Area(Point2f[] polygon)
    {
        float sum = 0;
        for (int i = 0; i < polygon.Length; i++)
        {
            var a = polygon[i];
            var b = polygon[(i + 1) % polygon.Length];
            sum += a.X * b.Y - b.X * a.Y;
        }
        return MathF.Abs(sum) / 2f;
    }

    private static Point2f Centroid(Point2f[] polygon)
    {
        float x = 0, y = 0;
        foreach (var point in polygon)
            (x, y) = (x + point.X, y + point.Y);
        return new Point2f(x / polygon.Length, y / polygon.Length);
    }

    private static float Distance(Point2f a, Point2f b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    private static Point2f Direction(float angle) => new(MathF.Cos(angle), MathF.Sin(angle));

    private float Next(float min, float max) => min + (float)_random.NextDouble() * (max - min);

    public void Dispose()
    {
        foreach (var mat in new[] { _ids, _mapX, _mapY, _fadeMap, _fadeSoft, _glint3, _crackColor, _crackAlpha, _crackDistance, _crackGate, _crackInverse, _warpColor, _warpAlpha, _vignette,
                                    _shimmer, _shimmerInverse, _shimmerSolid, _sample })
            mat.Dispose();
    }

    private sealed record Shard(
        Point2f[] Outline, Point2f Center, Point2f Direction, float Distance, float Spin, float Delay, float Glint);

    private readonly record struct Crack(Point2f From, Point2f To);
}
