#nullable enable
using System;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace helluvia01.Content.Mechanics.HolyMountain;

// The Work's axial composition. Drawn in the existing ambient batch, without
// a second rendering hook or a shader that changes SpriteBatch state.
internal static class HolyMountainRitualArt
{
    internal static bool Enabled = true;
    private const int StarHeightTiles = 51;
    private const float GlyphLiftPx = 118f;
    private const float GlyphRadiusX = 185f;
    private const float GlyphRadiusY = 118f;
    private const int GlyphCount = 11;
    private const float GlyphSize = 29f;
    private const float GlyphOpacity = 0.76f;
    private const float GlyphSpeed = 0.10f;
    private const float StarLength = 186f;
    private const float StarThickness = 21f;
    private const float StarHaloDiameter = 470f;
    private const float CullMargin = 600f;

    private static readonly Color Green = new(111, 171, 105);
    private static readonly Color GreenCore = new(204, 239, 185);
    private static readonly Color Gold = new(255, 216, 151);
    private static readonly Color Ivory = new(255, 246, 218);
    private static readonly Color Dark = new(35, 30, 23);

    private static Vector2 Artifact => new(HolyMountainLayout.AzothAnchor.X * 16f + 8f,
        HolyMountainLayout.AzothAnchor.Y * 16f + 8f);
    private static Vector2 Star => new(Artifact.X, (HolyMountainLayout.FloorY - StarHeightTiles) * 16f + 8f);

    private static float Breath(float time) => 0.5f + 0.5f * MathF.Sin(time * 1.8f);
    private static bool Visible(Vector2 world)
    {
        Vector2 p = world - Main.screenPosition;
        return p.X >= -CullMargin && p.X <= Main.screenWidth + CullMargin &&
            p.Y >= -CullMargin && p.Y <= Main.screenHeight + CullMargin;
    }

    internal static void AddLighting()
    {
        if (!Enabled)
            return;
        float pulse = Breath((float)Main.GlobalTimeWrappedHourly);
        if (Visible(Artifact))
            Lighting.AddLight(Artifact - new Vector2(0f, GlyphLiftPx), Green.ToVector3() * (0.45f + 0.10f * pulse));
        if (Visible(Star))
            Lighting.AddLight(Star, Gold.ToVector3() * (0.70f + 0.16f * pulse));
    }

    internal static void Draw(SpriteBatch batch, float time)
    {
        if (!Enabled)
            return;

        float pulse = Breath(time);
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        if (Visible(Artifact))
        {
            Vector2 center = Artifact - new Vector2(0f, GlyphLiftPx) - Main.screenPosition;
            Disc(batch, bloom, center, Green, 420f, 0.10f);
            // A slow orbit, elliptical in the room's plane; no repeating
            // full-screen pattern. Lift the orbit clear of the stone dais.
            for (int i = 0; i < GlyphCount; i++)
            {
                float angle = i * MathHelper.TwoPi / GlyphCount + time * GlyphSpeed;
                Vector2 pos = center + new Vector2(MathF.Cos(angle) * GlyphRadiusX, MathF.Sin(angle) * GlyphRadiusY);
                float depth = 0.5f + 0.5f * MathF.Sin(angle);
                float size = GlyphSize * (0.82f + 0.22f * depth);
                float alpha = GlyphOpacity * (0.55f + 0.45f * depth) * (0.87f + 0.13f * pulse);
                Texture2D? glyph = EffectDrawing.GetOccultGlyph(i);
                if (glyph == null)
                    continue;
                Disc(batch, bloom, pos, Green, size * 2.7f, alpha * 0.20f);
                Disc(batch, glyph, pos, Green, size * 1.13f, alpha * 0.62f);
                Disc(batch, glyph, pos, GreenCore, size, alpha);
            }
        }

        if (Visible(Star))
        {
            Vector2 center = Star - Main.screenPosition;
            Disc(batch, bloom, center, Gold, StarHaloDiameter, 0.13f + 0.06f * pulse);
            Disc(batch, bloom, center, Ivory, StarHaloDiameter * 0.48f, 0.20f + 0.08f * pulse);
            // Reuse the existing sharp flare at a stable point in its envelope.
            // The breathing animation modulates size, rather than restarting it.
            EffectDrawing.DrawSharpCrossFlare(center, 0f, 0.17f,
                StarLength * (0.93f + 0.14f * pulse), StarThickness,
                Dark, Gold, Ivory, 0.92f, 0.72f);
            Disc(batch, bloom, center, Ivory, 46f, 0.68f + 0.16f * pulse);
        }
    }

    private static void Disc(SpriteBatch batch, Texture2D tex, Vector2 screen, Color color, float diameter, float opacity)
    {
        batch.Draw(tex, screen, null, EffectDrawing.Emission(color, opacity), 0f,
            new Vector2(tex.Width * 0.5f, tex.Height * 0.5f), diameter / Math.Max(tex.Width, tex.Height),
            SpriteEffects.None, 0f);
    }
}
