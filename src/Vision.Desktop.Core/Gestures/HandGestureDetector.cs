using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

using OpenCvSharp;

using Vision.Desktop.Core.Segmentation;

namespace Vision.Desktop.Core.Gestures;

public sealed class HandGestureDetector : IDisposable
{
    public const int PalmSize = 192;
    public const int LandmarkSize = 224;
    private const float PalmScoreThreshold = 0.60f;
    private const float HandScoreThreshold = 0.50f;
    private const int MaxHandsToInspect = 2;

    private readonly InferenceSession _palmSession;
    private readonly InferenceSession _landmarkSession;
    private readonly string _palmInputName;
    private readonly string _landmarkInputName;

    private readonly Mat _palmPadded = new(PalmSize, PalmSize, MatType.CV_8UC3, Scalar.Black);
    private readonly Mat _palmResized = new();
    private readonly Mat _landmarkCrop = new(LandmarkSize, LandmarkSize, MatType.CV_8UC3, Scalar.Black);

    private readonly byte[] _palmBgr = new byte[PalmSize * PalmSize * 3];
    private readonly float[] _palmInput = new float[3 * PalmSize * PalmSize];
    private readonly byte[] _landmarkBgr = new byte[LandmarkSize * LandmarkSize * 3];
    private readonly float[] _landmarkInput = new float[3 * LandmarkSize * LandmarkSize];
    private readonly LandmarkPoint[] _landmarks = new LandmarkPoint[GestureClassifier.LandmarkCount];
    private readonly List<PalmCandidate> _candidates = new(4);

    public HandGestureDetector(string palmModelPath, string landmarkModelPath, bool useGpu = true)
    {
        (_palmSession, string palmProvider) = CreateSession(palmModelPath, useGpu);
        (_landmarkSession, string landmarkProvider) = CreateSession(landmarkModelPath, useGpu);
        _palmInputName = _palmSession.InputMetadata.Keys.First();
        _landmarkInputName = _landmarkSession.InputMetadata.Keys.First();
        Provider = palmProvider == "GPU" && landmarkProvider == "GPU" ? "GPU" : landmarkProvider;
    }

    public string Provider { get; }

    public double LastMs { get; private set; }

    public TeleportGesture? Detect(Mat bgrFrame)
    {
        if (bgrFrame.Empty())
            return null;

        var started = Stopwatch.GetTimestamp();
        try
        {
            FindPalms(bgrFrame);
            if (_candidates.Count == 0)
                return null;

            int limit = Math.Min(_candidates.Count, MaxHandsToInspect);
            for (int i = 0; i < limit; i++)
            {
                if (TryExtractLandmarks(bgrFrame, _candidates[i], _landmarks))
                {
                    var gesture = GestureClassifier.Classify(_landmarks);
                    if (gesture is not null)
                        return gesture;
                }
            }

            return null;
        }
        finally
        {
            LastMs = LastMs * 0.9 + Stopwatch.GetElapsedTime(started).TotalMilliseconds * 0.1;
        }
    }

    private void FindPalms(Mat frame)
    {
        _candidates.Clear();

        double scale = Math.Min((double)PalmSize / frame.Width, (double)PalmSize / frame.Height);
        int newW = Math.Clamp((int)(frame.Width * scale), 1, PalmSize);
        int newH = Math.Clamp((int)(frame.Height * scale), 1, PalmSize);

        Cv2.Resize(frame, _palmResized, new Size(newW, newH));
        _palmPadded.SetTo(Scalar.Black);
        int startX = (PalmSize - newW) / 2;
        int startY = (PalmSize - newH) / 2;
        using (var roi = _palmPadded[new Rect(startX, startY, newW, newH)])
            _palmResized.CopyTo(roi);

        PackBgrToRgbNchw(_palmPadded, _palmBgr, _palmInput, PalmSize, PalmSize);

        var inputTensor = new DenseTensor<float>(_palmInput, new[] { 1, 3, PalmSize, PalmSize });
        var inputs = new[] { NamedOnnxValue.CreateFromTensor(_palmInputName, inputTensor) };

        using var results = _palmSession.Run(inputs);
        var boxesTensor = results[0].AsTensor<float>();
        int count = (int)boxesTensor.Length / 8;
        if (count == 0)
            return;

        var raw = boxesTensor.ToArray();
        int standardSize = Math.Max(frame.Width, frame.Height);
        float padHalf = Math.Abs(frame.Height - frame.Width) / 2f;

        for (int i = 0; i < count; i++)
        {
            int o = i * 8;
            float score = raw[o];
            float boxX = raw[o + 1];
            float boxY = raw[o + 2];
            float boxSize = raw[o + 3];
            float kp0X = raw[o + 4];
            float kp0Y = raw[o + 5];
            float kp2X = raw[o + 6];
            float kp2Y = raw[o + 7];

            if (score < PalmScoreThreshold || boxSize <= 0f)
                continue;

            float kp02X = kp2X - kp0X;
            float kp02Y = kp2Y - kp0Y;
            double rotationRad = NormalizeRadians(0.5 * Math.PI - Math.Atan2(-kp02Y, kp02X));

            float sqnCenterX = boxX + 0.5f * boxSize * (float)Math.Sin(rotationRad);
            float sqnCenterY = boxY - 0.5f * boxSize * (float)Math.Cos(rotationRad);

            float cx = frame.Width >= frame.Height
                ? sqnCenterX * standardSize
                : sqnCenterX * standardSize - padHalf;
            float cy = frame.Width >= frame.Height
                ? sqnCenterY * standardSize - padHalf
                : sqnCenterY * standardSize;

            float side = 2.9f * boxSize * standardSize;
            if (side < 8f)
                continue;

            double angleDeg = rotationRad * (180.0 / Math.PI);
            _candidates.Add(new PalmCandidate(score, cx, cy, side, angleDeg));
        }

        if (_candidates.Count > 1)
            _candidates.Sort((a, b) => b.Score.CompareTo(a.Score));
    }

