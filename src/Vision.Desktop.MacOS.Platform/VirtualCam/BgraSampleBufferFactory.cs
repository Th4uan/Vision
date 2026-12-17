using Vision.Desktop.Core.VirtualCam;
using Vision.Desktop.MacOS.Platform.Interop;

namespace Vision.Desktop.MacOS.Platform.VirtualCam;

/// <summary>
/// Turns BGR24 frames into IOSurface-backed BGRA <c>CMSampleBuffer</c>s, recycling pixel buffers through a
/// <c>CVPixelBufferPool</c>. Not thread-safe; the owner serializes calls.
/// </summary>
internal sealed class BgraSampleBufferFactory : IDisposable
{
    private readonly int _width;
    private readonly int _height;
    private nint _pool;
    private nint _formatDescription;

    public BgraSampleBufferFactory(int width, int height)
    {
        _width = width;
        _height = height;
        _pool = CreatePool(width, height);
    }

    /// <summary>Returns a +1 <c>CMSampleBufferRef</c> the caller must release or hand over.</summary>
    public unsafe nint Create(ReadOnlySpan<byte> bgr, CoreMedia.CMTime presentationTime)
    {
        ObjectDisposedException.ThrowIf(_pool == 0, this);

        int status = CoreVideo.CVPixelBufferPoolCreatePixelBuffer(0, _pool, out nint pixelBuffer);
        if (status != 0)
            throw WriteFailed($"couldn't allocate a pixel buffer (CVReturn {status})");

        try
        {
            Fill(pixelBuffer, bgr);

            if (_formatDescription == 0)
            {
                status = CoreMedia.CMVideoFormatDescriptionCreateForImageBuffer(0, pixelBuffer, out _formatDescription);
                if (status != 0)
                    throw WriteFailed($"couldn't create a video format description (OSStatus {status})");
            }

            var timing = new CoreMedia.CMSampleTimingInfo(CoreMedia.CMTime.Invalid, presentationTime, CoreMedia.CMTime.Invalid);
            status = CoreMedia.CMSampleBufferCreateForImageBuffer(0, pixelBuffer, 1, 0, 0, _formatDescription, timing, out nint sampleBuffer);
            if (status != 0)
                throw WriteFailed($"couldn't create a sample buffer (OSStatus {status})");

            return sampleBuffer;
        }
        finally
        {
            CoreFoundation.CFRelease(pixelBuffer);
        }
    }

    private unsafe void Fill(nint pixelBuffer, ReadOnlySpan<byte> bgr)
    {
        int status = CoreVideo.CVPixelBufferLockBaseAddress(pixelBuffer, 0);
        if (status != 0)
            throw WriteFailed($"couldn't lock the pixel buffer (CVReturn {status})");

        try
        {
            int stride = checked((int)CoreVideo.CVPixelBufferGetBytesPerRow(pixelBuffer));
            var target = new Span<byte>((void*)CoreVideo.CVPixelBufferGetBaseAddress(pixelBuffer), checked(stride * _height));
            Bgr24ToBgra.Convert(bgr, target, _width, _height, stride);
        }
        finally
        {
            CoreVideo.CVPixelBufferUnlockBaseAddress(pixelBuffer, 0);
        }
    }

    private static nint CreatePool(int width, int height)
    {
        nint attributes = CoreFoundation.CreateMutableDictionary();
        try
        {
            CoreFoundation.SetAndRelease(attributes, CoreVideo.PixelBufferPixelFormatTypeKey, CoreFoundation.CreateNumber(CoreVideo.PixelFormat32Bgra));
            CoreFoundation.SetAndRelease(attributes, CoreVideo.PixelBufferWidthKey, CoreFoundation.CreateNumber(width));
            CoreFoundation.SetAndRelease(attributes, CoreVideo.PixelBufferHeightKey, CoreFoundation.CreateNumber(height));
            CoreFoundation.SetAndRelease(attributes, CoreVideo.PixelBufferIOSurfacePropertiesKey, CoreFoundation.CreateMutableDictionary());

            int status = CoreVideo.CVPixelBufferPoolCreate(0, 0, attributes, out nint pool);
            if (status != 0)
            {
                throw new VirtualCameraException(
                    VirtualCameraError.SetupFailed,
                    $"Couldn't create a {width}x{height} BGRA pixel buffer pool (CVReturn {status}).");
            }

            return pool;
        }
        finally
        {
            CoreFoundation.CFRelease(attributes);
        }
    }

    private static VirtualCameraException WriteFailed(string detail) =>
        new(VirtualCameraError.WriteFailed, $"Virtual camera frame dropped: {detail}.");

    public void Dispose()
    {
        CoreFoundation.ReleaseIfNotNull(_formatDescription);
        CoreFoundation.ReleaseIfNotNull(_pool);
        _formatDescription = 0;
        _pool = 0;
    }
}
