using OpenCvSharp;

using Vision.Desktop.Core.Video;
using Vision.Desktop.Core.Localization;

namespace Vision.Desktop.Core.Effects.Teleport.Styles;

public sealed class WindUpTeleportStyle : ITeleportStyle
{
    private const double Duration = 1.4;
    private const float Softness = 12f;
    private const float Overshoot = 0.04f;

    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;

    private readonly Mat _mask = new();
    private readonly float[] _profile = new float[H];

    private volatile bool _needsMeasure = true;
    private float _top = H * 0.2f;
    private float _bottom = H;

    public string Id => "windup";
    public string Name => Loc.T("Style.WindUp");
    public string Glyph => "🌪";
    public double DurationSeconds => Duration;

    public void Begin(bool appearing) => _needsMeasure = true;

    public void Transform(Mat person, Mat weights, in TeleportFrame frame)
    {
        if (_needsMeasure)
        {
            var bounds = PersonBounds.Measure(weights);
            _top = bounds.Top;
            _bottom = bounds.Bottom;
            _needsMeasure = false;
        }

        float p = Math.Clamp(frame.Progress, 0f, 1f);
        if (p <= 0.001f) return;

        float span = Math.Max(60f, _bottom - _top) * (1f + 2f * Overshoot);
        float start = _bottom + span * Overshoot / (1f + 2f * Overshoot);
        float line = frame.IsAppearing
            ? start - span * (1f - p)
            : start - span * p;

        for (int y = 0; y < H; y++)
        {
            float below = Math.Clamp((y - line) / Softness + 0.5f, 0f, 1f);
            _profile[y] = frame.IsAppearing ? below : 1f - below;
        }

        using (var column = Mat.FromPixelData(H, 1, MatType.CV_32FC1, _profile))
            Cv2.Repeat(column, 1, W, _mask);

        Cv2.Multiply(weights, _mask, weights);
    }

    public void Overlay(Mat output, in TeleportFrame frame)
    {
    }

    public void Dispose()
    {
        _mask.Dispose();
    }
}
