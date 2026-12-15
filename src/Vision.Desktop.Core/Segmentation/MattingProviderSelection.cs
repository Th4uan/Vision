using Microsoft.ML.OnnxRuntime;

namespace Vision.Desktop.Core.Segmentation;

public static class MattingProviderSelection
{
    /// <summary>
    /// Opens <paramref name="modelPath"/> on the platform's GPU provider when <paramref name="useGpu"/> is set,
    /// falling back to the CPU when that provider is unavailable.
    /// </summary>
    public static (InferenceSession Session, string Provider) CreateSession(string modelPath, bool useGpu)
    {
        var gpu = GpuExecutionProvider.Current;
        return Create(useGpu, gpu.Name, () => gpu.CreateSession(modelPath), () => new InferenceSession(modelPath));
    }

    public static (T Session, string Provider) Create<T>(
        bool useGpu,
        string gpuProviderName,
        Func<T> createGpu,
        Func<T> createCpu)
    {
        if (useGpu)
        {
            try
            {
                return (createGpu(), gpuProviderName);
            }
            catch (Exception ex) when (ex is OnnxRuntimeException or EntryPointNotFoundException or DllNotFoundException)
            {
                return (createCpu(), "CPU");
            }
        }

        return (createCpu(), "CPU");
    }
}
