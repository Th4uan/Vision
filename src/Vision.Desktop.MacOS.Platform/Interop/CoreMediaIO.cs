using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Vision.Desktop.MacOS.Platform.Interop;

/// <summary>CoreMediaIO hardware API (CMIOHardwareObject.h / CMIOHardwareDevice.h / CMIOHardwareStream.h).</summary>
internal static unsafe partial class CoreMediaIO
{
    public const string Path = "/System/Library/Frameworks/CoreMediaIO.framework/CoreMediaIO";

    public const uint SystemObject = 1;
    public const uint ElementMain = 0;

    public static readonly uint ScopeGlobal = FourCC("glob");

    public static readonly uint HardwarePropertyDevices = FourCC("dev#");
    public static readonly uint ObjectPropertyName = FourCC("lnam");
    public static readonly uint DevicePropertyDeviceUID = FourCC("uid ");
    public static readonly uint DevicePropertyStreams = FourCC("stm#");
    public static readonly uint StreamPropertyDirection = FourCC("sdir");

    /// <summary><c>kCMIOStreamPropertyDirection</c> value of a stream that receives data from the client (a sink).</summary>
    public const uint StreamDirectionOutput = 0;

    [LibraryImport(Path)]
    public static partial int CMIOObjectGetPropertyDataSize(
        uint objectId, in PropertyAddress address, uint qualifierDataSize, void* qualifierData, out uint dataSize);

    [LibraryImport(Path)]
    public static partial int CMIOObjectGetPropertyData(
        uint objectId, in PropertyAddress address, uint qualifierDataSize, void* qualifierData,
        uint dataSize, out uint dataUsed, void* data);

    [LibraryImport(Path)]
    public static partial int CMIOStreamCopyBufferQueue(
        uint streamId, delegate* unmanaged[Cdecl]<uint, void*, void*, void> queueAlteredProc, void* queueAlteredRefCon, out nint queue);

    [LibraryImport(Path)]
    public static partial int CMIODeviceStartStream(uint deviceId, uint streamId);

    [LibraryImport(Path)]
    public static partial int CMIODeviceStopStream(uint deviceId, uint streamId);

    public static uint[] GetUInt32Array(uint objectId, uint selector)
    {
        var address = new PropertyAddress(selector);
        int status = CMIOObjectGetPropertyDataSize(objectId, address, 0, null, out uint size);
        if (status != 0 || size == 0) return [];

        var values = new uint[size / sizeof(uint)];
        fixed (uint* data = values)
        {
            status = CMIOObjectGetPropertyData(objectId, address, 0, null, size, out uint used, data);
            if (status != 0) return [];
            return used == size ? values : values[..(int)(used / sizeof(uint))];
        }
    }

    public static bool TryGetUInt32(uint objectId, uint selector, out uint value)
    {
        uint result = 0;
        int status = CMIOObjectGetPropertyData(objectId, new PropertyAddress(selector), 0, null, sizeof(uint), out _, &result);
        value = result;
        return status == 0;
    }

    /// <summary>Reads a <c>CFStringRef</c> property; returns <c>null</c> when the object does not provide it.</summary>
    public static string? GetString(uint objectId, uint selector)
    {
        nint cfString = 0;
        int status = CMIOObjectGetPropertyData(objectId, new PropertyAddress(selector), 0, null, (uint)sizeof(nint), out _, &cfString);
        if (status != 0 || cfString == 0) return null;

        try
        {
            return CoreFoundation.ToManagedString(cfString);
        }
        finally
        {
            CoreFoundation.CFRelease(cfString);
        }
    }

    /// <summary>No-op callback for <see cref="CMIOStreamCopyBufferQueue"/>; the sink polls the queue instead.</summary>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    public static void IgnoreQueueAltered(uint streamId, void* token, void* refCon)
    {
    }

    public static uint FourCC(string code) =>
        (uint)code[0] << 24 | (uint)code[1] << 16 | (uint)code[2] << 8 | code[3];

    [StructLayout(LayoutKind.Sequential)]
    public readonly struct PropertyAddress(uint selector)
    {
        public readonly uint Selector = selector;
        public readonly uint Scope = ScopeGlobal;
        public readonly uint Element = ElementMain;
    }
}
