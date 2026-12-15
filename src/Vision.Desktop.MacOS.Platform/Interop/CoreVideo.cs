using System.Runtime.InteropServices;

namespace Vision.Desktop.MacOS.Platform.Interop;

internal static partial class CoreVideo
{
    public const string Path = "/System/Library/Frameworks/CoreVideo.framework/CoreVideo";

    /// <summary><c>kCVPixelFormatType_32BGRA</c> ('BGRA').</summary>
    public const int PixelFormat32Bgra = 0x42475241;

    private static readonly nint Library = NativeLibrary.Load(Path);

    public static nint PixelBufferPixelFormatTypeKey { get; } = CoreFoundation.ReadExportedConstant(Library, "kCVPixelBufferPixelFormatTypeKey");

    public static nint PixelBufferWidthKey { get; } = CoreFoundation.ReadExportedConstant(Library, "kCVPixelBufferWidthKey");

    public static nint PixelBufferHeightKey { get; } = CoreFoundation.ReadExportedConstant(Library, "kCVPixelBufferHeightKey");

    public static nint PixelBufferIOSurfacePropertiesKey { get; } = CoreFoundation.ReadExportedConstant(Library, "kCVPixelBufferIOSurfacePropertiesKey");

    [LibraryImport(Path)]
    public static partial int CVPixelBufferPoolCreate(nint allocator, nint poolAttributes, nint pixelBufferAttributes, out nint pool);

    [LibraryImport(Path)]
    public static partial int CVPixelBufferPoolCreatePixelBuffer(nint allocator, nint pool, out nint pixelBuffer);

    [LibraryImport(Path)]
    public static partial int CVPixelBufferLockBaseAddress(nint pixelBuffer, ulong lockFlags);

    [LibraryImport(Path)]
    public static partial int CVPixelBufferUnlockBaseAddress(nint pixelBuffer, ulong unlockFlags);

    [LibraryImport(Path)]
    public static partial nint CVPixelBufferGetBaseAddress(nint pixelBuffer);

    [LibraryImport(Path)]
    public static partial nint CVPixelBufferGetBytesPerRow(nint pixelBuffer);
}