    private bool TryExtractLandmarks(Mat frame, in PalmCandidate palm, LandmarkPoint[] destination)
    {
        using var matrix = Cv2.GetRotationMatrix2D(new Point2f(palm.CenterX, palm.CenterY), palm.AngleDegrees, LandmarkSize / palm.Side);
        matrix.Set(0, 2, matrix.At<double>(0, 2) + LandmarkSize * 0.5 - palm.CenterX);
        matrix.Set(1, 2, matrix.At<double>(1, 2) + LandmarkSize * 0.5 - palm.CenterY);

        Cv2.WarpAffine(
            frame,
            _landmarkCrop,
            matrix,
            new Size(LandmarkSize, LandmarkSize),
            InterpolationFlags.Linear,
            BorderTypes.Constant,
            Scalar.Black);

        PackBgrToRgbNchw(_landmarkCrop, _landmarkBgr, _landmarkInput, LandmarkSize, LandmarkSize);

        var inputTensor = new DenseTensor<float>(_landmarkInput, new[] { 1, 3, LandmarkSize, LandmarkSize });
        var inputs = new[] { NamedOnnxValue.CreateFromTensor(_landmarkInputName, inputTensor) };

        using var results = _landmarkSession.Run(inputs);
        if (results.Count < 2)
            return false;

        var xyz = results[0].AsTensor<float>().ToArray();
        var scoreTensor = results[1].AsTensor<float>().ToArray();
        if (scoreTensor.Length == 0 || scoreTensor[0] < HandScoreThreshold)
            return false;

        if (xyz.Length < GestureClassifier.LandmarkCount * 3)
            return false;

        for (int i = 0; i < GestureClassifier.LandmarkCount; i++)
        {
            int o = i * 3;
            destination[i] = new LandmarkPoint(xyz[o], xyz[o + 1], xyz[o + 2]);
        }

        return true;
    }

    private static void PackBgrToRgbNchw(Mat bgrMat, byte[] bgrBuffer, float[] nchwBuffer, int width, int height)
    {
        Marshal.Copy(bgrMat.Data, bgrBuffer, 0, bgrBuffer.Length);
        int plane = width * height;
        for (int i = 0, p = 0; i < plane; i++, p += 3)
        {
            nchwBuffer[i] = bgrBuffer[p + 2] / 255f;
            nchwBuffer[plane + i] = bgrBuffer[p + 1] / 255f;
            nchwBuffer[2 * plane + i] = bgrBuffer[p] / 255f;
        }
    }

    private static double NormalizeRadians(double angle) =>
        angle - 2.0 * Math.PI * Math.Floor((angle + Math.PI) / (2.0 * Math.PI));

    // On macOS these small models stay on the CPU: they have a dynamic batch size, which CoreML handles
    // poorly, and there is no CUDA to try there.
    private static (InferenceSession Session, string Provider) CreateSession(string path, bool useGpu) =>
        MattingProviderSelection.Create(
            useGpu && !OperatingSystem.IsMacOS(),
            "GPU",
            () =>
            {
                using var options = new SessionOptions
                {
                    EnableMemoryPattern = false,
                    ExecutionMode = ExecutionMode.ORT_SEQUENTIAL,
                };
                if (OperatingSystem.IsWindows())
                    options.AppendExecutionProvider_DML(0);
                else
                    options.AppendExecutionProvider_CUDA(0);
                return new InferenceSession(path, options);
            },
            () => new InferenceSession(path));

    public void Dispose()
    {
        _palmSession.Dispose();
        _landmarkSession.Dispose();
        _palmPadded.Dispose();
        _palmResized.Dispose();
        _landmarkCrop.Dispose();
    }

    private readonly record struct PalmCandidate(float Score, float CenterX, float CenterY, float Side, double AngleDegrees);
}
