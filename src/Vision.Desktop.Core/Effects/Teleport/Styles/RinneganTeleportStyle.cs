using OpenCvSharp;

using Vision.Desktop.Core.Video;
using Vision.Desktop.Core.Localization;

namespace Vision.Desktop.Core.Effects.Teleport.Styles;

/// <summary>
/// The person's own eyes turn into a Rinnegan, then a shockwave ripples space out from between them: the person
/// sinks into a purple-black shadow and comes apart in rings behind the wave, until only the room and a last few
/// ripples are left. Appearing plays it backwards: the ripples converge, the shadow condenses into the person and
/// the eyes turn back to normal at the very end.
/// </summary>
public sealed class RinneganTeleportStyle : ITeleportStyle
{
    private const double Duration = 1.8;

    // Phases, as fractions of vanishing.
    private const float EyesFrom = 0.01f;
    private const float EyesIn = 0.16f;
    private const float RingsFrom = 0.03f;
    private const float RingsIn = 0.24f;
    private const float ShadeFrom = 0.27f;
    private const float ShadeIn = 0.15f;
    private const float WaveFrom = 0.3f;
    private const float WaveSpan = 0.5f;
    private const float WaveFadeFrom = 0.66f;
    private const float WaveFade = 0.29f;
    private const float DissolveFrom = 0.33f;
    private const float DissolveSpan = 0.39f;
    private const float GoneFrom = 0.74f;

    // Eye searches: one as soon as the teleport starts, then every so often while the eyes show.
    private const float SearchEvery = 0.06f;
    private const float SearchUntil = 0.5f;
    private const float Follow = 0.5f;

    // Eye size from the distance between the eyes; ripple size from both.
    private const float EyeWidth = 0.42f;
    private const float WavelengthFactor = 0.75f;
    private const float MinWavelength = 36f;
    private const float MaxWavelength = 80f;
    private const float Decay = 1.4f;
    private const float Calm = 3.8f;
    private const float Lead = 0.18f;
    private const float Bend = 0.26f;
    private const float Chroma = 0.25f;
    private const float StillCore = 0.9f;
    private const float WaveSpeed = 1.6f;
    private const float Highlight = 0.1f;

    // Dissolve edge: a soft fade a few tens of pixels wide, banded by the ripples and broken into specks.
    private const float SoftFactor = 0.55f;
    private const float MinSoft = 20f;
    private const float MaxSoft = 40f;
    private const float BandRipple = 0.2f;
    private const float Grain = 0.9f;
    private const float FrontEase = 0.8f;
    private const float CrumbleFrom = 0.45f;
    private const float ThinReach = 45f;
    private const float ThinBy = 0.7f;

    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;
    private const int Cell = 4;

    // Shadow: a near-flat purple-black with a hint of the person's shading, per output channel B, G, R.
    private static readonly float[] ShadowBase = [40f, 14f, 30f];
    private static readonly float[] ShadowTint = [0.62f, 0.30f, 0.52f];
    private const float ShadowDetail = 0.18f;

    // Crest light as a 3x1 matrix, from one-channel intensity to B, G, R: lavender.
    private static readonly float[] WaveLight = [1f, 200 / 255f, 230 / 255f];

    private readonly EyeTracker _tracker;

    // Quarter resolution, whole frame: one pixel per cell of 4x4.
    private readonly Mat _gridX;
    private readonly Mat _gridY;
    private readonly Mat _ones;
    private readonly Mat _inside = new();
    private readonly Mat _thin = new();
    private readonly Mat _radius = new();
    private readonly Mat _unitX = new();
    private readonly Mat _unitY = new();
    private readonly Mat _bias = new();
    private readonly Mat _calm = new();

    // Full resolution, whole frame: fine grain, -0.5..0.5, that breaks the dissolve edge into specks.
    private readonly Mat _grain = new();

