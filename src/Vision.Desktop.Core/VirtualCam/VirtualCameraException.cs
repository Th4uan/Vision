namespace Vision.Desktop.Core.VirtualCam;

public enum VirtualCameraError
{
    MissingDevice,
    UnsupportedDevice,
    OpenFailed,
    SetupFailed,
    WriteFailed,
}

public sealed class VirtualCameraException : Exception
{
    public VirtualCameraException(VirtualCameraError error, string message)
        : base(message)
    {
        Error = error;
    }

    public VirtualCameraError Error { get; }
}
