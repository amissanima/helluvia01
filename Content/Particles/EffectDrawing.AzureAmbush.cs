#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public sealed record AzureAmbushPalette(
        Color DeepAbyss,
        Color SanctumBlue,
        Color SeraphAzure,
        Color IvoryGold,
        Color PureWhite,
        Color EmeraldHeal,
        Color MintCore)
    {
        public static AzureAmbushPalette Default { get; } = new(
            DeepAbyss: new Color(6, 16, 36),
            SanctumBlue: new Color(34, 118, 224),
            SeraphAzure: new Color(115, 226, 255),
            IvoryGold: new Color(255, 226, 148),
            PureWhite: new Color(246, 252, 255),
            EmeraldHeal: new Color(56, 232, 142),
            MintCore: new Color(214, 255, 232)
        );
    }

    public static readonly BurningShockwaveProfile AzurePortalRuptureWave = BurningShockwaveProfile.CosmicAbyss with
    {
        CoreColor = new Color(242, 252, 255),
        MidColor = new Color(115, 226, 255),
        TrailColor = new Color(26, 72, 168),
        StartRadiusPx = 32f,
        MaxRadiusPx = 1150f,
        EdgeThicknessPx = 22f,
        TrailLengthPx = 260f,
        FlowSpeed = 3.0f
    };

    public static readonly BurningShockwaveProfile AzureHolyBurstWave = BurningShockwaveProfile.CosmicAbyss with
    {
        CoreColor = new Color(246, 253, 255),
        MidColor = new Color(115, 226, 255),
        TrailColor = new Color(30, 104, 218),
        StartRadiusPx = 14f,
        MaxRadiusPx = 175f,
        EdgeThicknessPx = 16f,
        TrailLengthPx = 76f,
        EdgeJaggednessPx = 10f,
        FlowSpeed = 3.4f,
        ExpandEasePower = 2.6f
    };

    private static readonly OccultRingTier[] PriestAngelicCircleTiers =
    {
        new(
            RadiusPx: 64f,
            DepthParallax: 0.03f,
            RotationSpeed: 0.52f,
            PerimeterGlyphCount: 10,
            GlyphScale: 0.66f,
            RadialRaysDiameter: 112f,
            RadialRaysIntensity: 0.34f,
            IncludePentagram: false,
            MinAlpha: 0.32f,
            MaxAlpha: 0.90f,
            DarkColor: new Color(8, 22, 46),
            PrimaryColor: new Color(115, 226, 255),
            CoreColor: new Color(242, 252, 255)
        )
    };

    // Геометрические священные глифы для каста лечения Priest (зелёные и лазурные)
    private static readonly Vector4[][] SacredHealGlyphs =
    [
        [new(0, -7, 0, 7), new(-5, -2, 5, -2), new(0, -7, 4, -2), new(0, -7, -4, -2)],
        [new(-5, 0, 0, -6), new(0, -6, 5, 0), new(5, 0, 0, 6), new(0, 6, -5, 0), new(0, -3, 0, 3)],
        [new(-5, -5, 5, -5), new(0, -5, 0, 7), new(-4, 2, 4, 2)],
        [new(-5, 5, 0, -6), new(0, -6, 5, 5), new(-4, 1, 4, 1)],
        [new(0, -7, 0, 7), new(-5, -4, 5, 4), new(5, -4, -5, 4)],
        [new(-4, -6, -4, 6), new(4, -6, 4, 6), new(-4, 0, 4, 0), new(0, -7, 0, 7)]
    ];

    public static void DrawAzureSanctuaryPortal(
        SpriteBatch sb,
        Vector2 worldCenter,
        float openProgress,
        float stabilityGlow,
        Matrix? transformMatrix = null,
        AzureAmbushPalette? palette = null)
    {
        if (Main.dedServ || openProgress <= 0.005f)
            return;

        AzureAmbushPalette pal = palette ?? AzureAmbushPalette.Default;
        float t = Math.Clamp(openProgress, 0f, 1f);
        float time = Main.GlobalTimeWrappedHourly;
        Vector2 screenCenter = worldCenter - Main.screenPosition;

        float breath = 0.94f + 0.06f * MathF.Sin(time * 6.5f);
        float radius = MathHelper.Lerp(18f, 92f, MathHelper.SmoothStep(0f, 1f, t)) * breath;

        Texture2D bloom = SoftBloomCircle;
        Texture2D ring = SoftShockwaveRing;
        Texture2D diamond = SoftSharpDiamond;

        sb.Draw(bloom, screenCenter, null, Surface(pal.DeepAbyss, 0.84f * t),
            0f, bloom.Size() * 0.5f, (radius * 2.9f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, screenCenter, null, Emission(pal.SeraphAzure, (0.48f + 0.22f * stabilityGlow) * t),
            0f, bloom.Size() * 0.5f, (radius * 2.5f) / bloom.Width, SpriteEffects.None, 0f);

        DrawDimensionalTear(
            worldCenter: worldCenter,
            rotation: MathHelper.PiOver2,
            lengthPx: radius * 2.65f,
            widthPx: radius * 1.15f,
            openProgress: t,
            seed: 4.17f,
            abyssColor: pal.DeepAbyss,
            nebulaColor: pal.SanctumBlue,
            rimColor: stabilityGlow > 0.1f ? pal.IvoryGold : pal.SeraphAzure,
            intensity: (1.15f + 0.35f * stabilityGlow) * t,
            transformMatrix: transformMatrix
        );

        DrawAccretionVortex(
            worldCenter: worldCenter,
            diameterPx: radius * 2.15f,
            intensity: 1.05f * t,
            suctionSpeed: stabilityGlow > 0.1f ? 1.1f : 2.3f,
            darkColor: pal.DeepAbyss,
            primaryColor: pal.SeraphAzure,
            coreColor: pal.PureWhite
        );

        DrawSapphireRays(
            sb, screenCenter,
            diameterPx: radius * 2.75f,
            rotation: time * 0.9f,
            outerColor: pal.SanctumBlue,
            innerColor: pal.SeraphAzure,
            coreColor: pal.PureWhite,
            intensity: 0.72f * t,
            rayDensity: 1.15f,
            coreRadius: 0.20f
        );

        for (int i = 0; i < 2; i++)
        {
            float a = time * (i == 0 ? 0.85f : -0.65f) + i * MathHelper.PiOver4;
            float r = radius * (i == 0 ? 1.12f : 1.34f);
            Color rimCol = i == 0 ? pal.SeraphAzure : pal.IvoryGold;
            sb.Draw(ring, screenCenter, null, Emission(rimCol, 0.55f * t),
                a, ring.Size() * 0.5f, new Vector2(r * 1.45f, r * 2.15f) / ring.Size(), SpriteEffects.None, 0f);
        }

        sb.Draw(diamond, screenCenter, null, Emission(pal.PureWhite, 0.92f * t),
            MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2(radius * 1.15f, radius * 0.24f) / diamond.Size(), SpriteEffects.None, 0f);
    }

    public static void DrawAzureArenaBounds(
        SpriteBatch sb,
        Rectangle arenaWorld,
        Vector2 playerWorld,
        float opacity,
        float bumpFlash,
        AzureAmbushPalette? palette = null)
    {
        if (Main.dedServ || opacity <= 0.005f || arenaWorld.Width <= 0 || arenaWorld.Height <= 0)
            return;

        AzureAmbushPalette pal = palette ?? AzureAmbushPalette.Default;
        float op = Math.Clamp(opacity, 0f, 1f);
        float time = Main.GlobalTimeWrappedHourly;

        Vector2 tl = new Vector2(arenaWorld.Left, arenaWorld.Top) - Main.screenPosition;
        Vector2 tr = new Vector2(arenaWorld.Right, arenaWorld.Top) - Main.screenPosition;
        Vector2 bl = new Vector2(arenaWorld.Left, arenaWorld.Bottom) - Main.screenPosition;
        Vector2 br = new Vector2(arenaWorld.Right, arenaWorld.Bottom) - Main.screenPosition;

        Texture2D ribbon = SoftBeamRibbon;
        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 ribbonOrig = new(0f, ribbon.Height * 0.5f);

        float pulse = 0.85f + 0.15f * MathF.Sin(time * 5.2f);
        float boost = 1f + 0.55f * Math.Clamp(bumpFlash, 0f, 1f);

        void DrawEdge(Vector2 a, Vector2 b)
        {
            Vector2 delta = b - a;
            float len = delta.Length();
            if (len < 2f) return;

            float rot = MathF.Atan2(delta.Y, delta.X);
            sb.Draw(ribbon, a, null, Surface(pal.DeepAbyss, 0.65f * op), rot, ribbonOrig, new Vector2(len / ribbon.Width, 26f / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, a, null, Emission(pal.SanctumBlue, 0.62f * op * pulse * boost), rot, ribbonOrig, new Vector2(len / ribbon.Width, (18f * boost) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, a, null, Emission(pal.SeraphAzure, 0.88f * op * boost), rot, ribbonOrig, new Vector2(len / ribbon.Width, 6.5f / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, a, null, Emission(pal.PureWhite, 0.92f * op), rot, ribbonOrig, new Vector2(len / ribbon.Width, 2.2f / ribbon.Height), SpriteEffects.None, 0f);
        }

        DrawEdge(tl, tr);
        DrawEdge(tr, br);
        DrawEdge(br, bl);
        DrawEdge(bl, tl);

        ReadOnlySpan<Vector2> corners = [tl, tr, br, bl];
        for (int i = 0; i < corners.Length; i++)
        {
            Vector2 c = corners[i];
            sb.Draw(bloom, c, null, Emission(pal.SeraphAzure, 0.55f * op * pulse), 0f, bloom.Size() * 0.5f, 62f / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(diamond, c, null, Emission(pal.IvoryGold, 0.90f * op), time * 0.6f + i * MathHelper.PiOver4, diamond.Size() * 0.5f, new Vector2(28f, 10f) / diamond.Size(), SpriteEffects.None, 0f);
        }

        Vector2 pScreen = playerWorld - Main.screenPosition;
        const float proximityThreshold = 135f;

        void DrawProximityFlare(float dist, Vector2 wallPoint, float angle)
        {
            if (dist >= proximityThreshold) return;
            float k = 1f - dist / proximityThreshold;
            float strength = k * k * op * (0.75f + 0.55f * bumpFlash);
            sb.Draw(bloom, wallPoint, null, Emission(pal.SeraphAzure, 0.65f * strength), 0f, bloom.Size() * 0.5f, MathHelper.Lerp(40f, 128f, k) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(diamond, wallPoint, null, Emission(pal.PureWhite, 0.95f * strength), angle, diamond.Size() * 0.5f, new Vector2(MathHelper.Lerp(32f, 118f, k), 8f) / diamond.Size(), SpriteEffects.None, 0f);
        }

        DrawProximityFlare(MathF.Abs(playerWorld.X - arenaWorld.Left), new Vector2(tl.X, pScreen.Y), MathHelper.PiOver2);
        DrawProximityFlare(MathF.Abs(arenaWorld.Right - playerWorld.X), new Vector2(tr.X, pScreen.Y), MathHelper.PiOver2);
        DrawProximityFlare(MathF.Abs(playerWorld.Y - arenaWorld.Top), new Vector2(pScreen.X, tl.Y), 0f);
        DrawProximityFlare(MathF.Abs(arenaWorld.Bottom - playerWorld.Y), new Vector2(pScreen.X, bl.Y), 0f);
    }

    public static void DrawPunisherPhaseAura(SpriteBatch sb, Vector2 worldCenter, float phaseAlpha, Vector2 velocity)
    {
        if (Main.dedServ || phaseAlpha <= 0.01f) return;
        AzureAmbushPalette pal = AzureAmbushPalette.Default;
        Vector2 at = worldCenter - Main.screenPosition;
        Texture2D bloom = SoftBloomCircle;
        Texture2D ring = SoftShockwaveRing;

        float pulse = 0.90f + 0.10f * MathF.Sin(Main.GlobalTimeWrappedHourly * 9f);
        sb.Draw(bloom, at, null, Emission(pal.SeraphAzure, 0.32f * phaseAlpha * pulse), 0f, bloom.Size() * 0.5f, 74f / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(ring, at, null, Emission(pal.IvoryGold, 0.36f * phaseAlpha), velocity.ToRotation(), ring.Size() * 0.5f, new Vector2(44f, 62f) / ring.Size(), SpriteEffects.None, 0f);
    }

    public static void DrawPunisherLungeTelegraph(SpriteBatch sb, Vector2 worldOrigin, float angle, float lengthPx, float progress)
    {
        if (Main.dedServ || progress <= 0.01f) return;
        AzureAmbushPalette pal = AzureAmbushPalette.Default;
        Vector2 start = worldOrigin - Main.screenPosition;
        Texture2D ribbon = SoftBeamRibbon;
        Texture2D bloom = SoftBloomCircle;
        Vector2 orig = new(0f, ribbon.Height * 0.5f);

        float width = MathHelper.Lerp(11f, 2.4f, progress);
        float op = MathHelper.SmoothStep(0f, 1f, Math.Clamp(progress / 0.25f, 0f, 1f));
        Color col = progress > 0.65f ? pal.IvoryGold : pal.SeraphAzure;

        // Фокусирующая точка на дуле арбалета / острие копья
        sb.Draw(bloom, start, null, Emission(col, 0.58f * op), 0f, bloom.Size() * 0.5f, MathHelper.Lerp(16f, 34f, progress) / bloom.Width, SpriteEffects.None, 0f);

        sb.Draw(ribbon, start, null, Emission(col, 0.62f * op), angle, orig, new Vector2(lengthPx / ribbon.Width, width / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, start, null, Emission(pal.PureWhite, 0.86f * op), angle, orig, new Vector2(lengthPx / ribbon.Width, (width * 0.34f) / ribbon.Height), SpriteEffects.None, 0f);
    }

    public static void DrawAzureSpear(SpriteBatch sb, Vector2 worldCenter, float rotation, float opacity)
    {
        if (Main.dedServ || opacity <= 0.01f) return;
        AzureAmbushPalette pal = AzureAmbushPalette.Default;
        Vector2 at = worldCenter - Main.screenPosition;
        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D shard = SoftDiamondShard;

        sb.Draw(bloom, at, null, Emission(pal.SanctumBlue, 0.45f * opacity), 0f, bloom.Size() * 0.5f, 44f / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(diamond, at, null, Surface(pal.DeepAbyss, 0.85f * opacity), rotation, diamond.Size() * 0.5f, new Vector2(68f, 15f) / diamond.Size(), SpriteEffects.None, 0f);
        sb.Draw(shard, at, null, Emission(pal.SeraphAzure, 0.95f * opacity), rotation, shard.Size() * 0.5f, new Vector2(64f, 10f) / shard.Size(), SpriteEffects.None, 0f);
        sb.Draw(shard, at, null, Emission(pal.PureWhite, 0.98f * opacity), rotation, shard.Size() * 0.5f, new Vector2(46f, 4.2f) / shard.Size(), SpriteEffects.None, 0f);
    }

    // =========================================================================
    // 1. BULWARK: КРУГОВОЙ ВЗРЫВ СВЯТОЙ ЛАЗУРНОЙ ЭНЕРГИИ (ВМЕСТО СТОЛБА СВЕТА)
    // =========================================================================

    public static void DrawAzureHolyRadialBurst(
        SpriteBatch sb,
        Vector2 worldCenter,
        float radiusPx,
        float progress01,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || progress01 <= 0f || progress01 >= 1f)
            return;

        AzureAmbushPalette pal = AzureAmbushPalette.Default;
        Vector2 at = worldCenter - Main.screenPosition;
        float t = Math.Clamp(progress01, 0f, 1f);
        float ease = 1f - MathF.Pow(1f - t, 2.8f);
        float fade = MathF.Pow(1f - t, 1.35f);
        float coreFlash = MathF.Pow(1f - Math.Clamp(t * 2.4f, 0f, 1f), 1.6f);

        Texture2D bloom = SoftBloomCircle;
        Texture2D ring = SoftShockwaveRing;

        // 1. Рассеивающийся мягкий круговой свет (многослойный лазурно-белый диффузный ореол)
        float lightDiam = radiusPx * MathHelper.Lerp(0.85f, 2.75f, ease);
        sb.Draw(bloom, at, null, Emission(pal.SanctumBlue, 0.52f * fade),
            0f, bloom.Size() * 0.5f, (lightDiam * 1.18f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, at, null, Emission(pal.SeraphAzure, 0.68f * fade),
            0f, bloom.Size() * 0.5f, (lightDiam * 0.88f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, at, null, Emission(pal.PureWhite, 0.88f * coreFlash),
            0f, bloom.Size() * 0.5f, (lightDiam * 0.52f) / bloom.Width, SpriteEffects.None, 0f);

        // 2. Шейдерная круговая волна святой энергии
        BurningShockwaveProfile wave = AzureHolyBurstWave with
        {
            MaxRadiusPx = radiusPx * 1.12f,
            TrailLengthPx = radiusPx * 0.48f
        };
        DrawBurningShockwave(sb, worldCenter, t, in wave, opacity: 0.92f, transformMatrix: transformMatrix);

        // 3. Радиальные лучи и два тонких расширяющихся святых кольца
        DrawSapphireRays(
            sb, at,
            diameterPx: radiusPx * MathHelper.Lerp(1.1f, 2.45f, ease),
            rotation: t * 1.55f,
            outerColor: pal.SanctumBlue,
            innerColor: pal.SeraphAzure,
            coreColor: pal.PureWhite,
            intensity: 0.95f * fade,
            rayDensity: 1.30f,
            coreRadius: 0.22f
        );

        float outerRingDiam = radiusPx * MathHelper.Lerp(0.40f, 2.25f, ease);
        float innerRingDiam = radiusPx * MathHelper.Lerp(0.22f, 1.65f, ease);
        sb.Draw(ring, at, null, Emission(pal.SeraphAzure, 0.85f * fade),
            t * 1.1f, ring.Size() * 0.5f, outerRingDiam / ring.Width, SpriteEffects.None, 0f);
        sb.Draw(ring, at, null, Emission(pal.IvoryGold, 0.60f * fade),
            -t * 1.6f, ring.Size() * 0.5f, innerRingDiam / ring.Width, SpriteEffects.None, 0f);

        // 4. Короткая центральная вспышка-крест в эпицентре
        if (coreFlash > 0.02f)
        {
            DrawSharpCrossFlare(
                screenPos: at,
                forwardRotation: 0f,
                progress: t,
                maxLengthPx: radiusPx * 1.35f,
                maxThicknessPx: 20f * Math.Clamp(radiusPx / 130f, 0.65f, 1.25f),
                darkColor: pal.DeepAbyss,
                glowColor: pal.SeraphAzure,
                coreColor: pal.PureWhite,
                opacity: 0.90f * coreFlash,
                crossRatio: 0.82f
            );
        }
    }

    // =========================================================================
    // 2. PRIEST: АНГЕЛЬСКИЙ КРУГ (EFFECTDRAWING), ЗЕЛЁНЫЕ/ЛАЗУРНЫЕ ГЛИФЫ И КРИВОЙ ПОТОК ЛЕЧЕНИЯ
    // =========================================================================

    /// <summary>
    /// Рисует лазурный ангельский круг по центру Priest (через DrawConcentricOccultSanctum из EffectDrawing)
    /// и парящие зелёные + лазурные глифы за его спиной, а также мягкую вспышку в момент лечения.
    /// </summary>
    public static void DrawPriestHealAuraAndGlyphs(
        SpriteBatch sb,
        Vector2 priestWorld,
        float charge01,
        float healFlash01)
    {
        if (Main.dedServ || (charge01 <= 0.01f && healFlash01 <= 0.01f))
            return;

        AzureAmbushPalette pal = AzureAmbushPalette.Default;
        Vector2 screenCenter = priestWorld - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        float presence = Math.Max(charge01, healFlash01);

        // 1. Лазурный ангельский круг строго по центру Priest (встроенная система EffectDrawing)
        DrawConcentricOccultSanctum(
            sb,
            priestWorld,
            PriestAngelicCircleTiers,
            completedRings: 1,
            activeRingProgress: 1f,
            flashPulse: healFlash01 * 0.65f
        );

        // 2. Зелёные и лазурные священные глифы за спиной Priest (поднимаются и мягко пульсируют)
        Texture2D bloom = SoftBloomCircle;
        const int glyphCount = 8;
        for (int i = 0; i < glyphCount; i++)
        {
            float baseAngle = i * (MathHelper.TwoPi / glyphCount) + time * (i % 2 == 0 ? 0.65f : -0.52f);
            float orbitR = MathHelper.Lerp(34f, 56f, 0.5f + 0.5f * MathF.Sin(time * 2.4f + i * 1.7f));
            float rise = MathF.Sin(time * 3.1f + i * 2.1f) * 8f;
            Vector2 gPos = screenCenter + new Vector2(MathF.Cos(baseAngle) * orbitR, MathF.Sin(baseAngle) * orbitR * 0.82f + rise);

            bool isGreen = (i % 2) == 0;
            Color glyphCol = isGreen ? pal.EmeraldHeal : pal.SeraphAzure;
            Color coreCol = isGreen ? pal.MintCore : pal.PureWhite;
            float gAlpha = presence * (0.62f + 0.32f * MathF.Sin(time * 5.2f + i * 1.3f));
            float gScale = (0.95f + 0.22f * healFlash01) * MathHelper.Lerp(0.65f, 1.0f, presence);

            sb.Draw(bloom, gPos, null, Emission(glyphCol, 0.26f * gAlpha),
                0f, bloom.Size() * 0.5f, (26f * gScale) / bloom.Width, SpriteEffects.None, 0f);

            DrawSacredGlyph(sb, gPos, SacredHealGlyphs[i % SacredHealGlyphs.Length], gScale, glyphCol, coreCol, gAlpha);
        }

        // 3. Несильная красивая вспышка в момент самого лечения
        if (healFlash01 > 0.02f)
        {
            float progress = 1f - Math.Clamp(healFlash01, 0f, 1f);
            DrawSeraphicStarburstAndRunes(
                screenCenter: screenCenter,
                progress: progress,
                maxRayLengthPx: 145f,
                darkColor: pal.DeepAbyss,
                primaryColor: pal.SeraphAzure,
                secondaryColor: pal.EmeraldHeal,
                coreColor: pal.MintCore,
                intensity: 0.48f,
                grandFinale: false
            );

            sb.Draw(bloom, screenCenter, null, Emission(pal.EmeraldHeal, 0.32f * healFlash01),
                0f, bloom.Size() * 0.5f, 130f / bloom.Width, SpriteEffects.None, 0f);
        }
    }

    private static void DrawSacredGlyph(
        SpriteBatch sb,
        Vector2 screenCenter,
        Vector4[] strokes,
        float scale,
        Color glowColor,
        Color coreColor,
        float alpha)
    {
        for (int s = 0; s < strokes.Length; s++)
        {
            Vector4 st = strokes[s];
            Vector2 a = screenCenter + new Vector2(st.X, st.Y) * scale;
            Vector2 b = screenCenter + new Vector2(st.Z, st.W) * scale;
            DrawBeamSegment(sb, a, b, 3.8f * scale, Emission(glowColor, 0.55f * alpha));
            DrawBeamSegment(sb, a, b, 1.45f * scale, Emission(coreColor, 0.92f * alpha));
        }
    }

    private static readonly Vector2[] _healCurveBuffer = new Vector2[22];

    /// <summary>
    /// Рассеянный плавный зелёный свет лечения, тянущийся НЕ прямой линией (изогнутой дугой Безье) от Priest к цели.
    /// </summary>
    public static void DrawPriestHealStream(
        SpriteBatch sb,
        Vector2 priestWorld,
        Vector2 allyWorld,
        float progress01,
        float arcSign)
    {
        if (Main.dedServ || progress01 <= 0f || progress01 >= 1f)
            return;

        AzureAmbushPalette pal = AzureAmbushPalette.Default;
        float t = Math.Clamp(progress01, 0f, 1f);
        float fadeIn = MathHelper.SmoothStep(0f, 1f, Math.Clamp(t / 0.16f, 0f, 1f));
        float fadeOut = MathF.Pow(1f - Math.Clamp((t - 0.24f) / 0.76f, 0f, 1f), 1.45f);
        float alpha = fadeIn * fadeOut;
        if (alpha <= 0.01f)
            return;

        Vector2 chord = allyWorld - priestWorld;
        float dist = Math.Max(16f, chord.Length());
        Vector2 forward = chord / dist;
        Vector2 perp = new(-forward.Y, forward.X);

        float time = Main.GlobalTimeWrappedHourly;
        float arcAmp = Math.Clamp(dist * 0.34f, 52f, 165f) * (arcSign >= 0f ? 1f : -1f);
        float waveShift = MathF.Sin(time * 6.5f + t * 4f) * 18f;

        // Кубическая кривая с S-образным/дуговым изгибом — гарантированно не прямая линия
        Vector2 c1 = Vector2.Lerp(priestWorld, allyWorld, 0.32f) + perp * (arcAmp + waveShift);
        Vector2 c2 = Vector2.Lerp(priestWorld, allyWorld, 0.72f) + perp * (arcAmp * 0.55f - waveShift * 0.6f);

        // Поток быстро дотягивается до цели в первые 35% времени, затем мягко рассеивается
        float headT = MathHelper.SmoothStep(0f, 1f, Math.Clamp(t / 0.34f, 0f, 1f));
        float tailT = MathHelper.SmoothStep(0f, 1f, Math.Clamp((t - 0.22f) / 0.78f, 0f, 1f)) * 0.65f;

        int samples = _healCurveBuffer.Length;
        for (int i = 0; i < samples; i++)
        {
            float frac = i / (float)(samples - 1);
            float u = MathHelper.Lerp(headT, tailT, frac); // [0] = голова у цели, [last] = хвост у Priest
            float inv = 1f - u;
            Vector2 p =
                (inv * inv * inv) * priestWorld +
                (3f * inv * inv * u) * c1 +
                (3f * inv * u * u) * c2 +
                (u * u * u) * allyWorld;
            _healCurveBuffer[i] = p;
        }

        // 1. Широкая рассеянная зелёная световая лента
        PrimitiveTrailRenderer.DrawGradientTrail(
            _healCurveBuffer,
            baseWidth: 34f * (0.75f + 0.35f * fadeOut),
            startColor: pal.EmeraldHeal,
            endColor: pal.SeraphAzure * 0.45f,
            opacity: 0.42f * alpha,
            headTaper: false
        );

        // 2. Более плотная светлая изумрудно-белая сердцевина потока
        PrimitiveTrailRenderer.DrawGradientTrail(
            _healCurveBuffer,
            baseWidth: 11f * (0.70f + 0.30f * fadeOut),
            startColor: pal.MintCore,
            endColor: pal.EmeraldHeal,
            opacity: 0.78f * alpha,
            headTaper: false
        );

        // 3. Мягкие рассеянные световые сполохи вдоль дуги и на исцеляемом союзнике
        Texture2D bloom = SoftBloomCircle;
        for (int i = 0; i < samples; i += 4)
        {
            float edge = MathF.Sin((i / (float)(samples - 1)) * MathHelper.Pi);
            Vector2 pScreen = _healCurveBuffer[i] - Main.screenPosition;
            sb.Draw(bloom, pScreen, null, Emission(pal.EmeraldHeal, 0.28f * alpha * (0.4f + 0.6f * edge)),
                0f, bloom.Size() * 0.5f, 52f / bloom.Width, SpriteEffects.None, 0f);
        }

        if (headT > 0.75f)
        {
            float targetGlow = MathHelper.SmoothStep(0f, 1f, (headT - 0.75f) / 0.25f) * fadeOut;
            Vector2 allyScreen = allyWorld - Main.screenPosition;
            sb.Draw(bloom, allyScreen, null, Emission(pal.EmeraldHeal, 0.48f * targetGlow),
                0f, bloom.Size() * 0.5f, 94f / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, allyScreen, null, Emission(pal.MintCore, 0.42f * targetGlow),
                0f, bloom.Size() * 0.5f, 48f / bloom.Width, SpriteEffects.None, 0f);
        }
    }

    // =========================================================================
    // 3. INQUISITOR: СТРЕЛА-СИЛУЭТ ИЗ ПУЛЬСИРУЮЩЕЙ ЭНЕРГИИ + ВЫСТРЕЛ-ВЗРЫВ + ВЗРЫВ О ТАЙЛЫ
    // =========================================================================

    /// <summary>
    /// Силуэт арбалетной стрелы-сгустка из пульсирующей лазурно-белой энергии (наконечник, древко, оперение, ореол).
    /// </summary>
    public static void DrawInquisitorEnergyArrow(
        SpriteBatch sb,
        Vector2 worldCenter,
        float rotation,
        float ageTicks,
        float opacity = 1f)
    {
        if (Main.dedServ || opacity <= 0.01f)
            return;

        AzureAmbushPalette pal = AzureAmbushPalette.Default;
        Vector2 at = worldCenter - Main.screenPosition;
        Vector2 forward = rotation.ToRotationVector2();
        Vector2 normal = new(-forward.Y, forward.X);

        float time = Main.GlobalTimeWrappedHourly;
        float pulse = 0.86f + 0.22f * MathF.Sin(time * 36f + ageTicks * 0.7f);
        float corePulse = 0.90f + 0.16f * MathF.Cos(time * 48f - ageTicks * 0.5f);

        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D shard = SoftDiamondShard;
        Texture2D needle = ElongatedNeedleRay;

        // 1. Мягкий пульсирующий энергетический сгусток вокруг силуэта стрелы
        sb.Draw(bloom, at + forward * 4f, null, Emission(pal.SanctumBlue, 0.52f * opacity * pulse),
            rotation, bloom.Size() * 0.5f, new Vector2(86f * pulse, 34f * pulse) / bloom.Size(), SpriteEffects.None, 0f);
        sb.Draw(bloom, at + forward * 8f, null, Emission(pal.SeraphAzure, 0.62f * opacity * corePulse),
            rotation, bloom.Size() * 0.5f, new Vector2(54f * corePulse, 20f * corePulse) / bloom.Size(), SpriteEffects.None, 0f);

        // 2. Энергетическое древко (сужающийся сгусток)
        Vector2 shaftPos = at - forward * 4f;
        sb.Draw(shard, shaftPos, null, Surface(pal.DeepAbyss, 0.72f * opacity),
            rotation, shard.Size() * 0.5f, new Vector2(58f, 9.5f) / shard.Size(), SpriteEffects.None, 0f);
        sb.Draw(shard, shaftPos, null, Emission(pal.SeraphAzure, 0.95f * opacity * pulse),
            rotation, shard.Size() * 0.5f, new Vector2(56f * pulse, 7.2f * pulse) / shard.Size(), SpriteEffects.None, 0f);
        sb.Draw(shard, shaftPos, null, Emission(pal.PureWhite, 0.98f * opacity * corePulse),
            rotation, shard.Size() * 0.5f, new Vector2(46f, 3.2f * corePulse) / shard.Size(), SpriteEffects.None, 0f);

        // 3. Острый широкий наконечник стрелы (боковые грани + пронзающее острие)
        Vector2 tipPos = at + forward * 21f;
        sb.Draw(diamond, tipPos - forward * 2f, null, Emission(pal.SeraphAzure, 0.96f * opacity),
            rotation, diamond.Size() * 0.5f, new Vector2(26f * corePulse, 13f * pulse) / diamond.Size(), SpriteEffects.None, 0f);
        sb.Draw(diamond, tipPos, null, Emission(pal.PureWhite, 1.0f * opacity),
            rotation, diamond.Size() * 0.5f, new Vector2(20f, 5.5f) / diamond.Size(), SpriteEffects.None, 0f);

        for (int side = -1; side <= 1; side += 2)
        {
            // Боковые зубцы наконечника (чётко читается силуэт стрелы!)
            Vector2 barbRoot = tipPos - forward * 2f;
            float barbAngle = rotation + MathHelper.Pi + side * 0.46f;
            sb.Draw(needle, barbRoot, null, Emission(pal.SeraphAzure, 0.94f * opacity),
                barbAngle, new Vector2(0f, needle.Height * 0.5f), new Vector2(20f * pulse / needle.Width, 5.2f / needle.Height), SpriteEffects.None, 0f);
            sb.Draw(needle, barbRoot, null, Emission(pal.PureWhite, 0.96f * opacity),
                barbAngle, new Vector2(0f, needle.Height * 0.5f), new Vector2(14f / needle.Width, 2.2f / needle.Height), SpriteEffects.None, 0f);

            // Оперение стрелы в хвосте
            Vector2 fletchRoot = at - forward * 22f + normal * (side * 1.5f);
            float fletchAngle = rotation + MathHelper.Pi + side * 0.42f;
            sb.Draw(needle, fletchRoot, null, Emission(pal.SeraphAzure, 0.85f * opacity),
                fletchAngle, new Vector2(0f, needle.Height * 0.5f), new Vector2(17f / needle.Width, 4.4f / needle.Height), SpriteEffects.None, 0f);
            sb.Draw(needle, fletchRoot, null, Emission(pal.PureWhite, 0.88f * opacity),
                fletchAngle, new Vector2(0f, needle.Height * 0.5f), new Vector2(11f / needle.Width, 1.8f / needle.Height), SpriteEffects.None, 0f);
        }
    }

    /// <summary>
    /// Компактный эффектный взрыв + направленный shockwave в момент выстрела арбалета Инквизитора.
    /// </summary>
    public static void DrawInquisitorShotMuzzleBlast(
        SpriteBatch sb,
        Vector2 muzzleWorld,
        float aimAngle,
        float progress01)
    {
        if (Main.dedServ || progress01 <= 0f || progress01 >= 1f)
            return;

        AzureAmbushPalette pal = AzureAmbushPalette.Default;
        Vector2 at = muzzleWorld - Main.screenPosition;
        Vector2 forward = aimAngle.ToRotationVector2();
        float t = Math.Clamp(progress01, 0f, 1f);
        float ease = 1f - MathF.Pow(1f - t, 3.0f);
        float fade = MathF.Pow(1f - t, 1.35f);

        Texture2D bloom = SoftBloomCircle;
        Texture2D ring = SoftShockwaveRing;
        Texture2D needle = ElongatedNeedleRay;

        // 1. Мини-взрыв лазурно-белой энергии прямо на дуле
        float flashDiam = MathHelper.Lerp(26f, 96f, ease);
        sb.Draw(bloom, at + forward * 6f, null, Emission(pal.SanctumBlue, 0.65f * fade),
            0f, bloom.Size() * 0.5f, (flashDiam * 1.25f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, at + forward * 6f, null, Emission(pal.SeraphAzure, 0.85f * fade),
            0f, bloom.Size() * 0.5f, (flashDiam * 0.85f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, at + forward * 6f, null, Emission(pal.PureWhite, 0.98f * fade * fade),
            0f, bloom.Size() * 0.5f, (flashDiam * 0.45f) / bloom.Width, SpriteEffects.None, 0f);

        // 2. Направленный 2.5D shockwave (вылетает вперёд от дула арбалета)
        Vector2 wavePos = at + forward * MathHelper.Lerp(6f, 44f, ease);
        float ringH = MathHelper.Lerp(24f, 88f, ease);
        float ringW = ringH * 0.38f;
        sb.Draw(ring, wavePos, null, Emission(pal.SeraphAzure, 0.92f * fade),
            aimAngle, ring.Size() * 0.5f, new Vector2(ringW / ring.Width, ringH / ring.Height), SpriteEffects.None, 0f);
        sb.Draw(ring, wavePos, null, Emission(pal.PureWhite, 0.95f * fade),
            aimAngle, ring.Size() * 0.5f, new Vector2((ringW * 0.88f) / ring.Width, (ringH * 0.92f) / ring.Height), SpriteEffects.None, 0f);

        // 3. Резкий крестовой прострел энергии + вырывание лучей вперёд
        DrawSharpCrossFlare(
            screenPos: at + forward * 8f,
            forwardRotation: aimAngle,
            progress: t,
            maxLengthPx: 118f,
            maxThicknessPx: 14f,
            darkColor: pal.DeepAbyss,
            glowColor: pal.SeraphAzure,
            coreColor: pal.PureWhite,
            opacity: 0.96f * fade,
            crossRatio: 0.58f
        );

        Vector2 needleOrig = new(0f, needle.Height * 0.5f);
        for (int i = -2; i <= 2; i++)
        {
            float a = aimAngle + i * 0.24f;
            float len = MathHelper.Lerp(22f, i == 0 ? 94f : 62f, ease) * fade;
            float thick = (i == 0 ? 7f : 4f) * fade;
            sb.Draw(needle, at + forward * 4f, null, Emission(i == 0 ? pal.PureWhite : pal.SeraphAzure, 0.90f * fade),
                a, needleOrig, new Vector2(len / needle.Width, thick / needle.Height), SpriteEffects.None, 0f);
        }
    }

    /// <summary>
    /// Компактный красивый лазурно-белый взрыв стрелы Инквизитора при касании тайлов / цели.
    /// </summary>
    public static void DrawInquisitorBoltImpactBurst(
        SpriteBatch sb,
        Vector2 worldCenter,
        float progress01,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || progress01 <= 0f || progress01 >= 1f)
            return;

        AzureAmbushPalette pal = AzureAmbushPalette.Default;
        Vector2 at = worldCenter - Main.screenPosition;
        float t = Math.Clamp(progress01, 0f, 1f);
        float ease = 1f - MathF.Pow(1f - t, 2.6f);
        float fade = MathF.Pow(1f - t, 1.4f);

        Texture2D bloom = SoftBloomCircle;
        Texture2D ring = SoftShockwaveRing;

        float diam = MathHelper.Lerp(26f, 128f, ease);
        sb.Draw(bloom, at, null, Emission(pal.SanctumBlue, 0.55f * fade),
            0f, bloom.Size() * 0.5f, (diam * 1.25f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, at, null, Emission(pal.SeraphAzure, 0.78f * fade),
            0f, bloom.Size() * 0.5f, (diam * 0.85f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, at, null, Emission(pal.PureWhite, 0.96f * fade * fade),
            0f, bloom.Size() * 0.5f, (diam * 0.45f) / bloom.Width, SpriteEffects.None, 0f);

        sb.Draw(ring, at, null, Emission(pal.SeraphAzure, 0.88f * fade),
            t * 1.4f, ring.Size() * 0.5f, diam / ring.Width, SpriteEffects.None, 0f);
        sb.Draw(ring, at, null, Emission(pal.PureWhite, 0.92f * fade),
            -t * 1.8f, ring.Size() * 0.5f, (diam * 0.76f) / ring.Width, SpriteEffects.None, 0f);

        DrawSapphireRays(
            sb, at,
            diameterPx: diam * 1.15f,
            rotation: t * 2.0f,
            outerColor: pal.SanctumBlue,
            innerColor: pal.SeraphAzure,
            coreColor: pal.PureWhite,
            intensity: 0.88f * fade,
            rayDensity: 1.15f,
            coreRadius: 0.18f
        );

        DrawSharpCrossFlare(
            screenPos: at,
            forwardRotation: MathHelper.PiOver4 * 0.5f,
            progress: t,
            maxLengthPx: 112f,
            maxThicknessPx: 14f,
            darkColor: pal.DeepAbyss,
            glowColor: pal.SeraphAzure,
            coreColor: pal.PureWhite,
            opacity: 0.95f * fade,
            crossRatio: 0.85f
        );

        _ = transformMatrix;
    }

    public static void DrawAzureVerdictSigil(SpriteBatch sb, Vector2 worldCenter, float radiusPx, float telegraph01, float blast01)
    {
        if (Main.dedServ) return;
        AzureAmbushPalette pal = AzureAmbushPalette.Default;
        Vector2 at = worldCenter - Main.screenPosition;
        Texture2D ring = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;
        Texture2D ribbon = SoftBeamRibbon;

        if (blast01 <= 0.001f)
        {
            float op = MathHelper.SmoothStep(0f, 1f, Math.Clamp(telegraph01 / 0.20f, 0f, 1f));
            float innerR = MathHelper.Lerp(radiusPx * 0.15f, radiusPx, telegraph01);
            sb.Draw(bloom, at, null, Emission(pal.SanctumBlue, 0.28f * op), 0f, bloom.Size() * 0.5f, (radiusPx * 2.1f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(ring, at, null, Emission(pal.SeraphAzure, 0.80f * op), telegraph01 * 1.4f, ring.Size() * 0.5f, new Vector2(radiusPx * 2f) / ring.Size(), SpriteEffects.None, 0f);
            sb.Draw(ring, at, null, Emission(pal.IvoryGold, 0.85f * op), -telegraph01 * 2.1f, ring.Size() * 0.5f, new Vector2(innerR * 2f) / ring.Size(), SpriteEffects.None, 0f);
            return;
        }

        float fade = MathF.Pow(1f - blast01, 1.45f);
        float pillarWidth = radiusPx * 1.75f * (0.45f + 0.55f * fade);
        Vector2 pillarOrig = new(0f, ribbon.Height * 0.5f);

        sb.Draw(ribbon, at + new Vector2(0f, 420f), null, Emission(pal.SeraphAzure, 0.82f * fade), -MathHelper.PiOver2, pillarOrig, new Vector2(840f / ribbon.Width, pillarWidth / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, at + new Vector2(0f, 420f), null, Emission(pal.PureWhite, 0.95f * fade), -MathHelper.PiOver2, pillarOrig, new Vector2(840f / ribbon.Width, (pillarWidth * 0.35f) / ribbon.Height), SpriteEffects.None, 0f);

        DrawSapphireRays(sb, at, radiusPx * 2.4f, blast01 * 2.2f, pal.SanctumBlue, pal.SeraphAzure, pal.PureWhite, intensity: 0.90f * fade, rayDensity: 1.2f, coreRadius: 0.22f);
    }

    public static void DrawPriestResurrectionChannel(SpriteBatch sb, Vector2 priestWorld, Vector2 corpseWorld, float progress01)
    {
        if (Main.dedServ) return;
        AzureAmbushPalette pal = AzureAmbushPalette.Default;
        Vector2 start = priestWorld - Main.screenPosition;
        Vector2 end = corpseWorld - Main.screenPosition;
        float t = Math.Clamp(progress01, 0f, 1f);
        float time = Main.GlobalTimeWrappedHourly;

        DrawBeamSegment(sb, start, end, 14f, Emission(pal.SanctumBlue, 0.55f));
        DrawBeamSegment(sb, start, end, 7.5f, Emission(pal.IvoryGold, 0.90f));
        DrawBeamSegment(sb, start, end, 2.8f, Emission(pal.PureWhite, 0.98f));

        Texture2D ring = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;
        const float outerDiam = 144f;
        float fillDiam = MathHelper.Lerp(18f, outerDiam, t);

        sb.Draw(bloom, end, null, Emission(pal.IvoryGold, 0.35f + 0.35f * t), 0f, bloom.Size() * 0.5f, (outerDiam * 1.4f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(ring, end, null, Emission(pal.SeraphAzure, 0.85f), time * 1.2f, ring.Size() * 0.5f, new Vector2(outerDiam) / ring.Size(), SpriteEffects.None, 0f);
        sb.Draw(ring, end, null, Emission(pal.IvoryGold, 0.95f), -time * 2.2f, ring.Size() * 0.5f, new Vector2(fillDiam) / ring.Size(), SpriteEffects.None, 0f);
    }

    public static void DrawPriestHolyBlink(SpriteBatch sb, Vector2 fromWorld, Vector2 toWorld, float fade01)
    {
        if (Main.dedServ || fade01 <= 0.01f) return;
        AzureAmbushPalette pal = AzureAmbushPalette.Default;
        Vector2 a = fromWorld - Main.screenPosition;
        Vector2 b = toWorld - Main.screenPosition;
        Texture2D ring = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;

        DrawBeamSegment(sb, a, b, 8f * fade01, Emission(pal.IvoryGold, 0.75f * fade01));
        DrawBeamSegment(sb, a, b, 3f * fade01, Emission(pal.PureWhite, 0.95f * fade01));

        float diam = MathHelper.Lerp(96f, 28f, fade01);
        sb.Draw(bloom, a, null, Emission(pal.SeraphAzure, 0.55f * fade01), 0f, bloom.Size() * 0.5f, diam / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(ring, b, null, Emission(pal.IvoryGold, 0.90f * fade01), fade01 * 2f, ring.Size() * 0.5f, new Vector2(diam) / ring.Size(), SpriteEffects.None, 0f);
    }

    public static void DrawBulwarkMagnetField(SpriteBatch sb, Vector2 bulwarkWorld, float radiusPx, float hitFlash, float chargeRatio)
    {
        if (Main.dedServ) return;
        AzureAmbushPalette pal = AzureAmbushPalette.Default;
        Vector2 at = bulwarkWorld - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        Texture2D ring = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;

        float op = 0.24f + 0.30f * hitFlash;
        sb.Draw(ring, at, null, Emission(pal.SeraphAzure, op), time * 0.5f, ring.Size() * 0.5f, new Vector2(radiusPx * 2f) / ring.Size(), SpriteEffects.None, 0f);

        if (chargeRatio > 0.01f)
        {
            float inner = MathHelper.Lerp(42f, 118f, chargeRatio);
            sb.Draw(bloom, at, null, Emission(pal.IvoryGold, 0.25f + 0.35f * chargeRatio), 0f, bloom.Size() * 0.5f, (inner * 1.4f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(ring, at, null, Emission(pal.IvoryGold, 0.55f + 0.40f * hitFlash), -time * 1.8f, ring.Size() * 0.5f, new Vector2(inner) / ring.Size(), SpriteEffects.None, 0f);
        }
    }

    public static void DrawGuardianAegisShield(SpriteBatch sb, Vector2 worldCenter, float radiusPx, float shieldRatio, bool isSource)
    {
        if (Main.dedServ || shieldRatio <= 0.005f) return;
        AzureAmbushPalette pal = AzureAmbushPalette.Default;
        Vector2 at = worldCenter - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        Texture2D ring = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;

        float diam = radiusPx * 2f * (0.95f + 0.05f * MathF.Sin(time * 8f));
        Color col = isSource ? pal.IvoryGold : pal.SeraphAzure;
        sb.Draw(bloom, at, null, Emission(col, 0.34f + 0.22f * shieldRatio), 0f, bloom.Size() * 0.5f, (diam * 1.35f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(ring, at, null, Emission(pal.IvoryGold, 0.92f), time * 1.5f, ring.Size() * 0.5f, new Vector2(diam) / ring.Size(), SpriteEffects.None, 0f);
        sb.Draw(ring, at, null, Emission(pal.PureWhite, 0.78f * shieldRatio), -time * 1.1f, ring.Size() * 0.5f, new Vector2(diam * 0.84f) / ring.Size(), SpriteEffects.None, 0f);
    }

    public static void DrawGuardianRoarLink(SpriteBatch sb, Vector2 bulwarkWorld, Vector2 priestWorld, float shieldRatio)
    {
        if (Main.dedServ || shieldRatio <= 0.005f) return;
        AzureAmbushPalette pal = AzureAmbushPalette.Default;
        Vector2 a = bulwarkWorld - Main.screenPosition;
        Vector2 b = priestWorld - Main.screenPosition;
        DrawBeamSegment(sb, a, b, 11f, Emission(pal.SanctumBlue, 0.42f * shieldRatio));
        DrawBeamSegment(sb, a, b, 5.2f, Emission(pal.IvoryGold, 0.85f * shieldRatio));
        DrawBeamSegment(sb, a, b, 2.0f, Emission(pal.PureWhite, 0.92f));
    }

    public static void DrawWallKickBurst(SpriteBatch sb, Vector2 wallWorld, float fade01)
    {
        if (Main.dedServ || fade01 <= 0.01f) return;
        AzureAmbushPalette pal = AzureAmbushPalette.Default;
        Vector2 at = wallWorld - Main.screenPosition;
        Texture2D ring = SoftShockwaveRing;
        float diam = MathHelper.Lerp(96f, 22f, fade01);
        sb.Draw(ring, at, null, Emission(pal.SeraphAzure, 0.85f * fade01), 0f, ring.Size() * 0.5f, new Vector2(diam * 0.55f, diam) / ring.Size(), SpriteEffects.None, 0f);
    }

    public static void DrawGodGivenCourageAura(SpriteBatch sb, Vector2 worldCenter)
    {
        if (Main.dedServ) return;
        AzureAmbushPalette pal = AzureAmbushPalette.Default;
        Vector2 at = worldCenter - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;

        sb.Draw(bloom, at, null, Emission(pal.IvoryGold, 0.42f), 0f, bloom.Size() * 0.5f, 54f / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(diamond, at + new Vector2(0f, -26f + MathF.Sin(time * 6f) * 2.5f), null, Emission(pal.IvoryGold, 0.95f),
            0f, diamond.Size() * 0.5f, new Vector2(18f, 6.5f) / diamond.Size(), SpriteEffects.None, 0f);
    }
}
