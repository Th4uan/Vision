using OpenCvSharp;

namespace Vision.Desktop.Core.Effects.Teleport;

/// <summary>The centers of both eyes, in frame pixels; <see cref="Left"/> is the one on the left of the image.</summary>
public readonly record struct FaceEyes(Point2f Left, Point2f Right)
{
    public float Distance => MathF.Sqrt((Right.X - Left.X) * (Right.X - Left.X) + (Right.Y - Left.Y) * (Right.Y - Left.Y));

    /// <summary>Tilt of the line through the eyes, in radians, clockwise on screen.</summary>
    public float Roll => MathF.Atan2(Right.Y - Left.Y, Right.X - Left.X);

    public Point2f Between => new((Left.X + Right.X) / 2f, (Left.Y + Right.Y) / 2f);
}

public interface IEyeLocator : IDisposable
{
    /// <summary>The eyes of the largest face in a BGR frame, or <c>null</c> when there is no face.</summary>
    FaceEyes? Locate(Mat bgr);
}

/// <summary>Finds eyes with the YuNet face detector (OpenCV Zoo), on a downscaled copy of the frame.</summary>
public sealed class EyeLocator : IEyeLocator
{
    public const int InputWidth = 640;
    public const int InputHeight = 360;
    private const float ScoreThreshold = 0.7f;
    private const float NmsThreshold = 0.3f;
    private const int TopK = 50;

    // One row per face: box x, y, w, h, then the subject's right eye x, y and left eye x, y, ..., score.
    private const int RightEyeX = 4;
    private const int LeftEyeX = 6;

    private readonly FaceDetectorYN _detector;
    private readonly Mat _input = new(InputHeight, InputWidth, MatType.CV_8UC3, Scalar.Black);
    private readonly Mat _resized = new();
    private readonly Mat _faces = new();

    public EyeLocator(string modelPath) =>
        _detector = FaceDetectorYN.Create(modelPath, "", new Size(InputWidth, InputHeight), ScoreThreshold, NmsThreshold, TopK);

    /// <summary>A locator for the model at <paramref name="modelPath"/>, or <c>null</c> when it's missing or won't load.</summary>
    public static EyeLocator? TryCreate(string modelPath)
    {
        if (!File.Exists(modelPath)) return null;
        try
        {
            return new EyeLocator(modelPath);
        }
        catch (OpenCVException)
        {
            return null;
        }
    }

    public FaceEyes? Locate(Mat bgr)
    {
        if (bgr.Empty()) return null;

        // Letterboxed into the detector's input, so any frame shape works.
        float scale = Math.Min(InputWidth / (float)bgr.Cols, InputHeight / (float)bgr.Rows);
        var size = new Size(Math.Max(1, (int)(bgr.Cols * scale)), Math.Max(1, (int)(bgr.Rows * scale)));
        Cv2.Resize(bgr, _resized, size, 0, 0, InterpolationFlags.Area);
        _input.SetTo(Scalar.Black);
        using (var target = new Mat(_input, new Rect(0, 0, size.Width, size.Height)))
            _resized.CopyTo(target);

        _detector.Detect(_input, _faces);
        int count = _faces.Empty() ? 0 : _faces.Rows;
        int best = -1;
        float bestArea = 0;
        for (int i = 0; i < count; i++)
        {
            float area = _faces.At<float>(i, 2) * _faces.At<float>(i, 3);
            if (area > bestArea) (best, bestArea) = (i, area);
        }
        if (best < 0) return null;

        var a = new Point2f(_faces.At<float>(best, RightEyeX) / scale, _faces.At<float>(best, RightEyeX + 1) / scale);
        var b = new Point2f(_faces.At<float>(best, LeftEyeX) / scale, _faces.At<float>(best, LeftEyeX + 1) / scale);
        return a.X <= b.X ? new FaceEyes(a, b) : new FaceEyes(b, a);
    }

    public void Dispose()
    {
        _detector.Dispose();
        _input.Dispose();
        _resized.Dispose();
        _faces.Dispose();
    }
}
