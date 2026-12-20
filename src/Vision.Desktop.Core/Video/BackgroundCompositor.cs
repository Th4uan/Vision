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
    private readonly Mat _previousWeightsSmall = new();
    private readonly Mat _difference = new();
    private readonly Mat _differenceGray = new();
    private readonly Mat _overlayMask = new();
    private readonly Mat _alpha8 = new();
    private readonly Mat _personOnly = new();
    private readonly Mat _backgroundWarped = new();
    private readonly Mat _reference = new();
    private readonly Mat _closeKernel = Cv2.GetStructuringElement(MorphShapes.Ellipse, new Size(7, 7));
    private readonly byte[] _smallBytes = new byte[BackgroundMatter.Width * BackgroundMatter.Height * 3];
    private IBackgroundSource? _background;
    private volatile int _blurStrength;
    private volatile int _edgeSmoothing;
    private volatile int _maskFill = 50;
    private volatile bool _produceAlpha;
    private bool _hasPrevious;
    private bool _matteSkipped;

    public string Provider => matter.Provider;

    public double MattingMs => matter.LastMs;

    public int BlurStrength
    {
        get => _blurStrength;
        set => _blurStrength = Math.Clamp(value, 0, 100);
    }

    public int EdgeSmoothing
    {
        get => _edgeSmoothing;
        set => _edgeSmoothing = Math.Clamp(value, 0, 100);
    }

    public int MaskFill
    {
        get => _maskFill;
        set => _maskFill = Math.Clamp(value, 0, 100);
    }

    public bool ProduceAlpha
    {
        get => _produceAlpha;
        set => _produceAlpha = value;
    }

    public byte[] Alpha { get; } = new byte[W * H];

    public byte[] AlphaColor { get; } = new byte[OutputFormat.BufferSize];

    public bool HasAlpha { get; private set; }

    public IBackgroundSource? ReplaceBackground(IBackgroundSource? background) =>
        Interlocked.Exchange(ref _background, background);

    /// <param name="emptyRoom">
    /// Gives the empty room lined up with <paramref name="frame"/> (a 1280x720 BGR frame), or <c>null</c> when there
    /// is none. Without a background image, video or color, teleport shows it where the person was (blurred for
    /// Blur) and can't run without it. It is only asked for while teleporting.
    /// </param>
    public void Apply(byte[] frame, TeleportEffect teleport, Func<byte[]?>? emptyRoom = null)
    {
        HasAlpha = false;
        var source = _background;
        if (source is null)
        {
            ApplyWithoutBackground(frame, teleport, emptyRoom);
            return;
        }

        var backgroundFrame = source.CurrentFrame;
        if (backgroundFrame is null) return;

        var effect = teleport.Advance();

        using var person = Mat.FromPixelData(H, W, MatType.CV_8UC3, frame);
        using var background = Mat.FromPixelData(H, W, MatType.CV_8UC3, backgroundFrame);
        Composite(person, background, teleport, effect);
    }

    /// <summary>
    /// No background or Blur. Without blur the frame passes through untouched and the model only runs while
    /// teleporting; Blur mattes every frame as before. While teleporting, the empty room is the backdrop.
    /// </summary>
    private void ApplyWithoutBackground(byte[] frame, TeleportEffect teleport, Func<byte[]?>? emptyRoom)
    {
        var effect = teleport.Advance();
        var room = effect.IsActive ? emptyRoom?.Invoke() : null;
        if (effect.IsActive && room is null)
        {
            teleport.Reset();
            effect = TeleportFrame.None;
        }

        int blur = _blurStrength;
        if (!effect.IsActive && blur == 0)
        {
            _matteSkipped = true;
            return;
        }

        using var person = Mat.FromPixelData(H, W, MatType.CV_8UC3, frame);
        if (!effect.IsActive)
        {
            ComputePersonMask(person);
            Blend(person, Blur(person, blur));
            return;
        }

        using var backdrop = Mat.FromPixelData(H, W, MatType.CV_8UC3, room!);
        Composite(person, blur > 0 ? Blur(backdrop, blur) : backdrop, teleport, effect);
    }

    private void Composite(Mat person, Mat background, TeleportEffect teleport, in TeleportFrame effect)
    {
        var produceAlpha = _produceAlpha;

        if (effect.IsHidden)
        {
            background.CopyTo(person);
            teleport.Overlay(person, effect);
            if (produceAlpha)
                WriteAlpha(person, background, null, person);
            return;
        }

        ComputePersonMask(person);

        if (effect.IsActive)
            teleport.Transform(person, _weights, effect);

        if (produceAlpha)
            person.CopyTo(_personOnly);

        var backdrop = background;
        if (effect.IsActive && teleport.WarpsBackground)
        {
            background.CopyTo(_backgroundWarped);
            teleport.TransformBackground(_backgroundWarped, effect);
            backdrop = _backgroundWarped;
        }

        Blend(person, backdrop);

        if (effect.IsActive)
            teleport.Overlay(person, effect);

        if (produceAlpha)
        {
            var reference = _blended;
            if (!ReferenceEquals(backdrop, background))
            {
                Cv2.BlendLinear(_personOnly, background, _weights, _inverse, _reference);
                reference = _reference;
            }
            WriteAlpha(person, reference, _weights, _personOnly);
        }
    }

    private void WriteAlpha(Mat result, Mat beforeOverlay, Mat? weights, Mat color)
    {
        Cv2.Absdiff(result, beforeOverlay, _difference);
        Cv2.CvtColor(_difference, _differenceGray, ColorConversionCodes.BGR2GRAY);
        Cv2.Threshold(_differenceGray, _overlayMask, 6, 255, ThresholdTypes.Binary);

        if (weights is null)
        {
            _overlayMask.CopyTo(_alpha8);
        }
        else
        {
            weights.ConvertTo(_alpha8, MatType.CV_8U, 255);
            Cv2.Max(_alpha8, _overlayMask, _alpha8);
        }

        Marshal.Copy(_alpha8.Data, Alpha, 0, Alpha.Length);

        if (!ReferenceEquals(color, result))
            result.CopyTo(color, _overlayMask);
        Marshal.Copy(color.Data, AlphaColor, 0, AlphaColor.Length);
        HasAlpha = true;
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

    private void ComputePersonMask(Mat person)
    {
        if (_matteSkipped)
        {
            // The model and the edge smoothing remember earlier frames. After frames passed through without
            // matting, that memory is of a scene that may have changed since, so start afresh.
            matter.ResetState();
            _hasPrevious = false;
            _matteSkipped = false;
        }

        Cv2.Resize(person, _small, new Size(BackgroundMatter.Width, BackgroundMatter.Height), 0, 0, InterpolationFlags.Area);
        Marshal.Copy(_small.Data, _smallBytes, 0, _smallBytes.Length);
        var alpha = matter.Process(_smallBytes);

        using (var alphaSmall = Mat.FromPixelData(BackgroundMatter.Height, BackgroundMatter.Width, MatType.CV_8UC1, alpha))
            alphaSmall.ConvertTo(_weightsSmall, MatType.CV_32F, 1.0 / 255);
        SmoothEdges();
        FillMask();
        Cv2.Resize(_weightsSmall, _weights, new Size(W, H), 0, 0, InterpolationFlags.Linear);
    }

    private void FillMask()
    {
        int fill = _maskFill;
        if (fill == 0) return;

        Cv2.MorphologyEx(_weightsSmall, _weightsSmall, MorphTypes.Close, _closeKernel);

        double low = 0.02 + fill * 0.003;
        double high = 1.0 - fill * 0.006;
        _weightsSmall.ConvertTo(_weightsSmall, MatType.CV_32F, 1.0 / (high - low), -low / (high - low));
        Cv2.Threshold(_weightsSmall, _weightsSmall, 1, 1, ThresholdTypes.Trunc);
        Cv2.Threshold(_weightsSmall, _weightsSmall, 0, 0, ThresholdTypes.Tozero);
    }

    private void SmoothEdges()
    {
        int strength = _edgeSmoothing;
        if (strength == 0)
        {
            _hasPrevious = false;
            return;
        }

        Cv2.GaussianBlur(_weightsSmall, _weightsSmall, new Size(0, 0), 0.5 + strength * 0.025);

        double keep = strength * 0.006;
        if (_hasPrevious)
            Cv2.AddWeighted(_previousWeightsSmall, keep, _weightsSmall, 1 - keep, 0, _weightsSmall);
        _weightsSmall.CopyTo(_previousWeightsSmall);
        _hasPrevious = true;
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
        _previousWeightsSmall.Dispose();
        _difference.Dispose();
        _differenceGray.Dispose();
        _overlayMask.Dispose();
        _alpha8.Dispose();
        _personOnly.Dispose();
        _backgroundWarped.Dispose();
        _reference.Dispose();
        _closeKernel.Dispose();
    }
}
