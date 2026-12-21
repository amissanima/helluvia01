#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    // =========================================================================
    // A. REUSABLE BURNING SHOCKWAVE SYSTEM (BurningShockwave.fx + Fallback)
    // =========================================================================

    public readonly record struct BurningShockwaveProfile(
        Color CoreColor,
        Color MidColor,
        Color TrailColor,
        float StartRadiusPx = 28f,
        float MaxRadiusPx = 1550f,
        float EdgeThicknessPx = 28f,
        float TrailLengthPx = 380f,
        float EdgeJaggednessPx = 28f,
        float NoiseFrequency = 7.5f,
        float TrailTurbulence = 0.65f,
        float AspectRatio = 1.0f,
        float RotationRad = 0f,
        float LobeCount = 0f,
        float LobeAmplitude = 0f,
        float FlowSpeed = 2.6f,
        float ExpandEasePower = 2.25f,
        float Seed = 1.7f)
    {
        public static BurningShockwaveProfile SolarCrimson { get; } = new(
            CoreColor: new Color(255, 248, 240),
            MidColor: new Color(255, 110, 74),
            TrailColor: new Color(138, 28, 36),
            StartRadiusPx: 30f,
            MaxRadiusPx: 1650f,
            EdgeThicknessPx: 32f,
            TrailLengthPx: 410f,
            EdgeJaggednessPx: 30f,
            NoiseFrequency: 8.2f,
            TrailTurbulence: 0.68f,
            FlowSpeed: 2.8f,
            ExpandEasePower: 2.30f
        );

        public static BurningShockwaveProfile RubyConstellation { get; } = new(
            CoreColor: new Color(255, 244, 242),
            MidColor: new Color(255, 72, 82),
            TrailColor: new Color(118, 16, 36),
            StartRadiusPx: 26f,
            MaxRadiusPx: 1750f,
            EdgeThicknessPx: 30f,
            TrailLengthPx: 430f,
            EdgeJaggednessPx: 32f,
            NoiseFrequency: 8.6f,
            TrailTurbulence: 0.72f,
            FlowSpeed: 3.1f,
            ExpandEasePower: 2.35f
        );

        public static BurningShockwaveProfile CosmicAbyss { get; } = new(
            CoreColor: new Color(235, 248, 255),
            MidColor: new Color(76, 178, 255),
            TrailColor: new Color(46, 20, 118),
            StartRadiusPx: 24f,
            MaxRadiusPx: 1500f,
            EdgeThicknessPx: 28f,
            TrailLengthPx: 370f,
            EdgeJaggednessPx: 28f,
            NoiseFrequency: 7.8f,
            TrailTurbulence: 0.65f,
            FlowSpeed: 2.6f,
            ExpandEasePower: 2.25f
        );

        public static BurningShockwaveProfile SeraphicGold { get; } = new(
            CoreColor: new Color(255, 254, 246),
            MidColor: new Color(255, 212, 108),
            TrailColor: new Color(142, 86, 32),
            StartRadiusPx: 24f,
            MaxRadiusPx: 1450f,
            EdgeThicknessPx: 26f,
            TrailLengthPx: 350f,
            EdgeJaggednessPx: 22f,
            NoiseFrequency: 7.2f,
            TrailTurbulence: 0.58f,
            FlowSpeed: 2.4f,
            ExpandEasePower: 2.20f
        );
    }

    private static bool _checkedBurningWaveFx;
    private static Effect? _burningWaveFx;

    private static Effect? GetBurningShockwaveEffect()
    {
        if (!_checkedBurningWaveFx)
        {
            _checkedBurningWaveFx = true;
            const string path = "helluvia01/Content/Effects/BurningShockwave";
            if (ModContent.FileExists(path + ".fxb"))
                _burningWaveFx = GetShader(path);
        }
        return _burningWaveFx is { IsDisposed: false } fx ? fx : null;
    }

    public static void DrawBurningShockwave(
        SpriteBatch sb,
        Vector2 worldCenter,
        float progress,
        in BurningShockwaveProfile profile,
        float opacity = 1f,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || progress <= 0f || progress >= 1f || opacity <= 0.005f)
            return;

        float p = Math.Clamp(progress, 0f, 1f);
        float ease = 1f - MathF.Pow(1f - p, Math.Max(1.0f, profile.ExpandEasePower));
        float fadeIn = MathHelper.SmoothStep(0f, 1f, Math.Clamp(p / 0.08f, 0f, 1f));
        float fadeOut = MathF.Pow(1f - p, 1.35f);
        float finalOpacity = fadeIn * fadeOut * Math.Clamp(opacity, 0f, 1.5f);
        if (finalOpacity <= 0.006f)
            return;

        float radius = MathHelper.Lerp(profile.StartRadiusPx, profile.MaxRadiusPx, ease);
        float liveTrail = profile.TrailLengthPx * MathHelper.SmoothStep(0.18f, 1.0f, Math.Clamp(p / 0.25f, 0f, 1f)) * (0.72f + 0.28f * (1f - p));
        float liveEdge = profile.EdgeThicknessPx * MathHelper.Lerp(1.15f, 0.62f, p);
        float liveJagged = profile.EdgeJaggednessPx * MathHelper.Lerp(0.85f, 1.25f, ease);

        Vector2 screenCenter = worldCenter - Main.screenPosition;
        Matrix activeTransform = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

        Effect? fx = GetBurningShockwaveEffect();
        if (fx != null)
        {
            float safeAspect = Math.Max(0.15f, profile.AspectRatio);
            float maxExtent = (radius * (1f + MathF.Abs(profile.LobeAmplitude)) + liveEdge * 2.5f + liveJagged * 1.8f + 64f);
            float quadW = maxExtent * 2f;
            float quadH = maxExtent * 2f * Math.Max(1f, safeAspect);
            float quadSide = Math.Max(quadW, quadH);

            fx.Parameters["uQuadSize"]?.SetValue(new Vector2(quadSide, quadSide));
            fx.Parameters["uRadius"]?.SetValue(radius);
            fx.Parameters["uEdgeThickness"]?.SetValue(liveEdge);
            fx.Parameters["uTrailLength"]?.SetValue(liveTrail);
            fx.Parameters["uEdgeJaggedness"]?.SetValue(liveJagged);
            fx.Parameters["uNoiseFreq"]?.SetValue(profile.NoiseFrequency);
            fx.Parameters["uTrailTurbulence"]?.SetValue(profile.TrailTurbulence);
            fx.Parameters["uAspectRatio"]?.SetValue(safeAspect);
            fx.Parameters["uRotation"]?.SetValue(profile.RotationRad);
            fx.Parameters["uLobeCount"]?.SetValue(profile.LobeCount);
            fx.Parameters["uLobeAmp"]?.SetValue(profile.LobeAmplitude);
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uFlowSpeed"]?.SetValue(profile.FlowSpeed);
            fx.Parameters["uSeed"]?.SetValue(profile.Seed);
            fx.Parameters["uOpacity"]?.SetValue(finalOpacity);

            fx.Parameters["uCoreColor"]?.SetValue(profile.CoreColor.ToVector3());
            fx.Parameters["uMidColor"]?.SetValue(profile.MidColor.ToVector3());
            fx.Parameters["uTrailColor"]?.SetValue(profile.TrailColor.ToVector3());

            Texture2D pixel = TextureAssets.MagicPixel.Value;
            sb.End();
            sb.Begin(
                SpriteSortMode.Immediate,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                fx,
                activeTransform
            );
            sb.Draw(
                pixel,
                screenCenter,
                null,
                Color.White,
                0f,
                pixel.Size() * 0.5f,
                new Vector2(quadSide / pixel.Width, quadSide / pixel.Height),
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
                activeTransform
            );
            return;
        }

        Texture2D shock = SoftShockwaveRing;
        Vector2 shockOrig = shock.Size() * 0.5f;
        float aspect = Math.Max(0.15f, profile.AspectRatio);
        float baseDiam = radius * 2f / 0.84f;

        for (int i = 4; i >= 1; i--)
        {
            float frac = i / 4f;
            float rWake = Math.Max(12f, radius - liveTrail * frac * 0.72f);
            float dWake = rWake * 2f / 0.84f;
            float wakeA = (1f - frac) * 0.34f * finalOpacity;
            sb.Draw(shock, screenCenter, null, Emission(profile.TrailColor, wakeA),
                profile.RotationRad, shockOrig, new Vector2(dWake / shock.Width, (dWake * aspect) / shock.Height), SpriteEffects.None, 0f);
        }

        sb.Draw(shock, screenCenter, null, Emission(profile.MidColor, 0.88f * finalOpacity),
            profile.RotationRad, shockOrig, new Vector2((baseDiam * 1.04f) / shock.Width, (baseDiam * 1.04f * aspect) / shock.Height), SpriteEffects.None, 0f);
        sb.Draw(shock, screenCenter, null, Emission(profile.CoreColor, 0.96f * finalOpacity),
            profile.RotationRad, shockOrig, new Vector2(baseDiam / shock.Width, (baseDiam * aspect) / shock.Height), SpriteEffects.None, 0f);
    }

    // =========================================================================
    // B. REUSABLE FULL-SCREEN CURVED NEBULA SHADER (MinaCosmicInk.fx)
    // =========================================================================

    public readonly record struct CosmicNebulaSkyProfile(
        Color SpaceBase,
        Color NebulaWarm,
        Color NebulaCool,
        Color NebulaAccent,
        Color NebulaGold,
        Color RimColorA,
        Color RimColorB,
        float NebulaIntensity = 0.96f,
        float DustContrast = 0.94f,
        float StarDensity = 0.93f,
        float ParallaxScale = 1.0f,
        float RidgeTilt = -0.34f,
        float RidgeCurve = 0.11f,
        float ScatterSpread = 0.36f)
    {
        /// <summary>Полноэкранная изгибающаяся багрово-розовая туманность (в духе IC 434 / Конской Головы) с широким рассеивающимся светом, тёмным пылевым облаком снизу и синим ореолом отражения.</summary>
        public static CosmicNebulaSkyProfile OrionCrimsonCosmos { get; } = new(
            SpaceBase: new Color(1, 0, 2),
            NebulaWarm: new Color(214, 34, 54),
            NebulaCool: new Color(46, 114, 242),
            NebulaAccent: new Color(138, 28, 124),
            NebulaGold: new Color(255, 134, 116),
            RimColorA: new Color(12, 38, 146),
            RimColorB: new Color(34, 140, 228),
            NebulaIntensity: 0.96f,
            DustContrast: 0.95f,
            StarDensity: 0.94f,
            ParallaxScale: 1.0f,
            RidgeTilt: -0.34f,
            RidgeCurve: 0.115f,
            ScatterSpread: 0.36f
        );

        public static CosmicNebulaSkyProfile CarinaGoldCliffs { get; } = new(
            SpaceBase: new Color(2, 1, 2),
            NebulaWarm: new Color(196, 68, 24),
            NebulaCool: new Color(38, 92, 198),
            NebulaAccent: new Color(138, 38, 72),
            NebulaGold: new Color(255, 174, 88),
            RimColorA: new Color(165, 62, 24),
            RimColorB: new Color(248, 184, 88),
            NebulaIntensity: 1.02f,
            DustContrast: 0.94f,
            StarDensity: 0.94f,
            ParallaxScale: 1.0f,
            RidgeTilt: -0.26f,
            RidgeCurve: 0.13f,
            ScatterSpread: 0.38f
        );

        public static CosmicNebulaSkyProfile AbyssalSapphire { get; } = new(
            SpaceBase: new Color(0, 1, 3),
            NebulaWarm: new Color(108, 24, 146),
            NebulaCool: new Color(32, 128, 246),
            NebulaAccent: new Color(76, 36, 188),
            NebulaGold: new Color(128, 212, 255),
            RimColorA: new Color(12, 48, 162),
            RimColorB: new Color(46, 192, 248),
            NebulaIntensity: 0.94f,
            DustContrast: 0.94f,
            StarDensity: 0.92f,
            ParallaxScale: 1.0f,
            RidgeTilt: 0.30f,
            RidgeCurve: 0.12f,
            ScatterSpread: 0.36f
        );
    }

    public static bool DrawCosmicNebulaSky(
        SpriteBatch sb,
        Vector2 originViewportPx,
        float radiusPx,
        in CosmicNebulaSkyProfile profile,
        float rimStrength,
        float opacity,
        int viewportWidth,
        int viewportHeight)
    {
        if (Main.dedServ || viewportWidth <= 0 || viewportHeight <= 0)
            return false;

        Effect? fx = GetCosmicInkEffect();
        if (fx == null)
            return false;

        fx.Parameters["uCanvasSize"]?.SetValue(new Vector2(viewportWidth, viewportHeight));
        fx.Parameters["uOrigin"]?.SetValue(originViewportPx);
        fx.Parameters["uCameraPos"]?.SetValue(Main.screenPosition);
        fx.Parameters["uRadius"]?.SetValue(Math.Max(0f, radiusPx));
        fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
        fx.Parameters["uRimStrength"]?.SetValue(Math.Clamp(rimStrength, 0f, 1f));
        fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));

        fx.Parameters["uSpaceBase"]?.SetValue(profile.SpaceBase.ToVector3());
        fx.Parameters["uNebulaWarm"]?.SetValue(profile.NebulaWarm.ToVector3());
        fx.Parameters["uNebulaCool"]?.SetValue(profile.NebulaCool.ToVector3());
        fx.Parameters["uNebulaAccent"]?.SetValue(profile.NebulaAccent.ToVector3());
        fx.Parameters["uNebulaGold"]?.SetValue(profile.NebulaGold.ToVector3());
        fx.Parameters["uRimColorA"]?.SetValue(profile.RimColorA.ToVector3());
        fx.Parameters["uRimColorB"]?.SetValue(profile.RimColorB.ToVector3());

        fx.Parameters["uNebulaIntensity"]?.SetValue(profile.NebulaIntensity);
        fx.Parameters["uDustContrast"]?.SetValue(profile.DustContrast);
        fx.Parameters["uStarDensity"]?.SetValue(profile.StarDensity);
        fx.Parameters["uParallaxScale"]?.SetValue(profile.ParallaxScale);
        fx.Parameters["uRidgeTilt"]?.SetValue(profile.RidgeTilt);
        fx.Parameters["uRidgeCurve"]?.SetValue(profile.RidgeCurve);
        fx.Parameters["uScatterSpread"]?.SetValue(profile.ScatterSpread);

        Texture2D pixel = TextureAssets.MagicPixel.Value;

        sb.End();
        sb.Begin(
            SpriteSortMode.Immediate,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            fx,
            Matrix.Identity
        );
        sb.Draw(pixel, new Rectangle(0, 0, viewportWidth, viewportHeight), Color.White);
        sb.End();
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            Main.Rasterizer,
            null,
            Matrix.Identity
        );
        return true;
    }

    // =========================================================================
    // C. REUSABLE DEEP-SPACE BOKEH + MULTI-SCALE COLORFUL STARFIELD SYSTEM
    // =========================================================================

    public enum CosmicBokehKind : byte
    {
        GlowingOrb = 0,
        BlurredGalaxy = 1,
        NebulaCloud = 2,
        CrispClusterStar = 3
    }

    public readonly record struct CosmicBokehObject(
        Vector2 NormPos,
        float Parallax,
        float SizePx,
        float AspectRatio,
        float TiltRad,
        Color HaloColor,
        Color CoreColor,
        float Brightness,
        float BlurSoftness,
        CosmicBokehKind Kind
    );

    public sealed record CosmicBokehSkyProfile(
        CosmicBokehObject[] Objects,
        Color[] StarPalette,
        int PinpointCount = 250,
        int Seed = 104729,
        float GlobalBrightness = 1.0f,
        float ParallaxScale = 1.0f)
    {
        public static CosmicBokehSkyProfile CrimsonAbyssBokeh { get; } = new(
            Objects:
            [
                // --- СЛОЙ 1: Рассеивающееся свечение вдоль главной туманности ---
                new(new(0.24f, 0.72f), 0.032f, 540f, 0.72f, -0.30f, new Color(185, 28, 52),  new Color(255, 118, 126), 0.28f, 1.38f, CosmicBokehKind.NebulaCloud),
                new(new(0.52f, 0.48f), 0.032f, 620f, 0.54f, -0.34f, new Color(168, 22, 46),  new Color(242, 74, 96),   0.26f, 1.42f, CosmicBokehKind.NebulaCloud),
                new(new(0.76f, 0.32f), 0.034f, 520f, 0.58f, -0.28f, new Color(142, 24, 62),  new Color(224, 68, 112),  0.22f, 1.36f, CosmicBokehKind.NebulaCloud),
                new(new(0.25f, 0.56f), 0.036f, 340f, 0.88f,  0.12f, new Color(34, 94, 212),  new Color(148, 206, 255), 0.24f, 1.32f, CosmicBokehKind.NebulaCloud),

                // --- СЛОЙ 2: 9 ЗАМЫЛЕННЫХ ДАЛЁКИХ ГАЛАКТИК ---
                new(new(0.57f, 0.39f), 0.072f, 164f, 0.64f, -0.46f, new Color(156, 106, 198), new Color(248, 232, 255), 0.94f, 1.15f, CosmicBokehKind.BlurredGalaxy),
                new(new(0.31f, 0.26f), 0.054f, 146f, 0.48f,  0.88f, new Color(118, 134, 174), new Color(218, 228, 250), 0.64f, 1.22f, CosmicBokehKind.BlurredGalaxy),
                new(new(0.10f, 0.21f), 0.048f, 112f, 0.54f, -0.22f, new Color(146, 92, 174),  new Color(234, 210, 250), 0.66f, 1.18f, CosmicBokehKind.BlurredGalaxy),
                new(new(0.81f, 0.26f), 0.058f, 122f, 0.50f,  0.54f, new Color(78, 126, 204),  new Color(208, 232, 255), 0.60f, 1.24f, CosmicBokehKind.BlurredGalaxy),
                new(new(0.74f, 0.77f), 0.066f, 132f, 0.56f, -0.62f, new Color(164, 48, 104),  new Color(246, 186, 222), 0.60f, 1.20f, CosmicBokehKind.BlurredGalaxy),
                new(new(0.42f, 0.52f), 0.044f,  96f, 0.46f,  0.34f, new Color(152, 112, 152), new Color(238, 220, 236), 0.50f, 1.25f, CosmicBokehKind.BlurredGalaxy),
                new(new(0.18f, 0.78f), 0.052f, 118f, 0.52f, -0.78f, new Color(176, 96, 52),   new Color(252, 218, 178), 0.56f, 1.22f, CosmicBokehKind.BlurredGalaxy),
                new(new(0.89f, 0.52f), 0.046f,  88f, 0.55f,  1.12f, new Color(92, 114, 186),  new Color(214, 228, 254), 0.52f, 1.20f, CosmicBokehKind.BlurredGalaxy),
                new(new(0.49f, 0.86f), 0.056f, 108f, 0.48f, -0.15f, new Color(138, 76, 158),  new Color(228, 200, 246), 0.50f, 1.24f, CosmicBokehKind.BlurredGalaxy),

                // --- СЛОЙ 3: 16 СОЧНЫХ РАЗНОЦВЕТНЫХ БОКЕ-ГИГАНТОВ ---
                new(new(0.34f, 0.67f), 0.118f, 162f, 1.00f, 0f, new Color(245, 20, 48),   new Color(255, 236, 242), 1.05f, 1.04f, CosmicBokehKind.GlowingOrb),
                new(new(0.22f, 0.88f), 0.126f, 122f, 1.00f, 0f, new Color(255, 134, 24),  new Color(255, 248, 202), 1.00f, 1.04f, CosmicBokehKind.GlowingOrb),
                new(new(0.64f, 0.82f), 0.114f, 116f, 1.00f, 0f, new Color(36, 130, 255),  new Color(230, 248, 255), 0.96f, 1.04f, CosmicBokehKind.GlowingOrb),
                new(new(0.44f, 0.16f), 0.098f,  92f, 1.00f, 0f, new Color(46, 190, 255),  new Color(236, 252, 255), 0.88f, 1.06f, CosmicBokehKind.GlowingOrb),
                new(new(0.48f, 0.18f), 0.094f,  66f, 1.00f, 0f, new Color(80, 164, 255),  new Color(240, 250, 255), 0.76f, 1.06f, CosmicBokehKind.GlowingOrb),
                new(new(0.68f, 0.10f), 0.096f,  72f, 1.00f, 0f, new Color(242, 42, 134),  new Color(255, 238, 248), 0.86f, 1.02f, CosmicBokehKind.GlowingOrb),
                new(new(0.25f, 0.56f), 0.036f,  96f, 1.00f, 0f, new Color(72, 154, 255),  new Color(244, 250, 255), 0.92f, 1.06f, CosmicBokehKind.GlowingOrb),
                new(new(0.84f, 0.63f), 0.108f,  86f, 1.00f, 0f, new Color(246, 108, 28),  new Color(255, 238, 198), 0.82f, 1.08f, CosmicBokehKind.GlowingOrb),
                new(new(0.14f, 0.44f), 0.088f,  68f, 1.00f, 0f, new Color(164, 68, 252),  new Color(242, 228, 255), 0.74f, 1.12f, CosmicBokehKind.GlowingOrb),
                new(new(0.77f, 0.44f), 0.092f,  60f, 1.00f, 0f, new Color(252, 166, 88),  new Color(255, 246, 228), 0.70f, 1.10f, CosmicBokehKind.GlowingOrb),
                new(new(0.13f, 0.71f), 0.084f,  72f, 1.00f, 0f, new Color(84, 134, 250),  new Color(232, 244, 255), 0.68f, 1.14f, CosmicBokehKind.GlowingOrb),
                new(new(0.53f, 0.61f), 0.082f,  52f, 1.00f, 0f, new Color(248, 54, 94),   new Color(255, 230, 238), 0.66f, 1.10f, CosmicBokehKind.GlowingOrb),
                new(new(0.91f, 0.18f), 0.078f,  54f, 1.00f, 0f, new Color(74, 202, 255),  new Color(240, 252, 255), 0.68f, 1.10f, CosmicBokehKind.GlowingOrb),
                new(new(0.39f, 0.36f), 0.076f,  48f, 1.00f, 0f, new Color(255, 182, 74),  new Color(255, 248, 224), 0.64f, 1.08f, CosmicBokehKind.GlowingOrb),
                new(new(0.06f, 0.56f), 0.074f,  46f, 1.00f, 0f, new Color(232, 44, 78),   new Color(255, 222, 230), 0.62f, 1.12f, CosmicBokehKind.GlowingOrb),
                new(new(0.66f, 0.56f), 0.080f,  50f, 1.00f, 0f, new Color(148, 88, 250),  new Color(240, 230, 255), 0.64f, 1.10f, CosmicBokehKind.GlowingOrb),

                // --- СЛОЙ 4: ЧЁТКИЕ ЯРКИЕ ЗВЁЗДЫ-КЛАСТЕРЫ С ДИФРАКЦИОННЫМИ ЛУЧАМИ ---
                new(new(0.52f, 0.24f), 0.086f,  48f, 1.00f, 0f, new Color(120, 196, 255), new Color(255, 253, 250), 0.96f, 1.0f, CosmicBokehKind.CrispClusterStar),
                new(new(0.55f, 0.27f), 0.082f,  34f, 1.00f, 0f, new Color(255, 192, 122), new Color(255, 252, 242), 0.88f, 1.0f, CosmicBokehKind.CrispClusterStar),
                new(new(0.49f, 0.28f), 0.080f,  28f, 1.00f, 0f, new Color(184, 224, 255), new Color(255, 254, 255), 0.82f, 1.0f, CosmicBokehKind.CrispClusterStar),
                new(new(0.20f, 0.34f), 0.076f,  40f, 1.00f, 0f, new Color(106, 178, 255), new Color(248, 253, 255), 0.88f, 1.0f, CosmicBokehKind.CrispClusterStar),
                new(new(0.84f, 0.36f), 0.084f,  44f, 1.00f, 0f, new Color(255, 168, 108), new Color(255, 250, 238), 0.90f, 1.0f, CosmicBokehKind.CrispClusterStar),
                new(new(0.71f, 0.64f), 0.078f,  38f, 1.00f, 0f, new Color(255, 108, 152), new Color(255, 244, 250), 0.86f, 1.0f, CosmicBokehKind.CrispClusterStar),
                new(new(0.30f, 0.78f), 0.074f,  32f, 1.00f, 0f, new Color(132, 208, 255), new Color(248, 253, 255), 0.82f, 1.0f, CosmicBokehKind.CrispClusterStar),
                new(new(0.11f, 0.13f), 0.070f,  30f, 1.00f, 0f, new Color(255, 208, 142), new Color(255, 252, 246), 0.78f, 1.0f, CosmicBokehKind.CrispClusterStar),
                new(new(0.92f, 0.82f), 0.074f,  36f, 1.00f, 0f, new Color(152, 174, 255), new Color(248, 251, 255), 0.84f, 1.0f, CosmicBokehKind.CrispClusterStar),
                new(new(0.41f, 0.72f), 0.072f,  28f, 1.00f, 0f, new Color(255, 130, 92),  new Color(255, 248, 240), 0.80f, 1.0f, CosmicBokehKind.CrispClusterStar)
            ],
            StarPalette:
            [
                new Color(108, 184, 255),
                new Color(156, 232, 255),
                new Color(250, 250, 255),
                new Color(255, 224, 152),
                new Color(255, 150, 74),
                new Color(255, 68, 102),
                new Color(216, 120, 255),
                new Color(255, 140, 196)
            ],
            PinpointCount: 250,
            Seed: 104729,
            GlobalBrightness: 1.04f,
            ParallaxScale: 1.0f
        );
    }

    public static void DrawCosmicBokehBackdrop(
        SpriteBatch sb,
        Vector2 originViewportPx,
        float maskRadiusPx,
        int viewportWidth,
        int viewportHeight,
        in CosmicBokehSkyProfile profile,
        float opacity = 1f)
    {
        if (Main.dedServ || opacity <= 0.01f || maskRadiusPx <= 24f || viewportWidth <= 0 || viewportHeight <= 0)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        float master = Math.Clamp(opacity * profile.GlobalBrightness, 0f, 1.5f);

        Texture2D bloom = SoftBloomCircle;
        Texture2D swirl = SoftVortexSwirl;
        Texture2D starRay = PointedStarRay;
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        Vector2 swirlOrig = swirl.Size() * 0.5f;
        Vector2 starOrig = starRay.Size() * 0.5f;

        Vector2 cam = Main.screenPosition * profile.ParallaxScale;

        float MaskAt(Vector2 p, float feather = 85f)
        {
            float d = Vector2.Distance(p, originViewportPx);
            return MathHelper.SmoothStep(1f, 0f, Math.Clamp((d - (maskRadiusPx - feather)) / (feather * 1.35f), 0f, 1f)) * master;
        }

        Vector2 Wrap(Vector2 norm, float par)
        {
            float x = ((norm.X * viewportWidth - cam.X * par) % viewportWidth + viewportWidth) % viewportWidth;
            float y = ((norm.Y * viewportHeight - cam.Y * par) % viewportHeight + viewportHeight) % viewportHeight;
            return new Vector2(x, y);
        }

        var objs = profile.Objects;
        for (int i = 0; i < objs.Length; i++)
        {
            ref readonly CosmicBokehObject o = ref objs[i];
            if (o.Kind != CosmicBokehKind.NebulaCloud) continue;

            Vector2 pos = Wrap(o.NormPos, o.Parallax);
            float m = MaskAt(pos, 130f) * o.Brightness;
            if (m <= 0.008f) continue;

            float breathe = 0.92f + 0.08f * MathF.Sin(time * 0.38f + i * 1.7f);
            float w = o.SizePx * o.BlurSoftness;
            float h = w * o.AspectRatio;

            sb.Draw(bloom, pos, null, Emission(o.HaloColor, 0.72f * breathe * m),
                o.TiltRad, bloomOrig, new Vector2(w / bloom.Width, h / bloom.Height), SpriteEffects.None, 0f);
            sb.Draw(bloom, pos, null, Emission(o.CoreColor, 0.36f * breathe * m),
                o.TiltRad, bloomOrig, new Vector2((w * 0.56f) / bloom.Width, (h * 0.56f) / bloom.Height), SpriteEffects.None, 0f);
        }

        for (int i = 0; i < objs.Length; i++)
        {
            ref readonly CosmicBokehObject o = ref objs[i];
            if (o.Kind != CosmicBokehKind.BlurredGalaxy) continue;

            Vector2 pos = Wrap(o.NormPos, o.Parallax);
            float m = MaskAt(pos, 95f) * o.Brightness;
            if (m <= 0.01f) continue;

            float breathe = 0.94f + 0.06f * MathF.Sin(time * 0.48f + i * 2.3f);
            float w = o.SizePx * o.BlurSoftness;
            float h = w * o.AspectRatio;

            sb.Draw(bloom, pos, null, Emission(o.HaloColor, 0.44f * breathe * m),
                o.TiltRad, bloomOrig, new Vector2((w * 1.44f) / bloom.Width, (h * 1.44f) / bloom.Height), SpriteEffects.None, 0f);
            sb.Draw(swirl, pos, null, Emission(o.HaloColor, 0.26f * breathe * m),
                o.TiltRad + 0.15f, swirlOrig, new Vector2((w * 1.06f) / swirl.Width, (h * 1.06f) / swirl.Height), SpriteEffects.None, 0f);
            sb.Draw(bloom, pos, null, Emission(Color.Lerp(o.HaloColor, o.CoreColor, 0.55f), 0.60f * breathe * m),
                o.TiltRad, bloomOrig, new Vector2((w * 0.84f) / bloom.Width, (h * 0.84f) / bloom.Height), SpriteEffects.None, 0f);
            sb.Draw(bloom, pos, null, Emission(o.CoreColor, 0.76f * breathe * m),
                o.TiltRad, bloomOrig, new Vector2((w * 0.44f) / bloom.Width, (h * 0.46f) / bloom.Height), SpriteEffects.None, 0f);
        }

        int pinCount = Math.Clamp(profile.PinpointCount, 0, 320);
        Color[] palette = profile.StarPalette is { Length: > 0 } ? profile.StarPalette : [Color.White];
        float seedF = profile.Seed * 0.0013f;

        for (int i = 0; i < pinCount; i++)
        {
            float h1 = Hash01(i * 19.37f + seedF);
            float h2 = Hash01(i * 37.91f + seedF + 4.3f);
            float h3 = Hash01(i * 53.13f + seedF + 9.7f);
            float h4 = Hash01(i * 71.77f + seedF + 2.1f);

            int depthTier = i % 4;
            float par = depthTier switch { 0 => 0.025f, 1 => 0.052f, 2 => 0.082f, _ => 0.115f };
            Vector2 pos = Wrap(new Vector2(h1, h2), par);
            float m = MaskAt(pos, 52f);
            if (m <= 0.015f) continue;

            float twinkle = 0.78f + 0.22f * MathF.Sin(time * (0.8f + h4 * 1.4f) + h1 * 42f);
            float depthAlpha = MathHelper.Lerp(0.42f, 1.0f, depthTier / 3f);
            float alpha = MathHelper.Lerp(0.48f, 1.0f, h3) * depthAlpha * twinkle * m;

            Color starCol = palette[(int)(h4 * palette.Length) % palette.Length];

            float sizeMag = h3 * h3;
            float corePx = MathHelper.Lerp(2.8f, 13.5f, sizeMag) * MathHelper.Lerp(0.72f, 1.25f, depthTier / 3f);

            float haloMult = sizeMag > 0.45f ? 4.8f : 3.4f;
            sb.Draw(bloom, pos, null, Emission(starCol, (0.38f + 0.36f * sizeMag) * alpha),
                0f, bloomOrig, (corePx * haloMult) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, pos, null, Emission(Color.Lerp(starCol, Color.White, 0.75f), 0.98f * alpha),
                0f, bloomOrig, (corePx * 1.55f) / bloom.Width, SpriteEffects.None, 0f);

            if (h3 > 0.82f)
            {
                float spikeLen = corePx * 5.2f;
                float spikeThick = Math.Max(2.2f, corePx * 0.42f);
                sb.Draw(starRay, pos, null, Emission(starCol, 0.66f * alpha),
                    0f, starOrig, new Vector2(spikeLen / starRay.Width, (spikeThick * 1.45f) / starRay.Height), SpriteEffects.None, 0f);
                sb.Draw(starRay, pos, null, Emission(starCol, 0.66f * alpha),
                    MathHelper.PiOver2, starOrig, new Vector2(spikeLen / starRay.Width, (spikeThick * 1.45f) / starRay.Height), SpriteEffects.None, 0f);
                sb.Draw(starRay, pos, null, Emission(Color.White, 0.86f * alpha),
                    0f, starOrig, new Vector2((spikeLen * 0.68f) / starRay.Width, spikeThick / starRay.Height), SpriteEffects.None, 0f);
                sb.Draw(starRay, pos, null, Emission(Color.White, 0.86f * alpha),
                    MathHelper.PiOver2, starOrig, new Vector2((spikeLen * 0.68f) / starRay.Width, spikeThick / starRay.Height), SpriteEffects.None, 0f);
            }
        }

        for (int i = 0; i < objs.Length; i++)
        {
            ref readonly CosmicBokehObject o = ref objs[i];
            if (o.Kind != CosmicBokehKind.GlowingOrb) continue;

            Vector2 pos = Wrap(o.NormPos, o.Parallax);
            float m = MaskAt(pos, 95f) * o.Brightness;
            if (m <= 0.01f) continue;

            float breathe = 0.93f + 0.07f * MathF.Sin(time * 0.68f + i * 2.9f);
            float outerD = o.SizePx * o.BlurSoftness * (0.97f + 0.04f * breathe);

            sb.Draw(bloom, pos, null, Emission(o.HaloColor, 0.58f * breathe * m),
                0f, bloomOrig, (outerD * 1.56f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, pos, null, Emission(o.HaloColor, 0.86f * breathe * m),
                0f, bloomOrig, (outerD * 0.95f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, pos, null, Emission(Color.Lerp(o.HaloColor, o.CoreColor, 0.65f), 0.94f * breathe * m),
                0f, bloomOrig, (outerD * 0.50f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, pos, null, Emission(o.CoreColor, 0.98f * breathe * m),
                0f, bloomOrig, (outerD * 0.30f) / bloom.Width, SpriteEffects.None, 0f);
        }

        for (int i = 0; i < objs.Length; i++)
        {
            ref readonly CosmicBokehObject o = ref objs[i];
            if (o.Kind != CosmicBokehKind.CrispClusterStar) continue;

            Vector2 pos = Wrap(o.NormPos, o.Parallax);
            float m = MaskAt(pos, 75f) * o.Brightness;
            if (m <= 0.01f) continue;

            float twinkle = 0.84f + 0.16f * MathF.Sin(time * (1.25f + (i % 4) * 0.32f) + i * 2.1f);
            float sz = o.SizePx * (0.94f + 0.10f * twinkle);
            float raySpan = sz * 2.85f;
            float rayThick = Math.Max(2.8f, sz * 0.14f);

            sb.Draw(bloom, pos, null, Emission(o.HaloColor, 0.54f * twinkle * m),
                0f, bloomOrig, (sz * 2.25f) / bloom.Width, SpriteEffects.None, 0f);

            sb.Draw(starRay, pos, null, Emission(o.HaloColor, 0.88f * twinkle * m),
                0f, starOrig, new Vector2(raySpan / starRay.Width, (rayThick * 1.55f) / starRay.Height), SpriteEffects.None, 0f);
            sb.Draw(starRay, pos, null, Emission(o.HaloColor, 0.88f * twinkle * m),
                MathHelper.PiOver2, starOrig, new Vector2((raySpan * 1.18f) / starRay.Width, (rayThick * 1.55f) / starRay.Height), SpriteEffects.None, 0f);

            sb.Draw(starRay, pos, null, Emission(o.CoreColor, 0.98f * twinkle * m),
                0f, starOrig, new Vector2((raySpan * 0.72f) / starRay.Width, (rayThick * 0.62f) / starRay.Height), SpriteEffects.None, 0f);
            sb.Draw(starRay, pos, null, Emission(o.CoreColor, 0.98f * twinkle * m),
                MathHelper.PiOver2, starOrig, new Vector2((raySpan * 0.86f) / starRay.Width, (rayThick * 0.62f) / starRay.Height), SpriteEffects.None, 0f);

            sb.Draw(bloom, pos, null, Emission(o.CoreColor, 0.98f * m),
                0f, bloomOrig, (sz * 0.52f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, pos, null, Emission(Color.White, 1.0f * m),
                0f, bloomOrig, (sz * 0.28f) / bloom.Width, SpriteEffects.None, 0f);
        }
    }

    // =========================================================================
    // D. REUSABLE V-SHAPED BLACK FLAME WING BURST (uses MinaVoidFlame.fxb!)
    //    Erupts symmetrically at +-HalfSpreadRad forward from the impact origin
    //    along the strike direction (e.g., when Mina's attacking dash hits player).
    // =========================================================================

    public readonly record struct BlackFlameVBurstProfile(
        float HalfSpreadRad = 0.785f,       // ~45° в каждую сторону от вектора удара (V-образно вперёд!)
        float LengthPx = 880f,
        float OuterFlameWidthPx = 185f,
        float InnerFlameWidthPx = 92f,
        float StartOffsetPx = 14f,
        float FlameSpeed = 15.5f,
        Color SpineGlowColor = default,
        Color SecondaryAccent = default,
        Color CoreColor = default,
        float Seed = 3.1f)
    {
        public static BlackFlameVBurstProfile MinaDashPierce { get; } = new(
            HalfSpreadRad: 0.77f, // ~44° V-образный веер вперёд-в стороны от игрока
            LengthPx: 920f,
            OuterFlameWidthPx: 196f,
            InnerFlameWidthPx: 96f,
            StartOffsetPx: 14f,
            FlameSpeed: 16.5f,
            SpineGlowColor: new Color(245, 20, 56),
            SecondaryAccent: new Color(152, 40, 242),
            CoreColor: new Color(255, 242, 248),
            Seed: 3.1f
        );
    }

    /// <summary>
    /// Рисует V-образный веер быстро бегущих чёрных огненных языков (MinaVoidFlame.fxb +
    /// 3D-языки чёрного пламени с раскалённой багрово-белой кромкой), расходящихся вперёд-в стороны
    /// от точки удара (игрока) вдоль вектора impactAngle!
    /// </summary>
    public static void DrawBlackFlameVBurst(
        SpriteBatch sb,
        Vector2 originWorld,
        float impactAngle,
        float progress,
        in BlackFlameVBurstProfile profile,
        float opacity = 1f,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || progress < 0f || progress >= 1f || opacity <= 0.005f)
            return;

        float p = Math.Clamp(progress, 0f, 1f);
        float surgeEase = 1f - MathF.Pow(1f - Math.Clamp(p / 0.22f, 0f, 1f), 3.0f);
        float fade = MathF.Pow(1f - p, 1.18f) * Math.Clamp(opacity, 0f, 1.5f);
        if (fade <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Matrix activeTransform = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Vector2 originScreen = originWorld - Main.screenPosition;

        Color spineGlow = profile.SpineGlowColor.A == 0 ? new Color(245, 20, 56) : profile.SpineGlowColor;
        Color accent = profile.SecondaryAccent.A == 0 ? new Color(152, 40, 242) : profile.SecondaryAccent;
        Color coreCol = profile.CoreColor.A == 0 ? new Color(255, 242, 248) : profile.CoreColor;

        float curLen = MathHelper.Lerp(140f, profile.LengthPx, surgeEase) * (1f - 0.14f * p);
        float widthEnv = MathHelper.Lerp(0.75f, 1.08f, surgeEase) * (0.45f + 0.55f * fade);

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D ray = ElongatedNeedleRay;
        Texture2D bloom = SoftBloomCircle;
        Vector2 rayOrig = new(0f, ray.Height * 0.5f);
        Vector2 diamOrig = new(0f, diamond.Height * 0.5f);

        Effect? flameFx = GetVoidFlameEffect();

        // Две симметричные ветви V-образного разлёта (arm = -1 левая, arm = +1 правая)
        for (int arm = -1; arm <= 1; arm += 2)
        {
            float wingAngle = impactAngle + arm * profile.HalfSpreadRad;
            Vector2 dir = wingAngle.ToRotationVector2();
            // Внешняя нормаль наружу от оси V
            Vector2 outNorm = arm < 0 ? new Vector2(dir.Y, -dir.X) : new Vector2(-dir.Y, dir.X);
            Vector2 startScreen = originScreen + dir * profile.StartOffsetPx;
            float armSeed = profile.Seed + arm * 5.7f;

            // 1. Двусторонний нативный HLSL-шейдер MinaVoidFlame.fxb на каждом крыле V!
            //    (Внешняя широкая полоса уходит наружу, внутренняя поуже даёт объёмный двусторонний факел!)
            if (flameFx != null)
            {
                float outerW = profile.OuterFlameWidthPx * widthEnv;
                float innerW = profile.InnerFlameWidthPx * widthEnv;

                sb.End();
                sb.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp,
                    DepthStencilState.None, Main.Rasterizer, flameFx, activeTransform);

                // 1a. Основное широкое пламя наружу от V
                flameFx.Parameters["uTime"]?.SetValue(time);
                flameFx.Parameters["uSpeed"]?.SetValue(profile.FlameSpeed);
                flameFx.Parameters["uOpacity"]?.SetValue(fade);
                flameFx.Parameters["uSeed"]?.SetValue(armSeed);
                flameFx.Parameters["uSide"]?.SetValue((float)arm);

                Vector2 pivotOut = arm > 0 ? new Vector2(0f, 0f) : new Vector2(0f, pixel.Height);
                sb.Draw(pixel, startScreen, null, Color.White, wingAngle, pivotOut,
                    new Vector2(curLen / pixel.Width, outerW / pixel.Height), SpriteEffects.None, 0f);

                // 1b. Внутренний слой пламени для объёма самого «языка»
                if (innerW > 8f)
                {
                    flameFx.Parameters["uSpeed"]?.SetValue(profile.FlameSpeed * 1.18f);
                    flameFx.Parameters["uOpacity"]?.SetValue(fade * 0.82f);
                    flameFx.Parameters["uSeed"]?.SetValue(armSeed + 13.4f);
                    flameFx.Parameters["uSide"]?.SetValue((float)(-arm));

                    Vector2 pivotIn = arm > 0 ? new Vector2(0f, pixel.Height) : new Vector2(0f, 0f);
                    sb.Draw(pixel, startScreen, null, Color.White, wingAngle, pivotIn,
                        new Vector2((curLen * 0.86f) / pixel.Width, innerW / pixel.Height), SpriteEffects.None, 0f);
                }

                sb.End();
                sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                    DepthStencilState.None, Main.Rasterizer, null, activeTransform);
            }

            // 2. Быстро бегущие 3D-языки чёрного огня в багрово-белой короне вдоль каждого крыла V
            const int tongueCount = 16;
            float scrollRate = 1350f;
            for (int i = 0; i < tongueCount; i++)
            {
                float fracAlong = ((i + 0.35f) / tongueCount + p * 0.85f) % 1f;
                float travel = fracAlong * (curLen * 0.88f);
                float h1 = Hash01(i * 19.3f + armSeed);
                float h2 = Hash01(i * 31.7f + armSeed);
                float taper = MathF.Sin(fracAlong * MathHelper.Pi) * (1f - 0.35f * fracAlong);
                if (taper <= 0.05f) continue;

                float tLen = MathHelper.Lerp(95f, 225f, h1) * taper * fade;
                float tWidth = MathHelper.Lerp(26f, 68f, h2) * taper * fade;
                float sgn = (i % 3 == 0) ? -arm : arm;
                float lickAngle = wingAngle + sgn * MathHelper.Lerp(0.14f, 0.44f, h1);
                Vector2 root = startScreen + dir * travel + outNorm * ((sgn == arm ? 1f : -0.45f) * (6f + 12f * h2));

                // Раскалённая багрово-фиолетовая кайма
                sb.Draw(diamond, root, null, Emission(i % 2 == 0 ? spineGlow : accent, 0.90f * fade),
                    lickAngle, diamOrig, new Vector2((tLen * 1.16f) / diamond.Width, (tWidth * 1.28f) / diamond.Height), SpriteEffects.None, 0f);
                // Бело-горячий обод
                sb.Draw(diamond, root, null, Emission(coreCol, 0.62f * fade),
                    lickAngle, diamOrig, new Vector2((tLen * 1.06f) / diamond.Width, (tWidth * 1.10f) / diamond.Height), SpriteEffects.None, 0f);
                // Угольно-чёрный язык пламени строго внутри сияющей короны!
                sb.Draw(diamond, root, null, Surface(Color.Black, 0.99f * fade),
                    lickAngle, diamOrig, new Vector2((tLen * 0.92f) / diamond.Width, (tWidth * 0.82f) / diamond.Height), SpriteEffects.None, 0f);

                // Прокрутка времени не используется напрямую для траектории, добавляем микро-искры
                _ = scrollRate;
            }

            // 3. Острый горящий стержень каждого крыла V (чётко читает V-геометрию с первого кадра!)
            float spineThick = MathHelper.Lerp(24f, 5f, p) * fade;
            sb.Draw(ray, startScreen, null, Surface(Color.Black, 0.88f * fade),
                wingAngle, rayOrig, new Vector2((curLen * 0.95f) / ray.Width, (spineThick * 1.65f) / ray.Height), SpriteEffects.None, 0f);
            sb.Draw(ray, startScreen, null, Emission(spineGlow, 0.96f * fade),
                wingAngle, rayOrig, new Vector2(curLen / ray.Width, (spineThick * 1.15f) / ray.Height), SpriteEffects.None, 0f);
            sb.Draw(ray, startScreen, null, Emission(coreCol, 0.98f * fade),
                wingAngle, rayOrig, new Vector2((curLen * 0.78f) / ray.Width, (spineThick * 0.36f) / ray.Height), SpriteEffects.None, 0f);
        }

        // 4. Вспышка и тёмная подложка в точке выхода V-крыльев на игроке
        float rootFlash = Math.Clamp(1f - p * 2.4f, 0f, 1f);
        if (rootFlash > 0.02f)
        {
            sb.Draw(bloom, originScreen, null, Surface(Color.Black, 0.75f * rootFlash),
                0f, bloom.Size() * 0.5f, (135f * surgeEase) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, originScreen, null, Emission(spineGlow, 0.82f * rootFlash),
                0f, bloom.Size() * 0.5f, (110f * surgeEase) / bloom.Width, SpriteEffects.None, 0f);
            DrawSharpCrossFlare(originScreen, impactAngle, p, 220f, 18f,
                Color.Black, spineGlow, coreCol, rootFlash, 0.65f);
        }
    }
}
