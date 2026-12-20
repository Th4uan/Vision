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
    private const float ShadeSpan = 0.15f;
    private const float WaveFrom = 0.3f;
    private const float WaveSpan = 0.5f;
    private const float WaveFadeFrom = 0.66f;
    private const float WaveFade = 0.29f;
    private const float DissolveFrom = 0.38f;
    private const float DissolveSpan = 0.31f;
    private const float GoneFrom = 0.74f;

    // Eye searches: one as soon as the teleport starts, then every so often while the eyes show.
    private const float SearchEvery = 0.06f;
    private const float SearchUntil = 0.5f;
    private const float Follow = 0.5f;

    // Eye size from the distance between the eyes; ripple size from both.
    private const float EyeWidth = 0.5f;
    private const float WavelengthFactor = 0.75f;
    private const float MinWavelength = 36f;
    private const float MaxWavelength = 80f;

    // Shockwave: wide ripples, bent gently enough that lines never fold over (slope 2 pi Bend < 1).
    private const float RippleScale = 1.5f;
    private const float Decay = 1.4f;
    private const float Calm = 3.8f;
    private const float Lead = 0.18f;
    private const float Bend = 0.075f;
    private const float StillCore = 0.9f;
    private const float WaveSpeed = 1.6f;
    private const float Highlight = 0.045f;

    // Dissolve edge: a soft fade a few tens of pixels wide, frayed by noise and pushed in and out by broad blotches.
    private const float SoftFactor = 0.55f;
    private const float MinSoft = 20f;
    private const float MaxSoft = 40f;
    private const float BandRipple = 0.15f;
    private const float Fray = 0.45f;
    private const float Blotch = 0.14f;
    // The dissolve runs faster upward than downward: the head goes before the shoulders, and no part of it floats on
    // above a gap at the neck.
    private const float Lean = 0.2f;
    private const float FrontEase = 0.65f;
    private const float CrumbleFrom = 0.45f;
    private const float ThinReach = 45f;
    private const float ThinBy = 0.7f;

    // Pieces that break off fade by their size: below this share of the biggest piece left (or of a fair part of
    // the whole person, once only bits are left) they go, early in the dissolve.
    private const float Fragment = 0.35f;
    private const float FairPart = 0.15f;

    // Every piece left wears away a rim this wide, so thin bridges between parts go first and no part of the person
    // hangs on by a thin neck; comes in over the first part of the dissolve. Pieces end in a soft edge this wide.
    private const float Bridge = 20f;
    private const float BridgeIn = 0.15f;
    private const float PieceEdge = 8f;
    private const float RimFray = 20f;
    private const float FragmentFade = 0.2f;

    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;
    private const int Cell = 4;

    // Shadow: a near-flat dark purple with a hint of the person's shading, per output channel B, G, R, and a
    // purple light along its edges so it still reads over black.
    private static readonly float[] ShadowBase = [62f, 26f, 52f];
    private static readonly float[] ShadowTint = [0.62f, 0.30f, 0.52f];
    private const float ShadowDetail = 0.18f;
    // The shadow spreads from the eyes over the body behind a soft edge this many dissolve edges wide, pushed in and
    // out by broad blotches.
    private const float ShadeSoft = 3f;
    private const float ShadeBlotch = 0.6f;
    private const float Rim = 1.6f;

    // Lights as 3x1 matrices, from one-channel intensity to B, G, R: purple.
    private static readonly float[] WaveLight = [1f, 90 / 255f, 190 / 255f];
    private static readonly float[] RimLight = [1f, 110 / 255f, 200 / 255f];

    private readonly EyeTracker _tracker;

    // Quarter resolution, whole frame: one pixel per cell of 4x4.
    private readonly Mat _gridX;
    private readonly Mat _gridY;
    private readonly Mat _ones;
    private readonly Mat _inside = new();
    private readonly Mat _thin = new();
    private readonly Mat _radius = new();
    private readonly Mat _distance = new();
    private readonly Mat _unitX = new();
    private readonly Mat _unitY = new();
    private readonly Mat _bias = new();
    private readonly Mat _calm = new();

    private readonly Mat _fray = new();
    private readonly Mat _blotches = new();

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
    private readonly Mat _light = new();
    private readonly Mat _lightColor = new();
    private readonly Mat _lightFull = new();
    private readonly Mat _waveLight;
    private readonly Mat _rimLight;
    private readonly Mat _visible = new();
    private readonly Mat _visibleFull = new();
    private readonly Mat _matte = new();
    private readonly Mat _pieces = new();
    private readonly Mat _labels = new();
    private readonly Mat _stats = new();
    private readonly Mat _centroids = new();
    private readonly Mat _fade = new();
    private readonly Mat _depth = new();
    private readonly Mat _core = new();
    private readonly Mat _cores = new();
    private readonly Mat _fadeFull = new();
    private readonly Mat _edge = new();
    private readonly Mat _edgeSoft = new();
    private readonly Mat _edgeColor = new();
    private readonly Mat _edgeFull = new();
    private readonly Mat _shaded = new();
    private readonly Mat _lids = new(H, W, MatType.CV_8UC3, Scalar.All(0));
    private readonly Mat _dark = new();
    private readonly Mat _darkFull = new();
    private readonly Mat _darkInverse = new();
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
    private float _rippleLength = 90f;
    private float _soft = 30f;
    private float _spread = 1f;
    private int _bodyCells = 1;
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

        // Noise, -0.5..0.5: fine wisps about 12 pixels across, and broad blotches about 64.
        Noise(_fray, 3, w, h);
        Noise(_blotches, 16, w, h);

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

        // The real eyes as they come, for their lids and lashes to stay on top of the painted ones.
        float eyes = Easing.Smooth((p - EyesFrom) / EyesIn);
        float width = _eyes.Distance * EyeWidth;
        var eyeArea = (RinneganEye.Bounds(_eyes.Left, width) | RinneganEye.Bounds(_eyes.Right, width)) & new Rect(0, 0, W, H);
        float shade = (p - ShadeFrom) / ShadeSpan;
        bool keepLids = shade > 0 && eyes > 0.002f && eyeArea.Width > 0 && eyeArea.Height > 0;
        if (keepLids)
        {
            using var from = new Mat(person, eyeArea);
            using var to = new Mat(_lids, eyeArea);
            from.CopyTo(to);
        }

        if (shade > 0)
            Shade(person, Math.Min(shade, 1f));

        // On the person, so they come apart with the face.
        if (eyes > 0.002f)
        {
            float rings = Easing.Smooth((p - RingsFrom) / RingsIn);
            float glow = 1f + 1.4f * Easing.Pulse(p, WaveFrom + 0.01f, 0.035f);
            float breath = p * (float)Duration * 0.8f;
            var lids = keepLids ? _lids : person;
            RinneganEye.Draw(person, lids, _eyes.Left, width, _eyes.Roll, eyes, rings, breath, glow);
            RinneganEye.Draw(person, lids, _eyes.Right, width, _eyes.Roll, eyes, rings, breath + 0.5f, glow);
        }

        float dissolve = (p - DissolveFrom) / DissolveSpan;
        if (dissolve > 0)
            Dissolve(weights, Math.Min(dissolve, 1f));
        if (shade > 0)
            LightEdges(person, weights, Easing.Smooth(shade));
    }

    public bool WarpsBackground => true;

    /// <summary>The shockwave bends the room only, so what's left of the person keeps a sharp outline.</summary>
    public void TransformBackground(Mat background, in TeleportFrame frame)
    {
        if (!_ready) return;

        float p = frame.Progress;
        float amplitude = WaveStrength(p);
        if (amplitude > 0.005f)
            Ripple(background, Front(p), amplitude);
    }

    public void Overlay(Mat output, in TeleportFrame frame)
    {
        if (frame.IsHidden || !_ready) return;

        float p = frame.Progress;
        float amplitude = WaveStrength(p);
        if (amplitude > 0.005f)
            Shimmer(output, Front(p), amplitude);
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

    /// <summary>
    /// The shadow: spreading out from the eyes over the body as <paramref name="t"/> goes 0..1, over a soft edge
    /// that slows down as it goes.
    /// </summary>
    private void Shade(Mat person, float t)
    {
        // Each output channel: base + detail * tint * luma.
        for (int row = 0; row < 3; row++)
        {
            float k = ShadowDetail * ShadowTint[row];
            for (int col = 0; col < 3; col++)
            {
                float luma = col switch { 0 => 0.114f, 1 => 0.587f, _ => 0.299f };
                _tint.Set(row, col, k * luma);
            }
            _tint.Set(row, 3, ShadowBase[row]);
        }

        var body = Scaled(_body, Cell);
        using var roi = new Mat(person, body);
        Cv2.Transform(roi, _shaded, _tint);
        if (t >= 1f)
        {
            _shaded.CopyTo(roi);
            return;
        }

        // dark = 0.5 + (front - distance) / soft + blotches, clamped to 0..1; the front slows down as it goes.
        float soft = _soft * ShadeSoft;
        float margin = (0.5f + ShadeBlotch / 2f) * soft;
        float front = -margin + (_bodyReach + 2 * margin) * (1f - (1f - t) * (1f - t));
        using var distance = new Mat(_distance, _body);
        using var blotches = new Mat(_blotches, _body);
        distance.ConvertTo(_dark, MatType.CV_32F, -1.0 / soft, 0.5 + front / soft);
        Cv2.ScaleAdd(blotches, ShadeBlotch, _dark, _dark);
        Cv2.Resize(_dark, _darkFull, body.Size, 0, 0, InterpolationFlags.Linear);
        Clamp(_darkFull);
        _darkFull.ConvertTo(_darkInverse, MatType.CV_32F, -1.0, 1.0);
        Cv2.BlendLinear(_shaded, roi, _darkFull, _darkInverse, roi);
    }

    /// <summary>
    /// A dissolve front sweeps out from between the eyes behind the wave, timed to cross the farthest part of the
    /// body as it ends: the shadow fades over a soft, frayed edge that broad blotches push in and out. Meanwhile
    /// thin parts (arms, hands, strands of hair) and the outline wear away from their edges, pieces that break off
    /// fade by their size, and toward the end whatever is still left crumbles everywhere at once.
    /// </summary>
    private void Dissolve(Mat weights, float t)
    {
        // visible = 0.5 + (radius - front) / soft + bias - wear * thin - crumble, clamped to 0..1. The bias (ripples
        // and noise) stays within +-spread, so the margin keeps everything in place before the front and gone a
        // margin behind it; the crumble alone takes everything by the end.
        float margin = (0.5f + _spread) * _soft;
        float front = -margin + (_bodyReach + 2 * margin) * MathF.Pow(t, FrontEase);
        float crumble = (0.5f + _spread) * Easing.Smooth((t - CrumbleFrom) / (1f - CrumbleFrom));
        // Thin parts meet the front early: by up to the whole reach of the body, for the thinnest.
        float wear = _bodyReach * Easing.Smooth(t / ThinBy) / _soft;

        using var radius = new Mat(_distance, _body);
        using var bias = new Mat(_bias, _body);
        using var thin = new Mat(_thin, _body);
        Cv2.ScaleAdd(radius, 1.0 / _soft, bias, _visible);
        Cv2.ScaleAdd(thin, -wear, _visible, _visible);
        Cv2.Add(_visible, Scalar.All(0.5 - front / _soft - crumble), _visible);

        // Clamped after scaling up, so the edge stays smooth.
        var body = Scaled(_body, Cell);
        Cv2.Resize(_visible, _visibleFull, body.Size, 0, 0, InterpolationFlags.Linear);
        Clamp(_visibleFull);
        Clamp(_visible);

        using var bodyWeights = new Mat(weights, body);
        Cv2.Resize(bodyWeights, _matte, _body.Size, 0, 0, InterpolationFlags.Area);
        Cv2.Multiply(_matte, _visible, _matte);
        FadePieces(t);
        Cv2.Resize(_fade, _fadeFull, body.Size, 0, 0, InterpolationFlags.Linear);
        Cv2.Multiply(_visibleFull, _fadeFull, _visibleFull);
        Cv2.Multiply(bodyWeights, _visibleFull, bodyWeights);
    }

    /// <summary>
    /// Wears away what's left of the person (<see cref="_matte"/>) from its outlines in, into <see cref="_fade"/>:
    /// everything loses a rim, frayed so thin parts break into bits rather than thin out evenly, so thin bridges
    /// and limbs go and no part hangs on by a thin neck. What's left of the thicker parts are pieces; small ones
    /// (bits that came loose, or were apart all along like a hand reaching in from the edge) shrink to nothing early.
    /// Everything stays solid inside as it shrinks, rather than turning see-through.
    /// </summary>
    private unsafe void FadePieces(float t)
    {
        Cv2.Threshold(_matte, _pieces, 0.35, 255, ThresholdTypes.Binary);
        _pieces.ConvertTo(_pieces, MatType.CV_8U);
        Cv2.DistanceTransform(_pieces, _depth, DistanceTypes.L2, DistanceTransformMasks.Mask3);

        // In pixels from the outline, less the rim and its fray: above 0 is the core of a piece.
        float wearing = Easing.Smooth(t / BridgeIn);
        float rim = Bridge * wearing;
        using (var fray = new Mat(_fray, _body))
        {
            _depth.ConvertTo(_core, MatType.CV_32F, Cell, -rim);
            Cv2.ScaleAdd(fray, -RimFray * wearing, _core, _core);
        }
        Cv2.Threshold(_core, _cores, 0, 255, ThresholdTypes.Binary);
        _cores.ConvertTo(_cores, MatType.CV_8U);
        int count = Cv2.ConnectedComponentsWithStats(_cores, _labels, _stats, _centroids, PixelConnectivity.Connectivity8, MatType.CV_32S);

        int rows = _labels.Rows, cols = _labels.Cols;
        Span<float> deepest = count <= 256 ? stackalloc float[count] : new float[count];
        deepest.Clear();
        for (int y = 0; y < rows; y++)
        {
            int* label = (int*)_labels.Ptr(y);
            float* core = (float*)_core.Ptr(y);
            for (int x = 0; x < cols; x++)
                deepest[label[x]] = Math.Max(deepest[label[x]], core[x]);
        }

        // How much further each piece is worn, in pixels: nothing for the body, all of it for small bits.
        Span<float> cuts = count <= 256 ? stackalloc float[count] : new float[count];
        float soon = Math.Min(1f, t / FragmentFade);
        int biggest = (int)(FairPart * _bodyCells);
        for (int i = 1; i < count; i++)
            biggest = Math.Max(biggest, _stats.At<int>(i, (int)ConnectedComponentsTypes.Area));
        for (int i = 1; i < count; i++)
        {
            float size = Math.Min(1f, _stats.At<int>(i, (int)ConnectedComponentsTypes.Area) / (Fragment * biggest));
            float going = (1f - Easing.Smooth((size - 0.5f) / 0.5f)) * soon;
            cuts[i] = going * (deepest[i] + PieceEdge);
        }

        // Only the cores show, each worn by its own cut: solid inside, fading over a soft edge to nothing at the cut.
        // A thin limb with no core left goes altogether. Until the wear comes in, everything stays as it is.
        for (int y = 0; y < rows; y++)
        {
            int* label = (int*)_labels.Ptr(y);
            float* core = (float*)_core.Ptr(y);
            for (int x = 0; x < cols; x++)
                core[x] = label[x] == 0 ? 0f : Math.Clamp((core[x] - cuts[label[x]]) / PieceEdge, 0f, 1f);
        }
        if (wearing < 1f)
            _core.ConvertTo(_core, MatType.CV_32F, wearing, 1f - wearing);
        Cv2.GaussianBlur(_core, _fade, new Size(0, 0), 0.8);
    }

    /// <summary>A purple light just inside the edges of what's left of the shadow, so it reads over black.</summary>
    private void LightEdges(Mat person, Mat weights, float amount)
    {
        var body = Scaled(_body, Cell);
        using var bodyWeights = new Mat(weights, body);
        Cv2.Resize(bodyWeights, _edge, _body.Size, 0, 0, InterpolationFlags.Area);
        Cv2.GaussianBlur(_edge, _edgeSoft, new Size(0, 0), 1.2);
        Cv2.Subtract(_edge, _edgeSoft, _edge);
        Cv2.Threshold(_edge, _edge, 0, 0, ThresholdTypes.Tozero);
        _edge.ConvertTo(_edge, MatType.CV_8U, 255.0 * Rim * amount);
        Cv2.Transform(_edge, _edgeColor, _rimLight);
        Cv2.Resize(_edgeColor, _edgeFull, body.Size, 0, 0, InterpolationFlags.Linear);
        using var bodyPixels = new Mat(person, body);
        Cv2.Add(bodyPixels, _edgeFull, bodyPixels);
    }

    private static void Clamp(Mat values)
    {
        Cv2.Threshold(values, values, 0, 0, ThresholdTypes.Tozero);
        Cv2.Threshold(values, values, 1, 1, ThresholdTypes.Trunc);
    }

    /// <summary>Smooth noise, -0.5..0.5, with features about <paramref name="cells"/> cells across.</summary>
    private static void Noise(Mat noise, int cells, int width, int height)
    {
        using var seed = new Mat(height / cells + 2, width / cells + 2, MatType.CV_32FC1);
        Cv2.Randu(seed, Scalar.All(0), Scalar.All(1));
        using var big = new Mat();
        Cv2.Resize(seed, big, new Size(seed.Cols * cells, seed.Rows * cells), 0, 0, InterpolationFlags.Cubic);
        using (var crop = new Mat(big, new Rect(cells, cells, width, height)))
            crop.CopyTo(noise);
        Cv2.Normalize(noise, noise, -0.5, 0.5, NormTypes.MinMax);
    }

    /// <summary>
    /// The shockwave: a ring of displaced space with a few ripples trailing behind it, bending the room like a lens.
    /// </summary>
    private void Ripple(Mat background, float front, float amplitude)
    {
        int count = Regions(front);

        // Warped from the untouched room first, written back after, so the regions don't sample each other.
        for (int i = 0; i < count; i++)
            WarpRegion(background, _regions[i], _warped[i], front, amplitude);
        for (int i = 0; i < count; i++)
        {
            using var region = new Mat(background, Scaled(_regions[i], Cell));
            _warped[i].CopyTo(region);
        }
    }

    /// <summary>A faint purple shimmer on the crests of the shockwave, over the person and the room alike.</summary>
    private void Shimmer(Mat output, float front, float amplitude)
    {
        int count = Regions(front);
        for (int i = 0; i < count; i++)
            ShimmerRegion(output, _regions[i], front, amplitude);
    }

    /// <summary>
    /// The ring the ripples are in, as up to four regions in <see cref="_regions"/>: a square around the front, less a
    /// square inside where they've died out.
    /// </summary>
    /// <returns>How many regions there are.</returns>
    private int Regions(float front)
    {
        var frameCells = new Rect(0, 0, W / Cell, H / Cell);
        var outer = Square(front + _rippleLength, outward: true) & frameCells;
        if (outer.Width <= 0 || outer.Height <= 0) return 0;
        float calm = front - Calm * Decay * _rippleLength;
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
        return count;
    }

    /// <summary>
    /// A square around the wave center with the given half side, in whole cells: covering it when
    /// <paramref name="outward"/>, else inside it, and empty when no whole cell fits.
    /// </summary>
    private Rect Square(float half, bool outward)
    {
        float left = (_center.X - half) / Cell, top = (_center.Y - half) / Cell;
        float right = (_center.X + half) / Cell, bottom = (_center.Y + half) / Cell;
        var (l, t, r, b) = outward
            ? ((int)MathF.Floor(left), (int)MathF.Floor(top), (int)MathF.Ceiling(right), (int)MathF.Ceiling(bottom))
            : ((int)MathF.Ceiling(left), (int)MathF.Ceiling(top), (int)MathF.Floor(right), (int)MathF.Floor(bottom));
        return r > l && b > t ? new Rect(l, t, r - l, b - t) : default;
    }

    /// <summary>
    /// The ripples over <paramref name="cells"/> and a cell of margin around it, into <see cref="_profile"/>. The margin
    /// lets scaling up interpolate the region's edges like everywhere else, so neighbouring regions meet without a seam.
    /// </summary>
    /// <returns>The region with its margin, in cells.</returns>
    private Rect Profile(Rect cells, float front)
    {
        var padded = new Rect(cells.X - 1, cells.Y - 1, cells.Width + 2, cells.Height + 2) & new Rect(0, 0, W / Cell, H / Cell);
        using var radius = new Mat(_radius, padded);

        // Distance behind the front: ripples decay behind it, and fall off steeply ahead of it.
        float length = _rippleLength;
        radius.ConvertTo(_behind, MatType.CV_32F, -1.0, front);
        Cv2.Threshold(_behind, _ahead, 0, 0, ThresholdTypes.TozeroInv);
        Cv2.Multiply(_ahead, _ahead, _ahead, -1.0 / (Lead * Lead * length * length));
        Cv2.Threshold(_behind, _envelope, 0, 0, ThresholdTypes.Tozero);
        Cv2.ScaleAdd(_envelope, -1.0 / (Decay * length), _ahead, _envelope);
        Cv2.Exp(_envelope, _envelope);

        // profile = envelope * sin(2 pi d / length), d the distance behind the front.
        radius.ConvertTo(_angle, MatType.CV_32F, -MathF.Tau / length, MathF.Tau * front / length);
        Cv2.PolarToCart(_envelope, _angle, _cos, _profile);
        return padded;
    }

    /// <summary>Where <paramref name="cells"/> lies within <paramref name="padded"/>, in pixels.</summary>
    private static Rect Inner(Rect cells, Rect padded) =>
        new((cells.X - padded.X) * Cell, (cells.Y - padded.Y) * Cell, cells.Width * Cell, cells.Height * Cell);

    private void WarpRegion(Mat background, Rect cells, Mat warped, float front, float amplitude)
    {
        var padded = Profile(cells, front);
        using var unitX = new Mat(_unitX, padded);
        using var unitY = new Mat(_unitY, padded);
        using var gridX = new Mat(_gridX, padded);
        using var gridY = new Mat(_gridY, padded);
        using var calm = new Mat(_calm, padded);

        // Pushed outward on the crests, pulled in on the troughs.
        Cv2.Multiply(_profile, calm, _step, -Bend * _rippleLength * amplitude);
        Cv2.Multiply(_step, unitX, _mapX);
        Cv2.Add(gridX, _mapX, _mapX);
        Cv2.Multiply(_step, unitY, _mapY);
        Cv2.Add(gridY, _mapY, _mapY);
        Cv2.Merge([_mapX, _mapY], _map);

        Cv2.Resize(_map, _mapFull, Scaled(padded, Cell).Size, 0, 0, InterpolationFlags.Linear);
        using var map = new Mat(_mapFull, Inner(cells, padded));
        Cv2.Remap(background, warped, map, _noMap, InterpolationFlags.Linear, BorderTypes.Reflect);
    }

    /// <summary>Lights the crests over <paramref name="cells"/>, strongest on the leading one.</summary>
    private void ShimmerRegion(Mat output, Rect cells, float front, float amplitude)
    {
        var padded = Profile(cells, front);

        Cv2.Threshold(_profile, _light, 0, 0, ThresholdTypes.Tozero);
        Cv2.Multiply(_light, _light, _light, 255.0 * Highlight * amplitude);
        _light.ConvertTo(_light, MatType.CV_8U);
        Cv2.Transform(_light, _lightColor, _waveLight);
        Cv2.Resize(_lightColor, _lightFull, Scaled(padded, Cell).Size, 0, 0, InterpolationFlags.Linear);
        using var light = new Mat(_lightFull, Inner(cells, padded));
        using var region = new Mat(output, Scaled(cells, Cell));
        Cv2.Add(region, light, region);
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
        _bodyCells = Math.Max(1, Cv2.CountNonZero(_inside));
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
        _rippleLength = _wavelength * RippleScale;
        _soft = Math.Clamp(_wavelength * SoftFactor, MinSoft, MaxSoft);

        float farX = Math.Max(_center.X, W - _center.X), farY = Math.Max(_center.Y, H - _center.Y);
        _reach = MathF.Sqrt(farX * farX + farY * farY) + 2 * _rippleLength;

        using var dx = new Mat();
        using var dy = new Mat();
        using var safe = new Mat();
        Cv2.Subtract(_gridX, Scalar.All(_center.X), dx);
        Cv2.Subtract(_gridY, Scalar.All(_center.Y), dy);
        Cv2.Magnitude(dx, dy, _radius);
        Cv2.Max(_radius, 1.0, safe);
        Cv2.Divide(dx, safe, _unitX);
        Cv2.Divide(dy, safe, _unitY);

        // Dissolve distance: shorter upward, longer downward.
        _unitY.ConvertTo(_distance, MatType.CV_32F, Lean, 1.0);
        Cv2.Multiply(_distance, _radius, _distance);

        // How far the dissolve has to go: to the farthest bit of the person, so nothing is left over at the end.
        _bodyReach = 0;
        if (Cv2.CountNonZero(_inside) > 0)
        {
            Cv2.MinMaxLoc(_distance, out _, out double farthest, out _, out _, _inside);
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

        // Dissolve bias, in edge widths: faint rings a wavelength apart, fraying, and blotches that push the front
        // in and out by a fraction of the body's reach, so it never bites a clean circle.
        using var angle = new Mat();
        using var sin = new Mat();
        _radius.ConvertTo(angle, MatType.CV_32F, MathF.Tau / _wavelength);
        Cv2.PolarToCart(_ones, angle, _bias, sin);
        _bias.ConvertTo(_bias, MatType.CV_32F, BandRipple);
        Cv2.ScaleAdd(_fray, Fray, _bias, _bias);
        Cv2.ScaleAdd(_blotches, Blotch * _bodyReach / _soft, _bias, _bias);
        Cv2.MinMaxLoc(_bias, out double low, out double high);
        _spread = (float)Math.Max(-low, high);
    }

    private static Point2f Lerp(Point2f from, Point2f to, float amount) =>
        new(from.X + (to.X - from.X) * amount, from.Y + (to.Y - from.Y) * amount);

    private static float Distance(Point2f a, Point2f b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    /// <summary>Waits for a running eye search, so tests see its result on the next frame.</summary>
    internal void SettleEyes() => _tracker.Settle();

    public void Dispose()
    {
        _tracker.Dispose();
        foreach (var mat in _warped)
            mat.Dispose();
        foreach (var mat in new[] { _gridX, _gridY, _ones, _inside, _thin, _radius, _unitX, _unitY, _bias, _calm, _fray, _distance,
                                    _blotches, _behind, _ahead, _envelope, _angle, _cos, _profile, _step, _mapX, _mapY, _map,
                                    _mapFull, _noMap, _light, _lightColor, _lightFull, _waveLight, _rimLight, _visible,
                                    _visibleFull, _matte, _pieces, _labels, _stats, _centroids, _fade, _depth, _core, _cores, _fadeFull, _edge, _edgeSoft,
                                    _edgeColor, _edgeFull, _shaded, _sample, _tint, _dark, _darkFull,
                                    _darkInverse, _lids })
            mat.Dispose();
    }
}
