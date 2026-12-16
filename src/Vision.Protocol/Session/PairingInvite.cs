using System.Buffers.Text;

namespace Vision.Protocol.Session;

public sealed record PairingInvite(string PcId, string PcName, int Port, IReadOnlyList<string> Hosts, byte[] Secret)
{
    public const string Prefix = "vision://pair?";

    public string ToUri() =>
        Prefix +
        $"id={Uri.EscapeDataString(PcId)}" +
        $"&n={Uri.EscapeDataString(PcName)}" +
        $"&p={Port}" +
        $"&h={Uri.EscapeDataString(string.Join(',', Hosts))}" +
        $"&s={Base64Url.EncodeToString(Secret)}";

    public static PairingInvite? TryParse(string? text)
    {
        if (text is null || !text.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)) return null;

        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var part in text[Prefix.Length..].Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var pair = part.Split('=', 2);
            if (pair.Length == 2)
                values[pair[0]] = Uri.UnescapeDataString(pair[1]);
        }

        if (!values.TryGetValue("id", out var id) || id.Length == 0) return null;
        if (!values.TryGetValue("p", out var portText) || !int.TryParse(portText, out var port) || port is <= 0 or > 65535) return null;
        if (!values.TryGetValue("s", out var secretText)) return null;

        byte[] secret;
        try
        {
            secret = Base64Url.DecodeFromChars(secretText);
        }
        catch (FormatException)
        {
            return null;
        }
        if (secret.Length != PairingSecrets.KeySize) return null;

        var hosts = values.TryGetValue("h", out var hostText)
            ? hostText.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            : [];

        return new PairingInvite(id, values.GetValueOrDefault("n") ?? id, port, hosts, secret);
    }
}