    // Scratch, sized to the regions below.
    private readonly Mat _behind = new();
    private readonly Mat _ahead = new();
    private readonly Mat _envelope = new();
    private readonly Mat _angle = new();
    private readonly Mat _cos = new();
    private readonly Mat _profile = new();
    private readonly Mat _step = new();
    private readonly Mat _mapX = new();
    private readonly Mat _mapY = new();
    private readonly Mat _map = new();
    private readonly Mat _mapFull = new();
    private readonly Mat _redMap = new();
    private readonly Mat _redMapFull = new();
    private readonly Mat _noMap = new();
    private readonly Mat _red = new();
    private readonly Mat _redWarped = new();
    private readonly Rect[] _regions = new Rect[4];
    private readonly Mat[] _warped = [new(), new(), new(), new()];
    private readonly Mat[] _lit = [new(), new(), new(), new()];
    private readonly Mat _light = new();
    private readonly Mat _lightColor = new();
    private readonly Mat _lightFull = new();
    private readonly Mat _waveLight;
    private readonly Mat _visible = new();
    private readonly Mat _visibleFull = new();
    private readonly Mat _shaded = new();
    private readonly Mat _sample = new();
    private readonly Mat _tint = new(3, 4, MatType.CV_32FC1);

    private volatile bool _starting = true;
    private bool _ready;
    private float _lastSearch;
    private int _seenVersion;
    private bool _detected;
    private FaceEyes _guess;
    private FaceEyes _target;
    private FaceEyes _eyes;
    private Point2f _center;
    private float _wavelength = 60f;
    private float _reach = 900f;
    private float _bodyReach = 500f;

    // Body region in cells.
    private Rect _body;

    public RinneganTeleportStyle() : this(() => null) { }

    /// <param name="createEyeLocator">Makes the eye locator on first use; it may return <c>null</c> when there's none.</param>
    public RinneganTeleportStyle(Func<IEyeLocator?> createEyeLocator)
    {
        _tracker = new EyeTracker(createEyeLocator);

        // Each cell holds the coordinates of its center, so scaling up interpolates exact pixel coordinates.
        int w = W / Cell, h = H / Cell;
        var xs = new float[w * h];
        var ys = new float[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                xs[y * w + x] = x * Cell + (Cell - 1) / 2f;
                ys[y * w + x] = y * Cell + (Cell - 1) / 2f;
            }

        using (var gx = Mat.FromPixelData(h, w, MatType.CV_32FC1, xs)) _gridX = gx.Clone();
        using (var gy = Mat.FromPixelData(h, w, MatType.CV_32FC1, ys)) _gridY = gy.Clone();
        _ones = new Mat(h, w, MatType.CV_32FC1, Scalar.All(1));

        // Specks about two pixels across.
        using (var seed = new Mat(H / 2, W / 2, MatType.CV_32FC1))
        {
            Cv2.Randu(seed, Scalar.All(-0.5), Scalar.All(0.5));
            Cv2.Resize(seed, _grain, new Size(W, H), 0, 0, InterpolationFlags.Linear);
        }

        using (var m = Mat.FromPixelData(3, 1, MatType.CV_32FC1, WaveLight)) _waveLight = m.Clone();
    }

    public string Id => "rinnegan";
    public string Name => Loc.T("Style.Rinnegan");
    public string Glyph => "👁";
    public double DurationSeconds => Duration;

    public void Begin(bool appearing) => _starting = true;

