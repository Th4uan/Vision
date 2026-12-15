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
    private const float Decay = 1.1f;
    private const float Calm = 4.5f;
    private const float Lead = 0.18f;
    private const float Bend = 0.17f;
    private const float WaveSpeed = 1.6f;
    private const float Highlight = 0.3f;
    private const float Band = 2.4f;
    private const float BandRipple = 0.3f;
    private const float BandNoise = 0.7f;
    private const float Sharpness = 5f;

    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;
    private const int Cell = 4;

    // Shadow: luma tinted purple-black, per output channel B, G, R.
    private static readonly float[] ShadowTint = [0.62f, 0.30f, 0.52f];
    private const float ShadowLevel = 0.55f;
    private const float Rim = 0.8f;

    // Light colours as 3x1 matrices, from one-channel intensity to B, G, R.
    private static readonly float[] WaveLight = [1f, 185 / 255f, 230 / 255f];
    private static readonly float[] RimLight = [1f, 175 / 255f, 225 / 255f];

    private readonly EyeTracker _tracker;

    // Quarter resolution, whole frame: one pixel per cell of 4x4.
    private readonly Mat _gridX;
    private readonly Mat _gridY;
    private readonly Mat _ones;
    private readonly Mat _noise;
    private readonly Mat _radius = new();
    private readonly Mat _unitX = new();
    private readonly Mat _unitY = new();
    private readonly Mat _bias = new();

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
    private readonly Mat _noMap = new();
    private readonly Rect[] _regions = new Rect[4];
    private readonly Mat[] _warped = [new(), new(), new(), new()];
    private readonly Mat[] _lit = [new(), new(), new(), new()];
    private readonly Mat _light = new();
    private readonly Mat _lightColor = new();
    private readonly Mat _rim = new();
    private readonly Mat _rimColor = new();
    private readonly Mat _rimFull = new();
    private readonly Mat _waveLight;
    private readonly Mat _rimLight;
    private readonly Mat _visible = new();
    private readonly Mat _visibleFull = new();
    private readonly Mat _shaded = new();
    private readonly Mat _sample = new();
    private readonly Mat _tint = new(3, 3, MatType.CV_32FC1);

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

        int w = W / Cell, h = H / Cell;
        var xs = new float[w * h];
        var ys = new float[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                xs[y * w + x] = x * Cell;
                ys[y * w + x] = y * Cell;
            }

        using (var gx = Mat.FromPixelData(h, w, MatType.CV_32FC1, xs)) _gridX = gx.Clone();
        using (var gy = Mat.FromPixelData(h, w, MatType.CV_32FC1, ys)) _gridY = gy.Clone();
        _ones = new Mat(h, w, MatType.CV_32FC1, Scalar.All(1));

        // Soft blotches, -0.5..0.5, so the rings don't come apart along perfect circles.
        // Two octaves, at 32 and 16 pixels: finer than that shows the quarter resolution.
        _noise = new Mat(h, w, MatType.CV_32FC1, Scalar.All(0));
        using (var seed = new Mat())
        using (var octave = new Mat())
            foreach (var (cells, weight) in new[] { (8, 0.55), (4, 0.45) })
            {
                seed.Create(h / cells, w / cells, MatType.CV_32FC1);
                Cv2.Randu(seed, Scalar.All(0), Scalar.All(1));
                Cv2.Resize(seed, octave, new Size(w, h), 0, 0, InterpolationFlags.Cubic);
                Cv2.ScaleAdd(octave, weight, _noise, _noise);
            }
        Cv2.Normalize(_noise, _noise, -0.5, 0.5, NormTypes.MinMax);

        using (var m = Mat.FromPixelData(3, 1, MatType.CV_32FC1, WaveLight)) _waveLight = m.Clone();
        using (var m = Mat.FromPixelData(3, 1, MatType.CV_32FC1, RimLight)) _rimLight = m.Clone();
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
            Dissolve(person, weights, Math.Min(dissolve, 1f));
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

    /// <summary>
    /// A dissolve front sweeps out from between the eyes over the body; behind it the shadow comes apart in rings,
    /// the bands between them first.
    /// </summary>
    private void Dissolve(Mat person, Mat weights, float t)
    {
        // visible = 0.5 + sharpness (lift + bias - (front - radius) / band), clamped to 0..1: a crisp edge that
        // the bias (rings and noise, within +-spread) keeps behind the front, and that has crossed everything a
        // band and a bit behind it.
        const float spread = BandRipple + BandNoise / 2f;
        const float lift = 0.1f + spread;
        float band = _wavelength * Band;
        float front = (_bodyReach + (lift + spread + 0.5f / Sharpness) * band) * t;

        using var radius = new Mat(_radius, _body);
        using var bias = new Mat(_bias, _body);
        Cv2.ScaleAdd(radius, Sharpness / band, bias, _visible);
        Cv2.Add(_visible, Scalar.All(0.5 + Sharpness * (lift - front / band)), _visible);

        // Clamped after scaling up, so the crisp edge stays smooth.
        var body = Scaled(_body, Cell);
        Cv2.Resize(_visible, _visibleFull, body.Size, 0, 0, InterpolationFlags.Linear);
        Clamp(_visibleFull);
        using var bodyWeights = new Mat(weights, body);
        Cv2.Multiply(bodyWeights, _visibleFull, bodyWeights);
        Clamp(_visible);

        // The edges of what's left glow lavender: (4 v (1 - v))^2 peaks halfway through.
        _visible.ConvertTo(_rim, MatType.CV_32F, -1.0, 1.0);
        Cv2.Multiply(_rim, _visible, _rim, 4.0);
        Cv2.Multiply(_rim, _rim, _rim, 255.0 * Rim);
        _rim.ConvertTo(_rim, MatType.CV_8U);
        Cv2.Transform(_rim, _rimColor, _rimLight);
        Cv2.Resize(_rimColor, _rimFull, body.Size, 0, 0, InterpolationFlags.Linear);
        using var bodyPixels = new Mat(person, body);
        Cv2.Add(bodyPixels, _rimFull, bodyPixels);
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
        using var radius = new Mat(_radius, cells);
        using var unitX = new Mat(_unitX, cells);
        using var unitY = new Mat(_unitY, cells);
        using var gridX = new Mat(_gridX, cells);
        using var gridY = new Mat(_gridY, cells);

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

        // Pushed outward on the crests, pulled in on the troughs.
        _profile.ConvertTo(_step, MatType.CV_32F, -Bend * _wavelength * amplitude);
        Cv2.Multiply(_step, unitX, _mapX);
        Cv2.Add(gridX, _mapX, _mapX);
        Cv2.Multiply(_step, unitY, _mapY);
        Cv2.Add(gridY, _mapY, _mapY);
        Cv2.Merge([_mapX, _mapY], _map);

        var area = Scaled(cells, Cell);
        Cv2.Resize(_map, _mapFull, area.Size, 0, 0, InterpolationFlags.Linear);
        Cv2.Remap(output, warped, _mapFull, _noMap, InterpolationFlags.Linear, BorderTypes.Reflect);

        // Light on the crests, strongest on the leading one.
        Cv2.Threshold(_profile, _light, 0, 0, ThresholdTypes.Tozero);
        Cv2.Multiply(_light, _light, _light, 255.0 * Highlight * amplitude);
        _light.ConvertTo(_light, MatType.CV_8U);
        Cv2.Transform(_light, _lightColor, _waveLight);
        Cv2.Resize(_lightColor, lit, area.Size, 0, 0, InterpolationFlags.Linear);
    }

    private static void Clamp(Mat values)
    {
        Cv2.Threshold(values, values, 0, 0, ThresholdTypes.Tozero);
        Cv2.Threshold(values, values, 1, 1, ThresholdTypes.Trunc);
    }

    private static Rect Scaled(Rect cells, int factor) => new(cells.X * factor, cells.Y * factor, cells.Width * factor, cells.Height * factor);

    /// <summary>Finds the body in the matte, and guesses the eyes from the top of it for when no face is found.</summary>
    private void Measure(Mat weights)
    {
        Cv2.Resize(weights, _sample, new Size(W / Cell, H / Cell), 0, 0, InterpolationFlags.Area);
        using var inside = new Mat();
        Cv2.Threshold(_sample, inside, 0.4, 255, ThresholdTypes.Binary);
        inside.ConvertTo(inside, MatType.CV_8UC1);

        var frameCells = new Rect(0, 0, W / Cell, H / Cell);
        var box = Cv2.BoundingRect(inside);
        if (box.Width == 0 || box.Height == 0)
        {
            _body = frameCells;
            _guess = new FaceEyes(new Point2f(W / 2f - 45, H / 3f), new Point2f(W / 2f + 45, H / 3f));
            return;
        }

        // The eyes sit about halfway down the head, the top fifth of the person; the head is a bit over twice as
        // wide as the distance between them.
        var head = new Rect(box.X, box.Y, box.Width, Math.Max(1, box.Height / 5));
        using (var headPart = new Mat(inside, head))
        {
            var moments = Cv2.Moments(headPart, true);
            float x = moments.M00 > 0 ? (float)(moments.M10 / moments.M00) + head.X : box.X + box.Width / 2f;
            int row = Math.Clamp(box.Y + (int)(head.Height * 0.6f), 0, inside.Rows - 1);
            using var line = inside.Row(row);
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

        var body = Scaled(_body, Cell);
        float bodyX = Math.Max(Math.Abs(body.Left - _center.X), Math.Abs(body.Right - _center.X));
        float bodyY = Math.Max(Math.Abs(body.Top - _center.Y), Math.Abs(body.Bottom - _center.Y));
        _bodyReach = MathF.Sqrt(bodyX * bodyX + bodyY * bodyY);

        using var dx = new Mat();
        using var dy = new Mat();
        using var safe = new Mat();
        Cv2.Subtract(_gridX, Scalar.All(_center.X), dx);
        Cv2.Subtract(_gridY, Scalar.All(_center.Y), dy);
        Cv2.Magnitude(dx, dy, _radius);
        Cv2.Max(_radius, 1.0, safe);
        Cv2.Divide(dx, safe, _unitX);
        Cv2.Divide(dy, safe, _unitY);

        // Dissolve bias: rings a wavelength apart, roughened by the noise, scaled to the edge's sharpness.
        using var angle = new Mat();
        using var sin = new Mat();
        _radius.ConvertTo(angle, MatType.CV_32F, MathF.Tau / _wavelength);
        Cv2.PolarToCart(_ones, angle, _bias, sin);
        Cv2.AddWeighted(_bias, BandRipple * Sharpness, _noise, BandNoise * Sharpness, 0, _bias);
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
        foreach (var mat in new[] { _gridX, _gridY, _ones, _noise, _radius, _unitX, _unitY, _bias, _behind, _ahead, _envelope,
                                    _angle, _cos, _profile, _step, _mapX, _mapY, _map, _mapFull, _noMap, _light, _lightColor,
                                    _rim, _rimColor, _rimFull, _waveLight, _rimLight, _visible, _visibleFull, _shaded,
                                    _sample, _tint })
            mat.Dispose();
    }
}
