using Vision.Desktop.MacOS.Platform.VirtualCam;

namespace Vision.Desktop.MacOS.Platform.Tests.VirtualCam;

public sealed class Bgr24ToBgraTests
{
    [MacTheory]
    [InlineData(1, 1)]
    [InlineData(3, 2)]
    [InlineData(4, 1)]
    [InlineData(5, 3)]
    [InlineData(6, 1)]
    [InlineData(17, 5)]
    [InlineData(1280, 4)]
    public void Convert_CopiesChannelsAndSetsOpaqueAlpha(int width, int height)
    {
        byte[] bgr = RandomBytes(width * height * 3, seed: width * 31 + height);
        byte[] bgra = new byte[width * height * 4];

        Bgr24ToBgra.Convert(bgr, bgra, width, height, width * 4);

        Assert.Equal(Reference(bgr, width, height, width * 4), bgra);
    }

    [MacFact]
    public void Convert_HonoursPaddedTargetStrideAndLeavesPaddingUntouched()
    {
        const int width = 9, height = 3, stride = 64;
        byte[] bgr = RandomBytes(width * height * 3, seed: 7);
        byte[] bgra = Enumerable.Repeat((byte)0xAB, stride * height).ToArray();

        Bgr24ToBgra.Convert(bgr, bgra, width, height, stride);

        byte[] expected = Reference(bgr, width, height, stride, fill: 0xAB);
        Assert.Equal(expected, bgra);
    }

    [MacFact]
    public void Convert_AcceptsTargetWithoutPaddingAfterLastRow()
    {
        const int width = 8, height = 2, stride = 48;
        byte[] bgr = RandomBytes(width * height * 3, seed: 3);
        byte[] bgra = new byte[stride + width * 4];

        Bgr24ToBgra.Convert(bgr, bgra, width, height, stride);

        Assert.Equal(bgr[^3..], bgra[^4..^1]);
        Assert.Equal(0xFF, bgra[^1]);
    }

    [MacFact]
    public void Convert_RejectsShortSource()
    {
        Assert.Throws<ArgumentException>(() => Bgr24ToBgra.Convert(new byte[11], new byte[16], 2, 2, 8));
    }

    [MacFact]
    public void Convert_RejectsShortTarget()
    {
        Assert.Throws<ArgumentException>(() => Bgr24ToBgra.Convert(new byte[12], new byte[15], 2, 2, 8));
    }

    [MacFact]
    public void Convert_RejectsStrideNarrowerThanRow()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Bgr24ToBgra.Convert(new byte[12], new byte[16], 2, 2, 7));
    }

    [MacTheory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    public void Convert_RejectsEmptyDimensions(int width, int height)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Bgr24ToBgra.Convert(new byte[12], new byte[16], width, height, 8));
    }

    private static byte[] Reference(byte[] bgr, int width, int height, int stride, byte fill = 0)
    {
        byte[] result = Enumerable.Repeat(fill, stride * height).ToArray();
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int s = (y * width + x) * 3;
                int t = y * stride + x * 4;
                result[t] = bgr[s];
                result[t + 1] = bgr[s + 1];
                result[t + 2] = bgr[s + 2];
                result[t + 3] = 0xFF;
            }
        }
        return result;
    }

    private static byte[] RandomBytes(int length, int seed)
    {
        byte[] bytes = new byte[length];
        new Random(seed).NextBytes(bytes);
        return bytes;
    }
}
