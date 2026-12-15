using System.Runtime.InteropServices;

namespace Vision.Desktop.MacOS.Platform.Interop;

internal static partial class CoreMedia
{
    public const string Path = "/System/Library/Frameworks/CoreMedia.framework/CoreMedia";

    /// <summary>Returns the host time clock; follows the Get rule (do not release).</summary>
    [LibraryImport(Path)]
    public static partial nint CMClockGetHostTimeClock();

    [LibraryImport(Path)]
    public static partial CMTime CMClockGetTime(nint clock);

    [LibraryImport(Path)]
    public static partial int CMSimpleQueueEnqueue(nint queue, nint element);

    [LibraryImport(Path)]
    public static partial int CMSimpleQueueGetCount(nint queue);

    [LibraryImport(Path)]
    public static partial int CMSimpleQueueGetCapacity(nint queue);

    [LibraryImport(Path)]
    public static partial int CMVideoFormatDescriptionCreateForImageBuffer(nint allocator, nint imageBuffer, out nint formatDescription);

    [LibraryImport(Path)]
    public static partial int CMSampleBufferCreateForImageBuffer(
        nint allocator,
        nint imageBuffer,
        byte dataReady,
        nint makeDataReadyCallback,
        nint makeDataReadyRefcon,
        nint formatDescription,
        in CMSampleTimingInfo sampleTiming,
        out nint sampleBuffer);

    [StructLayout(LayoutKind.Sequential)]
    public readonly record struct CMTime(long Value, int Timescale, uint Flags, long Epoch)
    {
        private const uint FlagsValid = 1;

        public static CMTime Invalid => default;

        public static CMTime Make(long value, int timescale) => new(value, timescale, FlagsValid, 0);
    }

    [StructLayout(LayoutKind.Sequential)]
    public readonly record struct CMSampleTimingInfo(CMTime Duration, CMTime PresentationTimeStamp, CMTime DecodeTimeStamp);
}
