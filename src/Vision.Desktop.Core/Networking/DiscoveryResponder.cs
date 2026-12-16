using System.Net.Sockets;
using System.Text;

using Vision.Protocol;

namespace Vision.Desktop.Core.Networking;

public sealed class DiscoveryResponder(Func<DiscoveryReply> reply) : IDisposable
{
    private readonly UdpClient _udp = new(Ports.Discovery);
    private readonly CancellationTokenSource _cts = new();

    public void Start() => _ = Task.Run(LoopAsync);

    private async Task LoopAsync()
    {
        try
        {
            while (!_cts.IsCancellationRequested)
            {
                var result = await _udp.ReceiveAsync(_cts.Token);
                if (Encoding.UTF8.GetString(result.Buffer) != Discovery.Request) continue;

                var bytes = reply().ToBytes();
                await _udp.SendAsync(bytes, bytes.Length, result.RemoteEndPoint);
            }
        }
        catch (OperationCanceledException) { }
        catch (ObjectDisposedException) { }
        catch (SocketException) { }
    }

    public void Dispose()
    {
        _cts.Cancel();
        _udp.Dispose();
        _cts.Dispose();
    }
}
