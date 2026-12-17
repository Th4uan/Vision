using OpenCvSharp;

namespace Vision.Desktop.Core.Effects.Teleport.Styles;

/// <summary>
/// Paints one Rinnegan-like eye over a real one: a mid-lavender eyeball filling the whole eye opening, glowing softly
/// from within, with five thin dark purple rings evenly spaced from a small pupil out to the corners. Procedural,
/// pixel by pixel over the eye's own small patch.
/// </summary>
internal static class RinneganEye
{
    public const int Rings = 5;

    // Shape, as fractions of the half width of the eye. The pupil sits nearer the upper lid than the lower one.
    private const float UpperLid = 0.4f;
    private const float LowerLid = 0.68f;
    private const float LidCurve = 0.62f;
    private const float Pupil = 0.09f;
    private const float Outermost = 0.95f;
    private const float RingWidth = 0.2f;
    private const float RingInk = 0.6f;
    private const float MinSpacing = 2.8f;
    private const float InnerGlow = 0.22f;
    private const float BaseGlow = 0.15f;
    private const float RimGlow = 0.22f;
    private const float MaxGlow = 1.5f;
    // The edge fades in over this share of the half width; the lids and lashes, the dark pixels of the real eye
    // within this share of it, stay on top.
    private const float Feather = 0.1f;
    private const float LidReach = 0.3f;
    private const float Highlight = 0.1f;

    // B, G, R.
    private static readonly float[] Center = [222, 160, 182];
    private static readonly float[] Edge = [192, 116, 144];
    private static readonly float[] Ink = [120, 52, 88];
    private static readonly float[] PupilInk = [84, 30, 60];
    private static readonly float[] Glow = [255, 214, 232];

