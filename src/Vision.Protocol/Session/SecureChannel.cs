using System.Buffers.Binary;
using System.Security.Cryptography;

namespace Vision.Protocol.Session;

public sealed class SecureChannel : IDisposable
{
    public const int MaxMessage = 16 * 1024 * 1024;
    private const int TagSize = 16;
    private const int NonceSize = 12;

    private readonly Stream _stream;
    private readonly AesGcm _send;
    private readonly AesGcm _receive;
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private readonly byte[] _lengthBuffer = new byte[4];
    private ulong _sendCounter;
    private ulong _receiveCounter;

    internal SecureChannel(Stream stream, byte[] sendKey, byte[] receiveKey)
    {
        _stream = stream;
        _send = new AesGcm(sendKey, TagSize);
        _receive = new AesGcm(receiveKey, TagSize);
    }

    public async Task SendAsync(MessageType type, ReadOnlyMemory<byte> payload, CancellationToken ct = default)
    {
        int plainLength = payload.Length + 1;
        if (plainLength > MaxMessage)
            throw new ArgumentException("Message too large.", nameof(payload));

        var plain = new byte[plainLength];
        plain[0] = (byte)type;
        payload.Span.CopyTo(plain.AsSpan(1));
        var packet = new byte[4 + plainLength + TagSize];

        await _sendLock.WaitAsync(ct);
        try
        {
            var nonce = new byte[NonceSize];
            WriteNonce(nonce, _sendCounter++);
            _send.Encrypt(nonce, plain, packet.AsSpan(4, plainLength), packet.AsSpan(4 + plainLength, TagSize));
            BinaryPrimitives.WriteInt32LittleEndian(packet, plainLength);
            await _stream.WriteAsync(packet, ct);
            await _stream.FlushAsync(ct);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    public async Task<(MessageType Type, ReadOnlyMemory<byte> Payload)?> ReceiveAsync(CancellationToken ct = default)
    {
        try
        {
            await _stream.ReadExactlyAsync(_lengthBuffer, ct);
        }
        catch (EndOfStreamException)
        {
            return null;
        }

        int length = BinaryPrimitives.ReadInt32LittleEndian(_lengthBuffer);
        if (length is < 1 or > MaxMessage)
            throw new InvalidDataException("Invalid message length.");

        var cipher = new byte[length + TagSize];
        await _stream.ReadExactlyAsync(cipher, ct);

        var plain = new byte[length];
        var nonce = new byte[NonceSize];
        WriteNonce(nonce, _receiveCounter++);
        try
        {
            _receive.Decrypt(nonce, cipher.AsSpan(0, length), cipher.AsSpan(length, TagSize), plain);
        }
        catch (AuthenticationTagMismatchException ex)
        {
            throw new InvalidDataException("Message failed authentication.", ex);
        }

        return ((MessageType)plain[0], plain.AsMemory(1));
    }

    private static void WriteNonce(Span<byte> nonce, ulong counter)
    {
        nonce.Clear();
        BinaryPrimitives.WriteUInt64LittleEndian(nonce[4..], counter);
    }

    public void Dispose()
    {
        _send.Dispose();
        _receive.Dispose();
        _sendLock.Dispose();
    }
}