    public void Transform(Mat person, Mat weights, in TeleportFrame frame)
    {
        float p = frame.Progress;
        if (_starting)
        {
            _starting = false;
            Start(weights);
        }

        // Searched on the camera image as it comes, before any of the effect is painted on it.
        if ((float.IsNaN(_lastSearch) || (p < SearchUntil && MathF.Abs(p - _lastSearch) >= SearchEvery)) && _tracker.Search(person))
            _lastSearch = p;
        FollowEyes(p);

        if (p >= GoneFrom)
        {
            weights.SetTo(Scalar.All(0));
            return;
        }

        float shade = Easing.Smooth((p - ShadeFrom) / ShadeIn);
        if (shade > 0)
            Shade(person, shade);

        // On the person, so they come apart with the face.
        float eyes = Easing.Smooth((p - EyesFrom) / EyesIn);
        if (eyes > 0.002f)
        {
            float rings = Easing.Smooth((p - RingsFrom) / RingsIn);
            float glow = 1f + 1.4f * Easing.Pulse(p, WaveFrom + 0.01f, 0.035f);
            float width = _eyes.Distance * EyeWidth;
            float breath = p * (float)Duration * 0.8f;
            RinneganEye.Draw(person, _eyes.Left, width, _eyes.Roll, eyes, rings, breath, glow);
            RinneganEye.Draw(person, _eyes.Right, width, _eyes.Roll, eyes, rings, breath + 0.5f, glow);
        }

        float dissolve = (p - DissolveFrom) / DissolveSpan;
        if (dissolve > 0)
            Dissolve(weights, Math.Min(dissolve, 1f));
    }

    public void Overlay(Mat output, in TeleportFrame frame)
    {
        if (frame.IsHidden || !_ready) return;

        float p = frame.Progress;
        float amplitude = WaveStrength(p);
        if (amplitude > 0.005f)
            Ripple(output, Front(p), amplitude);
    }

    /// <summary>Wave amplitude: rising as the wave leaves the eyes, weakening as it spreads, gone at the end.</summary>
    private static float WaveStrength(float p)
    {
        float t = (p - WaveFrom) / WaveSpan;
        if (t <= 0) return 0;
        return Easing.Smooth(t / 0.05f) * (1f - 0.45f * Math.Min(t, 1f)) * (1f - Easing.Smooth((p - WaveFadeFrom) / WaveFade));
    }

    /// <summary>Radius of the wave front: fast off the eyes, slowing down, at the far corner at the end of its span.</summary>
    private float Front(float p)
    {
        float t = Math.Max(0f, (p - WaveFrom) / WaveSpan);
        return _reach * (1f - MathF.Exp(-WaveSpeed * t)) / (1f - MathF.Exp(-WaveSpeed));
    }

    private void Start(Mat weights)
    {
        _tracker.Forget();
        _seenVersion = _tracker.Found.Version;
        _detected = false;
        _lastSearch = float.NaN;
        Measure(weights);
        _eyes = _target = _guess;
        Aim(_guess);
        _ready = true;
    }

    /// <summary>Moves the painted eyes toward the latest ones found, and the wave with them while it's still.</summary>
    private void FollowEyes(float p)
    {
        var (found, version) = _tracker.Found;
        if (version != _seenVersion && found is { } eyes)
        {
            _seenVersion = version;
            _target = eyes;
            if (!_detected)
            {
                _detected = true;
                _eyes = eyes;
            }
            if (WaveStrength(p) <= 0.005f && Distance(eyes.Between, _center) > 2f)
                Aim(eyes);
        }

        _eyes = new FaceEyes(Lerp(_eyes.Left, _target.Left, Follow), Lerp(_eyes.Right, _target.Right, Follow));
    }

    private void Shade(Mat person, float amount)
    {
        // Each output channel: keep of itself, plus amount of (base + detail * tint * luma).
        float keep = 1f - amount;
        for (int row = 0; row < 3; row++)
        {
            float k = amount * ShadowDetail * ShadowTint[row];
            for (int col = 0; col < 3; col++)
            {
                float luma = col switch { 0 => 0.114f, 1 => 0.587f, _ => 0.299f };
                _tint.Set(row, col, k * luma + (row == col ? keep : 0f));
            }
            _tint.Set(row, 3, amount * ShadowBase[row]);
        }

        using var roi = new Mat(person, Scaled(_body, Cell));
        Cv2.Transform(roi, _shaded, _tint);
        _shaded.CopyTo(roi);
    }

