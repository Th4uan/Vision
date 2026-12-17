namespace Vision.Desktop.Core.VirtualCam;

public interface IFrameSender : IDisposable
{
    void Send(byte[] frame, byte[]? alpha);
}
