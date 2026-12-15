using Vision.Desktop.Core.Video;

namespace Vision.Desktop.Core.Diagnostics;

/// <summary>
/// The <c>--headless-verify</c> command line shared by the desktop heads: runs the frame pipeline once
/// without a UI and saves the composited frame as a PNG.
/// </summary>
public static class HeadlessVerifyCommand
{
    private const string Flag = "--headless-verify";

    public static bool IsRequested(string[] args) => args.Length > 0 && args[0] is Flag;

    public static async Task<int> RunAsync(string[] args)
    {
        if (args.Length < 3)
        {
            Console.Error.WriteLine($"Usage: Vision {Flag} <input.jpg> <output.png> [--background <image>] [--teleport <style>] [--gpu]");
            return 2;
        }

        string input = args[1];
        string output = args[2];
        string background = Path.Combine(AppPaths.BuiltInBackgrounds, "black.png");
        string teleport = "blink";
        bool useGpu = false;

        for (int i = 3; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--background" when i + 1 < args.Length:
                    background = args[++i];
                    break;
                case "--teleport" when i + 1 < args.Length:
                    teleport = args[++i];
                    break;
                case "--gpu":
                    useGpu = true;
                    break;
                default:
                    Console.Error.WriteLine($"Unknown argument: {args[i]}");
                    return 2;
            }
        }

        try
        {
            var jpeg = await File.ReadAllBytesAsync(input);
            var result = await HeadlessPipelineVerifier.RunAsync(
                jpeg, AppPaths.MattingModel, background, teleport, useGpu);

            HeadlessPipelineVerifier.SavePng(result.Frame, output);
            Console.WriteLine(
                $"Headless verification OK: {OutputFormat.Width}x{OutputFormat.Height}, " +
                $"{result.Frame.Length} bytes, style={result.TeleportStyleId}, provider={result.Provider}, " +
                $"frames={result.FramesSent}, saved={output}");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Headless verification failed: {ex.Message}");
            return 1;
        }
    }
}