    /// <summary>
    /// A dissolve front sweeps out from between the eyes behind the wave, timed to cross the farthest part of the
    /// body as it ends: the shadow fades over a soft edge, rippled and broken into dark specks. Meanwhile thin
    /// parts (arms, hands, strands of hair) and the outline wear away from their edges, and toward the end whatever
    /// is still left crumbles everywhere at once, so no limb floats on alone.
    /// </summary>
    private void Dissolve(Mat weights, float t)
    {
        // visible = 0.5 + (radius - front) / soft + ripple + grain - crumble, clamped to 0..1. The ripple and the
        // grain stay within +-spread, so the margin keeps everything in place before the front and gone a margin
        // behind it; the crumble alone takes everything by the end.
        float soft = Math.Clamp(_wavelength * SoftFactor, MinSoft, MaxSoft);
        const float spread = BandRipple + Grain / 2f;
        float margin = (0.5f + spread) * soft;
        float front = -margin + (_bodyReach + 2 * margin) * MathF.Pow(t, FrontEase);
        float crumble = (0.5f + spread) * Easing.Smooth((t - CrumbleFrom) / (1f - CrumbleFrom));
        // Thin parts meet the front early: by up to the whole reach of the body, for the thinnest.
        float wear = _bodyReach * Easing.Smooth(t / ThinBy) / soft;

        using var radius = new Mat(_radius, _body);
        using var bias = new Mat(_bias, _body);
        using var thin = new Mat(_thin, _body);
        Cv2.ScaleAdd(radius, 1.0 / soft, bias, _visible);
        Cv2.ScaleAdd(thin, -wear, _visible, _visible);
        Cv2.Add(_visible, Scalar.All(0.5 - front / soft - crumble), _visible);

        // The grain goes in at full resolution, and the clamp after it, so the specks stay smooth.
        var body = Scaled(_body, Cell);
        Cv2.Resize(_visible, _visibleFull, body.Size, 0, 0, InterpolationFlags.Linear);
        using var grain = new Mat(_grain, body);
        Cv2.ScaleAdd(grain, Grain, _visibleFull, _visibleFull);
        Cv2.Threshold(_visibleFull, _visibleFull, 0, 0, ThresholdTypes.Tozero);
        Cv2.Threshold(_visibleFull, _visibleFull, 1, 1, ThresholdTypes.Trunc);
        using var bodyWeights = new Mat(weights, body);
        Cv2.Multiply(bodyWeights, _visibleFull, bodyWeights);
    }

    /// <summary>
    /// The shockwave: a ring of displaced space with a few ripples trailing behind it, bending the frame like a
    /// lens and catching a faint lavender light on its crests.
    /// </summary>
    private void Ripple(Mat output, float front, float amplitude)
    {
        // Only the ring the ripples are in: a square around the front, less a square inside where they've died out.
        var frameCells = new Rect(0, 0, W / Cell, H / Cell);
        var outer = Square(front + _wavelength, outward: true) & frameCells;
        if (outer.Width <= 0 || outer.Height <= 0) return;
        float calm = front - Calm * Decay * _wavelength;
        var inner = calm > 0 ? Square(calm / MathF.Sqrt(2f), outward: false) & outer : default;

        int count = 0;
        if (inner.Width <= 0 || inner.Height <= 0)
            _regions[count++] = outer;
        else
        {
            foreach (var strip in (ReadOnlySpan<Rect>)[
                         new Rect(outer.X, outer.Y, outer.Width, inner.Y - outer.Y),
                         new Rect(outer.X, inner.Bottom, outer.Width, outer.Bottom - inner.Bottom),
                         new Rect(outer.X, inner.Y, inner.X - outer.X, inner.Height),
                         new Rect(inner.Right, inner.Y, outer.Right - inner.Right, inner.Height)])
                if (strip.Width > 0 && strip.Height > 0)
                    _regions[count++] = strip;
        }

        // Warped from the untouched frame first, written back after, so the regions don't sample each other.
        Cv2.ExtractChannel(output, _red, 2);
        for (int i = 0; i < count; i++)
            RippleRegion(output, _regions[i], _warped[i], _lit[i], front, amplitude);
        for (int i = 0; i < count; i++)
        {
            using var region = new Mat(output, Scaled(_regions[i], Cell));
            Cv2.Add(_warped[i], _lit[i], region);
        }
    }

