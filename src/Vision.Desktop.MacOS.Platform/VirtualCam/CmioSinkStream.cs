using Vision.Desktop.Core.VirtualCam;
using Vision.Desktop.MacOS.Platform.Interop;

namespace Vision.Desktop.MacOS.Platform.VirtualCam;

/// <summary>
/// A started CoreMediaIO sink stream: the client side of a camera extension's
/// <c>CMIOExtensionStream</c> with direction <c>.sink</c>. Not thread-safe; the owner serializes calls.
/// </summary>
internal sealed class CmioSinkStream : IDisposable
{
    private readonly CmioSinkEndpoint _endpoint;
    private readonly string _name;
    private nint _queue;

    public unsafe CmioSinkStream(CmioSinkEndpoint endpoint, string name)
    {
        _endpoint = endpoint;
        _name = name;

        int status = CoreMediaIO.CMIOStreamCopyBufferQueue(endpoint.StreamId, &CoreMediaIO.IgnoreQueueAltered, null, out _queue);
        if (status != 0 || _queue == 0)
        {
            throw new VirtualCameraException(
                VirtualCameraError.OpenFailed,
                $"{name}: couldn't get the sink buffer queue (OSStatus {status}).");
        }

        status = CoreMediaIO.CMIODeviceStartStream(endpoint.DeviceId, endpoint.StreamId);
        if (status != 0)
        {
            CoreFoundation.CFRelease(_queue);
            _queue = 0;
            throw new VirtualCameraException(
                VirtualCameraError.OpenFailed,
                $"{name}: couldn't start the sink stream (OSStatus {status}).");
        }
    }

    /// <summary>
    /// Hands a +1 <c>CMSampleBufferRef</c> to the extension. On success the queue owns the reference (the
    /// extension releases it after consuming); returns <c>false</c> when the queue is full and the caller keeps it.
    /// </summary>
    public bool TryEnqueue(nint sampleBuffer)
    {
        ObjectDisposedException.ThrowIf(_queue == 0, this);

        if (CoreMedia.CMSimpleQueueGetCount(_queue) >= CoreMedia.CMSimpleQueueGetCapacity(_queue))
            return false;

        int status = CoreMedia.CMSimpleQueueEnqueue(_queue, sampleBuffer);
        if (status != 0)
        {
            throw new VirtualCameraException(
                VirtualCameraError.WriteFailed,
                $"{_name}: couldn't enqueue a frame (OSStatus {status}).");
        }

        return true;
    }

    public void Dispose()
    {
        if (_queue == 0) return;

        CoreMediaIO.CMIODeviceStopStream(_endpoint.DeviceId, _endpoint.StreamId);
        CoreFoundation.CFRelease(_queue);
        _queue = 0;
    }
}
