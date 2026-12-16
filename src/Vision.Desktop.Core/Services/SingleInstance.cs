using System.IO;
using System.Net.Sockets;
using System.Text;

namespace Vision.Desktop.Core.Services;

public sealed class SingleInstance : IDisposable
{
    private readonly Socket? _listener;
    private readonly string? _path;
    private readonly CancellationTokenSource _cts = new();

    private SingleInstance(Socket? listener, string? path)
    {
        _listener = listener;
        _path = path;
        if (listener is not null)
            _ = Task.Run(AcceptLoopAsync);
    }

    public event Action? ActivationRequested;

    public static SingleInstance? TryAcquire()
    {
        var user = new string(Environment.UserName.Where(char.IsLetterOrDigit).ToArray());
        var path = Path.Combine(Path.GetTempPath(), $"vision-{user}.sock");

        for (int attempt = 0; attempt < 2; attempt++)
        {
            if (TryNotify(path)) return null;

            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }

            var listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            try
            {
                listener.Bind(new UnixDomainSocketEndPoint(path));
                listener.Listen(4);
                return new SingleInstance(listener, path);
            }
            catch (SocketException)
            {
                listener.Dispose();
            }
        }

        return new SingleInstance(null, null);
    }

    private static bool TryNotify(string path)
    {
        if (!File.Exists(path)) return false;

        try
        {
            using var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            socket.Connect(new UnixDomainSocketEndPoint(path));
            socket.Send(Encoding.ASCII.GetBytes("show"));
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
    }

    private async Task AcceptLoopAsync()
    {
        while (!_cts.IsCancellationRequested)
        {
            try
            {
                using var client = await _listener!.AcceptAsync(_cts.Token);
                ActivationRequested?.Invoke();
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (SocketException)
            {
            }
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        _listener?.Dispose();
        _cts.Dispose();

        if (_path is null) return;
        try
        {
            File.Delete(_path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