    /// <summary>A square around the wave center with the given half side, in whole cells.</summary>
    private Rect Square(float half, bool outward)
    {
        float left = (_center.X - half) / Cell, top = (_center.Y - half) / Cell;
        float right = (_center.X + half) / Cell, bottom = (_center.Y + half) / Cell;
        return outward
            ? Rect.FromLTRB((int)MathF.Floor(left), (int)MathF.Floor(top), (int)MathF.Ceiling(right), (int)MathF.Ceiling(bottom))
            : Rect.FromLTRB((int)MathF.Ceiling(left), (int)MathF.Ceiling(top), (int)MathF.Floor(right), (int)MathF.Floor(bottom));
    }

    private void RippleRegion(Mat output, Rect cells, Mat warped, Mat lit, float front, float amplitude)
    {
        // A cell of margin around the region, so scaling up interpolates its edges like everywhere else and
        // neighbouring regions meet without a seam.
        var padded = new Rect(cells.X - 1, cells.Y - 1, cells.Width + 2, cells.Height + 2) & new Rect(0, 0, W / Cell, H / Cell);
        using var radius = new Mat(_radius, padded);
        using var unitX = new Mat(_unitX, padded);
        using var unitY = new Mat(_unitY, padded);
        using var gridX = new Mat(_gridX, padded);
        using var gridY = new Mat(_gridY, padded);
        using var calm = new Mat(_calm, padded);

        // Distance behind the front: ripples decay behind it, and fall off steeply ahead of it.
        radius.ConvertTo(_behind, MatType.CV_32F, -1.0, front);
        Cv2.Threshold(_behind, _ahead, 0, 0, ThresholdTypes.TozeroInv);
        Cv2.Multiply(_ahead, _ahead, _ahead, -1.0 / (Lead * Lead * _wavelength * _wavelength));
        Cv2.Threshold(_behind, _envelope, 0, 0, ThresholdTypes.Tozero);
        Cv2.ScaleAdd(_envelope, -1.0 / (Decay * _wavelength), _ahead, _envelope);
        Cv2.Exp(_envelope, _envelope);

        // profile = envelope * sin(2 pi d / wavelength), d the distance behind the front.
        radius.ConvertTo(_angle, MatType.CV_32F, -MathF.Tau / _wavelength, MathF.Tau * front / _wavelength);
        Cv2.PolarToCart(_envelope, _angle, _cos, _profile);

        // Pushed outward on the crests, pulled in on the troughs; red a little further, for a hint of dispersion.
        Cv2.Multiply(_profile, calm, _step, -Bend * _wavelength * amplitude);
        Displace(gridX, gridY, unitX, unitY, 1f, _map);
        Displace(gridX, gridY, unitX, unitY, 1f + Chroma, _redMap);

        var area = Scaled(padded, Cell);
        var inner = new Rect((cells.X - padded.X) * Cell, (cells.Y - padded.Y) * Cell, cells.Width * Cell, cells.Height * Cell);
        Cv2.Resize(_map, _mapFull, area.Size, 0, 0, InterpolationFlags.Linear);
        Cv2.Resize(_redMap, _redMapFull, area.Size, 0, 0, InterpolationFlags.Linear);
        using (var map = new Mat(_mapFull, inner))
            Cv2.Remap(output, warped, map, _noMap, InterpolationFlags.Linear, BorderTypes.Reflect);
        using (var map = new Mat(_redMapFull, inner))
            Cv2.Remap(_red, _redWarped, map, _noMap, InterpolationFlags.Linear, BorderTypes.Reflect);
        Cv2.InsertChannel(_redWarped, warped, 2);

        // A faint light on the crests, strongest on the leading one.
        Cv2.Threshold(_profile, _light, 0, 0, ThresholdTypes.Tozero);
        Cv2.Multiply(_light, _light, _light, 255.0 * Highlight * amplitude);
        _light.ConvertTo(_light, MatType.CV_8U);
        Cv2.Transform(_light, _lightColor, _waveLight);
        Cv2.Resize(_lightColor, _lightFull, area.Size, 0, 0, InterpolationFlags.Linear);
        using (var light = new Mat(_lightFull, inner))
            light.CopyTo(lit);
    }

