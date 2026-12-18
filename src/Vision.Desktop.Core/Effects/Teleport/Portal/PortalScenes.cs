using System.Runtime.InteropServices;

using OpenCvSharp;

using Vision.Desktop.Core.Video;

namespace Vision.Desktop.Core.Effects.Teleport.Portal;

public static class PortalScenes
{
    private const int W = OutputFormat.Width;
    private const int H = OutputFormat.Height;
    private const float Aspect = (float)W / H;

    public static Mat Render(string id)
    {
        var image = new float[W * H * 3];
        Action<float[]> paint = id switch
        {
            "desert" => Desert,
            "ocean" => Ocean,
            "city" => City,
            "space" => Space,
            _ => Mountains,
        };
        paint(image);

        using var floats = new Mat(H, W, MatType.CV_32FC3);
        Marshal.Copy(image, 0, floats.Data, image.Length);
        var result = new Mat();
        floats.ConvertTo(result, MatType.CV_8UC3);

        if (id == "city") Skyline(result);
        if (id == "space") Stars(result);
        return result;
    }

    private static void Mountains(float[] image)
    {
        Sky(image, [185, 130, 80], [240, 228, 220], 0.6f);
        Glow(image, 0.72f, 0.28f, 0.004f, [180, 230, 255], 0.5f);

        (float Base, float Amp, float[] Color, int Seed, bool Snow)[] layers =
        [
            (0.5f, 0.3f, [200, 175, 160], 11, true),
            (0.6f, 0.22f, [150, 125, 108], 12, true),
            (0.78f, 0.14f, [80, 90, 75], 13, false),
        ];

        foreach (var layer in layers)
        {
            var main = new Fbm(2.5f, 1, 5, layer.Seed);
            var detail = new Fbm(12, 1, 3, layer.Seed + 5);
            var gully = new Fbm(12, 7, 4, layer.Seed + 40);
            var ridge = new float[W];
            var top = new float[W];
            for (int x = 0; x < W; x++)
            {
                float u = (float)x / W;
                ridge[x] = MathF.Pow(1f - MathF.Abs(2f * main.At(u, 0.5f) - 1f), 1.6f);
                top[x] = layer.Base - layer.Amp * ridge[x] - 0.03f * detail.At(u, 0.5f);
            }
            var slope = Slope(top, 25);

            for (int y = 0; y < H; y++)
            {
                float v = (float)y / H;
                for (int x = 0; x < W; x++)
                {
                    float below = v - top[x];
                    if (below < 0) continue;
                    float u = (float)x / W;
                    float g = gully.At(u + below * 0.6f, v);
                    float light = Math.Clamp(0.9f + slope[x] * 0.35f + 0.3f * (g - 0.5f), 0.55f, 1.2f);
                    float depth = Math.Clamp(below / 0.3f, 0f, 1f);
                    float snow = 0f;
                    if (layer.Snow)
                    {
                        float line = 0.02f + 0.1f * ridge[x] * ridge[x] + 0.06f * (g - 0.5f);
                        snow = Math.Clamp((line - below) / 0.015f, 0f, 1f);
                    }
                    float fog = Math.Clamp(1f - below / 0.07f, 0f, 1f) * 0.3f;
                    float snowLight = Math.Clamp(light * 1.05f, 0.6f, 1.1f);
                    float[] snowColor = [252, 248, 244];
                    float[] fogColor = [235, 222, 215];
                    int i = (y * W + x) * 3;
                    for (int c = 0; c < 3; c++)
                    {
                        float value = layer.Color[c] * (1f - 0.25f * depth) * light;
                        value = value * (1 - snow) + snowColor[c] * snowLight * snow;
                        image[i + c] = value * (1 - fog) + fogColor[c] * fog;
                    }
                }
            }
        }
    }

