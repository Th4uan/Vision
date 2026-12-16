using System.Net;
using System.Net.Sockets;

using Vision.Desktop.Core.Networking;
using Vision.Protocol.Session;

namespace Vision.Desktop.Core.Tests;

public sealed class FrameReceiverTests
{
    private static readonly ServerIdentity Identity = new("pc", "pc");

    private static FrameReceiver Create(IReadOnlyList<int> ports) => new(ports, Identity, new LocalOnlyAuthenticator());

    [Fact]
    public void Start_UsesFirstPort_WhenFree()
    {
        int free = ReserveFreePort();
        using var receiver = Create([free]);

        receiver.Start();

        Assert.Equal(free, receiver.Port);
    }

    [Fact]
    public void Start_SkipsPortInUse_AndReportsTheOneItBound()
    {
        using var occupied = new TcpListener(IPAddress.Any, 0);
        occupied.Start();
        int busy = ((IPEndPoint)occupied.LocalEndpoint).Port;

        using var receiver = Create([busy, 0]);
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

        using var receiver = Create([busy]);

        Assert.Throws<SocketException>(receiver.Start);
    }

    [Fact]
    public void Constructor_RejectsEmptyPortList() =>
        Assert.Throws<ArgumentException>(() => Create([]));

    private static int ReserveFreePort()
    {
        using var probe = new TcpListener(IPAddress.Any, 0);
        probe.Start();
        return ((IPEndPoint)probe.LocalEndpoint).Port;
    }
}
