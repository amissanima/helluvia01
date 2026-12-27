#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static Effect? DimensionalRiftShader =>
        GetShader("helluvia01/Content/Effects/DimensionalRiftSlash");

    /// <summary>
    /// Рисует шейдерный пространственный разлом в мировых координатах.
    /// Работает внутри активного SpriteBatch (перезапускает его с шейдером и аккуратно возвращает в Deferred).
    /// </summary>
    public static void DrawDimensionalRift(
        SpriteBatch sb,
        Vector2 worldCenter,
        float rotation,
        float lengthPx,
        float widthPx,
        float openProgress,
        float collapseProgress,
        float opacity,
        float seed,
        Color voidColor,
        Color edgeColor,
        Color coreColor,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || lengthPx <= 4f || widthPx <= 2f)
            return;

        Vector2 screenCenter = worldCenter - Main.screenPosition;
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Effect? shader = DimensionalRiftShader;

        if (shader != null)
        {
            Matrix activeMatrix = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

            shader.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            shader.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            shader.Parameters["uOpenProgress"]?.SetValue(Math.Clamp(openProgress, 0f, 1f));
            shader.Parameters["uCollapse"]?.SetValue(Math.Clamp(collapseProgress, 0f, 1f));
            shader.Parameters["uSeed"]?.SetValue(seed);
            shader.Parameters["uAspect"]?.SetValue(Math.Max(1.5f, lengthPx / Math.Max(1f, widthPx)));
            shader.Parameters["uVoidColor"]?.SetValue(voidColor.ToVector3());
            shader.Parameters["uEdgeColor"]?.SetValue(edgeColor.ToVector3());
            shader.Parameters["uCoreColor"]?.SetValue(coreColor.ToVector3());

            sb.End();
            sb.Begin(
                SpriteSortMode.Immediate,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                Main.Rasterizer,
                shader,
                activeMatrix
            );

            sb.Draw(
                pixel,
                screenCenter,
                new Rectangle(0, 0, 1, 1),
                Color.White,
                rotation,
                new Vector2(0.5f, 0.5f),
                new Vector2(lengthPx, widthPx),
                SpriteEffects.None,
                0f
            );

            sb.End();
            sb.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                Main.Rasterizer,
                null,
                activeMatrix
            );
            return;
        }

        // Процедурный фоллбек на случай, если .fxb ещё не скомпилирован
        Texture2D shard = SoftDiamondShard;
        Vector2 origin = shard.Size() * 0.5f;
        float openW = widthPx * MathHelper.Lerp(0.18f, 0.72f, openProgress);

        sb.Draw(shard, screenCenter, null, Emission(edgeColor, 0.85f * opacity),
            rotation, origin, new Vector2(lengthPx / shard.Width, (openW * 1.45f) / shard.Height), SpriteEffects.None, 0f);
        sb.Draw(shard, screenCenter, null, Surface(voidColor, 0.96f * opacity),
            rotation, origin, new Vector2((lengthPx * 0.92f) / shard.Width, (openW * 0.65f) / shard.Height), SpriteEffects.None, 0f);
        sb.Draw(shard, screenCenter, null, Emission(coreColor, (0.75f + 0.25f * collapseProgress) * opacity),
            rotation, origin, new Vector2((lengthPx * 0.98f) / shard.Width, (openW * 0.16f) / shard.Height), SpriteEffects.None, 0f);
    }

    /// <summary>
    /// Рисует 3-слойную контрастную ломаную молнию между startWorld и endWorld (в текущем AlphaBlend-батче).
    /// </summary>
    public static void DrawJaggedLightning(
        SpriteBatch sb,
        Vector2 startWorld,
        Vector2 endWorld,
        int segments,
        float jaggednessPx,
        float thicknessPx,
        float opacity,
        float seed,
        Color darkInk,
        Color glowColor,
        Color coreColor)
    {
        if (Main.dedServ || opacity <= 0.01f || segments < 2)
            return;

        Vector2 span = endWorld - startWorld;
        if (span.LengthSquared() < 4f)
            return;

        Vector2 perp = new Vector2(-span.Y, span.X).SafeNormalize(Vector2.UnitY);
        Texture2D beam = SoftDiamondShard;
        Vector2 beamOrigin = beam.Size() * 0.5f;

        Vector2 prev = startWorld;
        for (int i = 1; i <= segments; i++)
        {
            float t = i / (float)segments;
            Vector2 next = Vector2.Lerp(startWorld, endWorld, t);
            if (i < segments)
            {
                float h = MathF.Sin((i * 41.3f + seed * 17.7f) * 127.1f) * 43758.5453f;
                float rand = (h - MathF.Floor(h)) - 0.5f;
                next += perp * (rand * 2f * jaggednessPx * MathF.Sin(t * MathHelper.Pi));
            }

            Vector2 p1 = prev - Main.screenPosition;
            Vector2 p2 = next - Main.screenPosition;
            Vector2 diff = p2 - p1;
            float len = diff.Length();
            if (len > 0.5f)
            {
                float rot = diff.ToRotation();
                Vector2 mid = (p1 + p2) * 0.5f;

                sb.Draw(beam, mid, null, Surface(darkInk, 0.85f * opacity),
                    rot, beamOrigin, new Vector2((len * 1.24f) / beam.Width, (thicknessPx * 1.65f) / beam.Height), SpriteEffects.None, 0f);
                sb.Draw(beam, mid, null, Emission(glowColor, 0.95f * opacity),
                    rot, beamOrigin, new Vector2((len * 1.18f) / beam.Width, thicknessPx / beam.Height), SpriteEffects.None, 0f);
                sb.Draw(beam, mid, null, Emission(coreColor, 0.95f * opacity),
                    rot, beamOrigin, new Vector2((len * 1.08f) / beam.Width, (thicknessPx * 0.34f) / beam.Height), SpriteEffects.None, 0f);
            }

            prev = next;
        }
    }

    /// <summary>
    /// Кинематографичный многослойный блик + сжатая ударная волна (для импактов, финишеров и детонаций).
    /// </summary>
    public static void DrawKineticImpactStar(
        SpriteBatch sb,
        Vector2 worldPos,
        float angle,
        float radiusPx,
        float opacity,
        Color darkColor,
        Color glowColor,
        Color coreColor)
    {
        if (Main.dedServ || opacity <= 0.01f || radiusPx <= 2f)
            return;

        Vector2 screenPos = worldPos - Main.screenPosition;
        Texture2D bloom = SoftBloomCircle;
        Texture2D ray = PointedStarRay;
        Texture2D ring = SoftShockwaveRing;

        sb.Draw(bloom, screenPos, null, Surface(darkColor, 0.55f * opacity),
            0f, bloom.Size() * 0.5f, (radiusPx * 1.45f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, screenPos, null, Emission(glowColor, 0.72f * opacity),
            0f, bloom.Size() * 0.5f, (radiusPx * 1.25f) / bloom.Width, SpriteEffects.None, 0f);

        sb.Draw(ring, screenPos, null, Emission(glowColor, 0.80f * opacity),
            angle, ring.Size() * 0.5f, new Vector2(radiusPx * 1.5f / ring.Width, radiusPx * 0.55f / ring.Height), SpriteEffects.None, 0f);

        Vector2 mainRay = new((radiusPx * 2.4f) / ray.Width, (radiusPx * 0.24f) / ray.Height);
        Vector2 crossRay = new((radiusPx * 1.35f) / ray.Width, (radiusPx * 0.16f) / ray.Height);

        sb.Draw(ray, screenPos, null, Emission(glowColor, 0.95f * opacity), angle, ray.Size() * 0.5f, mainRay * 1.15f, SpriteEffects.None, 0f);
        sb.Draw(ray, screenPos, null, Emission(glowColor, 0.90f * opacity), angle + MathHelper.PiOver2, ray.Size() * 0.5f, crossRay * 1.15f, SpriteEffects.None, 0f);

        sb.Draw(ray, screenPos, null, Emission(coreColor, opacity), angle, ray.Size() * 0.5f, mainRay * new Vector2(0.85f, 0.48f), SpriteEffects.None, 0f);
        sb.Draw(ray, screenPos, null, Emission(coreColor, opacity), angle + MathHelper.PiOver2, ray.Size() * 0.5f, crossRay * new Vector2(0.85f, 0.48f), SpriteEffects.None, 0f);
    }
}
