namespace Vision.Protocol.Session;

public enum MessageType : byte
{
    PairingKey = 1,
    Frame = 2,
    PhoneStatus = 3,
    RemoteState = 4,
    RemoteCommand = 5,
}
