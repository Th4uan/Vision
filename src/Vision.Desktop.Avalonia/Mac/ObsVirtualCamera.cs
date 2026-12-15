using Vision.Desktop.Core.Video;
using Vision.Desktop.Core.VirtualCam;

namespace Vision.Desktop.Avalonia.Mac;

/// <summary>Feeds the camera extension that ships with OBS Studio ("OBS Virtual Camera").</summary>
public sealed class ObsVirtualCamera : IVirtualCamera
{
    private readonly Lock _lock = new();
    private nint _handle;

    /// <exception cref="VirtualCameraException">OBS's camera is not installed, or could not be started.</exception>
    public ObsVirtualCamera()
    {
        _handle = NativeMethods.vm_vcam_open(OutputFormat.Width, OutputFormat.Height, OutputFormat.FrameRate, out int result);
        if (_handle == 0)
        {
            throw result == NativeMethods.NotFound
                ? new VirtualCameraException(VirtualCameraError.MissingDevice, "OBS Virtual Camera was not found.")
                : new VirtualCameraException(VirtualCameraError.SetupFailed, "OBS Virtual Camera could not be started.");
        }
    }

    // The OBS extension does not tell its feeder whether an app is watching.
    public bool IsInUse => false;

    public void Send(byte[] frame)
    {
        // The native side reads a whole frame from the pointer, so a wrong size must never reach it.
        if (frame.Length != OutputFormat.BufferSize)
            throw new ArgumentException($"Expected {OutputFormat.BufferSize} bytes, got {frame.Length}.", nameof(frame));

        lock (_lock)
        {
            if (_handle != 0)
                NativeMethods.vm_vcam_send(_handle, frame);
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_handle == 0) return;
            NativeMethods.vm_vcam_close(_handle);
            _handle = 0;
        }
    }
}
