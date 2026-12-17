using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace Vision.Desktop.MacOS.Platform.VirtualCam;

/// <summary>Expands packed BGR24 rows into opaque BGRA32 rows (<c>kCVPixelFormatType_32BGRA</c>).</summary>
public static class Bgr24ToBgra
{
    public const int BytesPerPixel = 4;

    private const int PixelsPerVector = 4;
    private const int VectorSourceBytes = 16;

    private static readonly Vector128<byte> ExpandShuffle =
        Vector128.Create((byte)0, 1, 2, 0xFF, 3, 4, 5, 0xFF, 6, 7, 8, 0xFF, 9, 10, 11, 0xFF);

    private static readonly Vector128<byte> OpaqueAlpha = Vector128.Create(0xFF000000u).AsByte();

    public static void Convert(ReadOnlySpan<byte> bgr, Span<byte> bgra, int width, int height, int bgraStride)
    {
        if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
        if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));
        if (bgraStride < width * BytesPerPixel) throw new ArgumentOutOfRangeException(nameof(bgraStride));

        int sourceStride = checked(width * 3);
        int sourceSize = checked(sourceStride * height);
        if (bgr.Length < sourceSize)
            throw new ArgumentException($"BGR24 frame needs at least {sourceSize} bytes.", nameof(bgr));

        int targetSize = checked(bgraStride * (height - 1) + width * BytesPerPixel);
        if (bgra.Length < targetSize)
            throw new ArgumentException($"BGRA frame needs at least {targetSize} bytes.", nameof(bgra));

        ref byte source = ref MemoryMarshal.GetReference(bgr);
        ref byte target = ref MemoryMarshal.GetReference(bgra);

        for (int y = 0; y < height; y++)
        {
            int sourceRow = y * sourceStride;
            int targetRow = y * bgraStride;
            int x = 0;

            if (Vector128.IsHardwareAccelerated)
            {
                // Each step reads 16 source bytes but consumes 12, so stop before reading past the frame.
                for (; x + PixelsPerVector <= width && sourceRow + x * 3 + VectorSourceBytes <= sourceSize; x += PixelsPerVector)
                {
                    var pixels = Vector128.LoadUnsafe(ref source, (nuint)(sourceRow + x * 3));
                    var expanded = Vector128.Shuffle(pixels, ExpandShuffle) | OpaqueAlpha;
                    expanded.StoreUnsafe(ref target, (nuint)(targetRow + x * BytesPerPixel));
                }
            }

            for (; x < width; x++)
            {
                int s = sourceRow + x * 3;
                int t = targetRow + x * BytesPerPixel;
                Unsafe.Add(ref target, t) = Unsafe.Add(ref source, s);
                Unsafe.Add(ref target, t + 1) = Unsafe.Add(ref source, s + 1);
                Unsafe.Add(ref target, t + 2) = Unsafe.Add(ref source, s + 2);
                Unsafe.Add(ref target, t + 3) = 0xFF;
            }
        }
    }
}
