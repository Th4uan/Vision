using System.Diagnostics;
using System.IO;

using Vision.Protocol;

namespace Vision.Desktop.Core.Networking;

public enum UsbState
{
    Off,
    NoAdb,
    NoDevice,
    Unauthorized,
    Ready,
}

public sealed class AdbBridge : IDisposable
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan CommandTimeout = TimeSpan.FromSeconds(5);

    private readonly Func<int> _port;
    private readonly CancellationTokenSource _cts = new();
    private readonly Dictionary<string, string> _names = [];
    private readonly HashSet<string> _reversed = [];
    private string? _adb;
    private volatile bool _enabled;
    private bool _started;

    public AdbBridge(Func<int> port) => _port = port;

    public UsbState State { get; private set; } = UsbState.Off;

    public string? DeviceName { get; private set; }

    public event Action? Changed;

    public void Start(bool enabled)
    {
        _enabled = enabled;
        if (_started) return;
        _started = true;
        _ = Task.Run(LoopAsync);
    }

    public void SetEnabled(bool enabled)
    {
        _enabled = enabled;
        if (!enabled) Set(UsbState.Off, null);
    }

    private async Task LoopAsync()
    {
        while (!_cts.IsCancellationRequested)
        {
            try
            {
                await TickAsync();
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
            }

            try
            {
                await Task.Delay(Interval, _cts.Token);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task TickAsync()
    {
        if (!_enabled)
        {
            foreach (var serial in _reversed.ToList())
                await RunAsync("-s", serial, "reverse", "--remove", $"tcp:{Ports.Frames}");
            _reversed.Clear();
            Set(UsbState.Off, null);
            return;
        }

        _adb ??= FindAdb();
        if (_adb is null || await RunAsync("devices") is not { } output)
        {
            _adb = null;
            Set(UsbState.NoAdb, null);
            return;
        }

        var devices = output
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Skip(1)
            .Select(line => line.Split('\t', StringSplitOptions.RemoveEmptyEntries))
            .Where(parts => parts.Length >= 2)
            .Select(parts => (Serial: parts[0], State: parts[1]))
            .ToList();

        var ready = devices.Where(d => d.State == "device").Select(d => d.Serial).ToList();
        _reversed.IntersectWith(ready);
        int port = _port();
        var forward = $"tcp:{port}";
        var local = $"tcp:{Ports.Frames}";

        foreach (var serial in ready)
        {
            var list = await RunAsync("-s", serial, "reverse", "--list");
            if (list is null || !list.Contains($"{local} {forward}", StringComparison.Ordinal))
            {
                if (await RunAsync("-s", serial, "reverse", local, forward) is not null)
                    _reversed.Add(serial);
            }
            else
            {
                _reversed.Add(serial);
            }

            if (!_names.ContainsKey(serial))
                _names[serial] = (await RunAsync("-s", serial, "shell", "getprop", "ro.product.model"))?.Trim() is { Length: > 0 } model
                    ? model
                    : serial;
        }

        if (ready.Count > 0)
            Set(UsbState.Ready, _names[ready[0]]);
        else if (devices.Any(d => d.State == "unauthorized"))
            Set(UsbState.Unauthorized, null);
        else
            Set(UsbState.NoDevice, null);
    }

    private void Set(UsbState state, string? device)
    {
        if (State == state && DeviceName == device) return;
        State = state;
        DeviceName = device;
        Changed?.Invoke();
    }

    private async Task<string?> RunAsync(params string[] arguments)
    {
        if (_adb is null) return null;

        var info = new ProcessStartInfo(_adb)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in arguments)
            info.ArgumentList.Add(argument);

        try
        {
            using var process = Process.Start(info);
            if (process is null) return null;

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);
            timeout.CancelAfter(CommandTimeout);
            var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
            _ = process.StandardError.ReadToEndAsync(timeout.Token);
            try
            {
                await process.WaitForExitAsync(timeout.Token);
            }
            catch (OperationCanceledException)
            {
                process.Kill(entireProcessTree: true);
                throw;
            }

            return process.ExitCode == 0 ? await output : null;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException or InvalidOperationException)
        {
            return null;
        }
        catch (OperationCanceledException) when (!_cts.IsCancellationRequested)
        {
            return null;
        }
    }

    private static string? FindAdb()
    {
        var name = OperatingSystem.IsWindows() ? "adb.exe" : "adb";
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var candidates = new List<string>
        {
            Path.Combine(AppContext.BaseDirectory, "adb", name),
        };

        foreach (var variable in new[] { "ANDROID_HOME", "ANDROID_SDK_ROOT" })
            if (Environment.GetEnvironmentVariable(variable) is { Length: > 0 } sdk)
                candidates.Add(Path.Combine(sdk, "platform-tools", name));

        if (OperatingSystem.IsWindows())
            candidates.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Android", "Sdk", "platform-tools", name));
        else if (OperatingSystem.IsMacOS())
            candidates.AddRange([Path.Combine(home, "Library", "Android", "sdk", "platform-tools", name), "/opt/homebrew/bin/adb", "/usr/local/bin/adb"]);
        else
            candidates.Add(Path.Combine(home, "Android", "Sdk", "platform-tools", name));

        foreach (var directory in (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            candidates.Add(Path.Combine(directory, name));

        return candidates.FirstOrDefault(File.Exists);
    }

    public void Dispose()
    {
        _cts.Cancel();
        _cts.Dispose();

        if (_adb is not { } adb || !adb.StartsWith(AppContext.BaseDirectory, StringComparison.OrdinalIgnoreCase)) return;

        try
        {
            using var process = Process.Start(new ProcessStartInfo(adb, "kill-server")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
            });
            process?.WaitForExit(2000);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
        }
    }
}