    /// <summary>map = grid + scale * step * unit, as a two-channel map.</summary>
    private void Displace(Mat gridX, Mat gridY, Mat unitX, Mat unitY, float scale, Mat map)
    {
        Cv2.Multiply(_step, unitX, _mapX, scale);
        Cv2.Add(gridX, _mapX, _mapX);
        Cv2.Multiply(_step, unitY, _mapY, scale);
        Cv2.Add(gridY, _mapY, _mapY);
        Cv2.Merge([_mapX, _mapY], map);
    }

    private static Rect Scaled(Rect cells, int factor) => new(cells.X * factor, cells.Y * factor, cells.Width * factor, cells.Height * factor);

    /// <summary>Finds the body in the matte, and guesses the eyes from the top of it for when no face is found.</summary>
    private void Measure(Mat weights)
    {
        Cv2.Resize(weights, _sample, new Size(W / Cell, H / Cell), 0, 0, InterpolationFlags.Area);
        Cv2.Threshold(_sample, _inside, 0.2, 255, ThresholdTypes.Binary);
        _inside.ConvertTo(_inside, MatType.CV_8UC1);

        // 1 on the outline of the person, falling to 0 a little way in: how thin each part is.
        using (var depth = new Mat())
        {
            Cv2.DistanceTransform(_inside, depth, DistanceTypes.L2, DistanceTransformMasks.Mask3);
            depth.ConvertTo(_thin, MatType.CV_32F, -Cell / ThinReach, 1.0);
            Cv2.Threshold(_thin, _thin, 0, 0, ThresholdTypes.Tozero);
        }

        var frameCells = new Rect(0, 0, W / Cell, H / Cell);
        var box = Cv2.BoundingRect(_inside);
        if (box.Width == 0 || box.Height == 0)
        {
            _body = frameCells;
            _guess = new FaceEyes(new Point2f(W / 2f - 45, H / 3f), new Point2f(W / 2f + 45, H / 3f));
            return;
        }

        // The eyes sit about halfway down the head, the top fifth of the person; the head is a bit over twice as
        // wide as the distance between them.
        var head = new Rect(box.X, box.Y, box.Width, Math.Max(1, box.Height / 5));
        using (var headPart = new Mat(_inside, head))
        {
            var moments = Cv2.Moments(headPart, true);
            float x = moments.M00 > 0 ? (float)(moments.M10 / moments.M00) + head.X : box.X + box.Width / 2f;
            int row = Math.Clamp(box.Y + (int)(head.Height * 0.6f), 0, _inside.Rows - 1);
            using var line = _inside.Row(row);
            float headWidth = Cv2.CountNonZero(line) * Cell;
            float distance = Math.Clamp(headWidth * 0.42f, 24f, 220f);
            float y = (row + 0.5f) * Cell;
            _guess = new FaceEyes(new Point2f(x * Cell - distance / 2, y), new Point2f(x * Cell + distance / 2, y));
        }

        const int pad = 12;
        _body = new Rect(box.X - pad, box.Y - pad, box.Width + 2 * pad, box.Height + 2 * pad) & frameCells;
    }

