using System.Net;
using System.Net.Sockets;

namespace Vision.Desktop.Core.Networking;

/// <summary>
/// Starts a TCP listener on the preferred port, or on the next free one when it is taken
/// (on macOS the AirPlay Receiver holds TCP 5000). The phone learns the real port from discovery.
/// </summary>
public static class PortListener
{
    public const int MaxAttempts = 20;

    public static TcpListener StartFirstAvailable(IPAddress address, int preferredPort, IReadOnlySet<int> reservedPorts)
    {
        SocketException? lastError = null;
        foreach (int port in CandidatePorts(preferredPort, reservedPorts))
        {
            var listener = new TcpListener(address, port);
            try
            {
                listener.Start();
                return listener;
            }
            catch (SocketException ex) when (ex.SocketErrorCode == SocketError.AddressAlreadyInUse)
            {
                listener.Dispose();
                lastError = ex;
            }
        }

        throw lastError!;
    }

    internal static IEnumerable<int> CandidatePorts(int preferredPort, IReadOnlySet<int> reservedPorts) =>
        Enumerable.Range(preferredPort, MaxAttempts + reservedPorts.Count)
            .Where(port => !reservedPorts.Contains(port))
            .Take(MaxAttempts);
}
