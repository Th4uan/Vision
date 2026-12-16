using Avalonia;
using Avalonia.Media;

using Vision.Desktop.Core;
using Vision.Desktop.Core.Services;
using Vision.Desktop.Avalonia;
using Vision.Desktop.Core.Diagnostics;
using Vision.Desktop.Core.Video;

if (args.Length > 0 && args[0] is "--headless-verify")
    return await RunHeadlessAsync(args);

using var instance = SingleInstance.TryAcquire();
if (instance is null)
    return 0;

App.Instance = instance;
BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
return 0;

static async Task<int> RunHeadlessAsync(string[] args)
{
    if (args.Length < 3)
    {
        Console.Error.WriteLine("Usage: Vision --headless-verify <input.jpg> <output.png> [--background <image>] [--teleport <style>] [--gpu]");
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

static AppBuilder BuildAvaloniaApp() =>
    AppBuilder.Configure<App>()
        .UsePlatformDetect()
        .WithInterFont()
        .With(new FontManagerOptions
        {
            FontFallbacks =
            [
                new FontFallback { FontFamily = new FontFamily("Apple Color Emoji") },
                new FontFallback { FontFamily = new FontFamily("Noto Color Emoji") },
                new FontFallback { FontFamily = new FontFamily("Noto Sans Symbols2") },
                new FontFallback { FontFamily = new FontFamily("DejaVu Sans") },
            ],
        })
        .LogToTrace();
