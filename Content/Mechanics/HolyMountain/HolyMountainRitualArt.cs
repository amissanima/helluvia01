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
    private const string InnerRunes = "VITRIOL AZOTH";
    private const string OuterRunes = "SOLVE COAGULA";
    private const float GlyphSize = 31f;
    private const float GlyphOpacity = 0.88f;
    private const float GlyphSpeed = 0.10f;
    private const float OuterRadiusX = 294f;
    private const float OuterRadiusY = 178f;
    private const float OuterLiftPx = 190f;
    private const float OuterSpeed = -0.065f;
    private const float OuterOpacity = 0.64f;
    private const float StarLength = 372f;
    private const float StarThickness = 42f;
    private const float StarHaloDiameter = 940f;
    private const float CullMargin = 600f;

    private static readonly Color RuneGlow = new(210, 222, 240);
    private static readonly Color RuneCore = Color.White;
    // Normalized angular strokes: each group is x1,y1,x2,y2.
    // Glyphs are rendered from neutral textures, never pre-colored assets.
    private static readonly System.Collections.Generic.Dictionary<char, float[]> Runes = new()
    {
        ['A'] = new float[] {0,-.5f,0,.5f,0,-.45f,-.32f,-.06f,0,-.45f,.32f,-.06f,-.32f,-.06f,.32f,-.06f},
        ['C'] = new float[] {.28f,-.43f,-.24f,0,-.24f,0,.28f,.43f},
        ['G'] = new float[] {-.28f,-.44f,.28f,.44f,-.28f,.44f,.28f,-.44f,0,-.5f,0,.5f},
        ['H'] = new float[] {-.26f,-.5f,-.26f,.5f,.26f,-.5f,.26f,.5f,-.26f,-.18f,.26f,.18f},
        ['I'] = new float[] {0,-.5f,0,.5f,-.16f,-.5f,.16f,-.5f,-.16f,.5f,.16f,.5f},
        ['L'] = new float[] {0,-.5f,0,.5f,0,-.46f,.32f,-.12f},
        ['O'] = new float[] {0,-.5f,.31f,0,.31f,0,0,.5f,0,.5f,-.31f,0,-.31f,0,0,-.5f},
        ['R'] = new float[] {-.22f,-.5f,-.22f,.5f,-.22f,-.5f,.29f,-.22f,.29f,-.22f,-.22f,.03f,-.22f,.03f,.30f,.5f},
        ['S'] = new float[] {.24f,-.5f,-.23f,-.12f,-.23f,-.12f,.23f,.12f,.23f,.12f,-.24f,.5f},
        ['T'] = new float[] {0,-.5f,0,.5f,0,-.5f,-.32f,-.15f,0,-.5f,.32f,-.15f},
        ['U'] = new float[] {-.26f,-.5f,-.26f,.5f,-.26f,-.5f,.26f,-.06f,.26f,-.06f,.26f,.5f},
        ['V'] = new float[] {-.32f,-.5f,0,.5f,0,.5f,.32f,-.5f},
        ['Z'] = new float[] {-.28f,-.46f,.28f,-.46f,.28f,-.46f,-.28f,.46f,-.28f,.46f,.28f,.46f},
        ['E'] = new float[] {-.2f,-.5f,-.2f,.5f,-.2f,-.5f,.28f,-.22f,-.2f,0,.22f,.22f},
    };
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
            Lighting.AddLight(Artifact - new Vector2(0f, GlyphLiftPx), RuneGlow.ToVector3() * (0.36f + 0.10f * pulse));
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
            Disc(batch, bloom, center, RuneGlow, 420f, 0.065f);
            // Both ellipses retain projected depth, with the far orbit wider,
            // higher, fainter and moving in the opposite direction.
            DrawOrbit(batch, bloom, Artifact - new Vector2(0f, OuterLiftPx) - Main.screenPosition,
                OuterRunes, OuterRadiusX, OuterRadiusY, time * OuterSpeed + 0.32f,
                GlyphSize * 0.86f, OuterOpacity, pulse);
            DrawOrbit(batch, bloom, center, InnerRunes, GlyphRadiusX, GlyphRadiusY,
                time * GlyphSpeed, GlyphSize, GlyphOpacity, pulse);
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
            Disc(batch, bloom, center, Ivory, 92f, 0.68f + 0.16f * pulse);
        }
    }

    private static void DrawOrbit(SpriteBatch batch, Texture2D bloom, Vector2 center,
        string word, float radiusX, float radiusY, float phase, float size, float opacity, float pulse)
    {
        Texture2D stroke = EffectDrawing.SoftSharpDiamond;
        // Back half first; front half grows slightly and remains brighter.
        for (int pass = 0; pass < 2; pass++)
        for (int i = 0; i < word.Length; i++)
        {
            float angle = phase + i * MathHelper.TwoPi / word.Length;
            float sin = MathF.Sin(angle);
            if ((sin >= 0f) != (pass == 1) || !Runes.TryGetValue(word[i], out float[]? segments))
                continue;
            float depth = 0.5f + 0.5f * sin;
            Vector2 pos = center + new Vector2(MathF.Cos(angle) * radiusX, sin * radiusY);
            float scale = size * (0.78f + 0.34f * depth);
            float alpha = opacity * (0.52f + 0.48f * depth) * (0.90f + 0.10f * pulse);
            // Keep letters upright instead of turning them tangentially.
            // Their width foreshortens as they pass around the sides.
            float width = 0.62f + 0.38f * MathF.Abs(sin);
            Disc(batch, bloom, pos, RuneGlow, scale * 2.7f, alpha * 0.13f);
            for (int j = 0; j < segments.Length; j += 4)
            {
                Vector2 a = pos + new Vector2(segments[j] * width, segments[j+1]) * scale;
                Vector2 b = pos + new Vector2(segments[j+2] * width, segments[j+3]) * scale;
                Vector2 delta = b - a;
                float length = delta.Length();
                if (length < 0.1f) continue;
                float rotation = MathF.Atan2(delta.Y, delta.X);
                Vector2 mid = (a + b) * 0.5f;
                Vector2 origin = new(stroke.Width * 0.5f, stroke.Height * 0.5f);
                batch.Draw(stroke, mid, null, EffectDrawing.Emission(RuneGlow, alpha * 0.58f),
                    rotation, origin, new Vector2((length + 5f) / stroke.Width, 5.4f / stroke.Height), SpriteEffects.None, 0f);
                batch.Draw(stroke, mid, null, EffectDrawing.Emission(RuneCore, alpha),
                    rotation, origin, new Vector2((length + 2f) / stroke.Width, 2.8f / stroke.Height), SpriteEffects.None, 0f);
            }
        }
    }

    private static void Disc(SpriteBatch batch, Texture2D tex, Vector2 screen, Color color, float diameter, float opacity)
    {
        batch.Draw(tex, screen, null, EffectDrawing.Emission(color, opacity), 0f,
            new Vector2(tex.Width * 0.5f, tex.Height * 0.5f), diameter / Math.Max(tex.Width, tex.Height),
            SpriteEffects.None, 0f);
    }
}