    private static void Desert(float[] image)
    {
        Sky(image, [120, 80, 150], [140, 200, 255], 0.55f);
        Disc(image, 0.35f, 0.5f, 0.07f, [200, 240, 255]);
        Glow(image, 0.35f, 0.5f, 0.03f, [60, 140, 255], 0.6f);

        (float Base, float Amp, float[] Lit, float[] Dark)[] dunes =
        [
            (0.55f, 0.05f, [110, 170, 235], [70, 110, 170]),
            (0.66f, 0.08f, [90, 150, 225], [50, 85, 140]),
            (0.8f, 0.1f, [80, 135, 215], [40, 70, 120]),
        ];

        for (int d = 0; d < dunes.Length; d++)
        {
            var dune = dunes[d];
            var shape = new Fbm(3, 1, 3, 30 + d);
            var sand = new Fbm(60, 8, 2, 40 + d);
            var top = new float[W];
            for (int x = 0; x < W; x++)
            {
                float u = (float)x / W;
                top[x] = dune.Base - dune.Amp * (0.6f * MathF.Sin(u * MathF.PI * (2 + d) + d) + 0.8f * shape.At(u, 0.5f));
            }
            var slope = Slope(top, 0);

            for (int y = 0; y < H; y++)
            {
                float v = (float)y / H;
                for (int x = 0; x < W; x++)
                {
                    if (v < top[x]) continue;
                    float t = Math.Clamp(0.5f - slope[x] * 4f, 0f, 1f);
                    float grain = 0.92f + 0.16f * sand.At((float)x / W, v);
                    int i = (y * W + x) * 3;
                    for (int c = 0; c < 3; c++)
                        image[i + c] = (dune.Dark[c] * (1 - t) + dune.Lit[c] * t) * grain;
                }
            }
        }
    }

    private static void Ocean(float[] image)
    {
        Sky(image, [110, 60, 60], [150, 190, 250], 0.55f);
        Disc(image, 0.5f, 0.5f, 0.06f, [210, 245, 255]);
        Glow(image, 0.5f, 0.5f, 0.02f, [70, 150, 255], 0.5f);

        var waves = new Fbm(4, 40, 3, 60);
        float[] near = [120, 90, 70];
        float[] far = [70, 40, 20];
        float[] glitter = [160, 220, 255];
        for (int y = (int)(H * 0.55f); y < H; y++)
        {
            float v = (float)y / H;
            float d = Math.Clamp((v - 0.55f) / 0.45f, 0f, 1f);
            for (int x = 0; x < W; x++)
            {
                float u = (float)x / W;
                float w = waves.At(u, v);
                float spread = (u - 0.5f) * (3 + 6 * (1 - d));
                float glint = MathF.Exp(-spread * spread) * Math.Clamp((w - 0.45f) * 4f, 0f, 1f);
                int i = (y * W + x) * 3;
                for (int c = 0; c < 3; c++)
                    image[i + c] = (near[c] * (1 - d) + far[c] * d) * (0.85f + 0.3f * w) + glitter[c] * glint * 0.9f;
            }
        }
    }

    private static void City(float[] image)
    {
        Sky(image, [60, 20, 10], [120, 60, 40], 0.75f);
        var random = new Random(5);
        for (int i = 0; i < W * H * 0.6 * 0.0008; i++)
        {
            int x = random.Next(W), y = random.Next((int)(H * 0.6));
            for (int c = 0; c < 3; c++)
                image[(y * W + x) * 3 + c] = 230;
        }
        Disc(image, 0.8f, 0.18f, 0.04f, [220, 240, 250]);
        Glow(image, 0.8f, 0.18f, 0.01f, [90, 80, 60], 1f);
    }

    private static void Skyline(Mat image)
    {
        var random = new Random(5);
        (Scalar Color, double MinH, double MaxH, int MinW, int MaxW, double Lit)[] rows =
        [
            (new Scalar(70, 40, 30), 0.25, 0.55, 40, 90, 0.15),
            (new Scalar(40, 22, 16), 0.35, 0.75, 50, 120, 0.35),
        ];
        var warm = new Scalar(120, 210, 250);
        var cold = new Scalar(240, 230, 200);

        foreach (var row in rows)
        {
            int x = 0;
            while (x < W)
            {
                int width = random.Next(row.MinW, row.MaxW);
                int top = (int)(H * (1 - (row.MinH + random.NextDouble() * (row.MaxH - row.MinH))));
                Cv2.Rectangle(image, new Point(x, top), new Point(x + width, H), row.Color, -1);
                for (int wy = top + 8; wy < H; wy += 14)
                    for (int wx = x + 5; wx < x + width - 6; wx += 10)
                        if (random.NextDouble() < row.Lit)
                            Cv2.Rectangle(image, new Point(wx, wy), new Point(wx + 4, wy + 6), random.NextDouble() < 0.8 ? warm : cold, -1);
                x += width + random.Next(0, 6);
            }
        }
    }