    /// <param name="center">Center of the eye (the pupil), in pixels.</param>
    /// <param name="width">Width of the eye opening, corner to corner, in pixels.</param>
    /// <param name="roll">Tilt of the eye line, in radians.</param>
    /// <param name="opacity">0..1: how much the eye covers the real one.</param>
    /// <param name="rings">0..1: the rings ripple out of the pupil to their places as this rises.</param>
    /// <param name="breath">Phase of the rings' slow pulse, in turns.</param>
    /// <param name="glow">Strength of the glow; 1 is the resting glow.</param>
    /// <param name="lids">
    /// The real eye as the camera saw it, the same size as <paramref name="output"/>, whose dark lids and lashes stay
    /// on top of the painted eye; <paramref name="output"/> itself when it hasn't been painted over.
    /// </param>
    public static unsafe void Draw(Mat output, Mat lids, Point2f center, float width, float roll, float opacity, float rings, float breath, float glow)
    {
        if (opacity <= 0.002f || width < 4) return;

        float a = width / 2f;
        float upper = a * UpperLid, lower = a * LowerLid;
        float feather = Math.Max(1.2f, a * Feather);
        float pupil = Math.Max(1.2f, a * Pupil);
        // Evenly spaced out to the corners, but never closer than a few pixels: a small eye shows fewer rings.
        float spacing = Math.Max(a * (Outermost - Pupil) / Rings, MinSpacing);
        float halfLine = Math.Max(0.45f, spacing * RingWidth / 2f);

        Span<float> radii = stackalloc float[Rings];
        Span<float> strength = stackalloc float[Rings];
        for (int k = 0; k < Rings; k++)
        {
            float grow = Easing.Out((rings - k * 0.12f) / 0.45f);
            float wobble = 1f + 0.035f * MathF.Sin(MathF.Tau * (breath - k * 0.15f));
            radii[k] = (pupil + (k + 1) * spacing) * grow * wobble;
            strength[k] = Math.Clamp(grow * 1.6f, 0f, 1f) * RingInk;
        }

        var box = Bounds(center, width) & new Rect(0, 0, output.Cols, output.Rows);
        if (box.Width <= 0 || box.Height <= 0) return;

        float cos = MathF.Cos(roll), sin = MathF.Sin(roll);
        // A small, distant eye glows less, or it washes out to white.
        float glowAmount = Math.Min(glow, MaxGlow) * opacity * Math.Min(1f, a / 20f);
        long step = output.Step();
        byte* data = (byte*)output.Data;
        long lidStep = lids.Step();
        byte* lidData = (byte*)lids.Data;

        for (int y = box.Top; y < box.Bottom; y++)
        {
            byte* pixel = data + y * step + box.Left * 3;
            byte* real = lidData + y * lidStep + box.Left * 3;
            for (int x = box.Left; x < box.Right; x++, pixel += 3, real += 3)
            {
                float dx = x - center.X, dy = y - center.Y;
                float u = dx * cos + dy * sin;
                float v = -dx * sin + dy * cos;

                // Almond-shaped opening: two lids meeting in pointed corners; inside is roughly the distance in.
                float across = Math.Min(1f, MathF.Abs(u) / a);
                float lid = MathF.Pow(1f - across * across, LidCurve);
                float belowUpper = lid * upper + v, aboveLower = lid * lower - v;
                float inside = Math.Min(Math.Min(belowUpper, aboveLower), a - MathF.Abs(u));
                // Fades in from just outside the lids to a little inside them.
                float cover = Easing.Smooth(inside / (2f * feather) + 0.25f);
                if (cover <= 0) continue;

                // Lids and lashes stay on top: near the edge, the darker the real pixel, the more of it shows.
                float b = pixel[0], g = pixel[1], r = pixel[2];
                float luma = 0.114f * real[0] + 0.587f * real[1] + 0.299f * real[2];
                float lidZone = 1f - Math.Clamp(inside / (a * LidReach), 0f, 1f);
                float lash = Math.Clamp((100f - luma) / 60f, 0f, 1f) * lidZone;
                cover *= (1f - lash) * opacity;

                float radius = MathF.Sqrt(u * u + v * v);
                float t = MathF.Pow(Math.Min(1f, radius / a), 1.3f);
                // The upper lid and lashes cast a soft shadow over the top of the eye.
                float under = 1f - Math.Clamp(belowUpper / (upper * 0.7f), 0f, 1f);
                float shade = 1f - 0.5f * under * under;

                // Lit from within: brightest around the pupil.
                float within = 1f - Math.Min(1f, radius / a);
                float light = InnerGlow * within * within * glowAmount;
                // And a faint lavender glow over the eyeball, a little stronger just inside its rim.
                float nearRim = Math.Clamp(inside / feather, 0f, 1f) * (1f - Math.Clamp(inside / (a * LidReach), 0f, 1f));
                float rimGlow = (BaseGlow + RimGlow * nearRim) * glowAmount;

                float dot = Math.Clamp(pupil - radius + 0.5f, 0f, 1f);
                float ink = 0f;
                for (int k = 0; k < Rings; k++)
                    ink = Math.Max(ink, Math.Clamp(halfLine - MathF.Abs(radius - radii[k]) + 0.5f, 0f, 1f) * strength[k]);
                ink *= Math.Clamp(inside / (1.5f * feather), 0f, 1f);

                float hx = u + a * 0.3f, hy = v + a * 0.2f;
                float shine = Math.Clamp(1f - MathF.Sqrt(hx * hx + hy * hy) / (a * Highlight), 0f, 1f);
                shine *= shine * 0.4f;

                b = Mix(b, Eyeball(0, t, shade, light, rimGlow, ink, dot, shine), cover);
                g = Mix(g, Eyeball(1, t, shade, light, rimGlow, ink, dot, shine), cover);
                r = Mix(r, Eyeball(2, t, shade, light, rimGlow, ink, dot, shine), cover);
                pixel[0] = (byte)Math.Clamp(b, 0f, 255f);
                pixel[1] = (byte)Math.Clamp(g, 0f, 255f);
                pixel[2] = (byte)Math.Clamp(r, 0f, 255f);
            }
        }
    }

    /// <summary>The pixels an eye of this size at <paramref name="center"/> may paint, unclipped.</summary>
    public static Rect Bounds(Point2f center, float width)
    {
        float reach = width / 2f + 2;
        return new Rect((int)MathF.Floor(center.X - reach), (int)MathF.Floor(center.Y - reach), (int)MathF.Ceiling(2 * reach) + 1, (int)MathF.Ceiling(2 * reach) + 1);
    }

    private static float Eyeball(int channel, float t, float shade, float light, float glow, float ink, float dot, float shine)
    {
        float color = (Center[channel] + (Edge[channel] - Center[channel]) * t) * shade;
        color += (Glow[channel] - color) * glow;
        color += (255f - color) * light;
        color += (Ink[channel] - color) * ink;
        color += (PupilInk[channel] - color) * dot;
        return color + (255f - color) * shine;
    }

    private static float Mix(float from, float to, float amount) => from + (to - from) * amount;
}
