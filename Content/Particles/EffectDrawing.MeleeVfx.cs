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

    // --- Переиспользуемые ParticleSystemStyle для melee-арсенала (без ванильного Dust!) ---
    public static readonly ParticleSystemStyle NadirRiftStarParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(6, 4, 18),
        MainColor = new Color(46, 216, 255),
        CoreColor = new Color(242, 252, 255),
        AlignToVelocity = false,
        AngularVelocity = 0.18f,
        BloomHalo = true,
        Lifetime = 22,
        Drag = 0.92f
    };

    public static readonly ParticleSystemStyle NadirVoidNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(8, 6, 24),
        MainColor = new Color(82, 64, 255),
        CoreColor = new Color(242, 252, 255),
        Lifetime = 16,
        Drag = 0.90f,
        StretchBySpeed = 5.2f
    };

    public static readonly ParticleSystemStyle SiroccoSandNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(32, 18, 8),
        MainColor = new Color(245, 174, 58),
        CoreColor = new Color(255, 246, 215),
        Lifetime = 17,
        Drag = 0.91f,
        StretchBySpeed = 5.0f
    };

    public static readonly ParticleSystemStyle SiroccoOasisStarParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(18, 34, 38),
        MainColor = new Color(44, 232, 214),
        CoreColor = new Color(255, 250, 230),
        AlignToVelocity = false,
        AngularVelocity = 0.16f,
        BloomHalo = true,
        Lifetime = 22,
        Drag = 0.92f
    };

    public static readonly ParticleSystemStyle GloomquartzShardParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(16, 6, 28),
        MainColor = new Color(178, 72, 255),
        CoreColor = new Color(250, 242, 255),
        AlignToVelocity = false,
        AngularVelocity = 0.20f,
        BloomHalo = true,
        Lifetime = 24,
        Drag = 0.92f
    };

    public static readonly ParticleSystemStyle GloomquartzNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(14, 4, 26),
        MainColor = new Color(216, 118, 255),
        CoreColor = Color.White,
        Lifetime = 18,
        Drag = 0.90f,
        StretchBySpeed = 5.4f
    };

    public static readonly ParticleSystemStyle StormtalonAmberNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(20, 24, 44),
        MainColor = new Color(255, 198, 62),
        CoreColor = new Color(252, 254, 244),
        Lifetime = 17,
        Drag = 0.91f,
        StretchBySpeed = 5.4f
    };

    /// <summary>
    /// Рисует шейдерный пространственный разлом в мировых координатах (DimensionalRiftSlash.fx).
    /// КРИТИЧНО: MagicPixel в Terraria имеет размер 1x1000, поэтому sourceRect = null для полных UV 0..1!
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
                RasterizerState.CullNone,
                shader,
                activeMatrix
            );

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
            return;
        }

        // Процедурный фоллбек, если .fxb ещё не скомпилирован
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
    /// Перенаправляет на полноценный многооктавный DrawUltraHDLightning из EffectDrawing (с ветками и блумом узлов).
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
        if (Main.dedServ || opacity <= 0.01f)
            return;

        DrawUltraHDLightning(
            sb: sb,
            startScreenPos: startWorld - Main.screenPosition,
            endScreenPos: endWorld - Main.screenPosition,
            seed: seed,
            thicknessPx: Math.Max(1.8f, thicknessPx),
            maxDisplacementPx: Math.Max(6f, jaggednessPx),
            opacity: opacity,
            darkShadowColor: darkInk,
            primaryGlowColor: glowColor,
            coreColor: coreColor,
            spawnBranches: segments >= 6
        );
    }

    /// <summary>
    /// Кинематографичный многослойный блик + сжатая ударная волна (без экранных вспышек).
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
            0f, bloom.Size() * 0.5f, (radiusPx * 1.35f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, screenPos, null, Emission(glowColor, 0.68f * opacity),
            0f, bloom.Size() * 0.5f, (radiusPx * 1.18f) / bloom.Width, SpriteEffects.None, 0f);

        sb.Draw(ring, screenPos, null, Emission(glowColor, 0.78f * opacity),
            angle, ring.Size() * 0.5f, new Vector2(radiusPx * 1.45f / ring.Width, radiusPx * 0.52f / ring.Height), SpriteEffects.None, 0f);

        Vector2 mainRay = new((radiusPx * 2.3f) / ray.Width, (radiusPx * 0.22f) / ray.Height);
        Vector2 crossRay = new((radiusPx * 1.30f) / ray.Width, (radiusPx * 0.15f) / ray.Height);

        sb.Draw(ray, screenPos, null, Emission(glowColor, 0.95f * opacity), angle, ray.Size() * 0.5f, mainRay * 1.15f, SpriteEffects.None, 0f);
        sb.Draw(ray, screenPos, null, Emission(glowColor, 0.88f * opacity), angle + MathHelper.PiOver2, ray.Size() * 0.5f, crossRay * 1.15f, SpriteEffects.None, 0f);

        sb.Draw(ray, screenPos, null, Emission(coreColor, opacity), angle, ray.Size() * 0.5f, mainRay * new Vector2(0.85f, 0.46f), SpriteEffects.None, 0f);
        sb.Draw(ray, screenPos, null, Emission(coreColor, opacity), angle + MathHelper.PiOver2, ray.Size() * 0.5f, crossRay * new Vector2(0.85f, 0.46f), SpriteEffects.None, 0f);
    }

    /// <summary>
    /// Единая аккуратная полоска зарядки на базе SoftBeamRibbon + SoftSharpDiamond (стиль EffectDrawing.Mainspring).
    /// </summary>
    public static void DrawMeleeChargeBar(
        SpriteBatch sb,
        Vector2 anchorWorld,
        float charge01,
        float widthPx,
        Color darkColor,
        Color fillColor,
        Color coreColor)
    {
        if (Main.dedServ)
            return;

        float t = Math.Clamp(charge01, 0f, 1f);
        Texture2D ribbon = SoftBeamRibbon;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        Vector2 leftScreen = anchorWorld - Main.screenPosition - new Vector2(widthPx * 0.5f, 0f);

        sb.Draw(ribbon, leftScreen - new Vector2(2f, 0f), null, Surface(darkColor, 0.90f),
            0f, ribOrig, new Vector2((widthPx + 4f) / ribbon.Width, 9.0f / ribbon.Height), SpriteEffects.None, 0f);

        if (t > 0.01f)
        {
            Color activeCol = t >= 0.99f ? coreColor : fillColor;
            sb.Draw(ribbon, leftScreen, null, Emission(activeCol, 0.94f),
                0f, ribOrig, new Vector2((widthPx * t) / ribbon.Width, 4.8f / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, leftScreen, null, Emission(coreColor, 0.80f * t),
                0f, ribOrig, new Vector2((widthPx * t) / ribbon.Width, 2.0f / ribbon.Height), SpriteEffects.None, 0f);

            Vector2 cursorPos = leftScreen + new Vector2(widthPx * t, 0f);
            sb.Draw(diamond, cursorPos, null, Emission(coreColor, 0.98f),
                MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2(12f / diamond.Width, 3.0f / diamond.Height), SpriteEffects.None, 0f);
        }
    }
}
