using OpenCvSharp;

namespace Vision.Desktop.Core.Effects.Teleport.Styles;

/// <summary>
/// Paints one Rinnegan-like eye over a real one: a lavender eyeball filling the whole eye opening, dark concentric
/// rings around a small pupil, and a soft glow. Procedural, pixel by pixel over the eye's own small patch.
/// </summary>
internal static class RinneganEye
{
    public const int Rings = 5;

    // Shape, as fractions of the half width of the eye.
    private const float UpperLid = 0.47f;
    private const float LowerLid = 0.37f;
    private const float LidCurve = 0.62f;
    private const float RingSpacing = 0.25f;
    private const float RingWidth = 0.06f;
    private const float Pupil = 0.12f;
    private const float GlowReach = 0.85f;
    private const float GlowHeight = 0.52f;
    private const float GlowSpread = 0.32f;
    private const float Highlight = 0.1f;
    private const float GlowLevel = 0.24f;

    // B, G, R.
    private static readonly float[] Center = [234, 180, 202];
    private static readonly float[] Edge = [192, 112, 146];
    private static readonly float[] Ink = [92, 36, 66];
    private static readonly float[] GlowColor = [255, 170, 196];

    /// <param name="center">Center of the eye (the pupil), in pixels.</param>
    /// <param name="width">Width of the eye opening, corner to corner, in pixels.</param>
    /// <param name="roll">Tilt of the eye line, in radians.</param>
    /// <param name="opacity">0..1: how much the eye covers the real one.</param>
    /// <param name="rings">0..1: the rings ripple out of the pupil to their places as this rises.</param>
    /// <param name="breath">Phase of the rings' slow pulse, in turns.</param>
    /// <param name="glow">Strength of the glow; 1 is the resting glow.</param>
    public static unsafe void Draw(Mat output, Point2f center, float width, float roll, float opacity, float rings, float breath, float glow)
    {
        if (opacity <= 0.002f || width < 4) return;

        float a = width / 2f;
        float upper = a * UpperLid, lower = a * LowerLid;
        float feather = Math.Max(0.8f, a * 0.06f);
        float halfLine = Math.Max(0.5f, a * RingWidth / 2f);
        float pupil = Math.Max(1.2f, a * Pupil);
        // Rings never closer than a few pixels: a small eye shows fewer of them.
        float spacing = Math.Max(a * RingSpacing, 2.8f);

        Span<float> radii = stackalloc float[Rings];
        Span<float> strength = stackalloc float[Rings];
        for (int k = 0; k < Rings; k++)
        {
            float grow = Easing.Out((rings - k * 0.12f) / 0.45f);
            float wobble = 1f + 0.035f * MathF.Sin(MathF.Tau * (breath - k * 0.15f));
            radii[k] = (k + 1) * spacing * grow * wobble;
            strength[k] = Math.Clamp(grow * 1.6f, 0f, 1f);
        }

        float reach = a * (1f + GlowReach);
        var box = new Rect((int)MathF.Floor(center.X - reach), (int)MathF.Floor(center.Y - reach), (int)MathF.Ceiling(2 * reach) + 1, (int)MathF.Ceiling(2 * reach) + 1)
                  & new Rect(0, 0, output.Cols, output.Rows);
        if (box.Width <= 0 || box.Height <= 0) return;

        float cos = MathF.Cos(roll), sin = MathF.Sin(roll);
        float glowAmount = glow * opacity;
        long step = output.Step();
        byte* data = (byte*)output.Data;

        for (int y = box.Top; y < box.Bottom; y++)
        {
            byte* pixel = data + y * step + box.Left * 3;
            for (int x = box.Left; x < box.Right; x++, pixel += 3)
            {
                float dx = x - center.X, dy = y - center.Y;
                float u = dx * cos + dy * sin;
                float v = -dx * sin + dy * cos;

                // Glow: an elliptical halo, full inside the eye, fading out around it.
                float q = MathF.Sqrt(u * u / (a * a) + v * v / (a * a * GlowHeight * GlowHeight));
                float halo = q <= 1f ? 1f : MathF.Exp(-(q - 1f) * (q - 1f) / (GlowSpread * GlowSpread));
                float add = halo * glowAmount;

                // Almond-shaped opening: two lids meeting in pointed corners.
                float across = Math.Min(1f, MathF.Abs(u) / a);
                float lid = MathF.Pow(1f - across * across, LidCurve);
                float belowUpper = lid * upper + v, aboveLower = lid * lower - v;
                float inside = Math.Min(Math.Min(belowUpper, aboveLower), a - MathF.Abs(u));
                float cover = Math.Clamp(inside / feather + 0.5f, 0f, 1f) * opacity;

                float b = pixel[0], g = pixel[1], r = pixel[2];
                if (cover > 0)
                {
                    float radius = MathF.Sqrt(u * u + v * v);
                    float t = MathF.Pow(Math.Min(1f, radius / a), 1.3f);
                    float shade = 1f - 0.25f * Math.Clamp(1f - belowUpper / (upper * 0.8f), 0f, 1f);

                    float ink = Math.Clamp(pupil - radius + 0.5f, 0f, 1f);
                    for (int k = 0; k < Rings; k++)
                        ink = Math.Max(ink, Math.Clamp(halfLine - MathF.Abs(radius - radii[k]) + 0.5f, 0f, 1f) * strength[k]);

                    float hx = u + a * 0.3f, hy = v + a * 0.2f;
                    float shine = Math.Clamp(1f - MathF.Sqrt(hx * hx + hy * hy) / (a * Highlight), 0f, 1f);
                    shine *= shine * 0.6f;

                    b = Mix(b, Eyeball(0, t, shade, ink, shine), cover);
                    g = Mix(g, Eyeball(1, t, shade, ink, shine), cover);
                    r = Mix(r, Eyeball(2, t, shade, ink, shine), cover);
                    add *= 1f - 0.8f * cover;
                }

                pixel[0] = (byte)Math.Min(255f, b + GlowColor[0] * add * GlowLevel);
                pixel[1] = (byte)Math.Min(255f, g + GlowColor[1] * add * GlowLevel);
                pixel[2] = (byte)Math.Min(255f, r + GlowColor[2] * add * GlowLevel);
            }
        }
    }

    private static float Eyeball(int channel, float t, float shade, float ink, float shine)
    {
        float color = (Center[channel] + (Edge[channel] - Center[channel]) * t) * shade;
        color += (Ink[channel] - color) * ink;
        return color + (255f - color) * shine;
    }

    private static float Mix(float from, float to, float amount) => from + (to - from) * amount;
}
