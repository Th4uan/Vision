using System.Net;
using System.Net.Sockets;

namespace Vision.Desktop.Core.Networking;

/// <summary>
/// Starts a TCP listener on the preferred port, or on the next free one when it is taken
/// (on macOS the AirPlay Receiver holds TCP 5000). The phone learns the real port from discovery.
/// </summary>
/// <remarks>
/// Discovery listens on UDP 5001; TCP and UDP port numbers are separate, so TCP 5001 is a valid candidate.
/// </remarks>
public static class PortListener
{
    public const int MaxAttempts = 20;

    public static TcpListener StartFirstAvailable(IPAddress address, int preferredPort)
    {
        SocketException? lastError = null;
        for (int port = preferredPort; port < preferredPort + MaxAttempts; port++)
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
}
