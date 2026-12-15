using OpenCvSharp;

using Vision.Desktop.Core.Effects.Teleport;

namespace Vision.Desktop.Core.Tests;

public sealed class EyeLocatorTests
{
    // Eileen Collins, NASA portrait (public domain, via the scikit-image sample data), scaled down to 320x320.
    private static readonly string Astronaut = Path.Combine(AppContext.BaseDirectory, "Assets", "Images", "astronaut.jpg");

    [Fact]
    public void Locate_FindsBothEyesOfAFrontalFace()
    {
        using var locator = new EyeLocator(AppPaths.FaceModel);
        using var image = Cv2.ImRead(Astronaut);

        var eyes = locator.Locate(image);

        Assert.NotNull(eyes);
        var (left, right) = (eyes.Value.Left, eyes.Value.Right);
        Assert.InRange(left.X, 120, 134);
        Assert.InRange(left.Y, 58, 70);
        Assert.InRange(right.X, 146, 160);
        Assert.InRange(right.Y, 58, 70);
        Assert.InRange(eyes.Value.Distance, 20, 31);
        Assert.InRange(eyes.Value.Roll, -0.15f, 0.15f);
    }

    [Fact]
    public void Locate_WorksOnAFrameOfAnyShape()
    {
        using var locator = new EyeLocator(AppPaths.FaceModel);
        using var image = Cv2.ImRead(Astronaut);
        using var frame = new Mat(720, 1280, MatType.CV_8UC3, new Scalar(30, 60, 90));
        using (var placed = new Mat(frame, new Rect(700, 200, 320, 320)))
            image.CopyTo(placed);

        var eyes = locator.Locate(frame);

        Assert.NotNull(eyes);
        Assert.InRange(eyes.Value.Between.X, 700 + 132, 700 + 149);
        Assert.InRange(eyes.Value.Between.Y, 200 + 58, 200 + 72);
    }

    [Fact]
    public void Locate_FindsNothingWithoutAFace()
    {
        using var locator = new EyeLocator(AppPaths.FaceModel);
        using var empty = new Mat(720, 1280, MatType.CV_8UC3, new Scalar(120, 160, 60));
        Cv2.Rectangle(empty, new Rect(400, 200, 300, 300), new Scalar(40, 40, 200), -1);

        Assert.Null(locator.Locate(empty));
    }

    [Fact]
    public void TryCreate_ReturnsNullWithoutTheModel()
    {
        Assert.Null(EyeLocator.TryCreate(Path.Combine(AppContext.BaseDirectory, "missing.onnx")));

        using var locator = EyeLocator.TryCreate(AppPaths.FaceModel);
        Assert.NotNull(locator);
    }

    [Fact]
    public void FaceEyes_MeasuresDistanceRollAndMidpoint()
    {
        var eyes = new FaceEyes(new Point2f(100, 200), new Point2f(160, 260));

        Assert.Equal(MathF.Sqrt(2) * 60, eyes.Distance, 3);
        Assert.Equal(MathF.PI / 4, eyes.Roll, 4);
        Assert.Equal(new Point2f(130, 230), eyes.Between);
    }
}
