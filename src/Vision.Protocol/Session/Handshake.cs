using System.Buffers.Binary;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Vision.Protocol.Session;

public sealed record ClientCredentials(
    HandshakeMode Mode,
    string PhoneId,
    string PhoneName,
    Func<string, byte[]?> KeyForComputer,
    string? ExpectedPcId = null);

public sealed record ServerIdentity(string PcId, string PcName);

public sealed record AuthLookup(byte[]? Key, string? Error)
{
    public static AuthLookup Accept(byte[] key) => new(key, null);

    public static AuthLookup Reject(string error) => new(null, error);
}

public interface IServerAuthenticator
{
    AuthLookup Lookup(ClientHello hello, bool isLoopback);

    void Completed(ClientHello hello, bool success);
}

public sealed class ClientSession(string pcId, string pcName, SecureChannel channel, byte[]? pairingKey) : IDisposable
{
    public string PcId { get; } = pcId;
    public string PcName { get; } = pcName;
    public SecureChannel Channel { get; } = channel;
    public byte[]? PairingKey { get; } = pairingKey;

    public void Dispose() => Channel.Dispose();
}

public sealed class ServerSession(ClientHello hello, SecureChannel channel, byte[]? pairingKey) : IDisposable
{
    public ClientHello Hello { get; } = hello;
    public SecureChannel Channel { get; } = channel;
    public byte[]? PairingKey { get; } = pairingKey;

    public void Dispose() => Channel.Dispose();
}

public static class Handshake
{
    public const int Version = 2;
    private const int MaxHandshakeMessage = 16 * 1024;

    public static async Task<ClientSession> ConnectAsync(Stream stream, ClientCredentials credentials, CancellationToken ct = default)
    {
        using var ecdh = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        var hello = new ClientHello(
            Version, credentials.Mode, credentials.PhoneId, credentials.PhoneName,
            Convert.ToBase64String(ecdh.ExportSubjectPublicKeyInfo()));
        var helloBytes = await WriteAsync(stream, hello, ProtocolJson.Default.ClientHello, ct);

        var (serverBytes, server) = await ReadAsync(stream, ProtocolJson.Default.ServerHello, ct);
        if (server.Error is { } error) throw new HandshakeException(error);
        if (server.PcId is not { Length: > 0 } pcId || server.PublicKey is null)
            throw new HandshakeException(HandshakeException.Malformed);
        if (credentials.ExpectedPcId is { } expected && expected != pcId)
            throw new HandshakeException(HandshakeException.WrongComputer);

        var key = credentials.KeyForComputer(pcId) ?? throw new HandshakeException(HandshakeException.WrongComputer);
        var transcript = Transcript(helloBytes, serverBytes);
        var shared = Agree(ecdh, server.PublicKey);

        await WriteAsync(stream, new AuthMessage(Mac(key, "client", transcript), null), ProtocolJson.Default.AuthMessage, ct);
        var (_, reply) = await ReadAsync(stream, ProtocolJson.Default.AuthMessage, ct);
        if (reply.Error is { } authError) throw new HandshakeException(authError);
        if (!MacMatches(key, "server", transcript, reply.Mac))
            throw new HandshakeException(HandshakeException.ServerAuth);

        var (clientKey, serverKey) = SessionKeys(shared, key, transcript);
        var channel = new SecureChannel(stream, clientKey, serverKey);

        byte[]? pairingKey = null;
        if (credentials.Mode != HandshakeMode.Paired)
        {
            var message = await channel.ReceiveAsync(ct);
            if (message is not { Type: MessageType.PairingKey } pairing || pairing.Payload.Length != PairingSecrets.KeySize)
            {
                channel.Dispose();
                throw new HandshakeException(HandshakeException.Malformed);
            }
            pairingKey = pairing.Payload.ToArray();
        }

        return new ClientSession(pcId, server.PcName ?? pcId, channel, pairingKey);
    }

