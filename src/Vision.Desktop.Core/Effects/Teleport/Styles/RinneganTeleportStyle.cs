using OpenCvSharp;

using Vision.Desktop.Core.Video;
using Vision.Desktop.Core.Localization;

namespace Vision.Desktop.Core.Effects.Teleport.Styles;

/// <summary>
/// Concentric lavender rings pulse out from the face while the person sinks into a purple shadow and dissolves
/// band by band into the ripples. Appearing plays it backwards: the ripples converge and the shadow lifts.
/// </summary>
public sealed class RinneganTeleportStyle : ITeleportStyle
{
    private const double Duration = 1.6;
    private const float RiseLength = 0.18f;
    private const float FallFrom = 0.72f;
    private const float ShadowLength = 0.4f;
    private const float DissolveFrom = 0.3f;
    private const float DissolveLength = 0.6f;
    private const float RingTravel = 3.5f;
    private const float SpacingFactor = 0.075f;
    private const float MinSpacing = 34f;
    private const float ReachFactor = 0.72f;
    private const float MinReach = 280f;
    private const float Ripple = 7f;
    private const float WashRadius = 0.5f;
    private const float WashStrength = 0.62f;
    private const float RingOpacity = 0.9f;
    private const float LightOpacity = 0.55f;
    private const float CrestEdge = 0.86f;
    private const float CrestSoft = 0.08f;
    private const float TroughEdge = 0.55f;
    private const float TroughSoft = 0.45f;
    private const float EyeLevel = 0.15f;

    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;
    private const int MapScale = 2;
    private const int Cell = 4;

    // Shadow: luma tinted purple-black, per output channel B, G, R.
    private static readonly float[] ShadowTint = [0.62f, 0.30f, 0.52f];
    private const float ShadowLevel = 0.55f;

    private static readonly Scalar Iris = new(232, 165, 196);
    private static readonly Scalar RingInk = new(88, 26, 62);
    private static readonly Scalar RingLight = new(255, 190, 230);

    // Half resolution, whole frame, filled once per teleport.
    private readonly Mat _gridX;
    private readonly Mat _gridY;
    private readonly Mat _ones;
    private readonly Mat _radius = new();
    private readonly Mat _unitX = new();
    private readonly Mat _unitY = new();
    private readonly Mat _falloff = new();
    private readonly Mat _wash = new();
    private readonly Mat _ringFade = new();

    // Scratch, sized to the regions below.
    private readonly Mat _arg = new();
    private readonly Mat _sin = new();
    private readonly Mat _wave = new();
    private readonly Mat _bend = new();
    private readonly Mat _step = new();
    private readonly Mat _mapX = new();
    private readonly Mat _mapY = new();
    private readonly Mat _mapXFull = new();
    private readonly Mat _mapYFull = new();
    private readonly Mat _warped = new();
    private readonly Mat _visible = new();
    private readonly Mat _visibleFull = new();
    private readonly Mat _shaded = new();
    private readonly Mat _crest = new();
    private readonly Mat _trough = new();
    private readonly Mat _cover = new();
    private readonly Mat _washNow = new();
    private readonly Mat _mix = new();
    private readonly Mat _paintF = new();
    private readonly Mat _paint = new();
    private readonly Mat _paintFull = new();
    private readonly Mat _alphaFull = new();
    private readonly Mat _alphaInverse = new();
    private readonly Mat _palette;
    private readonly Mat _sample = new();
    private readonly Mat _tint = new(3, 3, MatType.CV_32FC1);

    private volatile bool _needsMeasure = true;
    private bool _ready;
    private Point2f _center = new(W / 2f, H / 3f);
    private float _spacing = 60f;
    private float _reach = 400f;
    private float _waveProgress = float.NaN;

    // Regions in cells of 4x4 pixels, so they line up at full, half and quarter resolution.
    private Rect _rings;
    private Rect _body;
    private Rect _work;

