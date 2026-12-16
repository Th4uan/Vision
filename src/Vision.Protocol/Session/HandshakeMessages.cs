namespace Vision.Protocol.Session;

public sealed record ClientHello(int Version, HandshakeMode Mode, string PhoneId, string PhoneName, string PublicKey);

public sealed record ServerHello(string? PcId, string? PcName, string? PublicKey, string? Error);

public sealed record AuthMessage(string? Mac, string? Error);

public sealed record PhoneStatus(int Battery, bool Charging, double? Temperature);
