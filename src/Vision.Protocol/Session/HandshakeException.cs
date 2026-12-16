namespace Vision.Protocol.Session;

public sealed class HandshakeException(string reason) : Exception(reason)
{
    public const string Version = "version";
    public const string UnknownPhone = "unknown-phone";
    public const string PairingClosed = "pairing-closed";
    public const string NotLocal = "not-local";
    public const string UsbDisabled = "usb-disabled";
    public const string WrongSecret = "auth";
    public const string WrongComputer = "wrong-computer";
    public const string ServerAuth = "server-auth";
    public const string Malformed = "malformed";
    public const string Rejected = "rejected";

    public string Reason { get; } = reason;
}