    public RinneganTeleportStyle()
    {
        int w = W / MapScale, h = H / MapScale;
        var xs = new float[w * h];
        var ys = new float[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                xs[y * w + x] = x * MapScale;
                ys[y * w + x] = y * MapScale;
            }

        using (var gx = Mat.FromPixelData(h, w, MatType.CV_32FC1, xs)) _gridX = gx.Clone();
        using (var gy = Mat.FromPixelData(h, w, MatType.CV_32FC1, ys)) _gridY = gy.Clone();
        _ones = new Mat(h, w, MatType.CV_32FC1, Scalar.All(1));

        // Paint colour from (crest, trough): iris, pulled toward the ring ink on crests and the light in troughs.
        var palette = new float[9];
        for (int c = 0; c < 3; c++)
        {
            palette[c * 3] = (float)(RingInk[c] - Iris[c]);
            palette[c * 3 + 1] = (float)(RingLight[c] - Iris[c]);
            palette[c * 3 + 2] = (float)Iris[c];
        }
        using (var m = Mat.FromPixelData(3, 3, MatType.CV_32FC1, palette)) _palette = m.Clone();
    }

    public string Id => "rinnegan";
    public string Name => Loc.T("Style.Rinnegan");
    public string Glyph => "👁";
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
        float shadow = Easing.Smooth(p / ShadowLength);
        if (shadow <= 0) return;

        Shade(person, shadow);

        float dissolve = Easing.Smooth((p - DissolveFrom) / DissolveLength);
        if (dissolve >= 0.999f)
        {
            weights.SetTo(Scalar.All(0));
            return;
        }

