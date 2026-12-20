using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    private static void MinaTellStroke(SpriteBatch sb, Vector2 a, Vector2 b, float width, Color color)
    {
        Vector2 delta = b - a;
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        sb.Draw(pixel, a, null, color, delta.ToRotation(), new Vector2(0f, pixel.Height * 0.5f),
            new Vector2(delta.Length() / pixel.Width, width / pixel.Height), SpriteEffects.None, 0f);
    }

    internal const int MinaDashHitRayTicks = 13;

    // Relative to the blow: lead with longer rays, counterweight with shorter reverse splinters.
    private static readonly (float Angle, float Length, bool Forked)[] MinaDashHitRays =
    [
        (-0.43f, 228f, false), (0.54f, 206f, true), (0.13f, 179f, false),
        (-1.08f, 150f, true), (1.23f, 126f, false), (-1.97f, 92f, false),
        (2.34f, 130f, true), (-2.82f, 118f, false), (2.95f, 81f, false)
    ];

    internal static void DrawMinaDashHitRays(SpriteBatch sb, Vector2 center, float angle, int age)
    {
        float t = age / (float)MinaDashHitRayTicks;
        float alpha = 1f - MathHelper.SmoothStep(0f, 1f, t);
        float extent = MathHelper.SmoothStep(0.72f, 1f, Math.Min(age / 4f, 1f));
        Vector2 origin = center - Main.screenPosition;
        Color ink = Surface(new Color(40, 4, 26), alpha * 0.94f);
        Color ruby = Surface(new Color(255, 61, 105), alpha * 0.95f);
        Color core = Surface(new Color(255, 238, 222), alpha);
        float root = 24f + 42f * t * t; // Leave the victim legible as the fragments fly out.

        void LightningSegment(Vector2 a, Vector2 b, float width)
        {
            MinaTellStroke(sb, a, b, width + 1.8f, ink);
            MinaTellStroke(sb, a, b, width, core);
        }

        foreach (var ray in MinaDashHitRays)
        {
            Vector2 axis = (angle + ray.Angle).ToRotationVector2();
            Vector2 start = origin + axis * root;
            Vector2 end = origin + axis * (ray.Length * extent + 38f * t);
            if (!ray.Forked)
            {
                DrawBeamSegment(sb, start, end, 4.3f, ink);
                DrawBeamSegment(sb, start, end, 2.9f, ruby);
                DrawBeamSegment(sb, start, Vector2.Lerp(start, end, 0.86f), 1.65f, core);
                continue;
            }

            Vector2 normal = new(-axis.Y, axis.X);
            float side = MathF.Sign(ray.Angle);
            Vector2 a = Vector2.Lerp(start, end, 0.33f) + normal * (8f * side);
            Vector2 b = Vector2.Lerp(start, end, 0.55f) - normal * (5f * side);
            Vector2 c = Vector2.Lerp(start, end, 0.78f) + normal * (5f * side);
            LightningSegment(start, a, 2.15f);
            LightningSegment(a, b, 1.9f);
            LightningSegment(b, c, 1.65f);
            LightningSegment(c, end, 1.2f);
            Vector2 fork = a + axis * 19f + normal * (17f * side);
            LightningSegment(a, fork, 1.25f);
            MinaTellStroke(sb, fork, fork + axis * 16f + normal * (9f * side), 1.25f, ruby);
        }
    }

    // Readable even over bright lasers: ruby silhouette, white pin, and one contracting clock.
    // All sizes are world pixels; the same mark can be drawn in output space for an offscreen Mina.
    internal static void DrawMinaPalmWarning(SpriteBatch sb, Vector2 at, float progress, float scale = 1f)
    {
        float t = Math.Clamp(progress, 0f, 1f);
        float onset = MathF.Pow(1f - t, 9f);
        float imminent = MathHelper.SmoothStep(0f, 1f, Math.Clamp((t - 0.72f) / 0.28f, 0f, 1f));
        float length = (87f + 32f * onset + 22f * imminent) * scale;
        float thickness = (9f + 3f * imminent) * scale;
        Texture2D flare = SoftSharpDiamond, glow = SoftBloomCircle, ring = SoftShockwaveRing;
        Color ruby = new(255, 22, 56), pink = new(255, 100, 118), ink = new(33, 3, 17);
        sb.Draw(glow, at, null, Emission(ruby, 0.45f + 0.18f * onset), 0f,
            glow.Size() * 0.5f, (90f + 25f * onset) * scale / glow.Width, SpriteEffects.None, 0f);
        float diameter = MathHelper.Lerp(125f, 35f, t) * scale;
        sb.Draw(ring, at, null, Emission(ruby, 0.72f), 0f, ring.Size() * 0.5f, diameter / ring.Width, SpriteEffects.None, 0f);
        for (int i = 0; i < 2; i++)
        {
            float angle = i * MathHelper.PiOver2;
            float arm = i == 0 ? length : length * 0.82f;
            Vector2 size = new Vector2(arm, thickness) / flare.Size();
            sb.Draw(flare, at, null, Surface(ink, 0.93f), angle, flare.Size() * 0.5f,
                size * new Vector2(1.03f, 1.75f), SpriteEffects.None, 0f);
            sb.Draw(flare, at, null, Emission(ruby, 1f), angle, flare.Size() * 0.5f, size, SpriteEffects.None, 0f);
            sb.Draw(flare, at, null, Emission(pink, 0.94f), angle, flare.Size() * 0.5f,
                size * new Vector2(0.78f, 0.55f), SpriteEffects.None, 0f);
            sb.Draw(flare, at, null, Emission(Color.White, 0.97f), angle, flare.Size() * 0.5f,
                size * new Vector2(0.32f, 0.26f), SpriteEffects.None, 0f);
        }
    }

    internal static void DrawMinaDashTell(SpriteBatch sb, Vector2 at, Vector2 axis, bool palm)
    {
        Color ink = Surface(new Color(16, 9, 24), 0.74f);
        if (palm)
        {
            Color gold = Surface(new Color(255, 226, 163), 0.85f);
            Texture2D diamond = SoftSharpDiamond;
            Vector2 origin = diamond.Size() * 0.5f;
            float angle = axis.ToRotation();
            sb.Draw(diamond, at, null, ink, angle, origin, new Vector2(11f, 8f) / diamond.Size(), SpriteEffects.None, 0f);
            sb.Draw(diamond, at, null, gold, angle, origin, new Vector2(8f, 5f) / diamond.Size(), SpriteEffects.None, 0f);
        }
        else
        {
            Color lilac = Surface(new Color(202, 168, 235), 0.72f);
            MinaTellStroke(sb, at - axis * 5f, at - axis * 2f, 2.8f, ink);
            MinaTellStroke(sb, at + axis * 2f, at + axis * 5f, 2.8f, ink);
            MinaTellStroke(sb, at - axis * 5f, at - axis * 2f, 1.2f, lilac);
            MinaTellStroke(sb, at + axis * 2f, at + axis * 5f, 1.2f, lilac);
        }
    }

    // Stroke pairs in local pixel coordinates; authored to hold their shapes at native size.
    private static readonly Vector4[][] MinaRefugeMarks =
    {
        new Vector4[] { new(-6, 4, 0, -7), new(0, -7, 6, 4), new(6, 4, -6, 4), new(0, 1, 0, 8) },
        new Vector4[] { new(0, -8, 0, 7), new(-6, -5, -3, 0), new(-3, 0, 3, 0), new(3, 0, 6, -5) },
        new Vector4[] { new(-6, 1, 0, -5), new(0, -5, 6, 1), new(6, 1, 0, 6), new(0, 6, -6, 1), new(0, -1, 0, 3) },
        new Vector4[] { new(5, -6, -2, -6), new(-2, -6, -6, 0), new(-6, 0, -2, 6), new(-2, 6, 5, 6), new(-2, 0, 5, 0) },
        new Vector4[] { new(-5, -6, 5, -6), new(-5, 6, 5, 6), new(-5, -6, 4, 6), new(5, -6, -4, 6) },
        new Vector4[] { new(-5, -7, -5, 7), new(-5, -1, 5, -7), new(-5, 3, 5, -3), new(5, -7, 5, 4) },
        new Vector4[] { new(-6, -2, 0, -7), new(0, -7, 6, -2), new(-6, 4, 0, -1), new(0, -1, 6, 4), new(0, 2, 0, 8) },
        new Vector4[] { new(-6, -6, 6, 6), new(6, -6, -6, 6), new(0, -8, 0, 8), new(-4, 0, 4, 0) }
    };

    internal static void DrawMinaRefugeGlyphs(SpriteBatch sb, Vector2 center, float radius, int age, float presence)
    {
        const float glyphScale = 2.25f;
        for (int i = 0; i < MinaRefugeMarks.Length; i++)
        {
            float phase = ((age + i * 47) % 128) / 128f;
            float glow = MathF.Max(0f, MathF.Sin(MathHelper.Pi * Math.Clamp((phase - 0.10f) / 0.80f, 0f, 1f)));
            float alpha = glow * glow * presence;
            if (alpha < 0.025f) continue;

            float angle = 0.19f + i * MathHelper.TwoPi / MinaRefugeMarks.Length + age * 0.0036f;
            float distance = radius * 1.65f + 9f * MathF.Sin(i * 2.4f + age * 0.021f);
            Vector2 point = center + angle.ToRotationVector2() * distance;
            Vector2 axis = (0.24f * MathF.Sin(angle)).ToRotationVector2();
            Vector2 vertical = new(-axis.Y, axis.X);
            Color chalk = Surface(Color.White, 0.86f * alpha);
            foreach (Vector4 stroke in MinaRefugeMarks[i])
            {
                Vector2 a = point + (axis * stroke.X + vertical * stroke.Y) * glyphScale;
                Vector2 b = point + (axis * stroke.Z + vertical * stroke.W) * glyphScale;
                MinaTellStroke(sb, a, b, 2.65f, chalk);
            }
        }
    }

    internal static void DrawMinaRefugeRim(SpriteBatch sb, Vector2 center, float radius, float urgency, float presence)
    {
        if (presence <= 0.01f) return;
        float width = MathHelper.Lerp(1.35f, 2.25f, urgency);
        Color ink = Surface(new Color(18, 8, 20), presence * MathHelper.Lerp(0.65f, 0.98f, urgency));
        Color chalk = Surface(Color.White, presence * MathHelper.Lerp(0.72f, 1f, urgency));
        const int segments = 112;
        Vector2 previous = center + new Vector2(radius, 0f);
        for (int i = 1; i <= segments; i++)
        {
            Vector2 next = center + (i * MathHelper.TwoPi / segments).ToRotationVector2() * radius;
            // A small overlap keeps the corners connected at reduced zoom.
            Vector2 overlap = (next - previous).SafeNormalize(Vector2.UnitX) * 0.5f;
            MinaTellStroke(sb, previous - overlap, next + overlap, width + 2.8f, ink);
            previous = next;
        }
        previous = center + new Vector2(radius, 0f);
        for (int i = 1; i <= segments; i++)
        {
            Vector2 next = center + (i * MathHelper.TwoPi / segments).ToRotationVector2() * radius;
            Vector2 overlap = (next - previous).SafeNormalize(Vector2.UnitX) * 0.5f;
            MinaTellStroke(sb, previous - overlap, next + overlap, width, chalk);
            previous = next;
        }

        // Engraving is on the danger side and points into the quiet side. Never draw a second boundary.
        for (int i = 0; i < 8; i++)
        {
            Vector2 outward = ((i + 0.5f) * MathHelper.PiOver4).ToRotationVector2();
            Vector2 tip = center + outward * (radius + 5f);
            DrawMinaRefugeChevron(sb, tip, -outward, 6f + 3f * urgency, presence * (0.48f + 0.40f * urgency));
        }
    }

    internal static void DrawMinaRefugeChevron(SpriteBatch sb, Vector2 tip, Vector2 direction, float length, float alpha)
    {
        Color outline = Surface(new Color(18, 8, 20), 0.94f * alpha);
        Color white = Surface(Color.White, alpha);
        for (int i = -1; i <= 1; i += 2)
        {
            Vector2 tail = tip - direction.RotatedBy(0.53f * i) * length;
            MinaTellStroke(sb, tail, tip, 4.4f, outline);
            MinaTellStroke(sb, tail, tip, 1.8f, white);
        }
    }
}
