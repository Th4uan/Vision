using System.Diagnostics;

namespace Vision.Desktop.Core.Settings;

public sealed class CommandSecretStore : ISecretStore
{
    private const string Service = "Vision";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private readonly ISecretStore _fallback = new FileSecretStore();
    private readonly bool _mac = OperatingSystem.IsMacOS();
    private readonly bool _available;

    public CommandSecretStore()
    {
        _available = _mac ? File.Exists("/usr/bin/security") : FindOnPath("secret-tool") is not null;
    }

    public byte[]? Read(string name)
    {
        if (_available)
        {
            var output = _mac
                ? Run("/usr/bin/security", ["find-generic-password", "-s", Service, "-a", name, "-w"], null)
                : Run("secret-tool", ["lookup", "service", Service, "account", name], null);
            if (Decode(output) is { } value) return value;
        }
        return _fallback.Read(name);
    }

    public bool Write(string name, byte[] value)
    {
        var text = Convert.ToBase64String(value);
        bool stored = _available && (_mac
            ? Run("/usr/bin/security", ["add-generic-password", "-U", "-s", Service, "-a", name, "-w", text], null) is not null
            : Run("secret-tool", ["store", "--label", "Vision " + name, "service", Service, "account", name], text) is not null);

        if (stored)
        {
            _fallback.Delete(name);
            return true;
        }
        return _fallback.Write(name, value);
    }

    public void Delete(string name)
    {
        if (_available)
        {
            if (_mac)
                Run("/usr/bin/security", ["delete-generic-password", "-s", Service, "-a", name], null);
            else
                Run("secret-tool", ["clear", "service", Service, "account", name], null);
        }
        _fallback.Delete(name);
    }

    private static string? Run(string tool, string[] arguments, string? input)
    {
        try
        {
            var info = new ProcessStartInfo(tool)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                RedirectStandardInput = input is not null,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            foreach (var argument in arguments)
                info.ArgumentList.Add(argument);

            using var process = Process.Start(info);
            if (process is null) return null;
            if (input is not null)
            {
                process.StandardInput.Write(input);
                process.StandardInput.Close();
            }
            var output = process.StandardOutput.ReadToEnd();
            if (!process.WaitForExit(Timeout))
            {
                process.Kill();
                return null;
            }
            return process.ExitCode == 0 ? output.Trim() : null;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            return null;
        }
    }

    private static byte[]? Decode(string? text)
    {
        if (string.IsNullOrEmpty(text)) return null;
        try
        {
            return Convert.FromBase64String(text);
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private static string? FindOnPath(string tool) =>
        (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(folder => Path.Combine(folder, tool))
            .FirstOrDefault(File.Exists);
}
