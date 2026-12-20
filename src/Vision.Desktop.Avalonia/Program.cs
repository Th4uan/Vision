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
        Console.Error.WriteLine("Usage: Vision --headless-verify <input.jpg> <output.png> [--background <image>|none] [--room <image>] [--teleport <style>] [--gpu]");
        return 2;
    }

    string input = args[1];
    string output = args[2];
    string? background = Path.Combine(AppPaths.BuiltInBackgrounds, "black.png");
    string? room = null;
    string teleport = "blink";
    bool useGpu = false;

    for (int i = 3; i < args.Length; i++)
    {
        switch (args[i])
        {
            case "--background" when i + 1 < args.Length:
                background = args[++i] is "none" ? null : args[i];
                break;
            case "--room" when i + 1 < args.Length:
                room = args[++i];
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

    if (background is null && room is null)
    {
        Console.Error.WriteLine("--background none needs the empty room to teleport over: --room <image>");
        return 2;
    }

    try
    {
        var jpeg = await File.ReadAllBytesAsync(input);
        var result = await HeadlessPipelineVerifier.RunAsync(
            jpeg, AppPaths.MattingModel, background, teleport, useGpu, room);

        string idle = SiblingPath(output, "idle");
        string hidden = SiblingPath(output, "hidden");
        HeadlessPipelineVerifier.SavePng(result.Frame, output);
        HeadlessPipelineVerifier.SavePng(result.IdleFrame, idle);
        HeadlessPipelineVerifier.SavePng(result.HiddenFrame, hidden);
        Console.WriteLine(
            $"Headless verification OK: {OutputFormat.Width}x{OutputFormat.Height}, " +
            $"{result.Frame.Length} bytes, background={background ?? "none"}, room={room ?? "none"}, " +
            $"style={result.TeleportStyleId}, matted while idle={(result.MattedWhileIdle ? "yes" : "no")}, " +
            $"hidden shows {(result.HiddenFrame.AsSpan().SequenceEqual(result.BackgroundFrame) ? "the background" : "something else")}, " +
            $"provider={result.Provider}, frames={result.FramesSent}, saved={output}, {idle}, {hidden}");
        return 0;
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"Headless verification failed: {ex.Message}");
        return 1;
    }
}

static string SiblingPath(string path, string suffix) =>
    Path.Combine(Path.GetDirectoryName(path) ?? string.Empty,
        $"{Path.GetFileNameWithoutExtension(path)}-{suffix}{Path.GetExtension(path)}");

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
