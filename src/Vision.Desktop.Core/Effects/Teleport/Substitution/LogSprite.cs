using System.Runtime.InteropServices;

using OpenCvSharp;

namespace Vision.Desktop.Core.Effects.Teleport.Substitution;

public sealed class LogSprite : IDisposable
{
    private const int Width = 360;
    private const int Height = 690;
    private const int CenterX = Width / 2;
    private const int Radius = 112;
    private const float CapRatio = 0.3f;
    private const int Pixels = Width * Height;

    public const int Top = 80;
    public const int Base = 600;
    public const int TrunkWidth = Radius * 2;
    public const float CapTop = Top - Radius * CapRatio;

    private static readonly float[] Crevice = [14, 20, 28];
    private static readonly float[] BarkMid = [52, 70, 90];
    private static readonly float[] BarkLight = [104, 120, 136];
    private static readonly float[] Lichen = [110, 140, 130];
    private static readonly float[] Moss = [40, 96, 70];
    private static readonly float[] KnotColor = [16, 26, 40];
    private static readonly float[] Wood = [118, 170, 208];
    private static readonly float[] WoodDark = [80, 124, 164];
    private static readonly float[] Heartwood = [62, 100, 140];
    private static readonly float[] CapBark = [30, 44, 62];
    private static readonly (float X, float Y, float A, float B)[] Knots = [(-0.25f, 330, 16, 26), (0.35f, 470, 11, 18)];
    private static readonly float[] Cracks = [0.7f, 2.3f, -1.8f, -0.6f];

