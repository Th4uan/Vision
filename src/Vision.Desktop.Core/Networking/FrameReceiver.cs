using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;

using Vision.Protocol.Frames;
using Vision.Desktop.Core.Localization;

namespace Vision.Desktop.Core.Networking;

/// <param name="port">The TCP port to listen on.</param>
/// <param name="fallBackToFreePort">
/// When set and <paramref name="port"/> is taken, listens on the next free port instead of failing
/// (see <see cref="PortListener"/>). Off by default: the receiver binds <paramref name="port"/> or throws.
/// </param>
public sealed class FrameReceiver(int port, bool fallBackToFreePort = false) : IDisposable
{
    private readonly CancellationTokenSource _cts = new();
    private TcpListener? _listener;

    /// <summary>The port actually listened on; valid after <see cref="Start"/>.</summary>
    public int Port { get; private set; }

    public event Action<byte[], int>? FrameReceived;
    public event Action<string>? StatusChanged;
    public event Action? Connected;
    public event Action? Disconnected;

    public void Start()
    {
        if (fallBackToFreePort)
        {
            _listener = PortListener.StartFirstAvailable(IPAddress.Any, port);
        }
        else
        {
            _listener = new TcpListener(IPAddress.Any, port);
            _listener.Start();
        }
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _ = Task.Run(() => AcceptLoopAsync(_cts.Token));
        StatusChanged?.Invoke(Loc.T("Phone.WaitingPort", Port));
    }

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var client = await _listener!.AcceptTcpClientAsync(ct);
                client.NoDelay = true;
                StatusChanged?.Invoke(Loc.T("Phone.Connected", client.Client.RemoteEndPoint));
                Connected?.Invoke();

                try
                {
                    await ReceiveLoopAsync(client.GetStream(), ct);
                    StatusChanged?.Invoke(Loc.T("Phone.Disconnected"));
                }
                finally
                {
                    Disconnected?.Invoke();
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or SocketException)
            {
                StatusChanged?.Invoke(Loc.T("Phone.Error", ex.Message));
            }
        }
    }

    private async Task ReceiveLoopAsync(Stream stream, CancellationToken ct)
    {
        while (await FrameReader.ReadFrameAsync(stream, ct) is { } frame)
            FrameReceived?.Invoke(frame.Payload, frame.Header.Rotation);
    }

    public void Dispose()
    {
        _cts.Cancel();
        _listener?.Stop();
        _cts.Dispose();
    }
}