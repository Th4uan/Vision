namespace Vision.Protocol.Session;

public sealed record ClientHello(int Version, HandshakeMode Mode, string PhoneId, string PhoneName, string PublicKey);

public sealed record ServerHello(string? PcId, string? PcName, string? PublicKey, string? Error);

public sealed record AuthMessage(string? Mac, string? Error);

public sealed record PhoneStatus(int Battery, bool Charging, double? Temperature);

public sealed record RemoteEffect(string Id, string Name);

public sealed record RemoteState(RemoteEffect[] Effects, string? Selected, bool Random, bool Ready, bool Busy, bool Hidden);

public sealed record RemoteCommand(string Action, string? Effect);

public static class RemoteActions
{
    public const string Teleport = "teleport";
    public const string Select = "select";
    public const string Random = "random";
    public const string Fixed = "fixed";
}
