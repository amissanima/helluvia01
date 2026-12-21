#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    private readonly record struct DeepSkyPalette(Color Void, Color Indigo, Color Blue, Color Teal, Color Crimson, Color Copper);

    private static readonly DeepSkyPalette RubyDeepSky = new(
        Void: new Color(3, 5, 10),
        Indigo: new Color(28, 32, 58),
        Blue: new Color(38, 79, 122),
        Teal: new Color(41, 120, 126),
        Crimson: new Color(111, 42, 55),
        Copper: new Color(153, 91, 56));

    // Cool pearl fallback for installations which have not built MinaIvorySanctum.fxb yet.
    private static readonly DeepSkyPalette IvoryDeepSky = new(
        Void: new Color(8, 12, 23), Indigo: new Color(33, 48, 77),
        Blue: new Color(75, 117, 153), Teal: new Color(122, 175, 193),
        Crimson: new Color(104, 100, 86), Copper: new Color(178, 165, 126));

    internal static readonly BurningShockwaveProfile MinaDeepSkyOpeningWave = BurningShockwaveProfile.SolarCrimson with
    {
        CoreColor = new Color(146, 166, 184),
        MidColor = new Color(63, 109, 124),
        TrailColor = new Color(112, 58, 34),
        EdgeThicknessPx = 11f,
        TrailLengthPx = 118f
    };

    private const string MinaDeepSkyAsset = "helluvia01/Content/Effects/MinaDeepSky";

    internal static void DrawMinaRubyCanopyThread(SpriteBatch sb, Vector2 a, Vector2 b, float bow,
        float opacity, Rectangle view)
    {
        Vector2 chord = b - a;
        float length = chord.Length();
        if (length < 2f) return;

        Vector2 normal = new Vector2(-chord.Y, chord.X) / length;
        Vector2 mid = (a + b) * 0.5f + normal * (Math.Min(length * 0.25f, 72f) * bow);
        // The quadratic stays inside the hull of its endpoints and control point;
        // a thread crossing a screen edge survives even if both nodes are outside.
        Vector2 low = Vector2.Min(Vector2.Min(a, b), mid), high = Vector2.Max(Vector2.Max(a, b), mid);
        if (high.X < view.Left || low.X > view.Right || high.Y < view.Top || low.Y > view.Bottom)
            return;

        Texture2D ribbon = SoftBeamRibbon;
        Vector2 pivot = new(0f, ribbon.Height * 0.5f);
        Color rose = Emission(new Color(172, 55, 85), opacity * 0.36f);
        const int steps = 6;
        Vector2 prev = a;
        for (int i = 1; i <= steps; i++)
        {
            float t = i / (float)steps, u = 1f - t;
            Vector2 next = (u * u) * a + (2f * u * t) * mid + (t * t) * b;
            Vector2 step = next - prev;
            sb.Draw(ribbon, prev, null, rose, MathF.Atan2(step.Y, step.X), pivot,
                new Vector2((step.Length() + 0.45f) / ribbon.Width, 3.4f / ribbon.Height), SpriteEffects.None, 0f);
            prev = next;
        }
    }

    internal static void DrawMinaRubyCanopyNode(SpriteBatch sb, Vector2 point, float opacity)
    {
        Texture2D halo = SoftBloomCircle, stone = SoftSharpDiamond;
        sb.Draw(halo, point, null, Emission(new Color(185, 31, 67), 0.38f * opacity), 0f,
            halo.Size() * 0.5f, 20f / halo.Width, SpriteEffects.None, 0f);
        sb.Draw(stone, point, null, Emission(new Color(220, 98, 122), 0.64f * opacity), 0f,
            stone.Size() * 0.5f, 7.2f / stone.Width, SpriteEffects.None, 0f);
    }

    // Uses the shared bytecode cache and its graphics-thread disposal. The only
    // texture bound here is Terraria's MagicPixel; there are no owned textures.
    internal static bool DrawMinaDeepSky(SpriteBatch sb, Vector2 origin, float radius, Viewport target,
        Vector2 visibleSize, Vector2 playerPixel, float stretch, bool ivory = false, float opacity = 1f)
    {
        if (Main.dedServ || target.Width < 1 || target.Height < 1 || visibleSize.X < 1 || visibleSize.Y < 1)
            return false;

        if (GetShader(MinaDeepSkyAsset) is not { } shader)
            return false;

        DeepSkyPalette palette = ivory ? IvoryDeepSky : RubyDeepSky;
        shader.CurrentTechnique = shader.Techniques[0];
        shader.Parameters["uCanvasSize"].SetValue(new Vector2(target.Width, target.Height));
        shader.Parameters["uVisibleSize"].SetValue(visibleSize);
        shader.Parameters["uOrigin"].SetValue(origin);
        shader.Parameters["uRadius"].SetValue(radius);
        shader.Parameters["uTime"].SetValue(Main.GlobalTimeWrappedHourly);
        shader.Parameters["uEdgePlayer"].SetValue(playerPixel);
        shader.Parameters["uEdgeStretch"].SetValue(stretch);
        shader.Parameters["uVoid"].SetValue(palette.Void.ToVector3());
        shader.Parameters["uIndigo"].SetValue(palette.Indigo.ToVector3());
        shader.Parameters["uBlue"].SetValue(palette.Blue.ToVector3());
        shader.Parameters["uTeal"].SetValue(palette.Teal.ToVector3());
        shader.Parameters["uCrimson"].SetValue(palette.Crimson.ToVector3());
        shader.Parameters["uCopper"].SetValue(palette.Copper.ToVector3());

        sb.End();
        sb.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, shader, Matrix.Identity);
        sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(0, 0, target.Width, target.Height), Color.White * Math.Clamp(opacity, 0f, 1f));
        sb.End();
        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, Main.Rasterizer, null, Matrix.Identity);
        return true;
    }

    // After scene warps, before the etched rim and center impact. The actual
    // world-to-output transform includes any camera, capture padding and scale.
    internal static void DrawMinaRefugeRays(SpriteBatch sb, Vector2 center, float radius, Matrix worldToOutput,
        float ambient, float recall, float whitening)
    {
        if (Math.Max(ambient, recall) <= 0.005f || GetShader(MinaDeepSkyAsset) is not { } shader)
            return;

        const float reach = 3.35f; // In units of the refuge radius.
        shader.CurrentTechnique = shader.Techniques["RefugeRays"];
        shader.Parameters["uRayReach"].SetValue(reach);
        shader.Parameters["uRayAmbient"].SetValue(ambient);
        shader.Parameters["uRayRecall"].SetValue(recall);
        shader.Parameters["uRayWhitening"].SetValue(whitening);
        shader.Parameters["uBlue"].SetValue(RubyDeepSky.Blue.ToVector3());
        shader.Parameters["uCrimson"].SetValue(RubyDeepSky.Crimson.ToVector3());

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        sb.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, shader, worldToOutput);
        sb.Draw(pixel, center, null, Color.White, 0f, pixel.Size() * 0.5f,
            new Vector2(2f * radius * reach) / pixel.Size(), SpriteEffects.None, 0f);
        sb.End();
    }
}
