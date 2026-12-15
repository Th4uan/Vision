using System.Runtime.InteropServices;

namespace Vision.Desktop.MacOS.Platform.Interop;

/// <summary>
/// Minimal CoreFoundation surface plus helpers for the Create/Copy ownership rule:
/// every reference returned by a *Create* or *Copy* function must be passed to <see cref="CFRelease"/>.
/// </summary>
internal static unsafe partial class CoreFoundation
{
    public const string Path = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";

    private const int NumberSInt32Type = 3;

    private static readonly nint Library = NativeLibrary.Load(Path);

    public static nint TypeDictionaryKeyCallBacks { get; } = NativeLibrary.GetExport(Library, "kCFTypeDictionaryKeyCallBacks");

    public static nint TypeDictionaryValueCallBacks { get; } = NativeLibrary.GetExport(Library, "kCFTypeDictionaryValueCallBacks");

    [LibraryImport(Path)]
    public static partial void CFRelease(nint cf);

    [LibraryImport(Path)]
    public static partial nint CFStringGetLength(nint theString);

    [LibraryImport(Path)]
    public static partial void CFStringGetCharacters(nint theString, CFRange range, char* buffer);

    [LibraryImport(Path)]
    public static partial nint CFDictionaryCreateMutable(nint allocator, nint capacity, nint keyCallBacks, nint valueCallBacks);

    [LibraryImport(Path)]
    public static partial void CFDictionarySetValue(nint theDict, nint key, nint value);

    [LibraryImport(Path)]
    public static partial nint CFNumberCreate(nint allocator, nint theType, void* valuePtr);

    /// <summary>Reads the value of an exported <c>CFStringRef</c> constant such as <c>kCVPixelBufferWidthKey</c>.</summary>
    public static nint ReadExportedConstant(nint library, string name) =>
        *(nint*)NativeLibrary.GetExport(library, name);

    public static string ToManagedString(nint cfString)
    {
        if (cfString == 0) return string.Empty;

        int length = checked((int)CFStringGetLength(cfString));
        if (length == 0) return string.Empty;

        return string.Create(length, cfString, static (span, source) =>
        {
            fixed (char* buffer = span)
                CFStringGetCharacters(source, new CFRange(0, span.Length), buffer);
        });
    }

    public static nint CreateMutableDictionary() =>
        CFDictionaryCreateMutable(0, 0, TypeDictionaryKeyCallBacks, TypeDictionaryValueCallBacks);

    /// <summary>Sets <paramref name="key"/> to <paramref name="value"/> and releases the caller's reference to the value.</summary>
    public static void SetAndRelease(nint dictionary, nint key, nint value)
    {
        try
        {
            CFDictionarySetValue(dictionary, key, value);
        }
        finally
        {
            CFRelease(value);
        }
    }

    public static nint CreateNumber(int value) => CFNumberCreate(0, NumberSInt32Type, &value);

    public static void ReleaseIfNotNull(nint cf)
    {
        if (cf != 0) CFRelease(cf);
    }

    [StructLayout(LayoutKind.Sequential)]
    public readonly struct CFRange(nint location, nint length)
    {
        public readonly nint Location = location;
        public readonly nint Length = length;
    }
}
