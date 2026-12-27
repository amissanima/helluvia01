#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static Effect? LiquidFlameArcShader =>
        GetShader("helluvia01/Content/Effects/LiquidFlameArc");

    public static Effect? VoltaicChainArcShader =>
        GetShader("helluvia01/Content/Effects/VoltaicChainArc");

    public static Effect? ArcanePrismSlashShader =>
        GetShader("helluvia01/Content/Effects/ArcanePrismSlash");

    private static void DrawShaderQuad(
        SpriteBatch sb,
        Effect shader,
        Vector2 worldCenter,
        float rotation,
        float lengthPx,
        float widthPx,
        Matrix? transformMatrix = null)
    {
        Matrix activeMatrix = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Vector2 screenCenter = worldCenter - Main.screenPosition;

        sb.End();
        sb.Begin(
            SpriteSortMode.Immediate,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            shader,
            activeMatrix
        );

        // КРИТИЧНО: MagicPixel = 1x1000 в Terraria -> sourceRect ОБЯЗАН быть null для UV [0..1] x [0..1]!
        sb.Draw(
            pixel,
            screenCenter,
            null,
            Color.White,
            rotation,
            pixel.Size() * 0.5f,
            new Vector2(lengthPx / pixel.Width, widthPx / pixel.Height),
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
    }

    /// <summary>
    /// Рисует процедурный вихрь / огненную или песчаную дугу через LiquidFlameArc.fx.
    /// </summary>
    public static void DrawLiquidElementArc(
        SpriteBatch sb,
        Vector2 worldCenter,
        float rotation,
        float lengthPx,
        float widthPx,
        float opacity,
        float seed,
        Color darkColor,
        Color midColor,
        Color coreColor,
        float flowSpeed = 5.2f,
        float turbulence = 1.0f,
        float heat = 0.25f,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || lengthPx <= 4f || widthPx <= 2f)
            return;

        Effect? shader = LiquidFlameArcShader;
        if (shader != null)
        {
            shader.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            shader.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            shader.Parameters["uFlowSpeed"]?.SetValue(flowSpeed);
            shader.Parameters["uTurbulence"]?.SetValue(turbulence);
            shader.Parameters["uHeat"]?.SetValue(Math.Clamp(heat, 0f, 1f));
            shader.Parameters["uSeed"]?.SetValue(seed);
            shader.Parameters["uAspect"]?.SetValue(Math.Max(1.4f, lengthPx / Math.Max(1f, widthPx)));
            shader.Parameters["uDarkColor"]?.SetValue(darkColor.ToVector3());
            shader.Parameters["uMidColor"]?.SetValue(midColor.ToVector3());
            shader.Parameters["uCoreColor"]?.SetValue(coreColor.ToVector3());

            DrawShaderQuad(sb, shader, worldCenter, rotation, lengthPx, widthPx, transformMatrix);
            return;
        }

        Vector2 screenCenter = worldCenter - Main.screenPosition;
        Texture2D shard = SoftDiamondShard;
        Vector2 origin = shard.Size() * 0.5f;
        sb.Draw(shard, screenCenter, null, Surface(darkColor, 0.85f * opacity),
            rotation, origin, new Vector2(lengthPx / shard.Width, (widthPx * 0.85f) / shard.Height), SpriteEffects.None, 0f);
        sb.Draw(shard, screenCenter, null, Emission(midColor, 0.90f * opacity),
            rotation, origin, new Vector2((lengthPx * 0.94f) / shard.Width, (widthPx * 0.58f) / shard.Height), SpriteEffects.None, 0f);
        sb.Draw(shard, screenCenter, null, Emission(coreColor, 0.85f * opacity),
            rotation, origin, new Vector2((lengthPx * 0.86f) / shard.Width, (widthPx * 0.22f) / shard.Height), SpriteEffects.None, 0f);
    }

    /// <summary>
    /// Рисует шейдерную высоковольтную дугу / плазменный разряд через VoltaicChainArc.fx между двумя точками.
    /// </summary>
    public static void DrawVoltaicBeamArc(
        SpriteBatch sb,
        Vector2 startWorld,
        Vector2 endWorld,
        float widthPx,
        float opacity,
        float seed,
        Color darkColor,
        Color arcColor,
        Color coreColor,
        float jaggedness = 0.48f,
        float boltFreq = 7.5f,
        float snapRate = 18f,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || widthPx <= 2f)
            return;

        Vector2 span = endWorld - startWorld;
        float lengthPx = span.Length();
        if (lengthPx <= 4f)
            return;

        Vector2 midWorld = (startWorld + endWorld) * 0.5f;
        float rotation = span.ToRotation();

        Effect? shader = VoltaicChainArcShader;
        if (shader != null)
        {
            shader.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            shader.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            shader.Parameters["uJaggedness"]?.SetValue(Math.Clamp(jaggedness, 0.08f, 0.85f));
            shader.Parameters["uBoltFreq"]?.SetValue(boltFreq);
            shader.Parameters["uSnapRate"]?.SetValue(snapRate);
            shader.Parameters["uSeed"]?.SetValue(seed);
            shader.Parameters["uAspect"]?.SetValue(Math.Max(1.5f, lengthPx / Math.Max(1f, widthPx)));
            shader.Parameters["uDarkColor"]?.SetValue(darkColor.ToVector3());
            shader.Parameters["uArcColor"]?.SetValue(arcColor.ToVector3());
            shader.Parameters["uCoreColor"]?.SetValue(coreColor.ToVector3());

            DrawShaderQuad(sb, shader, midWorld, rotation, lengthPx, widthPx, transformMatrix);
            return;
        }

        DrawUltraHDLightning(sb, startWorld - Main.screenPosition, endWorld - Main.screenPosition,
            seed, Math.Max(2.2f, widthPx * 0.14f), widthPx * 0.36f, opacity, darkColor, arcColor, coreColor, spawnBranches: true);
    }

    /// <summary>
    /// Рисует кристаллический / гранёный / ледяной разрез через ArcanePrismSlash.fx.
    /// </summary>
    public static void DrawArcanePrismSlash(
        SpriteBatch sb,
        Vector2 worldCenter,
        float rotation,
        float lengthPx,
        float widthPx,
        float opacity,
        float seed,
        Color darkColor,
        Color facetColor,
        Color specColor,
        float facetDensity = 7.0f,
        float shimmerSpeed = 4.8f,
        float shatter = 0.35f,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || lengthPx <= 4f || widthPx <= 2f)
            return;

        Effect? shader = ArcanePrismSlashShader;
        if (shader != null)
        {
            shader.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            shader.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            shader.Parameters["uFacetDensity"]?.SetValue(facetDensity);
            shader.Parameters["uShimmerSpeed"]?.SetValue(shimmerSpeed);
            shader.Parameters["uShatter"]?.SetValue(Math.Clamp(shatter, 0f, 1f));
            shader.Parameters["uSeed"]?.SetValue(seed);
            shader.Parameters["uAspect"]?.SetValue(Math.Max(1.2f, lengthPx / Math.Max(1f, widthPx)));
            shader.Parameters["uDarkColor"]?.SetValue(darkColor.ToVector3());
            shader.Parameters["uFacetColor"]?.SetValue(facetColor.ToVector3());
            shader.Parameters["uSpecColor"]?.SetValue(specColor.ToVector3());

            DrawShaderQuad(sb, shader, worldCenter, rotation, lengthPx, widthPx, transformMatrix);
            return;
        }

        Vector2 screenCenter = worldCenter - Main.screenPosition;
        Texture2D shard = SoftDiamondShard;
        Vector2 origin = shard.Size() * 0.5f;
        sb.Draw(shard, screenCenter, null, Surface(darkColor, 0.92f * opacity),
            rotation, origin, new Vector2(lengthPx / shard.Width, (widthPx * 0.78f) / shard.Height), SpriteEffects.None, 0f);
        sb.Draw(shard, screenCenter, null, Emission(facetColor, 0.90f * opacity),
            rotation, origin, new Vector2((lengthPx * 0.94f) / shard.Width, (widthPx * 0.48f) / shard.Height), SpriteEffects.None, 0f);
        sb.Draw(shard, screenCenter, null, Emission(specColor, 0.90f * opacity),
            rotation, origin, new Vector2((lengthPx * 0.88f) / shard.Width, (widthPx * 0.16f) / shard.Height), SpriteEffects.None, 0f);
    }
}
