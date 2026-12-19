#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    private static readonly Color ApertureGold = new(255, 183, 84);
    private static readonly Color ApertureIvory = new(255, 239, 204);
    private static readonly Color ApertureGoldOnPaper = new(127, 68, 22);
    private static readonly Color ApertureVioletOnPaper = new(91, 29, 147);

    internal static void DrawBlackApertureLance(SpriteBatch sb, Vector2 world, Vector2 velocity, int age, int launch,
        int flightTicks, int impactAge, int impactTicks, bool hitTile, bool paper, bool compact)
    {
        Vector2 at = world - Main.screenPosition;
        Vector2 along = velocity.SafeNormalize(Vector2.UnitX);
        float angle = along.ToRotation();
        Color violet = paper ? ApertureVioletOnPaper : BlackApertureGlow.PrimaryColor;
        Color gold = paper ? ApertureGoldOnPaper : ApertureGold;
        Color ivory = paper ? ApertureInk : ApertureIvory;
        float decor = compact ? .6f : 1f;
        int flight = age - launch + 1;
        int travel = Math.Max(0, flight - Math.Max(0, impactAge - 1));
        float kick = 1f - ApertureRamp(flight, 0f, 9f);
        if (kick > .01f && !hitTile)
        {
            Vector2 origin = at - velocity * travel;
            float charge = ApertureRamp(age, 0, launch);
            float size = MathHelper.Lerp(31f, compact ? 58f : 75f, charge);
            float opacity = (.28f + .72f * charge) * kick;
            DrawApertureIris(sb, origin, size, angle + MathHelper.PiOver2, age, opacity, violet, ivory, paper);
            DrawApertureBlades(sb, origin, angle - .34f * age, size * .51f, opacity * decor, violet, gold, paper, compact);
            if (flight > 0)
            {
                ApertureMark(sb, PointedStarRay, origin, new(72f * decor, 7f), angle,
                    ApertureLight(ivory, kick * .86f, paper));
                float swell = 32f + flight * 4f;
                ApertureMark(sb, SoftShockwaveRing, origin, new(swell * .53f, swell), angle,
                    ApertureLight(gold, kick * .72f * decor, paper));
            }
        }

        if (flight <= 0)
            return;

        float ribbon = Math.Min(compact ? 87f : 139f, velocity.Length() * travel);
        float trail = 1f - ApertureRamp(impactAge, 0f, 9f);
        if (impactAge == 0)
            trail *= 1f - .85f * ApertureRamp(flight, flightTicks - 7, flightTicks);
        if (trail > .01f)
            DrawApertureLanceWake(sb, at, along, angle, impactAge == 0 ? age : age - impactAge, ribbon, trail,
                decor, violet, gold, ivory, paper, compact);
        if (impactAge > 0)
            DrawApertureLanceBurst(sb, at, along, angle, impactAge - 1f, impactTicks, hitTile, violet, gold, ivory, paper, compact);
    }

    private static void DrawApertureBlades(SpriteBatch sb, Vector2 at, float angle, float radius,
        float opacity, Color violet, Color rim, bool paper, bool compact)
    {
        int count = compact ? 6 : 8;
        for (int i = 0; i < count; i++)
        {
            float ray = angle + i * MathHelper.TwoPi / count;
            Vector2 tip = at + ray.ToRotationVector2() * radius;
            float bladeAngle = ray + .72f;
            ApertureMark(sb, SoftSharpDiamond, tip, new(radius * .77f, radius * .23f), bladeAngle,
                Surface(ApertureInk, opacity * .95f));
            ApertureMark(sb, SoftDiamondShard, tip, new(radius * .92f, 2.4f), bladeAngle,
                ApertureLight(i % 2 == 0 ? rim : violet, opacity, paper));
        }
    }

    private static void DrawApertureLanceWake(SpriteBatch sb, Vector2 at, Vector2 along, float angle, int age,
        float length, float opacity, float decor, Color violet, Color gold, Color ivory, bool paper, bool compact)
    {
        Vector2 across = new(-along.Y, along.X);
        Vector2 mid = at - along * (length * .5f);
        ApertureMark(sb, SoftBloomCircle, mid, new(length + 15f, 29f * decor), angle,
            ApertureLight(violet, opacity * .4f * decor, paper));
        ApertureMark(sb, SoftDiamondShard, mid, new(length, 6f), angle,
            ApertureLight(violet, opacity * .85f, paper));

        // The two threads cross around the shaft. Neither is part of the hitbox.
        int segments = compact ? 6 : 10;
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Vector2 previous = at;
            for (int i = 1; i <= segments; i++)
            {
                float p = i / (float)segments;
                float coil = MathF.Sin(p * 11f - age * .37f) * MathF.Sin(p * MathHelper.Pi) * 12f * sign * decor;
                Vector2 point = at - along * (p * length) + across * coil;
                float alpha = opacity * (1f - .83f * p);
                ApertureLine(sb, previous, point, 3f, Surface(ApertureInk, alpha * .65f));
                ApertureLine(sb, previous, point, sign < 0 ? 1.45f : 1.8f,
                    ApertureLight(sign < 0 ? gold : violet, alpha, paper));
                previous = point;
            }
        }

        float head = Math.Min(49f, length + 9f);
        Vector2 grip = at - along * (head * .27f);
        ApertureMark(sb, SoftSharpDiamond, grip, new(head, 18f), angle, Surface(ApertureInk, .99f * opacity));
        ApertureMark(sb, SoftDiamondShard, grip - across * 2.4f, new(head * .96f, 5.8f), angle,
            Surface(ApertureIvory, .86f * opacity));
        ApertureMark(sb, SoftDiamondShard, grip + across * 3.5f, new(head * .69f, 3.2f), angle,
            ApertureLight(gold, .83f * opacity, paper));
        ApertureMark(sb, PointedStarRay, at + along * 4f, new(24f, 3.2f), angle,
            ApertureLight(ivory, .92f * opacity, paper));
    }

    private static void DrawApertureLanceBurst(SpriteBatch sb, Vector2 at, Vector2 along, float angle, float age,
        int duration, bool hitTile, Color violet, Color gold, Color ivory, bool paper, bool compact)
    {
        float decor = compact ? .62f : 1f;
        float flash = 1f - ApertureRamp(age, 0f, 5f);
        float tail = 1f - ApertureRamp(age, 3f, duration);
        float open = ApertureRamp(age, 0f, 10f);
        // Tile strikes throw the chips back out of the surface; NPC strikes flower in both directions.
        Vector2 center = at - (hitTile ? along * 5f : Vector2.Zero);
        ApertureMark(sb, SoftBloomCircle, center, new((58f + open * 70f) * decor, 87f * decor), angle,
            ApertureLight(violet, (.36f * flash + .20f * tail) * decor, paper));
        ApertureMark(sb, PointedStarRay, center, new(110f * decor, 8f), angle + MathHelper.PiOver2,
            ApertureLight(ivory, flash, paper));
        ApertureMark(sb, PointedStarRay, center, new(91f * decor, 5f), angle,
            ApertureLight(gold, flash * .91f, paper));

        for (int i = 0; i < (compact ? 2 : 3); i++)
        {
            float t = age - i * 3f;
            if (t < 0f)
                continue;
            float alpha = 1f - ApertureRamp(t, 2f, duration - 2f);
            float remaining = 1f - MathHelper.Clamp(t / (duration - 2f), 0f, 1f);
            float width = (24f + (1f - remaining * remaining) * (92f - i * 13f)) * decor;
            Vector2 size = new(width * (i == 0 ? .54f : .74f), width);
            float tilt = angle + (i - 1) * (.98f - remaining * remaining * .42f);
            ApertureMark(sb, SoftShockwaveRing, center, size * 1.065f, tilt, Surface(ApertureInk, alpha * .78f));
            ApertureMark(sb, SoftShockwaveRing, center, size, tilt,
                ApertureLight(i == 0 ? gold : i == 1 ? violet : ivory, alpha * .90f, paper));
        }

        DrawApertureBlades(sb, center, angle + age * .19f, (10f + open * 38f) * decor, tail, violet, gold, paper, compact);
        int count = compact ? 7 : 14;
        for (int i = 0; i < count; i++)
        {
            float seed = Hash01(i * 7.823f + 4.35f);
            float ray = hitTile ? angle + MathHelper.Pi + ((i + seed) / count - .5f) * 2.8f
                : angle + (i + seed) * MathHelper.TwoPi / count;
            Vector2 piece = center + ray.ToRotationVector2() * ((14f + age * (2.2f + seed * 2.1f)) * decor);
            ApertureMark(sb, SoftDiamondShard, piece, new((9f + seed * 20f) * tail, 2.4f), ray,
                ApertureLight(i % 3 == 0 ? ivory : i % 3 == 1 ? gold : violet, tail * .8f, paper));
        }
    }
}
