using OpenCvSharp;

using Vision.Desktop.Core.Effects;
using Vision.Desktop.Core.Effects.Teleport;
using Vision.Desktop.Core.Effects.Teleport.Styles;
using Vision.Desktop.Core.Localization;
using Vision.Desktop.Core.Video;

namespace Vision.Desktop.Core.Tests;

[Collection("Localization")]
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
    public void Rinnegan_PaintsRinneganEyesWhereTheLocatorFindsThem()
    {
        var eyes = new FaceEyes(new Point2f(600, 205), new Point2f(680, 215));
        var locator = new FixedEyeLocator(eyes);
        using var style = new RinneganTeleportStyle(() => locator);
        style.Begin(appearing: false);
        Transform(style, 0f);
        style.SettleEyes();

        // Before the shadow and the wave: only the eyes change.
        using var person = Transform(style, 0.25f);

        Assert.True(locator.Calls >= 1);
        foreach (var eye in new[] { eyes.Left, eyes.Right })
        {
            var at = new Point((int)eye.X, (int)eye.Y);
            var pupil = person.At<Vec3b>(at.Y, at.X);
            Assert.True(pupil.Item0 + pupil.Item1 + pupil.Item2 < 300, $"no dark pupil at {at}: {pupil}");

            // The eyeball between pupil and rings is lavender: blue and red over green.
            var ball = person.At<Vec3b>(at.Y, at.X + 3);
            Assert.True(ball.Item0 > ball.Item1 + 25 && ball.Item2 > ball.Item1 + 10, $"no lavender eyeball by {at}: {ball}");
        }

        // The rest of the person is untouched: the eyes are confined to the face.
        using var changed = new Mat();
        Cv2.Absdiff(person, _camera, changed);
        Cv2.CvtColor(changed, changed, ColorConversionCodes.BGR2GRAY);
        Cv2.Threshold(changed, changed, 2, 255, ThresholdTypes.Binary);
        var box = Cv2.BoundingRect(changed);
        Assert.True(box.Left >= 560 && box.Right <= 720 && box.Top >= 175 && box.Bottom <= 245, $"changes spread over {box}");

        style.Dispose();
        Assert.True(locator.Disposed);
    }

    [Fact]
    public void Rinnegan_FollowsTheTiltOfTheHead()
    {
        var level = new FaceEyes(new Point2f(600, 210), new Point2f(680, 210));
        var tilted = new FaceEyes(new Point2f(609, 184), new Point2f(671, 236));
        Assert.InRange(tilted.Distance, level.Distance - 2, level.Distance + 2);

        // The long axis of the painted left eye lies along the line through the eyes.
        Assert.InRange(EyeAxis(level), level.Roll - 0.15, level.Roll + 0.15);
        Assert.InRange(EyeAxis(tilted), tilted.Roll - 0.2, tilted.Roll + 0.2);

        double EyeAxis(FaceEyes eyes)
        {
            using var style = new RinneganTeleportStyle(() => new FixedEyeLocator(eyes));
            style.Begin(appearing: false);
            Transform(style, 0f);
            style.SettleEyes();
            using var person = Transform(style, 0.25f);
            using var changed = new Mat();
            Cv2.Absdiff(person, _camera, changed);
            Cv2.CvtColor(changed, changed, ColorConversionCodes.BGR2GRAY);
            Cv2.Threshold(changed, changed, 25, 255, ThresholdTypes.Binary);
            using var leftEye = new Mat(changed, new Rect((int)eyes.Left.X - 30, (int)eyes.Left.Y - 30, 60, 60));
            var m = Cv2.Moments(leftEye, true);
            return 0.5 * Math.Atan2(2 * m.Mu11, m.Mu20 - m.Mu02);
        }
    }

    [Fact]
    public void Rinnegan_WithoutAFaceGuessesTheEyesInTheHead()
    {
        using var style = new RinneganTeleportStyle();
        style.Begin(appearing: false);
        Transform(style, 0f);
        using var person = Transform(style, 0.25f);

        using var changed = new Mat();
        Cv2.Absdiff(person, _camera, changed);
        Cv2.CvtColor(changed, changed, ColorConversionCodes.BGR2GRAY);
        Cv2.Threshold(changed, changed, 2, 255, ThresholdTypes.Binary);
        var box = Cv2.BoundingRect(changed);

        Assert.True(box.Width > 40, "no eyes painted");
        Assert.True(box.Left >= 550 && box.Right <= 730 && box.Top >= 130 && box.Bottom <= 310, $"eyes outside the head: {box}");
    }

    [Fact]
    public void Rinnegan_ShockwaveBendsTheRoom()
    {
        using var style = new RinneganTeleportStyle();
        using var room = new Mat(H, W, MatType.CV_8UC3, Scalar.All(0));
        for (int x = 0; x < W; x += 16)
            Cv2.Line(room, new Point(x, 0), new Point(x, H), Scalar.All(255), 4);
        using var bent = new Mat();

        Assert.True(style.WarpsBackground);
        style.Begin(appearing: false);
        for (int i = 0; i <= Steps / 2; i++)
        {
            var frame = TeleportFrame.Vanishing(i / (float)Steps);
            using var person = _camera.Clone();
            using var weights = _weights.Clone();
            style.Transform(person, weights, frame);
            room.CopyTo(bent);
            style.TransformBackground(bent, frame);
        }

        Assert.True(Difference(bent, room) > 1.0, "the shockwave left the room as it was");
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
        string original = Loc.Culture.Name;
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
            Loc.SetLanguage(original);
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
        using var backdrop = _backdrop.Clone();
        using var inverse = new Mat();
        if (frame.IsActive)
        {
            style.Transform(person, weights, frame);
            if (style.WarpsBackground)
                style.TransformBackground(backdrop, frame);
        }
        weights.ConvertTo(inverse, MatType.CV_32F, -1.0, 1.0);
        Cv2.BlendLinear(person, backdrop, weights, inverse, output);
        if (frame.IsActive)
            style.Overlay(output, frame);
        return output;
    }

    private Mat Transform(ITeleportStyle style, float progress)
    {
        var person = _camera.Clone();
        using var weights = _weights.Clone();
        style.Transform(person, weights, TeleportFrame.Vanishing(progress));
        return person;
    }

    private sealed class FixedEyeLocator(FaceEyes eyes) : IEyeLocator
    {
        public int Calls { get; private set; }

        public bool Disposed { get; private set; }

        public FaceEyes? Locate(Mat bgr)
        {
            Calls++;
            return eyes;
        }

        public void Dispose() => Disposed = true;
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
