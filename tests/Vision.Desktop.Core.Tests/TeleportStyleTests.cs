using OpenCvSharp;

using Vision.Desktop.Core.Effects;
using Vision.Desktop.Core.Effects.Teleport;
using Vision.Desktop.Core.Effects.Teleport.Portal;
using Vision.Desktop.Core.Effects.Teleport.Styles;
using Vision.Desktop.Core.Effects.Teleport.Substitution;
using Vision.Desktop.Core.Video;

namespace Vision.Desktop.Core.Tests;

[Collection("Localization")]
public class TeleportStyleTests
{
    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;

    public static TheoryData<string> StyleIds()
    {
        var data = new TheoryData<string>();
        foreach (var style in TeleportStyleCatalog.CreateAll())
        {
            data.Add(style.Id);
            style.Dispose();
        }
        return data;
    }

    public static TheoryData<string> VanishingStyleIds() =>
        ["windup", "snap", "sand", "glitch", "hologram", "beamout", "clones", "portal", "leaves", "bamf", "rinnegan", "izanagi"];

    [Fact]
    public void Catalog_HasTwentyTwoStylesWithUniqueIdsAndNames()
    {
        var styles = TeleportStyleCatalog.CreateAll();
        try
        {
            Assert.Equal(22, styles.Count);
            Assert.Equal(styles.Count, styles.Select(s => s.Id).Distinct().Count());
            foreach (var style in styles)
            {
                Assert.False(string.IsNullOrWhiteSpace(style.Name));
                Assert.DoesNotContain("Style.", style.Name);
                Assert.True(style.DurationSeconds > 0);
            }
        }
        finally
        {
            foreach (var style in styles)
                style.Dispose();
        }
    }

    [Theory]
    [MemberData(nameof(StyleIds))]
    public void Preview_RendersAFullLoopForEveryStyle(string id)
    {
        using var style = Create(id);
        var frames = TeleportPreviewRenderer.Render(style);

        Assert.Equal(20, frames.Count);
        foreach (var frame in frames)
        {
            using var image = Cv2.ImDecode(frame, ImreadModes.Color);
            Assert.Equal(160, image.Width);
            Assert.Equal(90, image.Height);
        }
    }

    [Theory]
    [MemberData(nameof(VanishingStyleIds))]
    public void Vanishing_HidesThePersonAtTheEnd(string id)
    {
        using var style = Create(id);
        using var person = new Mat(H, W, MatType.CV_8UC3, new Scalar(120, 140, 160));
        using var weights = Figure();
        double before = Cv2.Sum(weights).Val0;

        style.Begin(false);
        foreach (var progress in new[] { 0.1f, 0.3f, 0.5f, 0.7f, 0.9f })
        {
            using var p = person.Clone();
            using var w = weights.Clone();
            style.Transform(p, w, TeleportFrame.Vanishing(progress));
        }

        using var last = person.Clone();
        using var end = weights.Clone();
        style.Transform(last, end, TeleportFrame.Vanishing(1f));

        Assert.True(Cv2.Sum(end).Val0 < before * 0.02, $"{id} leaves {Cv2.Sum(end).Val0 / before:P1} of the person visible");
    }

    [Theory]
    [MemberData(nameof(VanishingStyleIds))]
    public void Appearing_ShowsThePersonAtTheEnd(string id)
    {
        using var style = Create(id);
        using var person = new Mat(H, W, MatType.CV_8UC3, new Scalar(120, 140, 160));
        using var weights = Figure();
        double before = Cv2.Sum(weights).Val0;

        style.Begin(true);
        using var p = person.Clone();
        using var w = weights.Clone();
        style.Transform(p, w, TeleportFrame.Appearing(1f));
        style.Transform(person, weights, TeleportFrame.Appearing(0f));

        Assert.True(Cv2.Sum(weights).Val0 > before * 0.9, $"{id} shows only {Cv2.Sum(weights).Val0 / before:P1} of the person");
    }