    private static void Space(float[] image)
    {
        var dust = new Fbm(3, 2, 5, 70);
        var gas = new Fbm(4, 3, 4, 71);
        var bands = new Fbm(2, 8, 3, 72);
        const float px = 1000f, py = 520f, pr = 150f;

        for (int y = 0; y < H; y++)
        {
            float v = (float)y / H;
            for (int x = 0; x < W; x++)
            {
                float u = (float)x / W;
                int i = (y * W + x) * 3;
                float dx = (x - px) / pr, dy = (y - py) / pr;
                float p = MathF.Sqrt(dx * dx + dy * dy);
                if (p < 1f)
                {
                    float lit = Math.Clamp(0.2f + 0.8f * (-dx * 0.6f - dy * 0.5f + MathF.Sqrt(1 - p * p) * 0.6f), 0f, 1f);
                    float b = bands.At(u, v);
                    float[] light = [120, 140, 200];
                    float[] dark = [60, 90, 160];
                    for (int c = 0; c < 3; c++)
                        image[i + c] = (light[c] * (1 - b) + dark[c] * b) * lit;
                    continue;
                }

                float n = dust.At(u, v);
                float nebula = MathF.Pow(Math.Clamp((n - 0.45f) * 3f, 0f, 1f), 1.5f);
                float hot = Math.Clamp((gas.At(u, v) - 0.55f) * 3f, 0f, 1f) * nebula;
                image[i] = 20 + 170 * nebula * 0.8f + 200 * hot * 0.6f;
                image[i + 1] = 8 + 60 * nebula * 0.8f + 140 * hot * 0.6f;
                image[i + 2] = 6 + 130 * nebula * 0.8f + 40 * hot * 0.6f;
            }
        }
    }

    private static void Stars(Mat image)
    {
        var random = new Random(9);
        for (int i = 0; i < 700; i++)
        {
            int x = random.Next(W), y = random.Next(H);
            double b = Math.Pow(random.NextDouble(), 3);
            if (Math.Pow(x - 1000, 2) + Math.Pow(y - 520, 2) < 152 * 152) continue;
            Cv2.Circle(image, new Point(x, y), b < 0.8 ? 1 : 2, new Scalar(255 * b + 60, 240 * b + 60, 230 * b + 60), -1, LineTypes.AntiAlias);
        }
    }

    private static void Sky(float[] image, float[] top, float[] horizon, float level)
    {
        for (int y = 0; y < H; y++)
        {
            float t = Math.Clamp(MathF.Pow((float)y / H / level, 1.3f), 0f, 1f);
            for (int x = 0; x < W; x++)
            {
                int i = (y * W + x) * 3;
                for (int c = 0; c < 3; c++)
                    image[i + c] = top[c] * (1 - t) + horizon[c] * t;
            }
        }
    }

    private static void Disc(float[] image, float cx, float cy, float radius, float[] color)
    {
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float dx = ((float)x / W - cx) * Aspect, dy = (float)y / H - cy;
                if (dx * dx + dy * dy >= radius * radius) continue;
                int i = (y * W + x) * 3;
                for (int c = 0; c < 3; c++)
                    image[i + c] = color[c];
            }
    }

    private static void Glow(float[] image, float cx, float cy, float spread, float[] color, float strength)
    {
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float dx = ((float)x / W - cx) * Aspect, dy = (float)y / H - cy;
                float g = MathF.Exp(-(dx * dx + dy * dy) / spread) * strength;
                int i = (y * W + x) * 3;
                for (int c = 0; c < 3; c++)
                    image[i + c] = Math.Min(255f, image[i + c] + color[c] * g);
            }
    }

    private static float[] Slope(float[] top, double sigma)
    {
        var slope = new float[W];
        for (int x = 0; x < W; x++)
        {
            int a = Math.Max(0, x - 1), b = Math.Min(W - 1, x + 1);
            slope[x] = (top[b] - top[a]) / (b - a) * W;
        }
        if (sigma <= 0) return slope;

        using var row = new Mat(1, W, MatType.CV_32FC1);
        Marshal.Copy(slope, 0, row.Data, W);
        Cv2.GaussianBlur(row, row, new Size(0, 0), sigma, 0.01);
        Marshal.Copy(row.Data, slope, 0, W);
        return slope;
    }
}
