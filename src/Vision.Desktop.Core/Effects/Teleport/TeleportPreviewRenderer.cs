using OpenCvSharp;

using Vision.Desktop.Core.Video;

namespace Vision.Desktop.Core.Effects.Teleport;

public static class TeleportPreviewRenderer
{
    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;
    private const int PreviewWidth = 160;
    private const int PreviewHeight = 90;
    private const int Steps = 7;
    private const int Rest = 3;

    public static IReadOnlyList<byte[]> Render(ITeleportStyle style)
    {
        using var background = Background();
        using var person = new Mat();
        using var weights = new Mat();
        Figure(background, person, weights);

        var frames = new List<byte[]>();
        using var still = Compose(style, background, person, weights, TeleportFrame.None);
        for (int i = 0; i < Rest; i++)
            frames.Add(Encode(still));

        style.Begin(false);
        for (int i = 1; i <= Steps; i++)
        {
            using var frame = Compose(style, background, person, weights, TeleportFrame.Vanishing(i / (float)(Steps + 1)));
            frames.Add(Encode(frame));
        }

        for (int i = 0; i < Rest; i++)
            frames.Add(Encode(background));

        style.Begin(true);
        for (int i = 1; i <= Steps; i++)
        {
            using var frame = Compose(style, background, person, weights, TeleportFrame.Appearing(1f - i / (float)(Steps + 1)));
            frames.Add(Encode(frame));
        }

        return frames;
    }

    private static Mat Compose(ITeleportStyle style, Mat background, Mat person, Mat weights, TeleportFrame frame)
    {
        using var subject = person.Clone();
        using var mask = weights.Clone();
        using var backdrop = background.Clone();

        if (frame.IsActive)
        {
            style.Transform(subject, mask, frame);
            if (style.WarpsBackground)
                style.TransformBackground(backdrop, frame);
        }

        using var inverse = new Mat();
        mask.ConvertTo(inverse, MatType.CV_32F, -1.0, 1.0);
        var output = new Mat();
        Cv2.BlendLinear(subject, backdrop, mask, inverse, output);

        if (frame.IsActive)
            style.Overlay(output, frame);
        return output;
    }

    private static Mat Background()
    {
        var image = new Mat(H, W, MatType.CV_8UC3);
        for (int y = 0; y < H; y++)
        {
            double t = (double)y / H;
            Cv2.Line(image, new Point(0, y), new Point(W, y), new Scalar(70 + 30 * t, 62 + 22 * t, 52 + 18 * t));
        }
        Cv2.Rectangle(image, new Rect(110, 90, 260, 300), new Scalar(150, 125, 95), -1);
        Cv2.Rectangle(image, new Rect(110, 90, 260, 300), new Scalar(60, 50, 40), 8);
        Cv2.Rectangle(image, new Rect(930, 160, 200, 420), new Scalar(55, 75, 95), -1);
        return image;
    }

    private static void Figure(Mat background, Mat person, Mat weights)
    {
        using var mask = new Mat(H, W, MatType.CV_8UC1, Scalar.All(0));
        background.CopyTo(person);

        var shirt = new Scalar(150, 95, 45);
        var skin = new Scalar(140, 170, 215);
        var hair = new Scalar(35, 40, 50);

        Cv2.Ellipse(person, new Point(640, 760), new Size(250, 330), 0, 180, 360, shirt, -1, LineTypes.AntiAlias);
        Cv2.Ellipse(mask, new Point(640, 760), new Size(250, 330), 0, 180, 360, Scalar.All(255), -1, LineTypes.AntiAlias);
        Cv2.Rectangle(person, new Rect(605, 280, 70, 160), skin, -1);
        Cv2.Rectangle(mask, new Rect(605, 280, 70, 160), Scalar.All(255), -1);
        Cv2.Ellipse(person, new Point(640, 230), new Size(78, 98), 0, 0, 360, skin, -1, LineTypes.AntiAlias);
        Cv2.Ellipse(mask, new Point(640, 230), new Size(78, 98), 0, 0, 360, Scalar.All(255), -1, LineTypes.AntiAlias);
        Cv2.Ellipse(person, new Point(640, 180), new Size(82, 60), 0, 180, 360, hair, -1, LineTypes.AntiAlias);
        Cv2.Ellipse(mask, new Point(640, 180), new Size(82, 60), 0, 180, 360, Scalar.All(255), -1, LineTypes.AntiAlias);
        Cv2.Ellipse(person, new Point(640, 470), new Size(120, 40), 0, 0, 180, new Scalar(120, 75, 35), -1, LineTypes.AntiAlias);

        using var soft = new Mat();
        Cv2.GaussianBlur(mask, soft, new Size(0, 0), 2);
        soft.ConvertTo(weights, MatType.CV_32F, 1.0 / 255);
    }

    private static byte[] Encode(Mat frame)
    {
        using var small = new Mat();
        Cv2.Resize(frame, small, new Size(PreviewWidth, PreviewHeight), 0, 0, InterpolationFlags.Area);
        Cv2.ImEncode(".jpg", small, out var bytes, new ImageEncodingParam(ImwriteFlags.JpegQuality, 85));
        return bytes;
    }
}
