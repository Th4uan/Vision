using Vision.Desktop.Core.Segmentation;

namespace Vision.Desktop.Core.Tests;

public class BackgroundMatterTests
{
    private static byte[] Frame() => new byte[BackgroundMatter.Width * BackgroundMatter.Height * 3];

    [Fact]
    public void DynamicShapeModel_RunsTwice_CarryingState()
    {
        using var matter = new BackgroundMatter(AppPaths.MattingModel, useGpu: false);

        var first = matter.Process(Frame());
        var second = matter.Process(Frame());

        Assert.Equal(BackgroundMatter.Width * BackgroundMatter.Height, first.Length);
        Assert.Equal(first.Length, second.Length);
        Assert.Equal("CPU", matter.Provider);
    }

    // The CoreML copy has fixed shapes and no downsample_ratio input: the matter must size its
    // recurrent state from the model and leave the ratio out.
    [Fact]
    public void FixedShapeModel_RunsTwice_CarryingState()
    {
        using var matter = new BackgroundMatter(AppPaths.CoreMlMattingModel, useGpu: false);

        var first = matter.Process(Frame());
        var second = matter.Process(Frame());

        Assert.Equal(BackgroundMatter.Width * BackgroundMatter.Height, first.Length);
        Assert.Equal(first.Length, second.Length);
    }

    // Both models describe the same network, so a blank frame must give the same picture.
    [Fact]
    public void FixedShapeModel_MatchesDynamicModel()
    {
        using var dynamic = new BackgroundMatter(AppPaths.MattingModel, useGpu: false);
        using var fixedSize = new BackgroundMatter(AppPaths.CoreMlMattingModel, useGpu: false);
        var frame = Frame();
        Array.Fill(frame, (byte)128);

        var a = dynamic.Process(frame);
        var b = fixedSize.Process(frame);

        int different = 0;
        for (int i = 0; i < a.Length; i++)
        {
            if (Math.Abs(a[i] - b[i]) > 2)
                different++;
        }

        Assert.True(different < a.Length / 100, $"{different} of {a.Length} pixels differ by more than 2.");
    }
}
