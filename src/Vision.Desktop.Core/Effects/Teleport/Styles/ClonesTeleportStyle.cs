using OpenCvSharp;

using Vision.Desktop.Core.Video;
using Vision.Desktop.Core.Localization;

namespace Vision.Desktop.Core.Effects.Teleport.Styles;

public sealed class ClonesTeleportStyle : ITeleportStyle
{
    private const double Duration = 2.2;
    private const float SpreadLength = 0.22f;
    private const float SpreadStagger = 0.04f;
    private const float BobFrom = 0.25f;
    private const float BobAmount = 10f;
    private const float FirstPop = 0.5f;
    private const float PopStep = 0.08f;
    private const float PopLength = 0.05f;
    private const float FlashLength = 0.08f;
    private const float FlashRadius = 0.45f;
    private static readonly float[] Offsets = [-1.1f, -0.55f, 0.55f, 1.1f];

    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;

    private readonly Random _random = new();
    private readonly Mat _sourcePerson = new();
    private readonly Mat _sourceWeights = new();
    private readonly Mat _clonePerson = new();
    private readonly Mat _cloneWeights = new();
    private readonly Mat _front = new();
    private readonly Mat _flash = new(H, W, MatType.CV_8UC3);
    private readonly Mat _flashGlow = new();

    private int[] _popOrder = [0, 1, 2, 3];
    private volatile bool _needsMeasure = true;
    private bool _ready;
    private PersonBounds _bounds = PersonBounds.Default;

    public string Id => "clones";
    public string Name => Loc.T("Style.Clones");
    public string Glyph => "👥";
    public double DurationSeconds => Duration;

    public void Begin(bool appearing) => _needsMeasure = true;

    public void Transform(Mat person, Mat weights, in TeleportFrame frame)
    {
        if (_needsMeasure)
        {
            _bounds = PersonBounds.Measure(weights);
            _popOrder = [.. Enumerable.Range(0, Offsets.Length).OrderBy(_ => _random.Next())];
            _needsMeasure = false;
            _ready = true;
        }

        float p = frame.Progress;
        if (p <= 0.001f) return;

        person.CopyTo(_sourcePerson);
        weights.CopyTo(_sourceWeights);

        float self = 1f - Ramp(p, SelfPop());
        if (self < 0.999f)
            Cv2.Multiply(weights, Scalar.All(self), weights);

        float width = Math.Max(120f, _bounds.Width);
        for (int k = 0; k < Offsets.Length; k++)
        {
            float spread = Easing.Out((p - k * SpreadStagger) / SpreadLength);
            float alive = 1f - Ramp(p, PopTime(k));
            float opacity = Math.Min(spread * 1.5f, 1f) * alive;
            if (opacity <= 0.01f) continue;

            float bob = Easing.Smooth((p - BobFrom) / 0.1f) * MathF.Sin((p - BobFrom) * 40f + k * 1.7f) * BobAmount;
            float dx = Offsets[k] * width * spread + bob;
            PlaceClone(person, weights, dx, opacity);
        }
    }

    public void Overlay(Mat output, in TeleportFrame frame)
    {
        if (frame.IsHidden || !_ready) return;

        float p = frame.Progress;
        _flash.SetTo(Scalar.All(0));
        bool any = false;
        float width = Math.Max(120f, _bounds.Width);
        float height = Math.Max(120f, _bounds.Height);
        var centerY = _bounds.Top + height * 0.45f;

        for (int k = 0; k <= Offsets.Length; k++)
        {
            float start = k < Offsets.Length ? PopTime(k) : SelfPop();
            float t = (p - start) / FlashLength;
            if (t < 0 || t > 1) continue;

            float x = _bounds.CenterX + (k < Offsets.Length ? Offsets[k] * width : 0f);
            float radius = FlashRadius * height * (0.3f + 0.7f * Easing.Out(t));
            double strength = 255 * (1 - t);
            Cv2.Ellipse(_flash, new Point((int)x, (int)centerY), new Size((int)(radius * 0.55f), (int)radius), 0, 0, 360,
                Scalar.All(strength), Math.Max(2, (int)(10 * (1 - t))), LineTypes.AntiAlias);
            Cv2.Circle(_flash, new Point((int)x, (int)centerY), (int)(radius * 0.25f * (1 - t)), Scalar.All(strength), -1, LineTypes.AntiAlias);
            any = true;
        }

        if (!any) return;
        Cv2.GaussianBlur(_flash, _flashGlow, new Size(0, 0), 10);
        Cv2.Add(output, _flash, output);
        Cv2.Add(output, _flashGlow, output);
    }

    private void PlaceClone(Mat person, Mat weights, float dx, float opacity)
    {
        using var shift = Mat.FromPixelData(2, 3, MatType.CV_64FC1, new double[] { 1, 0, dx, 0, 1, 0 });
        Cv2.WarpAffine(_sourcePerson, _clonePerson, shift, person.Size(), InterpolationFlags.Linear, BorderTypes.Constant, Scalar.All(0));
        Cv2.WarpAffine(_sourceWeights, _cloneWeights, shift, weights.Size(), InterpolationFlags.Linear, BorderTypes.Constant, Scalar.All(0));
        if (opacity < 0.999f)
            Cv2.Multiply(_cloneWeights, Scalar.All(opacity), _cloneWeights);

        Cv2.Compare(_cloneWeights, weights, _front, CmpTypes.GT);
        _clonePerson.CopyTo(person, _front);
        Cv2.Max(weights, _cloneWeights, weights);
    }

    private float PopTime(int clone) => FirstPop + Array.IndexOf(_popOrder, clone) * PopStep;

    private float SelfPop() => FirstPop + Offsets.Length * PopStep;

    private static float Ramp(float p, float start) => Easing.Smooth((p - start) / PopLength);

    public void Dispose()
    {
        foreach (var mat in new[] { _sourcePerson, _sourceWeights, _clonePerson, _cloneWeights, _front, _flash, _flashGlow })
            mat.Dispose();
    }
}
