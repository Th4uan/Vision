using Vision.Protocol.Session;

namespace Vision.Desktop.Core.Networking;

public sealed class LocalOnlyAuthenticator : IServerAuthenticator
{
    public AuthLookup Lookup(ClientHello hello, bool isLoopback) =>
        hello.Mode == HandshakeMode.Usb && isLoopback
            ? AuthLookup.Accept(PairingSecrets.ForUsb())
            : AuthLookup.Reject(HandshakeException.NotLocal);

    public void Completed(ClientHello hello, bool success)
    {
    }
}