    public LogSprite()
    {
        var edge = new Fbm(1, 10, 3, 1);
        var warp = new Fbm(2, 3, 3, 5);
        var wobble = new Fbm(3, 10, 2, 7);
        var deepFissures = new Fbm(16, 2.6f, 3, 10);
        var fineFissures = new Fbm(22, 4, 3, 11);
        var plates = new Fbm(4, 6, 3, 12);
        var grain = new Fbm(40, 8, 2, 13);
        var roughness = new Fbm(60, 22, 2, 14);
        var lichen = new Fbm(5, 9, 4, 30);
        var moss = new Fbm(6, 8, 4, 31);
        var ringNoise = new Fbm(3, 3, 3, 50);
        var capGrain = new Fbm(30, 30, 2, 60);
        var saw = new Fbm(2, 2, 2, 61);
        var capBark = new Fbm(30, 30, 2, 62);
        var capEdge = new Fbm(8, 8, 2, 63);

        var radius = new float[Height];
        for (int y = 0; y < Height; y++)
        {
            float flare = Math.Clamp((y - (Base - 120f)) / 120f, 0f, 1f);
            radius[y] = Radius * (1 + 0.07f * flare * flare) + (edge.At(0.3f, (float)y / Height) - 0.5f) * 8f;
        }

        var u = new float[Pixels];
        var relief = new float[Pixels];
        for (int y = 0; y < Height; y++)
        {
            float v = (float)y / Height;
            for (int x = 0; x < Width; x++)
            {
                int i = y * Width + x;
                float nx = Math.Clamp((x - CenterX) / radius[y], -0.999f, 0.999f);
                float uu = 0.5f + MathF.Asin(nx) / MathF.PI * 0.5f;
                u[i] = uu;
                float warped = uu + (warp.At(uu, v) - 0.5f) * 0.08f;
                float deep = Ridge(deepFissures.At(warped + (wobble.At(uu, v) - 0.5f) * 0.05f, v));
                float fine = Ridge(fineFissures.At(warped + 0.3f, v));
                float depth = MathF.Pow(Math.Clamp((deep - 0.9f) / 0.07f, 0f, 1f), 0.7f) * 0.95f
                    + Math.Clamp((fine - 0.94f) / 0.05f, 0f, 1f) * 0.4f;
                relief[i] = 1f - Math.Clamp(depth, 0f, 1f);
            }
        }

        using (var reliefMat = new Mat(Height, Width, MatType.CV_32FC1))
        {
            Marshal.Copy(relief, 0, reliefMat.Data, Pixels);
            Cv2.GaussianBlur(reliefMat, reliefMat, new Size(0, 0), 0.7);
            Marshal.Copy(reliefMat.Data, relief, 0, Pixels);
        }

        var color = new float[Pixels * 3];
        var mask = new float[Pixels];
        float capHeight = Radius * CapRatio;

        for (int y = 0; y < Height; y++)
        {
            float v = (float)y / Height;
            float occlusion = 1f - 0.35f * Math.Clamp((y - (Base - 90f)) / 90f, 0f, 1f);
            float mossHeight = MathF.Pow(Math.Clamp((y - (Base - 170f)) / 170f, 0f, 1f), 1.5f);

            for (int x = 0; x < Width; x++)
            {
                int i = y * Width + x;
                float nx = (x - CenterX) / radius[y];
                float nxc = Math.Clamp(nx, -0.999f, 0.999f);
                float uu = u[i];

                float capX = (x - CenterX) / (float)Radius;
                float capY = (y - Top) / capHeight;
                float capDistance = MathF.Sqrt(capX * capX + capY * capY);
                bool face = capDistance <= 1f;
                bool body = MathF.Abs(nx) <= 1f && y >= Top
                    && y <= Base + radius[y] * CapRatio * MathF.Sqrt(Math.Max(0f, 1f - nx * nx));
                if (!face && !body) continue;
                mask[i] = 1f;

                if (face)
                {
                    PaintFace(color, i, x, y, capX, capY, capDistance, ringNoise, capGrain, saw, capBark, capEdge);
                    continue;
                }

                float height = relief[i];
                float slope = x > 0 && x < Width - 1 ? (relief[i + 1] - relief[i - 1]) * 0.5f : 0f;
                float bump = Math.Clamp(1f - 5f * slope, 0.5f, 1.5f);
                float facing = MathF.Sqrt(Math.Max(0f, 1f - nxc * nxc));
                float shade = 0.22f + 0.78f * Math.Clamp(-0.55f * nxc + 0.85f * facing, 0f, 1f);
                float rim = 1f - 0.35f * Math.Clamp((MathF.Abs(nxc) - 0.85f) / 0.15f, 0f, 1f);
                float plate = plates.At(uu, v);
                float bright = 0.85f + 0.3f * grain.At(uu, v);
                float lichenAmount = Math.Clamp((lichen.At(uu, v) - 0.68f) * 5f, 0f, 1f) * 0.6f * height;
                float mossAmount = mossHeight * Math.Clamp((moss.At(uu, v) - 0.35f) * 3f, 0f, 1f) * 0.85f;
                float light = shade * bump * rim * occlusion * (0.8f + 0.4f * roughness.At(uu, v));

                for (int c = 0; c < 3; c++)
                {
                    float value = (BarkMid[c] * (1 - plate) + BarkLight[c] * plate) * bright;
                    value = value * height + Crevice[c] * (1 - height);
                    value = value * (1 - lichenAmount) + Lichen[c] * lichenAmount;
                    value = value * (1 - mossAmount) + Moss[c] * mossAmount;
                    color[i * 3 + c] = value;
                }

                float knotLight = 1f;
                foreach (var knot in Knots)
                {
                    float px = CenterX + Radius * knot.X;
                    float d = Sq((x - px) / knot.A) + Sq((y - knot.Y) / knot.B);
                    float k = Math.Clamp(1 - d, 0f, 1f);
                    for (int c = 0; c < 3; c++)
                        color[i * 3 + c] = color[i * 3 + c] * (1 - 0.8f * k) + KnotColor[c] * 0.8f * k;
                    float ring = MathF.Exp(-Sq(MathF.Sqrt(d) - 1.35f) * 12f);
                    float side = (x - px) / knot.A;
                    knotLight *= 1f + 0.35f * ring * Math.Clamp(-side, 0f, 1f) - 0.3f * ring * Math.Clamp(side, 0f, 1f);
                }

                for (int c = 0; c < 3; c++)
                    color[i * 3 + c] *= light * knotLight;
            }
        }

        using var maskMat = new Mat(Height, Width, MatType.CV_32FC1);
        Marshal.Copy(mask, 0, maskMat.Data, Pixels);
        using var colorFloat = new Mat(Height, Width, MatType.CV_32FC3);
        Marshal.Copy(color, 0, colorFloat.Data, Pixels * 3);

        Color = new Mat();
        colorFloat.ConvertTo(Color, MatType.CV_8UC3);

        using var smooth = new Mat();
        Cv2.GaussianBlur(maskMat, smooth, new Size(0, 0), 0.8);
        using var shadow = new Mat(Height, Width, MatType.CV_32FC1, Scalar.All(0));
        Cv2.Ellipse(shadow, new Point(CenterX + 22, Base + 6), new Size((int)(Radius * 1.45f), (int)(Radius * 0.4f)), 0, 0, 360, Scalar.All(0.5), -1, LineTypes.AntiAlias);
        Cv2.GaussianBlur(shadow, shadow, new Size(0, 0), 10);

        Alpha = new Mat();
        Cv2.Max(smooth, shadow, Alpha);
    }

