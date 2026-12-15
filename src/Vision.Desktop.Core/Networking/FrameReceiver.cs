using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;

using Vision.Protocol.Frames;
using Vision.Desktop.Core.Localization;

namespace Vision.Desktop.Core.Networking;

/// <summary>Accepts the phone's video stream on the first free TCP port of a list.</summary>
public sealed class FrameReceiver : IDisposable
{
    private readonly IReadOnlyList<int> _ports;
    private readonly CancellationTokenSource _cts = new();
    private TcpListener? _listener;

    public FrameReceiver(int port) : this([port])
    {
    }

    /// <param name="ports">Ports to try in order. 0 lets the system choose, so a list ending in 0 always succeeds.</param>
    public FrameReceiver(IReadOnlyList<int> ports)
    {
        if (ports.Count == 0)
            throw new ArgumentException("At least one port is required.", nameof(ports));
        _ports = ports;
    }

    public event Action<byte[], int>? FrameReceived;
    public event Action<string>? StatusChanged;
    public event Action? Connected;
    public event Action? Disconnected;

    /// <summary>The port in use after <see cref="Start"/>. The phone learns it from the discovery reply.</summary>
    public int Port { get; private set; }

    /// <exception cref="SocketException">None of the ports could be used.</exception>
    public void Start()
    {
        _listener = Listen();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _ = Task.Run(() => AcceptLoopAsync(_cts.Token));
        StatusChanged?.Invoke(Loc.T("Phone.WaitingPort", Port));
    }

    private TcpListener Listen()
    {
        for (int i = 0; ; i++)
        {
            var listener = new TcpListener(IPAddress.Any, _ports[i]);
            try
            {
                listener.Start();
                return listener;
            }
            catch (SocketException) when (i < _ports.Count - 1)
            {
                // In use, for example by AirPlay Receiver on macOS: try the next one.
                listener.Dispose();
            }
        }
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