    [Fact]
    public void WindUp_KeepsTheVisiblePartUnchanged()
    {
        using var style = new WindUpTeleportStyle();
        using var person = new Mat(H, W, MatType.CV_8UC3, new Scalar(10, 20, 30));
        using var weights = Figure();
        using var original = weights.Clone();

        style.Begin(false);
        style.Transform(person, weights, TeleportFrame.Vanishing(0.5f));

        int top = (int)FigureTop + 10;
        using var visibleNow = new Mat(weights, new Rect(0, top, W, 20));
        using var visibleBefore = new Mat(original, new Rect(0, top, W, 20));
        Assert.Equal(Cv2.Sum(visibleBefore).Val0, Cv2.Sum(visibleNow).Val0, 1);

        using var hiddenNow = new Mat(weights, new Rect(0, 600, W, 20));
        using var hiddenBefore = new Mat(original, new Rect(0, 600, W, 20));
        Assert.True(Cv2.Sum(hiddenBefore).Val0 > 0);
        Assert.Equal(0, Cv2.Sum(hiddenNow).Val0, 1);
    }

    [Fact]
    public void LogSprite_HasMatchingColorAndAlpha()
    {
        using var log = new LogSprite();
        Assert.Equal(log.Color.Size(), log.Alpha.Size());
        Assert.Equal(MatType.CV_8UC3, log.Color.Type());
        Assert.True(Cv2.Sum(log.Alpha).Val0 > log.Alpha.Rows * log.Alpha.Cols * 0.2);
        Assert.True(LogSprite.Base < log.Alpha.Rows);
    }

    [Theory]
    [InlineData("mountains")]
    [InlineData("desert")]
    [InlineData("ocean")]
    [InlineData("city")]
    [InlineData("space")]
    public void PortalScenes_RenderAFullFramePicture(string id)
    {
        using var scene = PortalScenes.Render(id);
        Assert.Equal(new Size(W, H), scene.Size());
        Assert.Equal(MatType.CV_8UC3, scene.Type());
        Cv2.MeanStdDev(scene, out _, out var spread);
        Assert.True(spread.Val0 + spread.Val1 + spread.Val2 > 10, $"{id} looks flat");
    }

    [Fact]
    public void Portal_FallsBackWhenTheCustomImageIsMissing()
    {
        using var style = new PortalTeleportStyle();
        style.CustomImage = Path.Combine(Path.GetTempPath(), "vision-missing-" + Guid.NewGuid().ToString("N") + ".png");
        style.Color = PortalTeleportStyle.Palette.First(c => c.Id == PortalTeleportStyle.CustomId);

        using var person = new Mat(H, W, MatType.CV_8UC3, Scalar.All(50));
        using var weights = Figure();
        using var background = new Mat(H, W, MatType.CV_8UC3, Scalar.All(0));
        style.Begin(false);
        style.Transform(person, weights, TeleportFrame.Vanishing(0.5f));
        style.TransformBackground(background, TeleportFrame.Vanishing(0.5f));

        Assert.True(Cv2.Sum(background).Val0 > 0);
    }

    [Fact]
    public void Fbm_StaysInRangeAndRepeats()
    {
        var first = new Fbm(4, 3, 4, 42);
        var second = new Fbm(4, 3, 4, 42);
        for (int i = 0; i < 200; i++)
        {
            float u = i / 200f, v = (i * 7 % 200) / 200f;
            float value = first.At(u, v);
            Assert.InRange(value, 0f, 1f);
            Assert.Equal(value, second.At(u, v));
        }
    }

    private const float FigureTop = 200;

    private static Mat Figure()
    {
        var mask = new Mat(H, W, MatType.CV_32FC1, Scalar.All(0));
        Cv2.Rectangle(mask, new Rect(520, (int)FigureTop, 240, H - (int)FigureTop - 40), Scalar.All(1), -1);
        Cv2.Circle(mask, new Point(640, (int)FigureTop), 70, Scalar.All(1), -1);
        return mask;
    }

    private static ITeleportStyle Create(string id)
    {
        var styles = TeleportStyleCatalog.CreateAll();
        var match = styles.First(s => s.Id == id);
        foreach (var style in styles.Where(s => !ReferenceEquals(s, match)))
            style.Dispose();
        return match;
    }
}