    public static async Task<ServerSession> AcceptAsync(
        Stream stream, ServerIdentity identity, IServerAuthenticator authenticator, bool isLoopback, CancellationToken ct = default)
    {
        var (helloBytes, hello) = await ReadAsync(stream, ProtocolJson.Default.ClientHello, ct);
        if (hello.Version != Version)
            await RejectAsync(stream, HandshakeException.Version, ct);
        if (string.IsNullOrWhiteSpace(hello.PhoneId) || string.IsNullOrEmpty(hello.PublicKey))
            await RejectAsync(stream, HandshakeException.Malformed, ct);

        var lookup = authenticator.Lookup(hello, isLoopback);
        if (lookup.Key is not { } key)
        {
            await RejectAsync(stream, lookup.Error ?? HandshakeException.Rejected, ct);
            throw new UnreachableException();
        }

        using var ecdh = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        var server = new ServerHello(identity.PcId, identity.PcName, Convert.ToBase64String(ecdh.ExportSubjectPublicKeyInfo()), null);
        var serverBytes = await WriteAsync(stream, server, ProtocolJson.Default.ServerHello, ct);

        var transcript = Transcript(helloBytes, serverBytes);
        var shared = Agree(ecdh, hello.PublicKey);

        var (_, auth) = await ReadAsync(stream, ProtocolJson.Default.AuthMessage, ct);
        if (!MacMatches(key, "client", transcript, auth.Mac))
        {
            authenticator.Completed(hello, false);
            await WriteAsync(stream, new AuthMessage(null, HandshakeException.WrongSecret), ProtocolJson.Default.AuthMessage, ct);
            throw new HandshakeException(HandshakeException.WrongSecret);
        }

        await WriteAsync(stream, new AuthMessage(Mac(key, "server", transcript), null), ProtocolJson.Default.AuthMessage, ct);
        authenticator.Completed(hello, true);

        var (clientKey, serverKey) = SessionKeys(shared, key, transcript);
        var channel = new SecureChannel(stream, serverKey, clientKey);

        byte[]? pairingKey = null;
        if (hello.Mode != HandshakeMode.Paired)
        {
            pairingKey = PairingSecrets.NewKey();
            await channel.SendAsync(MessageType.PairingKey, pairingKey, ct);
        }

        return new ServerSession(hello, channel, pairingKey);
    }

    private static async Task RejectAsync(Stream stream, string error, CancellationToken ct)
    {
        await WriteAsync(stream, new ServerHello(null, null, null, error), ProtocolJson.Default.ServerHello, ct);
        throw new HandshakeException(error);
    }

    private static byte[] Agree(ECDiffieHellman own, string peerPublicKey)
    {
        try
        {
            using var peer = ECDiffieHellman.Create();
            peer.ImportSubjectPublicKeyInfo(Convert.FromBase64String(peerPublicKey), out _);
            return own.DeriveKeyFromHash(peer.PublicKey, HashAlgorithmName.SHA256);
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException)
        {
            throw new HandshakeException(HandshakeException.Malformed);
        }
    }

    private static byte[] Transcript(byte[] clientHello, byte[] serverHello)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(clientHello);
        hash.AppendData(serverHello);
        return hash.GetHashAndReset();
    }

    private static string Mac(byte[] key, string role, byte[] transcript)
    {
        using var hmac = IncrementalHash.CreateHMAC(HashAlgorithmName.SHA256, key);
        hmac.AppendData(System.Text.Encoding.ASCII.GetBytes(role));
        hmac.AppendData(transcript);
        return Convert.ToBase64String(hmac.GetHashAndReset());
    }

    private static bool MacMatches(byte[] key, string role, byte[] transcript, string? mac)
    {
        if (mac is null) return false;

        byte[] received;
        try
        {
            received = Convert.FromBase64String(mac);
        }
        catch (FormatException)
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(Convert.FromBase64String(Mac(key, role, transcript)), received);
    }

    private static (byte[] ClientToServer, byte[] ServerToClient) SessionKeys(byte[] shared, byte[] key, byte[] transcript)
    {
        var material = HKDF.DeriveKey(HashAlgorithmName.SHA256, shared.Concat(key).ToArray(), 64, transcript, "vision/2 session"u8.ToArray());
        return (material[..32], material[32..]);
    }

    private static async Task<byte[]> WriteAsync<T>(Stream stream, T message, JsonTypeInfo<T> type, CancellationToken ct)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(message, type);
        var packet = new byte[4 + json.Length];
        BinaryPrimitives.WriteInt32LittleEndian(packet, json.Length);
        json.CopyTo(packet, 4);
        await stream.WriteAsync(packet, ct);
        await stream.FlushAsync(ct);
        return json;
    }

    private static async Task<(byte[] Bytes, T Message)> ReadAsync<T>(Stream stream, JsonTypeInfo<T> type, CancellationToken ct)
        where T : class
    {
        var lengthBuffer = new byte[4];
        try
        {
            await stream.ReadExactlyAsync(lengthBuffer, ct);
        }
        catch (EndOfStreamException)
        {
            throw new HandshakeException(HandshakeException.Malformed);
        }

        int length = BinaryPrimitives.ReadInt32LittleEndian(lengthBuffer);
        if (length is < 2 or > MaxHandshakeMessage)
            throw new HandshakeException(HandshakeException.Malformed);

        var json = new byte[length];
        await stream.ReadExactlyAsync(json, ct);

        try
        {
            return (json, JsonSerializer.Deserialize(json, type) ?? throw new HandshakeException(HandshakeException.Malformed));
        }
        catch (JsonException)
        {
            throw new HandshakeException(HandshakeException.Malformed);
        }
    }
}
