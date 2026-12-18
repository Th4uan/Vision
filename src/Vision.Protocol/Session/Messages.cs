using System.Buffers.Binary;
using System.Text.Json;

namespace Vision.Protocol.Session;

public static class Messages
{
    public const int FrameHeaderSize = 8;

    public static byte[] EncodeFrame(uint number, int rotation, ReadOnlySpan<byte> jpeg)
    {
        var payload = new byte[FrameHeaderSize + jpeg.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(payload, number);
        BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(4), rotation);
        jpeg.CopyTo(payload.AsSpan(FrameHeaderSize));
        return payload;
    }

    public static bool TryDecodeFrame(ReadOnlyMemory<byte> payload, out uint number, out int rotation, out ReadOnlyMemory<byte> jpeg)
    {
        number = 0;
        rotation = 0;
        jpeg = default;
        if (payload.Length <= FrameHeaderSize) return false;

        var span = payload.Span;
        number = BinaryPrimitives.ReadUInt32LittleEndian(span);
        rotation = BinaryPrimitives.ReadInt32LittleEndian(span[4..]);
        if (rotation is not (0 or 90 or 180 or 270)) return false;

        jpeg = payload[FrameHeaderSize..];
        return true;
    }

    public static byte[] EncodeStatus(PhoneStatus status) =>
        JsonSerializer.SerializeToUtf8Bytes(status, ProtocolJson.Default.PhoneStatus);

    public static PhoneStatus? DecodeStatus(ReadOnlyMemory<byte> payload)
    {
        try
        {
            return JsonSerializer.Deserialize(payload.Span, ProtocolJson.Default.PhoneStatus);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static byte[] EncodeRemoteState(RemoteState state) =>
        JsonSerializer.SerializeToUtf8Bytes(state, ProtocolJson.Default.RemoteState);

    public static RemoteState? DecodeRemoteState(ReadOnlyMemory<byte> payload)
    {
        try
        {
            return JsonSerializer.Deserialize(payload.Span, ProtocolJson.Default.RemoteState);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static byte[] EncodeRemoteCommand(RemoteCommand command) =>
        JsonSerializer.SerializeToUtf8Bytes(command, ProtocolJson.Default.RemoteCommand);

    public static RemoteCommand? DecodeRemoteCommand(ReadOnlyMemory<byte> payload)
    {
        try
        {
            return JsonSerializer.Deserialize(payload.Span, ProtocolJson.Default.RemoteCommand);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
