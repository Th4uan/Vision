using System.Runtime.InteropServices;

namespace Vision.Desktop.MacOS.Platform.Interop;

/// <summary>
/// Minimal Objective-C runtime bridge. <c>objc_msgSend</c> is called through function pointers
/// cast to the exact native signature of each message; on arm64 a mismatched cast is undefined behaviour.
/// </summary>
internal static unsafe partial class ObjectiveC
{
    private const string LibObjC = "/usr/lib/libobjc.A.dylib";
    private const string LibSystem = "/usr/lib/libSystem.B.dylib";

    private static readonly nint MsgSendAddress = NativeLibrary.GetExport(NativeLibrary.Load(LibObjC), "objc_msgSend");

    [LibraryImport(LibObjC, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint objc_getClass(string name);

    [LibraryImport(LibObjC, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint sel_registerName(string name);

    [LibraryImport(LibObjC)]
    private static partial nint objc_autoreleasePoolPush();

    [LibraryImport(LibObjC)]
    private static partial void objc_autoreleasePoolPop(nint pool);

    /// <summary>Returns the class, throwing when it isn't loaded (load its framework first).</summary>
    public static nint GetClass(string name)
    {
        nint cls = objc_getClass(name);
        return cls != 0 ? cls : throw new EntryPointNotFoundException($"Objective-C class {name} not found.");
    }

    public static nint Selector(string name) => sel_registerName(name);

    /// <summary>Reads an exported Objective-C object constant such as <c>AVMediaTypeVideo</c>.</summary>
    public static nint GetObjectConstant(nint library, string symbol) => *(nint*)NativeLibrary.GetExport(library, symbol);

    /// <summary>Address of a data symbol exported by libSystem, e.g. <c>_NSConcreteGlobalBlock</c>.</summary>
    public static nint GetSystemSymbol(string symbol) => NativeLibrary.GetExport(NativeLibrary.Load(LibSystem), symbol);

    // - (id)selector
    public static nint SendObject(nint receiver, nint selector) =>
        ((delegate* unmanaged<nint, nint, nint>)MsgSendAddress)(receiver, selector);

    // - (id)selector:(id)arg
    public static nint SendObject(nint receiver, nint selector, nint arg) =>
        ((delegate* unmanaged<nint, nint, nint, nint>)MsgSendAddress)(receiver, selector, arg);

    // - (id)selector:(NSUInteger)arg
    public static nint SendObject(nint receiver, nint selector, nuint arg) =>
        ((delegate* unmanaged<nint, nint, nuint, nint>)MsgSendAddress)(receiver, selector, arg);

    // - (NSUInteger)selector
    public static nuint SendUInt(nint receiver, nint selector) =>
        ((delegate* unmanaged<nint, nint, nuint>)MsgSendAddress)(receiver, selector);

    // - (NSInteger)selector:(id)arg
    public static nint SendInt(nint receiver, nint selector, nint arg) =>
        ((delegate* unmanaged<nint, nint, nint, nint>)MsgSendAddress)(receiver, selector, arg);

    // - (const char *)selector
    public static byte* SendCString(nint receiver, nint selector) =>
        ((delegate* unmanaged<nint, nint, byte*>)MsgSendAddress)(receiver, selector);

    // - (void)selector:(id)arg1 with:(id)arg2
    public static void SendVoid(nint receiver, nint selector, nint arg1, nint arg2) =>
        ((delegate* unmanaged<nint, nint, nint, nint, void>)MsgSendAddress)(receiver, selector, arg1, arg2);

    /// <summary>
    /// Creates a block with no captured state (a "global" block, which <c>Block_copy</c> never copies or frees)
    /// around <paramref name="invoke"/>, whose first parameter is the block itself. The memory is never released,
    /// so create each block once and keep it for the lifetime of the process.
    /// </summary>
    public static nint CreateGlobalBlock(void* invoke)
    {
        const int BlockIsGlobal = 1 << 28;

        var block = (BlockLiteral*)NativeMemory.Alloc((nuint)(sizeof(BlockLiteral) + sizeof(BlockDescriptor)));
        var descriptor = (BlockDescriptor*)(block + 1);
        *descriptor = new BlockDescriptor { Reserved = 0, Size = (nuint)sizeof(BlockLiteral) };
        *block = new BlockLiteral
        {
            Isa = GetSystemSymbol("_NSConcreteGlobalBlock"),
            Flags = BlockIsGlobal,
            Reserved = 0,
            Invoke = invoke,
            Descriptor = descriptor,
        };
        return (nint)block;
    }

    /// <summary>Converts an <c>NSString</c> to a managed string (null for nil).</summary>
    public static string? ToManagedString(nint nsString) =>
        nsString == 0 ? null : Marshal.PtrToStringUTF8((nint)SendCString(nsString, Selectors.Utf8String));

    /// <summary>Drains autoreleased objects created inside the scope; required on threads without a run loop.</summary>
    public readonly struct AutoreleasePool() : IDisposable
    {
        private readonly nint _pool = objc_autoreleasePoolPush();

        public void Dispose() => objc_autoreleasePoolPop(_pool);
    }

    private static class Selectors
    {
        public static readonly nint Utf8String = Selector("UTF8String");
    }

    // Clang block ABI: https://clang.llvm.org/docs/Block-ABI-Apple.html
    private struct BlockLiteral
    {
        public nint Isa;
        public int Flags;
        public int Reserved;
        public void* Invoke;
        public BlockDescriptor* Descriptor;
    }

    private struct BlockDescriptor
    {
        public nuint Reserved;
        public nuint Size;
    }
}
