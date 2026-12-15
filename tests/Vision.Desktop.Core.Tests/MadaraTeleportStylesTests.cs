using OpenCvSharp;

using Vision.Desktop.Core.Effects;
using Vision.Desktop.Core.Effects.Teleport;
using Vision.Desktop.Core.Effects.Teleport.Styles;
using Vision.Desktop.Core.Localization;
using Vision.Desktop.Core.Video;

namespace Vision.Desktop.Core.Tests;

[Collection(LocalizationCollection.Name)]
public sealed class MadaraTeleportStylesTests : IDisposable
{
    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;
    private const int Steps = 24;

    private readonly Mat _camera = new(H, W, MatType.CV_8UC3, new Scalar(40, 90, 160));
    private readonly Mat _weights = new(H, W, MatType.CV_32FC1, Scalar.All(0));
    private readonly Mat _backdrop = new(H, W, MatType.CV_8UC3, new Scalar(120, 160, 60));

    public MadaraTeleportStylesTests()
    {
        // A person: head and shoulders in front of the camera's own background, with a soft matte edge.
        Cv2.Circle(_camera, new Point(640, 220), 90, new Scalar(90, 140, 220), -1);
        Cv2.Rectangle(_camera, new Rect(480, 300, 320, 420), new Scalar(160, 60, 40), -1);
        Cv2.Line(_camera, new Point(500, 400), new Point(780, 600), new Scalar(240, 240, 240), 12);
        Cv2.Circle(_weights, new Point(640, 220), 90, Scalar.All(1), -1);
        Cv2.Rectangle(_weights, new Rect(480, 300, 320, 420), Scalar.All(1), -1);
        Cv2.GaussianBlur(_weights, _weights, new Size(0, 0), 3);
    }

    public void Dispose()
    {
        _camera.Dispose();
        _weights.Dispose();
        _backdrop.Dispose();
    }

    public static TheoryData<string> Ids => ["rinnegan", "izanagi"];

    [Theory]
    [MemberData(nameof(Ids))]
    public void FullCycle_VanishesToTheBackdropAndAppearsBackIntact(string id)
    {
        using var style = Create(id);
        using var untouched = Composite(style, TeleportFrame.None);

        style.Begin(appearing: false);
        for (int i = 1; i < Steps; i++)
        {
            using var frame = Composite(style, TeleportFrame.Vanishing(i / (float)Steps));
            if (i == Steps / 2)
                Assert.True(Difference(frame, untouched) > 1.0, $"{id}: no visible effect halfway through vanishing");
        }

        using (var gone = Composite(style, TeleportFrame.Vanishing(1f)))
            Assert.Equal(0, Difference(gone, _backdrop));

        using (var hidden = Composite(style, TeleportFrame.Hidden))
            Assert.Equal(0, Difference(hidden, _backdrop));

        style.Begin(appearing: true);
        for (int i = 1; i < Steps; i++)
        {
            using var frame = Composite(style, TeleportFrame.Appearing(1f - i / (float)Steps));
            if (i == Steps / 2)
                Assert.True(Difference(frame, untouched) > 1.0, $"{id}: no visible effect halfway through appearing");
        }

        using var back = Composite(style, TeleportFrame.Appearing(0f));
        Assert.Equal(0, Difference(back, untouched));
    }

    [Theory]
    [MemberData(nameof(Ids))]
    public void Effect_StaysOnTheFrameAndKeepsTheInputs(string id)
    {
        using var style = Create(id);
        style.Begin(appearing: false);

        for (int i = 0; i <= Steps; i++)
        {
            using var person = _camera.Clone();
            using var weights = _weights.Clone();
            style.Transform(person, weights, TeleportFrame.Vanishing(i / (float)Steps));

            Assert.Equal(new Size(W, H), person.Size());
            Assert.Equal(MatType.CV_8UC3, person.Type());
            Assert.Equal(MatType.CV_32FC1, weights.Type());
            Cv2.MinMaxLoc(weights, out double min, out double max);
            Assert.InRange(min, 0.0, 1.0);
            Assert.InRange(max, 0.0, 1.0 + 1e-5);
        }
    }

