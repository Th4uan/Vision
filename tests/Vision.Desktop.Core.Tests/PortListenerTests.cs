using System.Net;
using System.Net.Sockets;

using Vision.Desktop.Core.Networking;

namespace Vision.Desktop.Core.Tests;

public class PortListenerTests
{
    [Fact]
    public void CandidatePorts_StartAtPreferredAndSkipReserved()
    {
        var ports = PortListener.CandidatePorts(5000, new HashSet<int> { 5001 }).ToList();

        Assert.Equal(PortListener.MaxAttempts, ports.Count);
        Assert.Equal([5000, 5002, 5003], ports.Take(3));
        Assert.DoesNotContain(5001, ports);
    }

    [Fact]
    public void StartFirstAvailable_FallsBackWhenPreferredPortIsTaken()
    {
        using var occupied = new TcpListener(IPAddress.Loopback, 0);
        occupied.Start();
        int taken = ((IPEndPoint)occupied.LocalEndpoint).Port;

        var listener = PortListener.StartFirstAvailable(IPAddress.Loopback, taken, new HashSet<int>());
        try
        {
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            Assert.NotEqual(taken, port);
            Assert.InRange(port, taken + 1, taken + PortListener.MaxAttempts);
        }
        finally
        {
            listener.Dispose();
        }
    }
}
