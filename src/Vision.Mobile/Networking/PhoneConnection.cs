using System.Net.Sockets;

using Vision.Protocol.Session;

namespace Vision.Mobile.Networking;

public sealed class PhoneConnection : IDisposable
{
    private readonly TcpClient _client;
    private readonly ClientSession _session;
    private readonly CancellationTokenSource _cts = new();
    private uint _frameNumber;
    private int _busy;
    private int _dropped;
    private int _closed;

    private PhoneConnection(TcpClient client, ClientSession session, bool isUsb)
    {
        _client = client;
        _session = session;
        IsUsb = isUsb;
    }

    public string PcId => _session.PcId;
    public string PcName => _session.PcName;
    public byte[]? PairingKey => _session.PairingKey;
    public bool IsUsb { get; }
    public int Dropped => _dropped;

    public event Action<string>? Disconnected;
    public event Action<RemoteState>? RemoteStateReceived;

    public static async Task<PhoneConnection> ConnectAsync(
        string host, int port, ClientCredentials credentials, TimeSpan timeout, CancellationToken ct)
    {
        var client = new TcpClient { NoDelay = true };
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(timeout);
            await client.ConnectAsync(host, port, cts.Token);
            var session = await Handshake.ConnectAsync(client.GetStream(), credentials, cts.Token);
            var connection = new PhoneConnection(client, session, credentials.Mode == HandshakeMode.Usb);
            connection.Watch();
            return connection;
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    public void Send(byte[] jpeg, int rotation)
    {
        if (Volatile.Read(ref _closed) == 1) return;
        if (Interlocked.Exchange(ref _busy, 1) == 1)
        {
            Interlocked.Increment(ref _dropped);
            return;
        }

        _ = SendFrameAsync(jpeg, rotation);
    }

    public void SendStatus(PhoneStatus status)
    {
        if (Volatile.Read(ref _closed) == 1) return;
        _ = SendAsync(MessageType.PhoneStatus, Messages.EncodeStatus(status));
    }

    public void SendCommand(RemoteCommand command)
    {
        if (Volatile.Read(ref _closed) == 1) return;
        _ = SendAsync(MessageType.RemoteCommand, Messages.EncodeRemoteCommand(command));
    }

    private async Task SendFrameAsync(byte[] jpeg, int rotation)
    {
        try
        {
            await SendAsync(MessageType.Frame, Messages.EncodeFrame(_frameNumber++, rotation, jpeg));
        }
        finally
        {
            Interlocked.Exchange(ref _busy, 0);
        }
    }

    private async Task SendAsync(MessageType type, byte[] payload)
    {
        try
        {
            await _session.Channel.SendAsync(type, payload, _cts.Token);
        }
        catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException or OperationCanceledException)
        {
            Fail(ex.Message);
        }
    }

    private void Watch() => _ = Task.Run(async () =>
    {
        string reason = string.Empty;
        try
        {
            while (await _session.Channel.ReceiveAsync(_cts.Token) is { } message)
            {
                if (message.Type == MessageType.RemoteState && Messages.DecodeRemoteState(message.Payload) is { } state)
                    RemoteStateReceived?.Invoke(state);
            }
        }
        catch (Exception ex)
        {
            reason = ex.Message;
        }
        Fail(reason);
    });

    private void Fail(string reason)
    {
        if (Interlocked.Exchange(ref _closed, 1) == 1) return;
        Close();
        Disconnected?.Invoke(reason);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _closed, 1) == 1) return;
        Close();
    }

    private void Close()
    {
        _cts.Cancel();
        _client.Dispose();
        _session.Dispose();
    }
}
