using System;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace helluvia01.Content.Mechanics.HolyMountain;

// The surviving sanctuary relic. A single composition, not a repeated pattern.
// Called inside the existing ambient SpriteBatch; no render targets or new assets.
internal static class HolyMountainSanctuaryArt
{
    internal static bool Enabled = true;

    private const int RelicHeightTiles = 38;
    private const float OuterDiameter = 322f;
    private const float InnerDiameter = 214f;
    private const float CoreDiameter = 82f;
    private const float RayLength = 326f;
    private const float RayWidth = 38f;
    private const float BloomOpacity = 0.26f;
    private const float RingOpacity = 0.44f;
    private const int MoteCount = 24;
    private const float CullMargin = 540f;
    private static readonly Color Gold = new(241, 187, 103);
    private static readonly Color Ivory = new(255, 239, 201);
    private static readonly Color Amber = new(181, 112, 49);

    private static Vector2 Center => new(
        HolyMountainLayout.SanctuaryDaisCenter.X * 16f + 8f,
        (HolyMountainLayout.FloorY - RelicHeightTiles) * 16f + 8f);

    internal static void AddLighting()
    {
        if (!Enabled || !Visible(Center))
            return;

        int x = HolyMountainLayout.SanctuaryDaisCenter.X;
        int y = HolyMountainLayout.FloorY - RelicHeightTiles;
        for (int offset = -8; offset <= 8; offset += 4)
        {
            Light(x + offset, y, 0.86f - Math.Abs(offset) * 0.045f);
            Light(x, y + offset, 0.68f - Math.Abs(offset) * 0.035f);
        }
        Light(x, y + 16, 0.60f);
        Light(x, y + 24, 0.45f);
    }

    private static void Light(int x, int y, float strength)
    {
        if (WorldGen.InWorld(x, y, 4) && !Main.tile[x, y].HasTile)
            Lighting.AddLight(x, y, strength, strength * 0.77f, strength * 0.48f);
    }

    internal static void Draw(SpriteBatch batch, float time)
    {
        Vector2 center = Center;
        if (!Enabled || !Visible(center))
            return;

        float breath = 0.94f + 0.06f * MathF.Sin(time * 1.15f);
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D rune = EffectDrawing.SeraphicRuneRing;
        Texture2D enso = EffectDrawing.CalligraphyEnsoRing;
        Texture2D shock = EffectDrawing.SoftShockwaveRing;
        Texture2D beam = EffectDrawing.SoftBeamRibbon;

        // Diffuse warm atmosphere beneath the sharp engraving.
        Disc(batch, bloom, center, Amber, 480f, BloomOpacity * 0.65f, 0f);
        Disc(batch, bloom, center, Gold, 248f * breath, BloomOpacity, 0f);

        // Three tapering shafts point down to the relief altar.
        for (int side = -1; side <= 1; side++)
        {
            Vector2 origin = center + new Vector2(side * 66f, 174f);
            float rotation = MathHelper.PiOver2 - side * 0.26f;
            DrawRibbon(batch, beam, origin, Gold, RayLength,
                side == 0 ? RayWidth * 1.6f : RayWidth,
                (side == 0 ? 0.16f : 0.075f) * breath, rotation);
        }

        // The outer engraving moves almost imperceptibly; the inner ring
        // counter-rotates. Two fine concentric rims keep the silhouette legible.
        Disc(batch, shock, center, Amber, OuterDiameter + 28f, 0.18f, 0f);
        Disc(batch, rune, center, Gold, OuterDiameter, RingOpacity, time * 0.055f);
        Disc(batch, shock, center, Ivory, InnerDiameter + 24f, 0.24f, 0f);
        Disc(batch, enso, center, Ivory, InnerDiameter, RingOpacity * 0.72f, -time * 0.10f);

        // Cardinal inlays and a luminous, diamond-shaped heart.
        for (int i = 0; i < 4; i++)
        {
            float angle = MathHelper.PiOver2 * i;
            Vector2 dir = new(MathF.Cos(angle), MathF.Sin(angle));
            Vector2 point = center + dir * (OuterDiameter * 0.5f + 10f);
            Disc(batch, bloom, point, Gold, 24f, 0.42f, 0f);
            DrawRibbon(batch, beam, point, Ivory, 28f, 4f, 0.65f, angle);
        }
        DrawRibbon(batch, beam, center, Gold, 146f, 16f, 0.32f, MathHelper.PiOver2);
        DrawRibbon(batch, beam, center, Ivory, 94f, 8f, 0.47f, 0f);
        Disc(batch, bloom, center, Gold, CoreDiameter * 1.8f, 0.42f * breath, 0f);
        Disc(batch, bloom, center, Ivory, CoreDiameter * breath, 0.78f, 0f);
        DrawRibbon(batch, beam, center, Ivory, 62f, 8f, 0.80f, MathHelper.PiOver4);
        DrawRibbon(batch, beam, center, Ivory, 62f, 8f, 0.80f, -MathHelper.PiOver4);

        // Deterministic orbiting fragments; no Dust allocation or Main.rand use.
        for (int i = 0; i < MoteCount; i++)
        {
            float phase = i * 2.3999632f;
            float radius = 106f + (i % 5) * 14f;
            float angle = phase + time * (0.065f + (i % 3) * 0.012f);
            Vector2 point = center + new Vector2(MathF.Cos(angle) * radius,
                MathF.Sin(angle) * radius * 0.88f);
            float flicker = 0.5f + 0.5f * MathF.Sin(time * 1.6f + phase);
            Disc(batch, bloom, point, i % 4 == 0 ? Ivory : Gold,
                7f + flicker * 8f, 0.10f + flicker * 0.28f, 0f);
        }
    }

    private static bool Visible(Vector2 world)
    {
        Vector2 p = world - Main.screenPosition;
        return p.X >= -CullMargin && p.Y >= -CullMargin &&
            p.X <= Main.screenWidth + CullMargin && p.Y <= Main.screenHeight + CullMargin;
    }

    private static void Disc(SpriteBatch batch, Texture2D tex, Vector2 world, Color tint,
        float diameter, float opacity, float rotation)
    {
        batch.Draw(tex, world - Main.screenPosition, null, EffectDrawing.Emission(tint, opacity),
            rotation, new Vector2(tex.Width, tex.Height) * 0.5f,
            diameter / tex.Width, SpriteEffects.None, 0f);
    }

    private static void DrawRibbon(SpriteBatch batch, Texture2D tex, Vector2 world, Color tint,
        float length, float width, float opacity, float rotation)
    {
        batch.Draw(tex, world - Main.screenPosition, null, EffectDrawing.Emission(tint, opacity),
            rotation, new Vector2(tex.Width, tex.Height) * 0.5f,
            new Vector2(length / tex.Width, width / tex.Height), SpriteEffects.None, 0f);
    }
}
