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
    public sealed record MinaBossPalette(
        Color ObsidianVoid,
        Color DeepViolet,
        Color ArcaneViolet,
        Color AmuletRuby,
        Color AmuletGold,
        Color EyeAmber,
        Color HotCore
    )
    {
        public static MinaBossPalette Default { get; } = new(
            ObsidianVoid: new Color(8, 2, 16),
            DeepViolet: new Color(68, 16, 128),
            ArcaneViolet: new Color(172, 58, 255),
            AmuletRuby: new Color(245, 22, 58),
            AmuletGold: new Color(255, 204, 68),
            EyeAmber: new Color(255, 222, 92),
            HotCore: new Color(255, 248, 255)
        );
    }

    private struct MinaVioletStar
    {
        public Vector2 NormalizedPos;
        public float Scale;
        public float Phase;
        public float Speed;
        public float Parallax;
        public byte ColorKind; // 0 = violet, 1 = gold, 2 = ruby
    }

    private static readonly MinaVioletStar[] _minaStars = new MinaVioletStar[148];
    private static bool _minaStarsReady;

    private static void EnsureMinaStarsInitialized()
    {
        if (_minaStarsReady)
            return;

        _minaStarsReady = true;
        for (int i = 0; i < _minaStars.Length; i++)
        {
            _minaStars[i] = new MinaVioletStar
            {
                NormalizedPos = new Vector2(Hash01(i * 17.3f + 2.1f), Hash01(i * 31.7f + 6.9f)),
                Scale = 0.45f + Hash01(i * 11.1f + 3.4f) * 1.25f,
                Phase = Hash01(i * 23.9f + 1.7f) * MathHelper.TwoPi,
                Speed = 2.6f + Hash01(i * 43.3f + 7.2f) * 6.0f,
                Parallax = 0.02f + Hash01(i * 59.1f + 4.3f) * 0.07f,
                ColorKind = (byte)(i % 7 == 0 ? 1 : (i % 5 == 0 ? 2 : 0))
            };
        }
    }

    /// <summary>
    /// Violet-black eclipse backdrop for Mina's Meditation / Desperate phases.
    /// Called inside ICinematicScenePass.DrawBackgroundLayer (SpriteBatch already open).
    /// </summary>
    public static void DrawMinaVioletEclipseBackdrop(SpriteBatch sb, float intensity, MinaBossPalette? palette = null)
    {
        if (Main.dedServ || intensity <= 0.01f)
            return;

        MinaBossPalette p = palette ?? MinaBossPalette.Default;
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Rectangle fullBounds = GetFullViewportRect(minPaddingPx: Math.Max(64, Main.offScreenRange));

        float alpha = Math.Clamp(intensity * 1.15f, 0f, 1f);
        sb.Draw(pixel, fullBounds, new Rectangle(0, 0, 1, 1), Color.Lerp(Color.Black, p.ObsidianVoid, 0.72f) * alpha);

        // Soft arcane nebula glow at center
        Texture2D bloom = SoftBloomCircle;
        Vector2 center = new(fullBounds.X + fullBounds.Width * 0.5f, fullBounds.Y + fullBounds.Height * 0.5f);
        float maxDim = Math.Max(fullBounds.Width, fullBounds.Height) * 1.15f;
        sb.Draw(bloom, center, null, Emission(p.DeepViolet, 0.28f * intensity),
            0f, bloom.Size() * 0.5f, maxDim / bloom.Width, SpriteEffects.None, 0f);
    }

    /// <summary>
    /// Parallax starfield in Mina's Noita violet / ruby / gold palette.
    /// </summary>
    public static void DrawMinaVioletStarfield(
        SpriteBatch sb,
        Matrix transform,
        float intensity,
        MinaBossPalette? palette = null,
        bool beginEndBatch = true)
    {
        if (Main.dedServ)
            return;

        float master = MathF.Pow(Math.Clamp(intensity, 0f, 1f), 1.25f);
        if (master <= 0.02f)
            return;

        EnsureMinaStarsInitialized();
        MinaBossPalette p = palette ?? MinaBossPalette.Default;

        Texture2D flare = SoftSharpDiamond;
        Texture2D bloom = SoftBloomCircle;
        float time = Main.GlobalTimeWrappedHourly;
        Vector2 camPos = Main.screenPosition;
        Rectangle bounds = GetFullViewportRect(transform, minPaddingPx: 0);
        float spanW = Math.Max(1f, bounds.Width);
        float spanH = Math.Max(1f, bounds.Height);

        if (beginEndBatch)
        {
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, null, transform);
        }

        for (int i = 0; i < _minaStars.Length; i++)
        {
            ref readonly MinaVioletStar s = ref _minaStars[i];
            float sx = bounds.X + (((s.NormalizedPos.X * spanW - camPos.X * s.Parallax) % spanW + spanW) % spanW);
            float sy = bounds.Y + (((s.NormalizedPos.Y * spanH - camPos.Y * s.Parallax) % spanH + spanH) % spanH);
            Vector2 pos = new(sx, sy);

            float twinkle = 0.32f + 0.68f * (0.5f + 0.5f * MathF.Sin(time * s.Speed + s.Phase));
            float alpha = master * twinkle;
            float size = 15f * s.Scale * (0.72f + 0.38f * twinkle);
            Color starCol = s.ColorKind == 1 ? p.AmuletGold : (s.ColorKind == 2 ? p.AmuletRuby : p.ArcaneViolet);

            sb.Draw(bloom, pos, null, Emission(starCol, 0.48f * alpha),
                0f, bloom.Size() * 0.5f, (size * 1.75f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(flare, pos, null, Emission(starCol, 0.94f * alpha),
                0f, flare.Size() * 0.5f, new Vector2(size / flare.Width, (size * 0.22f) / flare.Height), SpriteEffects.None, 0f);
            sb.Draw(flare, pos, null, Emission(p.HotCore, 0.90f * alpha),
                MathHelper.PiOver2, flare.Size() * 0.5f, new Vector2((size * 0.85f) / flare.Width, (size * 0.18f) / flare.Height), SpriteEffects.None, 0f);
        }

        if (beginEndBatch)
            sb.End();
    }

    /// <summary>
    /// Evolving alchemical sanctum behind Mina with Axiom Orb node halo & ruby-gold glow.
    /// </summary>
    public static void DrawMinaSanctumBackdrop(
        SpriteBatch sb,
        Vector2 worldCenter,
        float rotation,
        int orbCount,
        float intensity,
        bool isMeditating,
        bool isDesperate,
        Matrix? transformMatrix = null,
        MinaBossPalette? palette = null)
    {
        if (Main.dedServ || intensity <= 0.01f)
            return;

        MinaBossPalette p = palette ?? MinaBossPalette.Default;
        Vector2 screenPos = worldCenter - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;

        // Heavy vortex + 9-point Axiom star during Meditation / Desperate
        if (isMeditating || isDesperate)
        {
            float vortexDiam = isDesperate ? 540f : 440f;
            DrawAccretionVortex(
                worldCenter: worldCenter,
                diameterPx: vortexDiam,
                intensity: (isDesperate ? 1.35f : 1.10f) * intensity,
                suctionSpeed: isDesperate ? 3.4f : 2.3f,
                darkColor: p.ObsidianVoid,
                primaryColor: isDesperate ? p.AmuletRuby : p.ArcaneViolet,
                coreColor: p.AmuletGold,
                transformMatrix: transformMatrix
            );

            DrawProceduralNinePointStar(
                sb: sb,
                screenCenter: screenPos,
                spinAngle: -rotation * 1.45f,
                brokenRayMask: 0,
                scale: isDesperate ? 2.35f : 1.90f,
                isLastStand: orbCount >= 11 || isDesperate
            );
        }

        // Base violet witch ring (0+ Orbs)
        Texture2D demonicRing = DemonicRuneRing;
        Vector2 demonicOrig = demonicRing.Size() * 0.5f;
        float baseScale = isMeditating ? 1.65f : 1.25f;
        sb.Draw(demonicRing, screenPos, null, Surface(p.ObsidianVoid, 0.72f * intensity),
            rotation * 0.7f, demonicOrig, baseScale * 1.03f, SpriteEffects.None, 0f);
        sb.Draw(demonicRing, screenPos, null, Emission(p.ArcaneViolet, 0.88f * intensity),
            rotation * 0.7f, demonicOrig, baseScale, SpriteEffects.None, 0f);

        // Ruby hex ring (4+ Orbs or meditating)
        if (orbCount >= 4 || isMeditating)
        {
            Texture2D hexSeal = CursedHexSeal;
            sb.Draw(hexSeal, screenPos, null, Emission(p.AmuletRuby, 0.82f * intensity),
                -rotation * 0.95f, hexSeal.Size() * 0.5f, baseScale * 1.24f, SpriteEffects.None, 0f);
        }

        // Seraphic gold halo & radial rays (8+ Orbs or desperate)
        if (orbCount >= 8 || isDesperate)
        {
            Texture2D seraphic = SeraphicRuneRing;
            sb.Draw(seraphic, screenPos, null, Emission(p.AmuletGold, 0.92f * intensity),
                rotation * 1.25f, seraphic.Size() * 0.5f, baseScale * 1.45f, SpriteEffects.None, 0f);

            DrawSapphireRays(
                sb, screenPos,
                diameterPx: isDesperate ? 520f : 380f,
                rotation: -rotation * 0.55f,
                outerColor: p.DeepViolet,
                innerColor: isDesperate ? p.AmuletRuby : p.AmuletGold,
                coreColor: p.HotCore,
                intensity: (isDesperate ? 0.95f : 0.58f) * intensity,
                rayDensity: 1.45f,
                coreRadius: 0.16f,
                transformMatrix: transformMatrix
            );
        }

        // Orbiting miniature Axiom Orb echoes (1 per collected Axiom Orb, up to 12)
        int echoCount = Math.Clamp(orbCount, 0, 12);
        if (echoCount > 0)
        {
            Texture2D bloom = SoftBloomCircle;
            Texture2D star = PointedStarRay;
            float orbitR = (isMeditating ? 156f : 108f) + MathF.Sin(time * 3.1f) * 6f;

            for (int i = 0; i < echoCount; i++)
            {
                float ang = rotation * 1.35f + i * (MathHelper.TwoPi / echoCount);
                Vector2 echoPos = screenPos + new Vector2(MathF.Cos(ang) * orbitR, MathF.Sin(ang) * orbitR * 0.72f);
                float pulse = 0.75f + 0.25f * MathF.Sin(time * 7f + i * 1.4f);
                Color nodeCol = i >= 10 ? p.AmuletRuby : (i >= 6 ? p.AmuletGold : p.ArcaneViolet);

                sb.Draw(bloom, echoPos, null, Emission(nodeCol, 0.85f * pulse * intensity),
                    0f, bloom.Size() * 0.5f, (26f * pulse) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(star, echoPos, null, Emission(p.HotCore, 0.95f * pulse * intensity),
                    time * 2.5f + i, star.Size() * 0.5f, new Vector2(18f / star.Width, 5.5f / star.Height), SpriteEffects.None, 0f);
                sb.Draw(star, echoPos, null, Emission(p.HotCore, 0.95f * pulse * intensity),
                    time * 2.5f + i + MathHelper.PiOver2, star.Size() * 0.5f, new Vector2(18f / star.Width, 5.5f / star.Height), SpriteEffects.None, 0f);
            }
        }
    }

    /// <summary>
    /// Full-scale Meditation / Power-Up ritual circle: 3D gyroscope, universe collapse core,
    /// spherical lightning cage, runic AXIOM arc, and demonic hex seal.
    /// </summary>
    public static void DrawMinaMeditationHellCircle(
        SpriteBatch sb,
        Vector2 worldCenter,
        float ageTicks,
        float intensity,
        int orbCount,
        bool isDesperate = false,
        Matrix? transformMatrix = null,
        MinaBossPalette? palette = null)
    {
        if (Main.dedServ || intensity <= 0.01f)
            return;

        MinaBossPalette p = palette ?? MinaBossPalette.Default;
        Vector2 screenCenter = worldCenter - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        float ramp = Math.Clamp(ageTicks / 32f, 0f, 1f);
        float alpha = intensity * MathHelper.SmoothStep(0f, 1f, ramp);

        Texture2D seraphic = SeraphicRuneRing;
        Texture2D demonic = DemonicRuneRing;
        Texture2D outerSeal = ModContent.HasAsset("helluvia01/Content/Assets/Effects/DemonicSealOuterRing")
            ? ModContent.Request<Texture2D>("helluvia01/Content/Assets/Effects/DemonicSealOuterRing").Value
            : demonic;
        Texture2D pentagram = ModContent.HasAsset("helluvia01/Content/Assets/Effects/DemonicSealPentagram")
            ? ModContent.Request<Texture2D>("helluvia01/Content/Assets/Effects/DemonicSealPentagram").Value
            : seraphic;

        float baseR = MathHelper.Lerp(120f, isDesperate ? 560f : 440f, ramp);

        // 1. Universe collapse singularity centered behind Mina's amulet
        DrawUniverseCollapse(
            worldCenter: worldCenter,
            diameterPx: MathHelper.Lerp(90f, isDesperate ? 390f : 310f, ramp),
            phase: 0.24f + 0.16f * MathF.Sin(time * 5.2f),
            stageScale: isDesperate ? 1.35f : 1.12f,
            tint: Color.Lerp(p.ArcaneViolet, p.AmuletRuby, isDesperate ? 0.65f : 0.30f) * alpha,
            transformMatrix: transformMatrix
        );

        // 2. Three nested 3D gyroscopic rings spinning on tilted planes
        Draw3DGyroscopeQuad(
            sb, seraphic, worldCenter, baseR,
            spinZ: time * 1.1f, pitchX: time * 0.62f, yawY: MathF.Sin(time * 0.45f) * 0.72f, rollAfterZ: 0.28f,
            tint: (isDesperate ? p.AmuletRuby : p.ArcaneViolet) * (0.68f * alpha),
            additive: true, transformMatrix: transformMatrix, passes: 2
        );
        Draw3DGyroscopeQuad(
            sb, outerSeal, worldCenter, baseR * 0.74f,
            spinZ: -time * 1.45f, pitchX: MathF.Cos(time * 0.55f) * 0.95f, yawY: time * 0.78f, rollAfterZ: -0.45f,
            tint: p.AmuletGold * (0.72f * alpha),
            additive: true, transformMatrix: transformMatrix, passes: 1
        );
        Draw3DGyroscopeQuad(
            sb, pentagram, worldCenter, baseR * 0.52f,
            spinZ: time * 2.1f, pitchX: -time * 0.85f, yawY: -time * 0.58f, rollAfterZ: 0.62f,
            tint: p.AmuletRuby * (0.78f * alpha),
            additive: true, transformMatrix: transformMatrix, passes: 1
        );

        // 3. Flat demonic hex seal + AXIOM runic ring
        DrawDemonicHexSeal(
            sb, screenCenter, baseR * 0.56f, -time * 0.9f, 0.85f * alpha,
            isDesperate ? p.AmuletRuby : p.ArcaneViolet, p.AmuletGold,
            blackOuterRing: false, includePentagram: true, transformMatrix: transformMatrix
        );

        string word = orbCount >= 11 ? "SAMPO AXIOM " : (isDesperate ? "ASCEND " : "AXIOM SEAL ");
        DrawRunicArc(
            sb, screenCenter, word, baseR * 0.64f, time * 1.15f,
            20f, 3.3f, p.ObsidianVoid,
            isDesperate ? p.AmuletRuby : p.ArcaneViolet,
            p.AmuletGold, 0.94f * alpha,
            fullCircle: true, outwardRaysIntensity: 0.72f
        );

        // 4. Spherical lightning cage crackling around the meditating witch
        DrawSphericalLightningCage(
            sb, screenCenter, baseR * 0.42f, time * 1.85f, 9.7f,
            frontHalf: true, darkColor: p.ObsidianVoid,
            glowColor: isDesperate ? p.AmuletGold : p.ArcaneViolet,
            coreColor: p.HotCore, arcCount: 6, opacity: 0.92f * alpha, thicknessPx: 3.1f
        );
    }

    /// <summary>
    /// Signature ruby-gold amulet burst and amber eye-flare drawn over Mina's boss sprite.
    /// </summary>
    public static void DrawMinaAmuletAndEyes(
        SpriteBatch sb,
        Vector2 eyeLeftScreen,
        Vector2 eyeRightScreen,
        Vector2 amuletScreen,
        float amuletPower,
        float time,
        float opacity,
        MinaBossPalette? palette = null)
    {
        if (Main.dedServ || opacity <= 0.01f)
            return;

        MinaBossPalette p = palette ?? MinaBossPalette.Default;
        Texture2D bloom = SoftBloomCircle;
        float beat = 0.5f + 0.5f * MathF.Sin(time * 5.2f);
        float eyeBoost = 0.85f + 0.45f * amuletPower;

        // Glowing yellow-amber eyes shining out of the shadow under her hat
        sb.Draw(bloom, eyeLeftScreen, null, Emission(p.EyeAmber, (0.76f + 0.20f * beat) * opacity),
            0f, bloom.Size() * 0.5f, (18f * eyeBoost) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, eyeLeftScreen, null, Emission(p.HotCore, 0.92f * opacity),
            0f, bloom.Size() * 0.5f, (7.5f * eyeBoost) / bloom.Width, SpriteEffects.None, 0f);

        sb.Draw(bloom, eyeRightScreen, null, Emission(p.EyeAmber, (0.76f + 0.20f * beat) * opacity),
            0f, bloom.Size() * 0.5f, (18f * eyeBoost) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, eyeRightScreen, null, Emission(p.HotCore, 0.92f * opacity),
            0f, bloom.Size() * 0.5f, (7.5f * eyeBoost) / bloom.Width, SpriteEffects.None, 0f);

        // Famous Noita golden amulet with ruby gemstone
        float amuletScale = 1f + 0.35f * amuletPower + 0.14f * beat;
        sb.Draw(bloom, amuletScreen, null, Emission(p.AmuletRuby, (0.68f + 0.32f * amuletPower) * opacity),
            0f, bloom.Size() * 0.5f, (38f * amuletScale) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, amuletScreen, null, Emission(p.AmuletGold, (0.45f + 0.40f * amuletPower) * opacity),
            0f, bloom.Size() * 0.5f, (24f * amuletScale) / bloom.Width, SpriteEffects.None, 0f);

        if (amuletPower > 0.2f || beat > 0.85f)
        {
            float glint = Math.Clamp(amuletPower * 0.9f + (beat > 0.85f ? (beat - 0.85f) * 4f : 0f), 0f, 1f);
            DrawSharpCrossFlare(
                screenPos: amuletScreen,
                forwardRotation: time * 0.8f,
                progress: 0.16f,
                maxLengthPx: MathHelper.Lerp(26f, 110f, glint),
                maxThicknessPx: MathHelper.Lerp(3.2f, 9.5f, glint),
                darkColor: p.ObsidianVoid,
                glowColor: p.AmuletRuby,
                coreColor: p.AmuletGold,
                opacity: glint * opacity,
                crossRatio: 0.72f
            );
        }
    }

    /// <summary>
    /// High-impact shockwave and cross-flare rendered around Mina's palm during a flying palm-strike dash.
    /// </summary>
    public static void DrawMinaPalmStrikeAura(
        SpriteBatch sb,
        Vector2 palmWorld,
        float dashAngle,
        float intensity,
        MinaBossPalette? palette = null)
    {
        if (Main.dedServ || intensity <= 0.01f)
            return;

        MinaBossPalette p = palette ?? MinaBossPalette.Default;
        Vector2 palmScreen = palmWorld - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;

        DrawPerspectiveAlchemicalCircle(
            sb, palmScreen,
            radiusPx: 54f * intensity,
            aimRotation: dashAngle,
            spinRotation: time * 8.5f,
            opacity: intensity,
            darkColor: p.ObsidianVoid,
            primaryColor: p.AmuletRuby,
            coreColor: p.AmuletGold,
            foreshorten: 0.34f,
            flashProgress: intensity * 0.85f,
            isFrontRing: false
        );

        DrawSharpCrossFlare(
            screenPos: palmScreen,
            forwardRotation: dashAngle,
            progress: 0.14f,
            maxLengthPx: 195f * intensity,
            maxThicknessPx: 16f * intensity,
            darkColor: p.ObsidianVoid,
            glowColor: p.ArcaneViolet,
            coreColor: p.HotCore,
            opacity: intensity,
            crossRatio: 0.65f
        );
    }
}
