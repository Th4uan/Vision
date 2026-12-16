using System.Text;
using System.Text.Json;

namespace Vision.Protocol;

public sealed record DiscoveryReply(string Id, string Name, int Port, bool PairingOpen)
{
    public byte[] ToBytes() =>
        Encoding.UTF8.GetBytes(Discovery.ResponsePrefix + JsonSerializer.Serialize(this, ProtocolJson.Default.DiscoveryReply));

    public static DiscoveryReply? TryParse(ReadOnlySpan<byte> data)
    {
        string text;
        try
        {
            text = Encoding.UTF8.GetString(data);
        }
        catch (ArgumentException)
        {
            return null;
        }

        if (!text.StartsWith(Discovery.ResponsePrefix, StringComparison.Ordinal)) return null;

        try
        {
            var reply = JsonSerializer.Deserialize(text[Discovery.ResponsePrefix.Length..], ProtocolJson.Default.DiscoveryReply);
            return reply is { Id.Length: > 0, Port: > 0 and < 65536 } ? reply : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
