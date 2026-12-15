using System.Runtime.InteropServices;

using Vision.Desktop.Core.Segmentation;
using Vision.Desktop.Core.Settings;

namespace Vision.Desktop.Core.Tests;

public class GpuExecutionProviderTests
{
    [Fact]
    public void Windows_UsesDirectML()
    {
        var provider = GpuExecutionProvider.For(os => os == OSPlatform.Windows);

        Assert.Same(GpuExecutionProvider.DirectML, provider);
        Assert.Equal("DirectML", provider.Name);
    }

    [Fact]
    public void MacOS_UsesCoreML()
    {
        var provider = GpuExecutionProvider.For(os => os == OSPlatform.OSX);

        Assert.Same(GpuExecutionProvider.CoreML, provider);
        Assert.Equal("CoreML", provider.Name);
    }

    [Fact]
    public void Linux_UsesCuda()
    {
        var provider = GpuExecutionProvider.For(os => os == OSPlatform.Linux);

        Assert.Same(GpuExecutionProvider.Cuda, provider);
        Assert.Equal("CUDA", provider.Name);
    }

    [Fact]
    public void CoreML_IsOffByDefault_OtherProvidersOn()
    {
        Assert.False(GpuExecutionProvider.CoreML.EnabledByDefault);
        Assert.True(GpuExecutionProvider.DirectML.EnabledByDefault);
        Assert.True(GpuExecutionProvider.Cuda.EnabledByDefault);
    }

    [Fact]
    public void NewSettings_UseGpuFollowsCurrentProviderDefault()
    {
        Assert.Equal(GpuExecutionProvider.Current.EnabledByDefault, new AppSettings().UseGpu);
    }

    [Fact]
    public void Current_MatchesRunningOperatingSystem()
    {
        var expected = OperatingSystem.IsWindows() ? GpuExecutionProvider.DirectML
            : OperatingSystem.IsMacOS() ? GpuExecutionProvider.CoreML
            : GpuExecutionProvider.Cuda;

        Assert.Same(expected, GpuExecutionProvider.Current);
    }

    [MacFact]
    public void MacOS_MattingRunsOnCoreMLAndMatchesCpu()
    {
        using var gpu = new BackgroundMatter(AppPaths.MattingModel, useGpu: true);
        using var cpu = new BackgroundMatter(AppPaths.MattingModel, useGpu: false);
        var frame = CreateFrame();

        byte[] gpuAlpha = [];
        byte[] cpuAlpha = [];
        for (int i = 0; i < 3; i++)
        {
            gpuAlpha = gpu.Process(frame).ToArray();
            cpuAlpha = cpu.Process(frame).ToArray();
        }

        Assert.Equal("CoreML", gpu.Provider);
        Assert.Equal("CPU", cpu.Provider);
        double meanDifference = gpuAlpha.Zip(cpuAlpha, (a, b) => Math.Abs(a - b)).Average();
        Assert.True(meanDifference < 2.0, $"CoreML alpha differs from CPU by {meanDifference:F2} on average.");
    }

    private static byte[] CreateFrame()
    {
        var frame = new byte[BackgroundMatter.Width * BackgroundMatter.Height * 3];
        for (int y = 0; y < BackgroundMatter.Height; y++)
        {
            for (int x = 0; x < BackgroundMatter.Width; x++)
            {
                int i = (y * BackgroundMatter.Width + x) * 3;
                frame[i] = (byte)(x * 255 / BackgroundMatter.Width);
                frame[i + 1] = (byte)(y * 255 / BackgroundMatter.Height);
                frame[i + 2] = (byte)((x + y) % 256);
            }
        }

        return frame;
    }
}
