using System.Net;
using System.Net.Sockets;

using Vision.Desktop.Core.Networking;

namespace Vision.Desktop.Core.Tests;

public sealed class FrameReceiverTests
{
    [Fact]
    public void Start_UsesFirstPort_WhenFree()
    {
        int free = ReserveFreePort();
        using var receiver = new FrameReceiver([free]);

        receiver.Start();

        Assert.Equal(free, receiver.Port);
    }

    [Fact]
    public void Start_SkipsPortInUse_AndReportsTheOneItBound()
    {
        using var occupied = new TcpListener(IPAddress.Any, 0);
        occupied.Start();
        int busy = ((IPEndPoint)occupied.LocalEndpoint).Port;

        using var receiver = new FrameReceiver([busy, 0]);
        receiver.Start();

        Assert.NotEqual(busy, receiver.Port);
        Assert.True(receiver.Port > 0);
    }

    [Fact]
    public void Start_Throws_WhenEveryPortIsInUse()
    {
        using var occupied = new TcpListener(IPAddress.Any, 0);
        occupied.Start();
        int busy = ((IPEndPoint)occupied.LocalEndpoint).Port;

        using var receiver = new FrameReceiver([busy]);

        Assert.Throws<SocketException>(receiver.Start);
    }

    [Fact]
    public void Constructor_RejectsEmptyPortList() =>
        Assert.Throws<ArgumentException>(() => new FrameReceiver([]));

    private static int ReserveFreePort()
    {
        using var probe = new TcpListener(IPAddress.Any, 0);
        probe.Start();
        return ((IPEndPoint)probe.LocalEndpoint).Port;
    }
}
