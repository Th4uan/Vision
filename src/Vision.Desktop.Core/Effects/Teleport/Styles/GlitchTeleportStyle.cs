using OpenCvSharp;

using Vision.Desktop.Core.Video;
using Vision.Desktop.Core.Localization;

namespace Vision.Desktop.Core.Effects.Teleport.Styles;

public sealed class GlitchTeleportStyle : ITeleportStyle
{
    private const double Duration = 1.4;
    private const double Tick = 0.05;
    private const float RampLength = 0.55f;
    private const float VanishFrom = 0.55f;
    private const float VanishLength = 0.3f;
    private const float SpikeChance = 0.25f;
    private const int MaxSlices = 14;
    private const float SliceShift = 90f;
    private const int MaxBlocks = 12;
    private const float MaxSplit = 14f;
    private const int MaxTears = 4;
    private const int Margin = 80;

    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;

    private static readonly Scalar[] Corrupt = [new(255, 255, 0), new(255, 0, 255), new(0, 255, 0), new(255, 255, 255)];

    private readonly Random _random = new();
    private readonly Mat _band = new();
    private readonly Mat _block = new();
    private readonly Mat _shifted = new();

    private volatile bool _needsMeasure = true;
    private bool _ready;
    private int _seed;
    private Rect _area = new(0, 0, W, H);

    public string Id => "glitch";
    public string Name => Loc.T("Style.Glitch");
    public string Glyph => "📺";
    public double DurationSeconds => Duration;

    public void Begin(bool appearing)
    {
        _needsMeasure = true;
        _seed = _random.Next();
    }

    public void Transform(Mat person, Mat weights, in TeleportFrame frame)
    {
        if (_needsMeasure)
        {
            var bounds = PersonBounds.Measure(weights);
            var box = new Rect((int)(bounds.CenterX - bounds.Width / 2f) - Margin, (int)bounds.Top - Margin,
                (int)bounds.Width + 2 * Margin, (int)bounds.Height + 2 * Margin);
            _area = box & new Rect(0, 0, W, H);
            if (_area.Width < 16 || _area.Height < 16)
                _area = new Rect(0, 0, W, H);
            _needsMeasure = false;
            _ready = true;
        }

        float p = frame.Progress;
        if (p <= 0.001f) return;

        var rng = Ticker(p, 0);
        float intensity = Intensity(p, rng);

        int slices = (int)(2 + (MaxSlices - 2) * intensity);
        for (int i = 0; i < slices; i++)
        {
            int h = rng.Next(4, 40);
            int y = _area.Y + rng.Next(Math.Max(1, _area.Height - h));
            int dx = (int)((rng.NextDouble() * 2 - 1) * SliceShift * intensity);
            ShiftBand(person, y, h, dx);
            ShiftBand(weights, y, h, dx);
        }

        int blocks = (int)(MaxBlocks * intensity);
        for (int i = 0; i < blocks; i++)
        {
            int size = rng.Next(16, 48);
            var rect = new Rect(_area.X + rng.Next(Math.Max(1, _area.Width - size)), _area.Y + rng.Next(Math.Max(1, _area.Height - size)), size, size)
                & new Rect(0, 0, W, H);
            if (rect.Width <= 0 || rect.Height <= 0) continue;

            double kind = rng.NextDouble();
            using var personBlock = new Mat(person, rect);
            using var weightBlock = new Mat(weights, rect);
            if (kind < 0.4)
            {
                weightBlock.SetTo(Scalar.All(0));
            }
            else if (kind < 0.8)
            {
                var source = new Rect(rect.X + rng.Next(-60, 61), rect.Y + rng.Next(-30, 31), rect.Width, rect.Height);
                if ((source & new Rect(0, 0, W, H)) != source) continue;
                using (var from = new Mat(person, source)) from.CopyTo(_block);
                _block.CopyTo(personBlock);
                using (var from = new Mat(weights, source)) from.CopyTo(_block);
                _block.CopyTo(weightBlock);
            }
            else
            {
                personBlock.SetTo(Corrupt[rng.Next(Corrupt.Length)]);
                weightBlock.SetTo(Scalar.All(0.85));
            }
        }

        float visible = 1f - Smooth((p - VanishFrom) / VanishLength);
        if (rng.NextDouble() < 0.5 * intensity)
            visible *= rng.NextDouble() < 0.5 ? 0.15f : 1f;
        if (visible < 0.999f)
            Cv2.Multiply(weights, Scalar.All(visible), weights);
    }

    public void Overlay(Mat output, in TeleportFrame frame)
    {
        if (frame.IsHidden || !_ready) return;

        float p = frame.Progress;
        if (p <= 0.001f) return;

        var rng = Ticker(p, 7919);
        float intensity = Intensity(p, rng) * (1f - Smooth((p - 0.9f) / 0.1f));
        if (intensity <= 0.01f) return;

        int split = (int)(MaxSplit * intensity);
        if (split > 0)
        {
            using var region = new Mat(output, _area);
            Cv2.Split(region, out var channels);
            Shift(channels[0], -split);
            Shift(channels[2], split);
            Cv2.Merge(channels, region);
            foreach (var channel in channels)
                channel.Dispose();
        }

        int tears = (int)(MaxTears * intensity);
        for (int i = 0; i < tears; i++)
        {
            int y = _area.Y + rng.Next(_area.Height);
            var color = Corrupt[rng.Next(Corrupt.Length)];
            Cv2.Line(output, new Point(_area.X, y), new Point(_area.Right, y), new Scalar(color.Val0 * 0.6, color.Val1 * 0.6, color.Val2 * 0.6), rng.Next(1, 3));
        }
    }

    private Random Ticker(float progress, int salt) => new(_seed + salt + (int)(progress * Duration / Tick));

    private static float Intensity(float progress, Random rng)
    {
        float ramp = Smooth(progress / RampLength);
        float spike = rng.NextDouble() < SpikeChance ? 0.5f : 0f;
        return Math.Clamp(0.15f + ramp + spike * (1f - ramp * 0.5f), 0f, 1f);
    }

    private void ShiftBand(Mat image, int y, int height, int dx)
    {
        if (dx == 0) return;
        height = Math.Min(height, H - y);
        if (height <= 0) return;

        using var band = new Mat(image, new Rect(0, y, W, height));
        band.CopyTo(_band);
        band.SetTo(Scalar.All(0));
        int width = W - Math.Abs(dx);
        if (width <= 0) return;

        var from = dx > 0 ? new Rect(0, 0, width, height) : new Rect(-dx, 0, width, height);
        var to = dx > 0 ? new Rect(dx, 0, width, height) : new Rect(0, 0, width, height);
        using var source = new Mat(_band, from);
        using var target = new Mat(band, to);
        source.CopyTo(target);
    }

    private void Shift(Mat channel, int dx)
    {
        using var matrix = Mat.FromPixelData(2, 3, MatType.CV_64FC1, new double[] { 1, 0, dx, 0, 1, 0 });
        Cv2.WarpAffine(channel, _shifted, matrix, channel.Size(), InterpolationFlags.Nearest, BorderTypes.Replicate);
        _shifted.CopyTo(channel);
    }

    private static float Smooth(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    public void Dispose()
    {
        _band.Dispose();
        _block.Dispose();
        _shifted.Dispose();
    }
}