        if (dissolve > 0)
        {
            // Bands on the ring crests go first, the troughs last: the person comes apart along the ripples.
            UpdateWave(p);
            using var wave = new Mat(_wave, Relative(_body, _work, MapScale));
            wave.ConvertTo(_visible, MatType.CV_32F, -0.8 * dissolve, 1.6 - 2.4 * dissolve);
            Cv2.Threshold(_visible, _visible, 0, 0, ThresholdTypes.Tozero);
            Cv2.Threshold(_visible, _visible, 1, 1, ThresholdTypes.Trunc);

            var body = Scaled(_body, Cell);
            Cv2.Resize(_visible, _visibleFull, body.Size, 0, 0, InterpolationFlags.Linear);
            using var bodyWeights = new Mat(weights, body);
            Cv2.Multiply(bodyWeights, _visibleFull, bodyWeights);
        }
    }

    public void Overlay(Mat output, in TeleportFrame frame)
    {
        if (frame.IsHidden || !_ready) return;

        float p = frame.Progress;
        float strength = Easing.Smooth(p / RiseLength) * (1f - Easing.Smooth((p - FallFrom) / (1f - FallFrom)));
        if (strength <= 0.005f) return;

        UpdateWave(p);
        RippleOutput(output, strength);
        DrawRings(output, strength);
    }

    private void Shade(Mat person, float amount)
    {
        float keep = 1f - amount;
        for (int row = 0; row < 3; row++)
        {
            float k = amount * ShadowLevel * ShadowTint[row];
            for (int col = 0; col < 3; col++)
            {
                float luma = col switch { 0 => 0.114f, 1 => 0.587f, _ => 0.299f };
                _tint.Set(row, col, k * luma + (row == col ? keep : 0f));
            }
        }

        using var roi = new Mat(person, Scaled(_body, Cell));
        Cv2.Transform(roi, _shaded, _tint);
        _shaded.CopyTo(roi);
    }

    /// <summary>The ring wave over the work region at half resolution: 1 on every ring, -1 halfway between.</summary>
    private void UpdateWave(float progress)
    {
        if (progress == _waveProgress) return;
        _waveProgress = progress;

        var work = Scaled(_work, Cell / MapScale);
        using var radius = new Mat(_radius, work);
        using var ones = new Mat(_ones, work);
        radius.ConvertTo(_arg, MatType.CV_32F, MathF.Tau / _spacing, -MathF.Tau * progress * RingTravel);
        Cv2.PolarToCart(ones, _arg, _wave, _sin);
    }

    private void RippleOutput(Mat output, float strength)
    {
        var half = Scaled(_rings, Cell / MapScale);
        using var wave = new Mat(_wave, Relative(_rings, _work, MapScale));
        using var falloff = new Mat(_falloff, half);
        using var unitX = new Mat(_unitX, half);
        using var unitY = new Mat(_unitY, half);
        using var gridX = new Mat(_gridX, half);
        using var gridY = new Mat(_gridY, half);

        Cv2.Multiply(wave, falloff, _bend, Ripple * strength);
        Cv2.Multiply(_bend, unitX, _step);
        Cv2.Add(gridX, _step, _mapX);
        Cv2.Multiply(_bend, unitY, _step);
        Cv2.Add(gridY, _step, _mapY);

        var area = Scaled(_rings, Cell);
        Cv2.Resize(_mapX, _mapXFull, area.Size, 0, 0, InterpolationFlags.Linear);
        Cv2.Resize(_mapY, _mapYFull, area.Size, 0, 0, InterpolationFlags.Linear);
        Cv2.Remap(output, _warped, _mapXFull, _mapYFull, InterpolationFlags.Linear, BorderTypes.Reflect);
        using var region = new Mat(output, area);
        _warped.CopyTo(region);
    }

    /// <summary>
    /// Paints the iris over the ring area: a lavender wash fading out from the eye, dark rings on the wave crests
    /// and pale glowing bands in the troughs, all at half resolution and blended in once.
    /// </summary>
    private void DrawRings(Mat output, float strength)
    {
        var half = Scaled(_rings, Cell / MapScale);
        using var wave = new Mat(_wave, Relative(_rings, _work, MapScale));
        using var fade = new Mat(_ringFade, half);
        using var wash = new Mat(_wash, half);

        Band(wave, 1f, CrestEdge, CrestSoft, _crest);
        Band(wave, -1f, TroughEdge, TroughSoft, _trough);

        Cv2.AddWeighted(_crest, RingOpacity * strength, _trough, LightOpacity * strength, 0, _cover);
        Cv2.Multiply(_cover, fade, _cover);
        wash.ConvertTo(_washNow, MatType.CV_32F, WashStrength * strength);
        Cv2.Max(_cover, _washNow, _cover);

        Cv2.Merge([_crest, _trough], _mix);
        Cv2.Transform(_mix, _paintF, _palette);
        _paintF.ConvertTo(_paint, MatType.CV_8UC3);

        var area = Scaled(_rings, Cell);
        Cv2.Resize(_paint, _paintFull, area.Size, 0, 0, InterpolationFlags.Linear);
        Cv2.Resize(_cover, _alphaFull, area.Size, 0, 0, InterpolationFlags.Linear);
        _alphaFull.ConvertTo(_alphaInverse, MatType.CV_32F, -1.0, 1.0);

        using var region = new Mat(output, area);
        Cv2.BlendLinear(_paintFull, region, _alphaFull, _alphaInverse, region);
    }

    /// <summary>0..1 where <paramref name="sign"/> * wave rises from <paramref name="edge"/> over <paramref name="soft"/>.</summary>
    private static void Band(Mat wave, float sign, float edge, float soft, Mat result)
    {
        wave.ConvertTo(result, MatType.CV_32F, sign / soft, -edge / soft);
        Cv2.Threshold(result, result, 0, 0, ThresholdTypes.Tozero);
        Cv2.Threshold(result, result, 1, 1, ThresholdTypes.Trunc);
    }

    private static Rect Scaled(Rect cells, int factor) => new(cells.X * factor, cells.Y * factor, cells.Width * factor, cells.Height * factor);

    /// <summary><paramref name="inner"/> relative to <paramref name="outer"/>, both in cells, at 1/<paramref name="scale"/> resolution.</summary>
    private static Rect Relative(Rect inner, Rect outer, int scale) =>
        Scaled(new Rect(inner.X - outer.X, inner.Y - outer.Y, inner.Width, inner.Height), Cell / scale);

    private void Measure(Mat weights)
    {
        Cv2.Resize(weights, _sample, new Size(W / Cell, H / Cell), 0, 0, InterpolationFlags.Area);
        using var inside = new Mat();
        Cv2.Threshold(_sample, inside, 0.4, 255, ThresholdTypes.Binary);
        inside.ConvertTo(inside, MatType.CV_8UC1);

        var frameCells = new Rect(0, 0, W / Cell, H / Cell);
        float bodyHeight = H * 0.6f;
        var box = Cv2.BoundingRect(inside);
        if (box.Width == 0 || box.Height == 0)
        {
            _center = new Point2f(W / 2f, H / 3f);
            _body = frameCells;
        }
        else
        {
            var head = new Rect(box.X, box.Y, box.Width, Math.Max(1, box.Height / 5));
            using var headPart = new Mat(inside, head);
            var moments = Cv2.Moments(headPart, true);
            float x = moments.M00 > 0 ? (float)(moments.M10 / moments.M00) + head.X : box.X + box.Width / 2f;
            float y = moments.M00 > 0 ? (float)(moments.M01 / moments.M00) + head.Y : box.Y + head.Height / 2f;
            y = Math.Max(y, box.Y + box.Height * EyeLevel);
            _center = new Point2f(x * Cell, y * Cell);
            bodyHeight = box.Height * Cell;

            const int pad = 12;
            _body = new Rect(box.X - pad, box.Y - pad, box.Width + 2 * pad, box.Height + 2 * pad) & frameCells;
        }

        _spacing = Math.Max(MinSpacing, bodyHeight * SpacingFactor);
        _reach = Math.Max(MinReach, bodyHeight * ReachFactor);

        int reachCells = (int)MathF.Ceiling(_reach / Cell) + 2;
        int cx = (int)(_center.X / Cell), cy = (int)(_center.Y / Cell);
        _rings = new Rect(cx - reachCells, cy - reachCells, 2 * reachCells, 2 * reachCells) & frameCells;
        _work = _rings | _body;

        using var dx = new Mat();
        using var dy = new Mat();
        using var safe = new Mat();
        Cv2.Subtract(_gridX, Scalar.All(_center.X), dx);
        Cv2.Subtract(_gridY, Scalar.All(_center.Y), dy);
        Cv2.Magnitude(dx, dy, _radius);
        Cv2.Max(_radius, 1.0, safe);
        Cv2.Divide(dx, safe, _unitX);
        Cv2.Divide(dy, safe, _unitY);

        _radius.ConvertTo(_falloff, MatType.CV_32F, -1.0 / _reach, 1.0);
        Cv2.Threshold(_falloff, _falloff, 0, 0, ThresholdTypes.Tozero);
        Cv2.Multiply(_falloff, _falloff, _falloff);

        _radius.ConvertTo(_wash, MatType.CV_32F, -1.0 / (_reach * WashRadius), 1.0);
        Cv2.Threshold(_wash, _wash, 0, 0, ThresholdTypes.Tozero);
        Cv2.Pow(_wash, 1.5, _wash);

        // Rings: smoothstep in over the first ring and a half, thinning out toward the reach.
        using (var inner = new Mat())
        using (var outer = new Mat())
        using (var smooth = new Mat())
        {
            _radius.ConvertTo(inner, MatType.CV_32F, 1.0 / (_spacing * 1.5f));
            Cv2.Threshold(inner, inner, 1, 1, ThresholdTypes.Trunc);
            inner.ConvertTo(smooth, MatType.CV_32F, -2.0, 3.0);
            Cv2.Multiply(smooth, inner, smooth);
            Cv2.Multiply(smooth, inner, smooth);
            _radius.ConvertTo(outer, MatType.CV_32F, -1.0 / _reach, 1.0);
            Cv2.Threshold(outer, outer, 0, 0, ThresholdTypes.Tozero);
            Cv2.Pow(outer, 0.7, outer);
            Cv2.Multiply(smooth, outer, _ringFade);
        }

        _waveProgress = float.NaN;
    }

    public void Dispose()
    {
        foreach (var mat in new[] { _gridX, _gridY, _ones, _radius, _unitX, _unitY, _falloff, _wash, _ringFade, _arg, _sin, _wave, _bend,
                                    _step, _mapX, _mapY, _mapXFull, _mapYFull, _warped, _visible, _visibleFull, _shaded,
                                    _crest, _trough, _cover, _washNow, _mix, _paintF, _paint, _paintFull, _alphaFull,
                                    _alphaInverse, _palette, _sample, _tint })
            mat.Dispose();
    }
}
