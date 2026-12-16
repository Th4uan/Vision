using System.Net;
using System.Net.Sockets;

using Vision.Protocol.Session;

namespace Vision.Protocol.Tests;

public sealed class SessionTests
{
    private static readonly ServerIdentity Pc = new("pc-1", "Desk");

    private sealed class Authenticator(Func<ClientHello, bool, AuthLookup> lookup) : IServerAuthenticator
    {
        public List<bool> Results { get; } = [];

        public AuthLookup Lookup(ClientHello hello, bool isLoopback) => lookup(hello, isLoopback);

        public void Completed(ClientHello hello, bool success) => Results.Add(success);
    }

    [Fact]
    public async Task Pin_Pairs_AndBothSidesGetTheSameKey()
    {
        var auth = new Authenticator((_, _) => AuthLookup.Accept(PairingSecrets.FromPin(Pc.PcId, "123456")));
        var credentials = new ClientCredentials(HandshakeMode.Pin, "phone-1", "Pixel", pcId => PairingSecrets.FromPin(pcId, "123456"));

        var (client, server) = await RunAsync(credentials, auth);

        Assert.Equal(Pc.PcId, client.PcId);
        Assert.Equal("Desk", client.PcName);
        Assert.Equal("phone-1", server.Hello.PhoneId);
        Assert.NotNull(client.PairingKey);
        Assert.Equal(client.PairingKey, server.PairingKey);
        Assert.Equal([true], auth.Results);
    }

    [Fact]
    public async Task WrongPin_IsRejected()
    {
        var auth = new Authenticator((_, _) => AuthLookup.Accept(PairingSecrets.FromPin(Pc.PcId, "123456")));
        var credentials = new ClientCredentials(HandshakeMode.Pin, "phone-1", "Pixel", pcId => PairingSecrets.FromPin(pcId, "654321"));

        var error = await Assert.ThrowsAsync<HandshakeException>(() => RunAsync(credentials, auth));

        Assert.Equal(HandshakeException.WrongSecret, error.Reason);
        Assert.Equal([false], auth.Results);
    }

    [Fact]
    public async Task Paired_UsesStoredKey_AndSendsNoNewKey()
    {
        var key = PairingSecrets.NewKey();
        var auth = new Authenticator((hello, _) => hello.PhoneId == "phone-1" ? AuthLookup.Accept(key) : AuthLookup.Reject(HandshakeException.UnknownPhone));
        var credentials = new ClientCredentials(HandshakeMode.Paired, "phone-1", "Pixel", _ => key, Pc.PcId);

        var (client, server) = await RunAsync(credentials, auth);

        Assert.Null(client.PairingKey);
        Assert.Null(server.PairingKey);
    }

    [Fact]
    public async Task Paired_WithUnknownPhone_ReportsTheReason()
    {
        var auth = new Authenticator((_, _) => AuthLookup.Reject(HandshakeException.UnknownPhone));
        var credentials = new ClientCredentials(HandshakeMode.Paired, "phone-2", "Other", _ => PairingSecrets.NewKey());

        var error = await Assert.ThrowsAsync<HandshakeException>(() => RunAsync(credentials, auth));

        Assert.Equal(HandshakeException.UnknownPhone, error.Reason);
    }

    [Fact]
    public async Task Paired_WithDifferentComputer_IsRejectedByThePhone()
    {
        var auth = new Authenticator((_, _) => AuthLookup.Accept(PairingSecrets.NewKey()));
        var credentials = new ClientCredentials(HandshakeMode.Paired, "phone-1", "Pixel", _ => PairingSecrets.NewKey(), "another-pc");

        var error = await Assert.ThrowsAsync<HandshakeException>(() => RunAsync(credentials, auth));

        Assert.Equal(HandshakeException.WrongComputer, error.Reason);
    }

    [Fact]
    public async Task Channel_CarriesFramesAndStatus_BothWays()
    {
        var auth = new Authenticator((_, local) => local ? AuthLookup.Accept(PairingSecrets.ForUsb()) : AuthLookup.Reject(HandshakeException.NotLocal));
        var credentials = new ClientCredentials(HandshakeMode.Usb, "phone-1", "Pixel", _ => PairingSecrets.ForUsb());

        var (client, server) = await RunAsync(credentials, auth);
        var jpeg = new byte[] { 0xFF, 0xD8, 1, 2, 3, 0xFF, 0xD9 };

        await client.Channel.SendAsync(MessageType.Frame, Messages.EncodeFrame(7, 90, jpeg));
        await client.Channel.SendAsync(MessageType.PhoneStatus, Messages.EncodeStatus(new PhoneStatus(55, true, 31.5)));

        var frame = await server.Channel.ReceiveAsync();
        Assert.Equal(MessageType.Frame, frame!.Value.Type);
        Assert.True(Messages.TryDecodeFrame(frame.Value.Payload, out var number, out var rotation, out var data));
        Assert.Equal(7u, number);
        Assert.Equal(90, rotation);
        Assert.Equal(jpeg, data.ToArray());

        var status = await server.Channel.ReceiveAsync();
        Assert.Equal(MessageType.PhoneStatus, status!.Value.Type);
        Assert.Equal(new PhoneStatus(55, true, 31.5), Messages.DecodeStatus(status.Value.Payload));
    }

    [Fact]
    public void Invite_RoundTrips()
    {
        var invite = new PairingInvite("pc-1", "Desk & Co", 5000, ["192.168.1.10", "10.0.0.2"], PairingSecrets.NewKey());

        var parsed = PairingInvite.TryParse(invite.ToUri());

        Assert.NotNull(parsed);
        Assert.Equal(invite.PcId, parsed.PcId);
        Assert.Equal(invite.PcName, parsed.PcName);
        Assert.Equal(invite.Port, parsed.Port);
        Assert.Equal(invite.Hosts, parsed.Hosts);
        Assert.Equal(invite.Secret, parsed.Secret);
    }

    [Theory]
    [InlineData("https://example.com")]
    [InlineData("vision://pair?id=pc&p=5000")]
    [InlineData("vision://pair?id=pc&p=0&s=AAAA")]
    public void Invite_RejectsInvalidText(string text) => Assert.Null(PairingInvite.TryParse(text));

    [Fact]
    public void DiscoveryReply_RoundTrips()
    {
        var reply = new DiscoveryReply("pc-1", "Desk", 5002, true);

        Assert.Equal(reply, DiscoveryReply.TryParse(reply.ToBytes()));
    }

    [Fact]
    public void Pin_HasSixDigits() => Assert.Matches("^[0-9]{6}$", PairingSecrets.NewPin());

    private static async Task<(ClientSession Client, ServerSession Server)> RunAsync(ClientCredentials credentials, IServerAuthenticator auth)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        var serverTask = Task.Run(async () =>
        {
            var socket = await listener.AcceptTcpClientAsync(cts.Token);
            return await Handshake.AcceptAsync(socket.GetStream(), Pc, auth, isLoopback: true, cts.Token);
        });

        var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, port, cts.Token);
        var clientTask = Handshake.ConnectAsync(client.GetStream(), credentials, cts.Token);

        try
        {
            await Task.WhenAll(serverTask, clientTask);
        }
        catch
        {
            client.Dispose();
            if (clientTask.IsFaulted) await clientTask;
            await serverTask;
            throw;
        }

        return (await clientTask, await serverTask);
    }
}