    public Mat Color { get; }
    public Mat Alpha { get; }

    public void Dispose()
    {
        Color.Dispose();
        Alpha.Dispose();
    }

    private static void PaintFace(float[] color, int i, int x, int y, float dx, float dy, float distance,
        Fbm ringNoise, Fbm capGrain, Fbm saw, Fbm capBark, Fbm capEdge)
    {
        float fx = (float)x / Width;
        float fy = (float)y / Height;

        if (distance > 0.9f + 0.03f * (capEdge.At(fx, fy) - 0.5f))
        {
            float bark = 0.8f + 0.4f * capBark.At(fx, fy);
            for (int c = 0; c < 3; c++)
                color[i * 3 + c] = CapBark[c] * bark;
            return;
        }

        float warped = distance + (ringNoise.At(fx, fy) - 0.5f) * 0.1f;
        float rings = MathF.Pow(0.5f + 0.5f * MathF.Cos(warped * 2f * MathF.PI * 13f), 3f);
        float heart = Math.Clamp((0.3f - warped) / 0.2f, 0f, 1f);
        float sawMarks = 0.92f + 0.08f * MathF.Sin((x * 0.9f + y * 3.2f) * 0.35f + saw.At(fx, fy) * 6f);
        float light = (0.88f + 0.12f * capGrain.At(fx, fy)) * sawMarks * (0.9f + 0.12f * Math.Clamp(-dx, 0f, 1f));

        float angle = MathF.Atan2(dy, dx);
        foreach (var direction in Cracks)
        {
            float delta = MathF.Abs(Wrap(angle - direction + MathF.PI) - MathF.PI);
            float width = 0.012f + 0.07f * MathF.Pow(Math.Clamp((distance - 0.35f) / 0.5f, 0f, 1f), 1.5f);
            if (delta < width && distance > 0.35f - 0.15f * MathF.Abs(MathF.Sin(direction * 5f)))
                light *= 0.22f;
        }

        if (distance > 0.84f) light *= 0.7f;

        for (int c = 0; c < 3; c++)
        {
            float value = Wood[c] * (1 - 0.7f * rings) + WoodDark[c] * 0.7f * rings;
            value = value * (1 - 0.5f * heart) + Heartwood[c] * 0.5f * heart;
            color[i * 3 + c] = value * light;
        }
    }

    private static float Wrap(float angle)
    {
        float full = 2f * MathF.PI;
        return (angle % full + full) % full;
    }

    private static float Ridge(float n) => 1f - MathF.Abs(2f * n - 1f);

    private static float Sq(float v) => v * v;

    private static float Fade(float t) => t * t * (3 - 2 * t);

    private sealed class Fbm
    {
        private readonly (float[,] Grid, float X, float Y)[] _layers;

        public Fbm(float frequencyX, float frequencyY, int octaves, int seed)
        {
            _layers = new (float[,], float, float)[octaves];
            for (int octave = 0; octave < octaves; octave++)
            {
                float fx = frequencyX * (1 << octave);
                float fy = frequencyY * (1 << octave);
                var random = new Random(seed + octave);
                var grid = new float[(int)fy + 3, (int)fx + 3];
                for (int y = 0; y < grid.GetLength(0); y++)
                    for (int x = 0; x < grid.GetLength(1); x++)
                        grid[y, x] = (float)random.NextDouble();
                _layers[octave] = (grid, fx, fy);
            }
        }

        public float At(float u, float v)
        {
            float result = 0f, amplitude = 1f, total = 0f;
            foreach (var (grid, fx, fy) in _layers)
            {
                result += Sample(grid, u * fx, v * fy) * amplitude;
                total += amplitude;
                amplitude *= 0.5f;
            }
            return result / total;
        }

        private static float Sample(float[,] grid, float gx, float gy)
        {
            int x0 = (int)MathF.Floor(gx);
            int y0 = (int)MathF.Floor(gy);
            float tx = Fade(gx - x0);
            float ty = Fade(gy - y0);
            x0 = Math.Clamp(x0, 0, grid.GetLength(1) - 2);
            y0 = Math.Clamp(y0, 0, grid.GetLength(0) - 2);
            float upper = grid[y0, x0] * (1 - tx) + grid[y0, x0 + 1] * tx;
            float lower = grid[y0 + 1, x0] * (1 - tx) + grid[y0 + 1, x0 + 1] * tx;
            return upper * (1 - ty) + lower * ty;
        }
    }
}
