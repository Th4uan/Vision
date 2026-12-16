using System.Net;
using System.Net.Sockets;
using System.Text;

using Vision.Protocol;

namespace Vision.Mobile.Networking;

public sealed record DiscoveredHost(string Address, int Port, string Id, string Name, bool PairingOpen);

public static class DiscoveryClient
{
    public static async Task<IReadOnlyList<DiscoveredHost>> FindAllAsync(TimeSpan duration, CancellationToken ct = default)
    {
        var found = new Dictionary<string, DiscoveredHost>();
        using var udp = new UdpClient { EnableBroadcast = true };
        var request = Encoding.UTF8.GetBytes(Discovery.Request);
        var target = new IPEndPoint(IPAddress.Broadcast, Ports.Discovery);
        var slice = TimeSpan.FromTicks(duration.Ticks / 3);

        for (var i = 0; i < 3; i++)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                await udp.SendAsync(request, request.Length, target);
            }
            catch (SocketException)
            {
                return [];
            }

            using var window = CancellationTokenSource.CreateLinkedTokenSource(ct);
            window.CancelAfter(slice);
            try
            {
                while (true)
                {
                    var result = await udp.ReceiveAsync(window.Token);
                    if (DiscoveryReply.TryParse(result.Buffer) is { } reply)
                        found[reply.Id] = new DiscoveredHost(
                            result.RemoteEndPoint.Address.ToString(), reply.Port, reply.Id, reply.Name, reply.PairingOpen);
                }
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
            }
        }

        return [.. found.Values.OrderBy(h => h.Name, StringComparer.CurrentCultureIgnoreCase)];
    }
}
