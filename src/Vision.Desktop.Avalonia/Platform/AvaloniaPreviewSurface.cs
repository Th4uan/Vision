using System.Runtime.InteropServices;

using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

using Vision.Desktop.Core.Video;
using Vision.Desktop.Core.Platform;

namespace Vision.Desktop.Avalonia.Platform;

public sealed class AvaloniaPreviewSurface(Action updated) : IPreviewSurface
{
    private const int Stride = OutputFormat.Width * 4;

    private readonly WriteableBitmap _bitmap = new(
        new PixelSize(OutputFormat.Width, OutputFormat.Height),
        new Vector(96, 96),
        PixelFormat.Bgra8888,
        AlphaFormat.Opaque);
    private readonly byte[] _bgra = new byte[OutputFormat.Width * OutputFormat.Height * 4];

    public object Image => _bitmap;

    public void Write(byte[] bgrFrame)
    {
        for (int source = 0, target = 0; source < bgrFrame.Length; source += 3, target += 4)
        {
            _bgra[target] = bgrFrame[source];
            _bgra[target + 1] = bgrFrame[source + 1];
            _bgra[target + 2] = bgrFrame[source + 2];
            _bgra[target + 3] = 255;
        }

        using (var framebuffer = _bitmap.Lock())
        {
            if (framebuffer.RowBytes == Stride)
            {
                Marshal.Copy(_bgra, 0, framebuffer.Address, _bgra.Length);
            }
            else
            {
                for (int y = 0; y < OutputFormat.Height; y++)
                    Marshal.Copy(_bgra, y * Stride, framebuffer.Address + y * framebuffer.RowBytes, Stride);
            }
        }

        updated();
    }

    public void Dispose() => _bitmap.Dispose();
}