    [Fact]
    public void Izanagi_ShardLayoutDependsOnlyOnTheSeed()
    {
        using var first = new IzanagiTeleportStyle(new Random(7));
        using var second = new IzanagiTeleportStyle(new Random(7));
        using var other = new IzanagiTeleportStyle(new Random(8));

        var a = Shards(first);
        var b = Shards(second);
        var c = Shards(other);

        Assert.True(a.Count >= 20, $"only {a.Count} shards");
        Assert.Equal(a.Count, b.Count);
        for (int i = 0; i < a.Count; i++)
            Assert.Equal(a[i], b[i]);
        Assert.False(a.Count == c.Count && a.Zip(c).All(pair => pair.First.SequenceEqual(pair.Second)));
    }

    [Fact]
    public void Izanagi_ShardsTileThePerson()
    {
        using var style = new IzanagiTeleportStyle(new Random(3));
        var shards = Shards(style);

        var all = shards.SelectMany(outline => outline).ToArray();
        float left = all.Min(p => p.X), right = all.Max(p => p.X), top = all.Min(p => p.Y), bottom = all.Max(p => p.Y);
        Assert.True(left <= 480 && right >= 800 && top <= 130 && bottom >= H - 1, $"shards cover {left},{top} - {right},{bottom}");

        double area = shards.Sum(outline => Math.Abs(Cv2.ContourArea(outline)));
        Assert.InRange(area, (right - left) * (bottom - top) * 0.98, (right - left) * (bottom - top) * 1.02);
    }

    [Fact]
    public void Catalog_EndsWithTheMadaraStyles()
    {
        var styles = TeleportStyleCatalog.CreateAll();
        try
        {
            Assert.Equal(["rinnegan", "izanagi"], styles.TakeLast(2).Select(s => s.Id));
            Assert.Equal(styles.Count, styles.Select(s => s.Id).Distinct().Count());
        }
        finally
        {
            foreach (var style in styles)
                style.Dispose();
        }
    }

    [Fact]
    public void Localization_AllLanguagesNameTheMadaraStyles()
    {
        string? original = Loc.Culture.Name;
        try
        {
            foreach (var language in Loc.Languages)
            {
                Loc.SetLanguage(language.Code);
                foreach (var key in new[] { "Style.Rinnegan", "Style.Izanagi" })
                {
                    string text = Loc.T(key);
                    Assert.False(string.IsNullOrWhiteSpace(text), $"{language.Code}: empty {key}");
                    Assert.NotEqual(key, text);
                }
            }
        }
        finally
        {
            Loc.SetLanguage(original is "en" or "de" or "pl" ? original : "en");
        }
    }

    private static ITeleportStyle Create(string id) => id switch
    {
        "rinnegan" => new RinneganTeleportStyle(),
        "izanagi" => new IzanagiTeleportStyle(new Random(1)),
        _ => throw new ArgumentOutOfRangeException(nameof(id)),
    };

    /// <summary>What <see cref="BackgroundCompositor"/> does with one frame.</summary>
    private Mat Composite(ITeleportStyle style, in TeleportFrame frame)
    {
        var output = new Mat();
        if (frame.IsHidden)
        {
            _backdrop.CopyTo(output);
            style.Overlay(output, frame);
            return output;
        }

        using var person = _camera.Clone();
        using var weights = _weights.Clone();
        using var inverse = new Mat();
        if (frame.IsActive)
            style.Transform(person, weights, frame);
        weights.ConvertTo(inverse, MatType.CV_32F, -1.0, 1.0);
        Cv2.BlendLinear(person, _backdrop, weights, inverse, output);
        if (frame.IsActive)
            style.Overlay(output, frame);
        return output;
    }

    private List<Point2f[]> Shards(IzanagiTeleportStyle style)
    {
        style.Begin(appearing: false);
        using var person = _camera.Clone();
        using var weights = _weights.Clone();
        style.Transform(person, weights, TeleportFrame.Vanishing(0.01f));
        return [.. style.ShardOutlines];
    }

    private static double Difference(Mat a, Mat b)
    {
        using var diff = new Mat();
        Cv2.Absdiff(a, b, diff);
        var mean = Cv2.Mean(diff);
        return (mean.Val0 + mean.Val1 + mean.Val2) / 3;
    }
}