    /// <summary>Centers the wave and the dissolve between the eyes, sized after them.</summary>
    private void Aim(FaceEyes eyes)
    {
        _center = eyes.Between;
        _wavelength = Math.Clamp(eyes.Distance * WavelengthFactor, MinWavelength, MaxWavelength);

        float farX = Math.Max(_center.X, W - _center.X), farY = Math.Max(_center.Y, H - _center.Y);
        _reach = MathF.Sqrt(farX * farX + farY * farY) + 2 * _wavelength;

        using var dx = new Mat();
        using var dy = new Mat();
        using var safe = new Mat();
        Cv2.Subtract(_gridX, Scalar.All(_center.X), dx);
        Cv2.Subtract(_gridY, Scalar.All(_center.Y), dy);
        Cv2.Magnitude(dx, dy, _radius);
        Cv2.Max(_radius, 1.0, safe);
        Cv2.Divide(dx, safe, _unitX);
        Cv2.Divide(dy, safe, _unitY);

        // How far the dissolve has to go: to the farthest bit of the person, so nothing is left over at the end.
        _bodyReach = 0;
        if (Cv2.CountNonZero(_inside) > 0)
        {
            Cv2.MinMaxLoc(_radius, out _, out double farthest, out _, out _, _inside);
            _bodyReach = (float)farthest + Cell;
        }
        if (_bodyReach <= 0)
        {
            var body = Scaled(_body, Cell);
            float bodyX = Math.Max(Math.Abs(body.Left - _center.X), Math.Abs(body.Right - _center.X));
            float bodyY = Math.Max(Math.Abs(body.Top - _center.Y), Math.Abs(body.Bottom - _center.Y));
            _bodyReach = MathF.Sqrt(bodyX * bodyX + bodyY * bodyY);
        }

        // The wave leaves the eyes themselves still: no bending within an eye distance or so of their middle.
        float still = eyes.Distance * StillCore;
        _radius.ConvertTo(_calm, MatType.CV_32F, 1.0 / still, -0.5);
        Cv2.Threshold(_calm, _calm, 0, 0, ThresholdTypes.Tozero);
        Cv2.Threshold(_calm, _calm, 1, 1, ThresholdTypes.Trunc);
        using (var squared = new Mat())
        {
            Cv2.Multiply(_calm, _calm, squared);
            _calm.ConvertTo(_calm, MatType.CV_32F, -2.0, 3.0);
            Cv2.Multiply(_calm, squared, _calm);
        }

        // Dissolve bias: rings a wavelength apart.
        using var angle = new Mat();
        using var sin = new Mat();
        _radius.ConvertTo(angle, MatType.CV_32F, MathF.Tau / _wavelength);
        Cv2.PolarToCart(_ones, angle, _bias, sin);
        _bias.ConvertTo(_bias, MatType.CV_32F, BandRipple);
    }

    private static Point2f Lerp(Point2f from, Point2f to, float amount) =>
        new(from.X + (to.X - from.X) * amount, from.Y + (to.Y - from.Y) * amount);

    private static float Distance(Point2f a, Point2f b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    /// <summary>Waits for a running eye search, so tests see its result on the next frame.</summary>
    internal void SettleEyes() => _tracker.Settle();

    public void Dispose()
    {
        _tracker.Dispose();
        foreach (var mat in _warped.Concat(_lit))
            mat.Dispose();
        foreach (var mat in new[] { _gridX, _gridY, _ones, _inside, _radius, _unitX, _unitY, _bias, _calm, _thin, _grain, _behind, _ahead,
                                    _envelope, _angle, _cos, _profile, _step, _mapX, _mapY, _map, _mapFull, _redMap,
                                    _redMapFull, _noMap, _red, _redWarped, _light, _lightColor, _lightFull, _waveLight,
                                    _visible, _visibleFull, _shaded, _sample, _tint })
            mat.Dispose();
    }
}
