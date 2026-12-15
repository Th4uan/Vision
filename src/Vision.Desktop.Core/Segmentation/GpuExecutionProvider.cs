using System.Runtime.InteropServices;

using Microsoft.ML.OnnxRuntime;

namespace Vision.Desktop.Core.Segmentation;

/// <summary>
/// The ONNX Runtime hardware-accelerated execution provider used on the current OS:
/// DirectML on Windows, CoreML on macOS and CUDA elsewhere.
/// </summary>
public sealed class GpuExecutionProvider
{
    public static readonly GpuExecutionProvider DirectML = new("DirectML", true, options => options.AppendExecutionProvider_DML(0));

    // MLProgram keeps fp32 precision (the legacy NeuralNetwork format runs in fp16 and visibly degrades the matte),
    // and ALL lets CoreML schedule each partition on the CPU, GPU or Neural Engine.
    // Off by default: the matting model has dynamic shapes, so CoreML only takes part of the graph
    // and runs about 1.5x slower than the CPU provider on Apple Silicon.
    public static readonly GpuExecutionProvider CoreML = new("CoreML", false, options => options.AppendExecutionProvider(
        "CoreML",
        new Dictionary<string, string>
        {
            ["ModelFormat"] = "MLProgram",
            ["MLComputeUnits"] = "ALL",
        }));

    public static readonly GpuExecutionProvider Cuda = new("CUDA", true, options => options.AppendExecutionProvider_CUDA(0));

    public static GpuExecutionProvider Current { get; } = For(RuntimeInformation.IsOSPlatform);

    private readonly Action<SessionOptions> _append;

    private GpuExecutionProvider(string name, bool enabledByDefault, Action<SessionOptions> append)
    {
        Name = name;
        EnabledByDefault = enabledByDefault;
        _append = append;
    }

    /// <summary>Provider name reported to the user, e.g. "CoreML".</summary>
    public string Name { get; }

    /// <summary>Whether new installs should use this provider before the user picks one.</summary>
    public bool EnabledByDefault { get; }

    internal static GpuExecutionProvider For(Func<OSPlatform, bool> isOSPlatform) =>
        isOSPlatform(OSPlatform.Windows) ? DirectML
        : isOSPlatform(OSPlatform.OSX) ? CoreML
        : Cuda;

    public InferenceSession CreateSession(string modelPath)
    {
        using var options = new SessionOptions
        {
            EnableMemoryPattern = false,
            ExecutionMode = ExecutionMode.ORT_SEQUENTIAL,
        };
        _append(options);
        return new InferenceSession(modelPath, options);
    }
}
