using System.Runtime.InteropServices;

using OpenCvSharp;

using Vision.Desktop.Core.Backgrounds;
using Vision.Desktop.Core.Effects;
using Vision.Desktop.Core.Effects.Teleport;
using Vision.Desktop.Core.Segmentation;

namespace Vision.Desktop.Core.Video;

public sealed class BackgroundCompositor(BackgroundMatter matter) : IDisposable
{
    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;

    private readonly Mat _small = new();
    private readonly Mat _weightsSmall = new();
    private readonly Mat _weights = new();
    private readonly Mat _inverse = new();
    private readonly Mat _blended = new();
    private readonly Mat _blurSmall = new();
    private readonly Mat _blurred = new();
    private readonly byte[] _smallBytes = new byte[BackgroundMatter.Width * BackgroundMatter.Height * 3];
    private IBackgroundSource? _background;
    private volatile int _blurStrength;
    private bool _maskStale;

    public string Provider => matter.Provider;

    public double MattingMs => matter.LastMs;

    public int BlurStrength
    {
        get => _blurStrength;
        set => _blurStrength = Math.Clamp(value, 0, 100);
    }

    public IBackgroundSource? ReplaceBackground(IBackgroundSource? background) =>
        Interlocked.Exchange(ref _background, background);

    /// <param name="room">
    /// The empty room (a 1280x720 BGR frame) to teleport over while no background image or video is set, or
    /// <c>null</c> when there is none: teleport can't run then.
    /// </param>
    public void Apply(byte[] frame, TeleportEffect teleport, byte[]? room = null)
    {
        var source = _background;
        if (source is null)
        {
            ApplyWithoutBackground(frame, teleport, room);
            return;
        }

        var backgroundFrame = source.CurrentFrame;
        if (backgroundFrame is null) return;

        var effect = teleport.Advance();

        using var person = Mat.FromPixelData(H, W, MatType.CV_8UC3, frame);
        using var background = Mat.FromPixelData(H, W, MatType.CV_8UC3, backgroundFrame);

        if (!effect.IsHidden)
            ComputePersonMask(person);
        Composite(person, background, teleport, effect);
    }

    /// <summary>
    /// No background or Blur. Without blur the frame passes through untouched and the model only runs while
    /// teleporting; Blur mattes every frame as before. While teleporting, the empty room (blurred for Blur) is the
    /// backdrop.
    /// </summary>
    private void ApplyWithoutBackground(byte[] frame, TeleportEffect teleport, byte[]? room)
    {
        if (room is null)
            teleport.Reset();
        var effect = teleport.Advance();
        int blur = _blurStrength;

        if (!effect.IsActive && blur == 0)
        {
            _maskStale = true;
            return;
        }

        using var person = Mat.FromPixelData(H, W, MatType.CV_8UC3, frame);
        if (!effect.IsActive)
        {
            ComputeFreshPersonMask(person);
            Blend(person, Blur(person, blur));
            return;
        }

        using var backdrop = Mat.FromPixelData(H, W, MatType.CV_8UC3, room!);
        if (effect.IsHidden)
            _maskStale = true;
        else
            ComputeFreshPersonMask(person);
        Composite(person, blur > 0 ? Blur(backdrop, blur) : backdrop, teleport, effect);
    }

    private void Composite(Mat person, Mat background, TeleportEffect teleport, in TeleportFrame effect)
    {
        if (effect.IsHidden)
        {
            background.CopyTo(person);
            teleport.Overlay(person, effect);
            return;
        }

        if (effect.IsActive)
            teleport.Transform(person, _weights, effect);

        Blend(person, background);

        if (effect.IsActive)
            teleport.Overlay(person, effect);
    }

    private void Blend(Mat person, Mat background)
    {
        _weights.ConvertTo(_inverse, MatType.CV_32F, -1.0, 1.0);
        Cv2.BlendLinear(person, background, _weights, _inverse, _blended);
        _blended.CopyTo(person);
    }

    private Mat Blur(Mat source, int strength)
    {
        Cv2.Resize(source, _blurSmall, new Size(W / 4, H / 4), 0, 0, InterpolationFlags.Area);
        double sigma = 1 + strength * 0.12;
        Cv2.GaussianBlur(_blurSmall, _blurSmall, new Size(0, 0), sigma);
        Cv2.Resize(_blurSmall, _blurred, new Size(W, H), 0, 0, InterpolationFlags.Linear);
        return _blurred;
    }

    /// <summary>Mattes like <see cref="ComputePersonMask"/>, starting the model afresh after frames it skipped.</summary>
    private void ComputeFreshPersonMask(Mat person)
    {
        if (_maskStale)
        {
            matter.ResetState();
            _maskStale = false;
        }

        ComputePersonMask(person);
    }

    private void ComputePersonMask(Mat person)
    {
        Cv2.Resize(person, _small, new Size(BackgroundMatter.Width, BackgroundMatter.Height), 0, 0, InterpolationFlags.Area);
        Marshal.Copy(_small.Data, _smallBytes, 0, _smallBytes.Length);
        var alpha = matter.Process(_smallBytes);

        using (var alphaSmall = Mat.FromPixelData(BackgroundMatter.Height, BackgroundMatter.Width, MatType.CV_8UC1, alpha))
            alphaSmall.ConvertTo(_weightsSmall, MatType.CV_32F, 1.0 / 255);
        Cv2.Resize(_weightsSmall, _weights, new Size(W, H), 0, 0, InterpolationFlags.Linear);
    }

    public void Dispose()
    {
        ReplaceBackground(null)?.Dispose();
        matter.Dispose();
        _small.Dispose();
        _weightsSmall.Dispose();
        _weights.Dispose();
        _inverse.Dispose();
        _blended.Dispose();
        _blurSmall.Dispose();
        _blurred.Dispose();
    }
}
