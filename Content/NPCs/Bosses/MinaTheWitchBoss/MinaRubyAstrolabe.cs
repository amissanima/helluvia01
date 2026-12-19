using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

public sealed partial class MinaAmuletWardOrbProjectile
{
    // The brightness maximum of SoftShockwaveRing is at 0.84 of the texture radius.
    private const float Front = 0.84f;
    private static readonly Color Pearl = new(255, 232, 238);

    private static void Hairline(SpriteBatch sb, Vector2 a, Vector2 b, float width, float energy)
    {
        Vector2 d = b - a;
        float length = d.Length();
        if (length < 0.5f || energy <= 0.005f) return;
        Texture2D tex = EffectDrawing.SoftBeamRibbon;
        Vector2 pivot = new(0f, tex.Height * 0.5f);
        float angle = d.ToRotation();
        sb.Draw(tex, a, null, EffectDrawing.Emission(Ruby, energy * 0.42f), angle, pivot,
            new Vector2(length / tex.Width, 8f * width / tex.Height), SpriteEffects.None, 0f);
        sb.Draw(tex, a, null, EffectDrawing.Emission(Pearl, energy), angle, pivot,
            new Vector2(length / tex.Width, 2.65f * width / tex.Height), SpriteEffects.None, 0f);
    }

    private static void Meridian(SpriteBatch sb, Vector2 center, float radius, float tilt, float spin,
        float alpha, int segments, bool marks)
    {
        Vector2 x = spin.ToRotationVector2() * radius;
        Vector2 y = new Vector2(-x.Y, x.X) * tilt;
        Vector2 prev = center + x;
        for (int k = 1; k <= segments; k++)
        {
            float a = MathHelper.TwoPi * k / segments;
            Vector2 offset = x * MathF.Cos(a) + y * MathF.Sin(a);
            Vector2 next = center + offset;
            float facing = 0.61f + 0.34f * MathF.Sin(a);
            Hairline(sb, prev, next, 1.05f, alpha * facing);
            if (marks && k % 3 == 0)
            {
                float len = k % 12 == 0 ? 0.12f : 0.044f;
                Hairline(sb, next - offset * len, next + offset * len * 0.28f, 1.2f, alpha);
            }
            prev = next;
        }
    }

    private static void RimDischarge(SpriteBatch sb, Vector2 p, Vector2 x, Vector2 y,
        float phase, float strength, int clock, float scale)
    {
        // Two short arcs advance around the same projected ellipse as the light.
        // A stable two-tick seed lets the channel flicker without frame-rate-dependent noise.
        for (int n = 0; n < 2; n++)
        {
            float head = phase + n * MathHelper.Pi;
            float pulse = 0.56f + 0.44f * MathF.Sin(clock * 0.57f + n * 2.1f);
            if (pulse < 0.10f) continue;
            Vector2 prev = p + x * MathF.Cos(head) + y * MathF.Sin(head);
            for (int k = 1; k <= 17; k++)
            {
                float t = k / 17f;
                float angle = head - 0.86f * t;
                Vector2 axis = x * MathF.Cos(angle) + y * MathF.Sin(angle);
                float noise = MathF.Sin(k * 37.3f + (clock / 2) * 13.77f + n * 4.7f);
                Vector2 normal = axis.SafeNormalize(Vector2.UnitX);
                Vector2 tip = p + axis + normal * (noise * 12f * scale * MathF.Sin(MathHelper.Pi * t));
                float opacity = strength * pulse * (1f - 0.65f * t);
                Hairline(sb, prev, tip, 3.6f * scale, opacity);
                MinaTheWitchBoss.Stroke(sb, prev, tip, 3.8f * scale, Color.Black * Unit(opacity * 1.7f));
                if (k % 5 == 0)
                {
                    Vector2 fork = tip + normal.RotatedBy(noise) * (18f * scale * MathF.Sign(noise));
                    Hairline(sb, tip, fork, 1.7f * scale, opacity);
                    MinaTheWitchBoss.Stroke(sb, tip, fork, 1.75f * scale, Color.Black * opacity);
                }
                prev = tip;
            }
        }
    }

    private static void EngraveWave(SpriteBatch sb, Vector2 p, float diameter, float depth,
        float angle, float opacity, int clock, int band, bool wide)
    {
        if (opacity < 0.045f) return;
        float r = diameter * Front * 0.5f;
        Vector2 x = angle.ToRotationVector2() * r;
        Vector2 y = new Vector2(-x.Y, x.X) * depth;
        float spin = clock * (band % 2 == 0 ? 0.027f : -0.032f) + band * 1.91f;
        // Projected axes and crossed chords share the ring's basis.
        Vector2 u = x * MathF.Cos(spin) + y * MathF.Sin(spin);
        Vector2 v = y * MathF.Cos(spin) - x * MathF.Sin(spin);
        float fine = opacity * (wide ? 0.52f : 0.76f);
        Hairline(sb, p - u, p + u, 1f, fine);
        Hairline(sb, p - v, p + v, 1f, fine);
        Hairline(sb, p + u, p + v, 0.88f, fine * 0.66f);
        Hairline(sb, p - v, p - u, 0.88f, fine * 0.66f);
        if (wide)
            Meridian(sb, p, r, depth, angle, opacity * 0.85f, 96, true);
        if (wide || r > 55f)
            RimDischarge(sb, p, x, y, spin + clock * 0.084f, opacity, clock, Math.Clamp(r / 145f, 0.46f, 1.5f));

        int count = wide ? 12 : 4;
        for (int k = 0; k < count; k++)
        {
            int tick = (clock + k * 7 + band * 13) % 23;
            if (tick >= 6) continue;
            float a = spin + MathHelper.TwoPi * k / count;
            Vector2 star = p + x * MathF.Cos(a) + y * MathF.Sin(a);
            float flare = 1f - tick / 6f;
            flare *= flare;
            EffectDrawing.DrawSharpCrossFlare(star, angle + a, 0.15f,
                (wide ? 119f : 54f) * (0.44f + flare), 4f + 7f * flare,
                Blood, Pearl, Color.White, opacity * flare * 1.32f, 0.78f);
        }
    }

    private static void DrawAstrolabe(SpriteBatch sb, Vector2 p, int clock, float radius, float energy)
    {
        float spin = clock * 0.026f;
        Meridian(sb, p, radius, 1f, spin, energy, 48, true);
        Meridian(sb, p, radius * 1.08f, 1f, -spin, energy * 0.56f, 48, false);
        for (int k = 0; k < 3; k++)
        {
            float angle = k * MathHelper.Pi / 3f + spin * (k == 1 ? -1.32f : 0.78f);
            float tilt = 0.31f + 0.19f * MathF.Sin(spin * 1.7f + k);
            Meridian(sb, p, radius * 1.24f, tilt, angle, energy, 36, false);
            Vector2 arm = angle.ToRotationVector2() * (radius * 1.24f);
            Hairline(sb, p - arm, p + arm, 1.18f, energy * 0.82f);
            EffectDrawing.DrawSharpCrossFlare(p + arm, angle, 0.15f, 38f, 5f, Blood, Ruby, Color.White, energy);
        }
    }
}
