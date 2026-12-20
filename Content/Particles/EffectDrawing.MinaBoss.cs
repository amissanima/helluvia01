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

    // =========================================================================
    // 1. SIGNATURE DASH LAUNCH PORTAL (THE CORE VISUAL IDENTITY OF MINA)
    //    - NO trail behind the witch! All violence erupts at launch & backward.
    //    - 2.5D Pentagram + 3D Gyroscope Ring + Dimensional Tear + Runic Arc
    //    - 3-4 cascading 2.5D shockwaves fired BACKWARD
    //    - Supersonic recoil fan of razor rays + Crimson & UltraHD lightning BACKWARD
    // =========================================================================

    public static void DrawMinaDashLaunchPortal(
        SpriteBatch sb,
        Vector2 worldOrigin,
        float dashAngle,
        float progress,
        float seed,
        bool isSuddenStrike,
        Matrix? transformMatrix = null,
        MinaBossPalette? palette = null)
    {
        if (Main.dedServ || progress < 0f || progress >= 1f)
            return;

        MinaBossPalette p = palette ?? MinaBossPalette.Default;
        float time = Main.GlobalTimeWrappedHourly;
        Vector2 screenCenter = worldOrigin - Main.screenPosition;
        Vector2 forward = dashAngle.ToRotationVector2();
        Vector2 backward = -forward;
        float backAngle = dashAngle + MathHelper.Pi;

        float open = MathHelper.SmoothStep(0f, 1f, Math.Clamp(progress / 0.14f, 0f, 1f));
        float fade = MathF.Pow(1f - progress, isSuddenStrike ? 1.15f : 1.30f);
        if (fade <= 0.01f)
            return;

        float flash = Math.Clamp(1f - progress * 3.8f, 0f, 1f);
        float foreshorten = isSuddenStrike ? 0.36f : 0.38f;
        float recoilEase = 1f - MathF.Pow(1f - progress, 2.5f);

        Color obsidian = p.ObsidianVoid;
        Color primary = isSuddenStrike ? p.AmuletRuby : p.ArcaneViolet;
        Color secondary = isSuddenStrike ? p.ArcaneViolet : p.AmuletRuby;
        Color gold = p.AmuletGold;
        Color core = p.HotCore;

        float baseRadius = isSuddenStrike
            ? MathHelper.Lerp(48f, 118f, open)
            : MathHelper.Lerp(32f, 76f, open);

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D needle = ElongatedNeedleRay;
        Texture2D shard = SoftDiamondShard;
        Vector2 needleOrig = new(0f, needle.Height * 0.5f);

        // 1. Глубокая тень и взрывной ореол в точке отрыва (контраст на любом фоне)
        sb.Draw(bloom, screenCenter, null, Surface(obsidian, 0.85f * fade),
            0f, bloom.Size() * 0.5f, (baseRadius * 3.1f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, screenCenter, null, Emission(primary, (isSuddenStrike ? 0.72f : 0.52f) * fade),
            0f, bloom.Size() * 0.5f, (baseRadius * 2.75f) / bloom.Width, SpriteEffects.None, 0f);

        // 2. Пространственный разлом бездны (AbyssWindow.fx) — НА КАЖДОМ РЫВКЕ!
        DrawDimensionalTear(
            worldCenter: worldOrigin,
            rotation: dashAngle + MathHelper.PiOver2,
            lengthPx: MathHelper.Lerp(isSuddenStrike ? 110f : 72f, isSuddenStrike ? 285f : 165f, open),
            widthPx: (isSuddenStrike ? 74f : 48f) * fade,
            openProgress: fade,
            seed: seed,
            abyssColor: obsidian,
            nebulaColor: primary,
            rimColor: gold,
            intensity: (isSuddenStrike ? 1.50f : 1.18f) * fade,
            transformMatrix: transformMatrix
        );

        // 3. Аккреционный вихрь + двойные встречные RadialRays
        DrawAccretionVortex(
            worldCenter: worldOrigin,
            diameterPx: baseRadius * (isSuddenStrike ? 2.85f : 2.35f),
            intensity: (isSuddenStrike ? 1.55f : 1.15f) * fade,
            suctionSpeed: isSuddenStrike ? 9.5f : 6.2f,
            darkColor: obsidian,
            primaryColor: primary,
            coreColor: gold,
            transformMatrix: transformMatrix
        );

        DrawSapphireRays(
            sb, screenCenter,
            diameterPx: baseRadius * (isSuddenStrike ? 4.45f : 3.55f),
            rotation: dashAngle + time * (isSuddenStrike ? 2.8f : 1.9f) + seed,
            outerColor: obsidian,
            innerColor: primary,
            coreColor: core,
            intensity: (isSuddenStrike ? 1.75f : 1.15f) * fade,
            rayDensity: isSuddenStrike ? 1.75f : 1.40f,
            coreRadius: 0.14f,
            transformMatrix: transformMatrix
        );

        DrawSapphireRays(
            sb, screenCenter,
            diameterPx: baseRadius * (isSuddenStrike ? 3.15f : 2.45f),
            rotation: dashAngle - time * 2.4f - seed,
            outerColor: secondary,
            innerColor: gold,
            coreColor: core,
            intensity: (isSuddenStrike ? 1.15f : 0.72f) * fade,
            rayDensity: 1.85f,
            coreRadius: 0.12f,
            transformMatrix: transformMatrix
        );

        // 4. Честное 3D-кольцо портала (Draw3DGyroscopeQuad), наклоненное перпендикулярно вектору рывка
        Texture2D sealRing = ModContent.HasAsset("helluvia01/Content/Assets/Effects/DemonicSealOuterRing")
            ? ModContent.Request<Texture2D>("helluvia01/Content/Assets/Effects/DemonicSealOuterRing").Value
            : SeraphicRuneRing;

        float tiltYaw = 1.18f; // ~68° в глубину — совпадает с 2.5D перспективой!
        Draw3DGyroscopeQuad(
            sb, sealRing, worldOrigin,
            radiusPx: baseRadius * 1.18f,
            spinZ: time * (isSuddenStrike ? 4.8f : 3.2f) + seed,
            pitchX: 0f,
            yawY: tiltYaw,
            rollAfterZ: dashAngle,
            tint: primary * (0.90f * fade),
            additive: true,
            transformMatrix: transformMatrix,
            passes: 2
        );
        Draw3DGyroscopeQuad(
            sb, SeraphicRuneRing, worldOrigin + forward * 5f,
            radiusPx: baseRadius * 0.92f,
            spinZ: -time * 4.2f - seed,
            pitchX: 0f,
            yawY: tiltYaw,
            rollAfterZ: dashAngle,
            tint: gold * (0.78f * fade),
            additive: true,
            transformMatrix: transformMatrix,
            passes: 1
        );

        // 5. Яркая, жирная 2.5D-пентаграмма + алхимические глифы по эллипсу (Vector of Perdition стиль)
        DrawPerspectiveAlchemicalCircle(
            sb: sb,
            screenCenter: screenCenter,
            radiusPx: baseRadius * 1.04f,
            aimRotation: dashAngle,
            spinRotation: time * 4.2f + seed,
            opacity: fade * 0.95f,
            darkColor: obsidian,
            primaryColor: primary,
            coreColor: gold,
            foreshorten: foreshorten,
            flashProgress: flash,
            isFrontRing: false
        );

        var crispPentagram = new OccultSealProfile(
            Foreshorten: foreshorten,
            FlashIntensity: isSuddenStrike ? 1.65f : 1.25f,
            FlashScaleMult: isSuddenStrike ? 2.5f : 1.9f,
            RingThickness: isSuddenStrike ? 4.8f : 3.6f,
            PentagramThickness: isSuddenStrike ? 4.2f : 3.2f
        );

        DrawOccultPentagramSeal(
            sb: sb,
            screenCenter: screenCenter,
            radiusPx: baseRadius,
            aimRotation: dashAngle,
            spinRotation: -time * (isSuddenStrike ? 5.6f : 3.8f) + seed,
            opacity: fade,
            darkColor: obsidian,
            crimsonColor: primary,
            coreColor: core,
            flashProgress: flash,
            profile: crispPentagram
        );

        // Рунический обод на портале
        DrawRunicArc(
            sb, screenCenter,
            word: isSuddenStrike ? "PIERCE AXIOM " : "BLINK SHIFT ",
            radiusPx: baseRadius * 1.16f,
            centerAngle: dashAngle + time * 2.8f + seed,
            glyphSizePx: isSuddenStrike ? 19f : 14f,
            thicknessPx: isSuddenStrike ? 3.1f : 2.3f,
            darkColor: obsidian,
            glowColor: primary,
            coreColor: gold,
            opacity: (isSuddenStrike ? 0.92f : 0.72f) * fade,
            fullCircle: true,
            outwardRaysIntensity: isSuddenStrike ? 0.62f : 0.42f
        );

        // 6. СВЕРХЗВУКОВОЙ КОНУС ОТДАЧИ НАЗАД (острые клинья света, бьющие строго ПРОТИВ вектора рывка!)
        int recoilRays = isSuddenStrike ? 16 : 11;
        for (int r = 0; r < recoilRays; r++)
        {
            float frac = (r / (float)(recoilRays - 1)) * 2f - 1f; // -1..1
            float hLen = Hash01(seed + r * 13.7f);
            float hShift = Hash01(seed + r * 29.3f);
            float rayAng = backAngle + frac * (isSuddenStrike ? 0.62f : 0.50f) + (hShift - 0.5f) * 0.08f;

            float maxLen = (isSuddenStrike ? 360f : 230f) * (1f - MathF.Abs(frac) * 0.34f) * (0.72f + 0.38f * hLen);
            float curLen = maxLen * MathHelper.Lerp(0.45f, 1.0f, recoilEase) * (1f - progress * 0.25f);
            float thick = MathHelper.Lerp(isSuddenStrike ? 22f : 15f, 6f, MathF.Abs(frac)) * fade;
            float backSlide = MathHelper.Lerp(4f, (isSuddenStrike ? 92f : 58f) * (0.6f + 0.4f * hLen), recoilEase);

            Vector2 rootPos = screenCenter + rayAng.ToRotationVector2() * backSlide;
            Color rayCol = (r % 3 == 0) ? gold : (r % 2 == 0 ? primary : secondary);

            sb.Draw(needle, rootPos, null, Surface(obsidian, 0.55f * fade),
                rayAng, needleOrig, new Vector2((curLen * 1.03f) / needle.Width, (thick * 1.45f) / needle.Height), SpriteEffects.None, 0f);
            sb.Draw(needle, rootPos, null, Emission(rayCol, 0.88f * fade),
                rayAng, needleOrig, new Vector2(curLen / needle.Width, thick / needle.Height), SpriteEffects.None, 0f);
            sb.Draw(needle, rootPos, null, Emission(core, 0.82f * fade),
                rayAng, needleOrig, new Vector2((curLen * 0.68f) / needle.Width, (thick * 0.32f) / needle.Height), SpriteEffects.None, 0f);
        }

        // 7. КАСКАД 2.5D SHOCKWAVE-КОЛЕЦ, ВЫСТРЕЛИВАЮЩИХ НАЗАД ОТ ПОРТАЛА
        Vector2 shockOrig = shock.Size() * 0.5f;
        int waveCount = isSuddenStrike ? 4 : 3;
        for (int w = 0; w < waveCount; w++)
        {
            float wDelay = w * 0.065f;
            float wt = Math.Clamp((progress - wDelay) / (1f - wDelay), 0f, 1f);
            if (wt <= 0f || wt >= 1f)
                continue;

            float wEase = 1f - MathF.Pow(1f - wt, 2.35f);
            float wFade = MathF.Pow(1f - wt, 1.25f);
            float backTravel = MathHelper.Lerp(10f, (isSuddenStrike ? 195f : 128f) + w * 34f, wEase);
            float ringDiam = MathHelper.Lerp(baseRadius * 0.92f, (isSuddenStrike ? 310f : 210f) + w * 38f, wEase);

            Vector2 ringPos = screenCenter + backward * backTravel;
            Vector2 scale25D = new((ringDiam * foreshorten) / shock.Width, ringDiam / shock.Height);
            Color ringCol = w == 0 ? primary : (w == 1 ? gold : secondary);

            sb.Draw(shock, ringPos, null, Surface(obsidian, 0.62f * wFade),
                dashAngle, shockOrig, scale25D * 1.09f, SpriteEffects.None, 0f);
            sb.Draw(shock, ringPos, null, Emission(ringCol, 0.96f * wFade),
                dashAngle, shockOrig, scale25D, SpriteEffects.None, 0f);
            sb.Draw(shock, ringPos, null, Emission(core, 0.84f * wFade),
                dashAngle, shockOrig, scale25D * 0.92f, SpriteEffects.None, 0f);
        }

        // 8. МОЛНИИ ОТДАЧИ (CrimsonLightning.fx + ветвистые UltraHDLightning бьют назад!)
        Vector2 backWorldTip = worldOrigin + backward * MathHelper.Lerp(85f, isSuddenStrike ? 340f : 220f, recoilEase);
        DrawCrimsonLightning(
            startWorldPos: worldOrigin,
            endWorldPos: backWorldTip,
            progress: progress,
            seed: seed + 7.3f,
            intensity: (isSuddenStrike ? 1.45f : 0.95f) * fade,
            blackMode: false,
            tint: isSuddenStrike ? gold : core,
            transformMatrix: transformMatrix
        );

        float boltTick = MathF.Floor(time * 28f);
        int boltCount = isSuddenStrike ? 3 : 2;
        for (int b = 0; b < boltCount; b++)
        {
            float spread = (b - (boltCount - 1) * 0.5f) * 0.44f;
            float bLen = MathHelper.Lerp(70f, isSuddenStrike ? 310f : 195f, recoilEase);
            Vector2 bEndScreen = screenCenter + (backAngle + spread).ToRotationVector2() * bLen;

            DrawUltraHDLightning(
                sb, screenCenter, bEndScreen,
                seed: boltTick * 4.1f + seed + b * 17.3f,
                thicknessPx: isSuddenStrike ? 4.4f : 3.0f,
                maxDisplacementPx: isSuddenStrike ? 26f : 18f,
                opacity: 0.94f * fade,
                darkShadowColor: obsidian,
                primaryGlowColor: b == 0 ? primary : gold,
                coreColor: core,
                spawnBranches: true
            );
        }

        // 10. Острая вспышка-крест прорыва и диагональный блик
        DrawSharpCrossFlare(
            screenPos: screenCenter,
            forwardRotation: dashAngle,
            progress: Math.Clamp(progress * 1.25f, 0f, 1f),
            maxLengthPx: isSuddenStrike ? 360f : 210f,
            maxThicknessPx: isSuddenStrike ? 28f : 16f,
            darkColor: obsidian,
            glowColor: primary,
            coreColor: core,
            opacity: fade,
            crossRatio: isSuddenStrike ? 0.72f : 0.52f
        );

        // Острые осколки-искры, разлетающиеся по краям 2.5D-портала
        Vector2 perp = new(-forward.Y, forward.X);
        for (int k = 0; k < 6; k++)
        {
            float side = k % 2 == 0 ? 1f : -1f;
            float spreadFrac = 0.35f + (k / 2) * 0.30f;
            Vector2 shardPos = screenCenter + backward * (18f + 95f * recoilEase * spreadFrac) + perp * (side * baseRadius * (0.55f + 0.45f * recoilEase));
            float shardLen = (isSuddenStrike ? 46f : 30f) * fade;
            sb.Draw(shard, shardPos, null, Emission(k % 3 == 0 ? gold : primary, 0.90f * fade),
                backAngle + side * 0.22f, shard.Size() * 0.5f, new Vector2(shardLen / shard.Width, (6.5f * fade) / shard.Height), SpriteEffects.None, 0f);
        }
    }

    // =========================================================================
    // 2. DIRECTIONAL MOTION BLUR ON MINA (SourceRect-aware for 4x4 Spritesheet)
    // =========================================================================

    public static void DrawMinaSpriteMotionBlur(
        SpriteBatch sb,
        Texture2D texture,
        Rectangle sourceRect,
        Vector2 screenPos,
        Vector2 velocityWorld,
        float rotation,
        Vector2 origin,
        float scale,
        SpriteEffects effects,
        float blurStrength,
        bool isSuddenStrike,
        MinaBossPalette? palette = null)
    {
        if (Main.dedServ || texture == null || blurStrength <= 0.02f || velocityWorld.LengthSquared() < 9f)
            return;

        MinaBossPalette p = palette ?? MinaBossPalette.Default;
        Vector2 velDir = Vector2.Normalize(velocityWorld);
        float speed = velocityWorld.Length();
        float spanPx = Math.Clamp(speed * 2.1f, 22f, isSuddenStrike ? 115f : 64f) * blurStrength;

        int taps = isSuddenStrike ? 8 : 6;
        Color outerCol = isSuddenStrike ? p.AmuletRuby : p.ArcaneViolet;
        Color midCol = isSuddenStrike ? p.AmuletGold : p.HotCore;

        for (int i = taps; i >= 1; i--)
        {
            float t = i / (float)taps;
            float falloff = MathF.Pow(1f - t, 1.35f) * blurStrength;
            Vector2 tapPos = screenPos - velDir * (spanPx * t);
            Vector2 stretchedScale = new(scale * (1f + 0.10f * t * blurStrength), scale * (1f - 0.04f * t * blurStrength));

            sb.Draw(texture, tapPos, sourceRect, Surface(p.ObsidianVoid, 0.36f * falloff),
                rotation, origin, stretchedScale * 1.02f, effects, 0f);
            sb.Draw(texture, tapPos, sourceRect, Emission(Color.Lerp(midCol, outerCol, t), (isSuddenStrike ? 0.56f : 0.42f) * falloff),
                rotation, origin, stretchedScale, effects, 0f);
        }
    }

    // =========================================================================
    // 3. THROUGH-PIERCE IMPACT ERUPTION (Багровое пламя + молнии + shockwave
    //    вырываются с ОБРАТНОЙ стороны игрока, будто ведьма прошла насквозь!)
    // =========================================================================

    public static void DrawMinaThroughPierceEruption(
        SpriteBatch sb,
        Vector2 exitWorldPos,
        float exitAngle,
        float progress,
        float seed,
        Matrix? transformMatrix = null,
        MinaBossPalette? palette = null)
    {
        if (Main.dedServ || progress < 0f || progress >= 1f)
            return;

        MinaBossPalette p = palette ?? MinaBossPalette.Default;
        float time = Main.GlobalTimeWrappedHourly;
        Vector2 exitScreen = exitWorldPos - Main.screenPosition;
        Vector2 dir = exitAngle.ToRotationVector2();
        Vector2 perp = new(-dir.Y, dir.X);

        float surgeEase = 1f - MathF.Pow(1f - Math.Clamp(progress / 0.24f, 0f, 1f), 3.2f);
        float dissipate = MathF.Pow(1f - progress, 1.25f);
        if (dissipate <= 0.01f)
            return;

        Color obsidian = new(14, 1, 5);
        Color deepCrimson = new(148, 8, 28);
        Color arterialFlame = new(245, 20, 52);
        Color hotFlame = new(255, 112, 68);
        Color whiteGold = new(255, 240, 212);

        Vector2 visible = new Vector2(Main.screenWidth, Main.screenHeight) / Main.GameViewMatrix.Zoom;
        float reach = Math.Clamp(visible.Length() * 0.77f, 1040f, 3200f);
        float plumeLength = MathHelper.Lerp(185f, reach, surgeEase);
        float plumeWidth = MathHelper.Lerp(96f, 346f, surgeEase) * (0.55f + 0.45f * dissipate);

        DrawDimensionalTear(
            worldCenter: exitWorldPos,
            rotation: exitAngle + MathHelper.PiOver2,
            lengthPx: MathHelper.Lerp(105f, 345f, surgeEase),
            widthPx: 54f * dissipate,
            openProgress: dissipate,
            seed: seed,
            abyssColor: obsidian,
            nebulaColor: deepCrimson,
            rimColor: arterialFlame,
            intensity: 1.50f * dissipate,
            transformMatrix: transformMatrix
        );

        DrawSapphireRays(
            sb, exitScreen + dir * (plumeLength * 0.29f),
            diameterPx: plumeLength * 0.54f,
            rotation: exitAngle + progress * 1.8f,
            outerColor: obsidian,
            innerColor: arterialFlame,
            coreColor: whiteGold,
            intensity: 1.55f * dissipate,
            rayDensity: 1.75f,
            coreRadius: 0.14f,
            transformMatrix: transformMatrix
        );

        DrawGodRayPillar(
            worldBasePos: exitWorldPos,
            heightPx: plumeLength,
            baseWidthPx: plumeWidth * 0.82f,
            directionAngle: exitAngle,
            spreadAngle: 0.50f,
            rayDensity: 18f,
            darkColor: obsidian,
            primaryColor: arterialFlame,
            coreColor: hotFlame,
            intensity: 1.60f * dissipate,
            transformMatrix: transformMatrix
        );

        DrawAlchemicalBeam(
            sb: sb,
            startWorld: exitWorldPos,
            directionAngle: exitAngle,
            lengthPx: plumeLength * 0.86f,
            widthPx: MathHelper.Lerp(115f, 22f, progress) * dissipate,
            time: time,
            seed: seed * 1.7f,
            darkColor: obsidian,
            primaryColor: arterialFlame,
            coreColor: whiteGold,
            opacity: 0.96f * dissipate,
            scrollSpeed: 14.0f,
            drawNozzleBloom: true,
            transformMatrix: transformMatrix
        );

        Texture2D needle = ElongatedNeedleRay;
        Texture2D bloom = SoftBloomCircle;
        Vector2 needleOrig = new(0f, needle.Height * 0.5f);
        const int tongueCount = 17;

        for (int i = 0; i < tongueCount; i++)
        {
            float frac = (i / (float)(tongueCount - 1)) * 2f - 1f;
            float spreadAng = exitAngle + frac * 0.56f + MathF.Sin(seed + i * 3.7f) * 0.08f;
            float lenMul = (1f - MathF.Abs(frac) * 0.34f) * (0.78f + 0.22f * Hash01(seed + i * 11.3f));
            float travelDrift = progress * (95f + (i % 3) * 38f);
            float tLen = plumeLength * 0.94f * lenMul * (1f - progress * 0.25f);
            float tThick = MathHelper.Lerp(51f, 15f, MathF.Abs(frac)) * dissipate;

            Vector2 tongueStart = exitScreen + spreadAng.ToRotationVector2() * travelDrift;
            sb.Draw(needle, tongueStart, null, Surface(obsidian, 0.72f * dissipate),
                spreadAng, needleOrig, new Vector2((tLen * 1.04f) / needle.Width, (tThick * 1.5f) / needle.Height), SpriteEffects.None, 0f);
            sb.Draw(needle, tongueStart, null, Emission(i % 2 == 0 ? arterialFlame : hotFlame, 0.94f * dissipate),
                spreadAng, needleOrig, new Vector2(tLen / needle.Width, tThick / needle.Height), SpriteEffects.None, 0f);
            sb.Draw(needle, tongueStart, null, Emission(whiteGold, 0.86f * dissipate),
                spreadAng, needleOrig, new Vector2((tLen * 0.65f) / needle.Width, (tThick * 0.34f) / needle.Height), SpriteEffects.None, 0f);
        }

        Vector2 endCenterWorld = exitWorldPos + dir * (plumeLength * 0.95f);
        DrawCrimsonLightning(
            startWorldPos: exitWorldPos,
            endWorldPos: endCenterWorld,
            progress: progress,
            seed: seed + 4.1f,
            intensity: 1.65f * dissipate,
            blackMode: false,
            tint: whiteGold,
            transformMatrix: transformMatrix
        );

        float lightningSnap = MathF.Floor(time * 26f);
        for (int b = -2; b <= 2; b++)
        {
            float bAng = exitAngle + b * 0.275f + MathF.Sin(lightningSnap + b * 5.3f + seed) * 0.09f;
            float bLen = plumeLength * (b == 0 ? 1.08f : 0.85f) * (0.75f + 0.25f * surgeEase);
            Vector2 bEndScreen = exitScreen + bAng.ToRotationVector2() * bLen;

            DrawUltraHDLightning(
                sb: sb,
                startScreenPos: exitScreen + perp * (b * 6f),
                endScreenPos: bEndScreen,
                seed: lightningSnap * 4.3f + seed + b * 19.1f,
                thicknessPx: b == 0 ? 7.8f : 4.2f,
                maxDisplacementPx: 48f,
                opacity: 0.96f * dissipate,
                darkShadowColor: obsidian,
                primaryGlowColor: b == 0 ? arterialFlame : hotFlame,
                coreColor: whiteGold,
                spawnBranches: true
            );
        }

        DrawSeraphicRiftSlash(
            screenCenter: exitScreen + dir * (plumeLength * 0.46f),
            rotation: exitAngle,
            progress: progress,
            lengthPx: plumeLength * 0.86f,
            thicknessPx: 138f * dissipate,
            darkColor: obsidian,
            primaryColor: arterialFlame,
            secondaryColor: hotFlame,
            coreColor: whiteGold,
            intensity: 1.40f * dissipate
        );

        Texture2D shock = SoftShockwaveRing;
        Vector2 shockOrig = shock.Size() * 0.5f;
        // Two near-field compression fronts, narrow on the axis of travel.
        for (int k = 0; k < 2; k++)
        {
            float t = (progress - k * 0.075f) / 0.44f;
            if (t < 0f || t >= 1f) continue;
            float travel = 1f - MathF.Pow(1f - t, 2.1f);
            float diameter = 60f + travel * (k == 0 ? 314f : 226f);
            Vector2 pos = exitScreen + dir * (16f + (k == 0 ? 244f : 152f) * travel);
            Vector2 size = new(diameter * (0.24f + 0.12f * t) / shock.Width, diameter / shock.Height);
            float alpha = (1f - t) * (1f - t) * 1.4f;
            sb.Draw(shock, pos, null, Emission(arterialFlame, alpha), exitAngle, shockOrig, size * 1.11f, SpriteEffects.None, 0f);
            sb.Draw(shock, pos, null, Emission(whiteGold, alpha), exitAngle, shockOrig, size, SpriteEffects.None, 0f);
        }
        for (int s = 0; s < 6; s++)
        {
            // Each ring leaves the exit plane separately, then outruns the previous ring's glow.
            float local = (progress - 0.049f * s) / (0.52f + 0.024f * s);
            if (local < 0f || local >= 1f) continue;
            float front = 1f - MathF.Pow(1f - local, 2.6f);
            float swTravel = 18f + front * reach * (0.87f - 0.086f * s);
            float swDiam = 52f + front * (740f - 54f * s);
            float ringFade = (1f - local) * (1f - local);
            Vector2 swPos = exitScreen + dir * swTravel;
            Vector2 scale25D = new((swDiam * 0.36f) / shock.Width, swDiam / shock.Height);

            sb.Draw(shock, swPos, null, Emission(s == 0 ? arterialFlame : p.AmuletGold, 0.94f * ringFade),
                exitAngle, shockOrig, scale25D, SpriteEffects.None, 0f);
            sb.Draw(shock, swPos, null, Emission(whiteGold, 0.72f * ringFade),
                exitAngle, shockOrig, scale25D * 0.92f, SpriteEffects.None, 0f);
        }

        sb.Draw(bloom, exitScreen, null, Emission(arterialFlame, 0.94f * dissipate),
            0f, bloom.Size() * 0.5f, MathHelper.Lerp(110f, 285f, surgeEase) / bloom.Width, SpriteEffects.None, 0f);

        DrawSharpCrossFlare(
            screenPos: exitScreen,
            forwardRotation: exitAngle,
            progress: progress,
            maxLengthPx: 340f,
            maxThicknessPx: 28f,
            darkColor: obsidian,
            glowColor: arterialFlame,
            coreColor: whiteGold,
            opacity: 1f,
            crossRatio: 0.65f
        );
    }

    // =========================================================================
    // 4. BACKDROP, MEDITATION HELL & REFINED AMULET / EYES
    // =========================================================================

    public static void DrawMinaVioletEclipseBackdrop(SpriteBatch sb, float intensity, MinaBossPalette? palette = null)
    {
        if (Main.dedServ || intensity <= 0.01f)
            return;

        MinaBossPalette p = palette ?? MinaBossPalette.Default;
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Rectangle fullBounds = GetFullViewportRect(minPaddingPx: Math.Max(64, Main.offScreenRange));

        float alpha = Math.Clamp(intensity * 1.15f, 0f, 1f);
        sb.Draw(pixel, fullBounds, new Rectangle(0, 0, 1, 1), Color.Lerp(Color.Black, p.ObsidianVoid, 0.72f) * alpha);

        Texture2D bloom = SoftBloomCircle;
        Vector2 center = new(fullBounds.X + fullBounds.Width * 0.5f, fullBounds.Y + fullBounds.Height * 0.5f);
        float maxDim = Math.Max(fullBounds.Width, fullBounds.Height) * 1.15f;
        sb.Draw(bloom, center, null, Emission(p.DeepViolet, 0.28f * intensity),
            0f, bloom.Size() * 0.5f, maxDim / bloom.Width, SpriteEffects.None, 0f);
    }

    internal static void DrawMinaConstellationBackdrop(SpriteBatch sb, float white, float flare)
    {
        float intensity = Math.Max(white, flare);
        if (Main.dedServ || intensity <= 0.005f) return;

        EnsureMinaStarsInitialized();
        Rectangle bounds = GetFullViewportRect(Matrix.Identity);
        Vector2 span = new(bounds.Width, bounds.Height);
        Vector2 camera = Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        Color tint = new(246, 247, 255);
        Texture2D diamond = SoftSharpDiamond, bloom = SoftBloomCircle;
        Vector2 diamondOrigin = diamond.Size() * 0.5f, bloomOrigin = bloom.Size() * 0.5f;
        for (int i = 0; i < _minaStars.Length; i++)
        {
            ref readonly MinaVioletStar s = ref _minaStars[i];
            Vector2 relative = s.NormalizedPos * span - camera * s.Parallax;
            Vector2 p = bounds.TopLeft() + new Vector2(
                relative.X - MathF.Floor(relative.X / span.X) * span.X,
                relative.Y - MathF.Floor(relative.Y / span.Y) * span.Y);

            bool accent = i % 3 == 0;
            if (flare > 0f)
            {
                // Fixed star positions, only a single committed pulse. Most stars stay small and red;
                // the larger crosses get a narrow warm-white pin so the field still reads scarlet.
                Color scarlet = new(255, 32, 64);
                float sizeRed = s.Scale * (5f + 6f * flare);
                float redLight = flare * (0.66f + 0.16f * MathF.Sin(s.Phase));
                float angle = -0.12f;
                sb.Draw(diamond, p, null, Emission(scarlet, redLight), angle, diamondOrigin,
                    new Vector2(sizeRed * 1.32f, sizeRed * 0.72f) / diamond.Size(), SpriteEffects.None, 0f);
                if (accent)
                {
                    sb.Draw(bloom, p, null, Emission(new Color(220, 13, 48), redLight * 0.34f), 0f,
                        bloomOrigin, sizeRed * 2.35f / bloom.Width, SpriteEffects.None, 0f);
                    sb.Draw(diamond, p, null, Emission(scarlet, redLight * 0.65f), angle + MathHelper.PiOver2,
                        diamondOrigin, new Vector2(sizeRed * 1.12f, sizeRed * 0.55f) / diamond.Size(), SpriteEffects.None, 0f);
                    sb.Draw(diamond, p, null, Emission(new Color(255, 230, 225), 0.37f * flare * flare), angle,
                        diamondOrigin, new Vector2(sizeRed * 0.38f, sizeRed * 0.24f) / diamond.Size(), SpriteEffects.None, 0f);
                }
                continue;
            }

            float twinkle = 0.58f + 0.42f * MathF.Sin(time * s.Speed + s.Phase);
            float light = white * (0.58f + 0.41f * twinkle);
            float size = s.Scale * 3.6f;
            sb.Draw(diamond, p, null, Emission(tint, light), -0.12f, diamondOrigin,
                new Vector2(size) / diamond.Size(), SpriteEffects.None, 0f);
            if (accent)
                sb.Draw(bloom, p, null, Emission(tint, light * 0.2f), 0f,
                    bloomOrigin, size * 2f / bloom.Width, SpriteEffects.None, 0f);
        }
    }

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
    /// Только орбитальные микро-эхо собранных Axiom Orbs (без фоновой пентаграммы сзади Мины!).
    /// </summary>
    public static void DrawMinaAxiomEchoHalo(
        SpriteBatch sb,
        Vector2 worldCenter,
        float rotation,
        int orbCount,
        float intensity,
        MinaBossPalette? palette = null)
    {
        int echoCount = Math.Clamp(orbCount, 0, 12);
        if (Main.dedServ || echoCount <= 0 || intensity <= 0.02f)
            return;

        MinaBossPalette p = palette ?? MinaBossPalette.Default;
        Vector2 screenPos = worldCenter - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        Texture2D bloom = SoftBloomCircle;
        Texture2D star = PointedStarRay;
        float orbitR = 92f + MathF.Sin(time * 3.1f) * 5f;

        for (int i = 0; i < echoCount; i++)
        {
            float ang = rotation * 1.4f + i * (MathHelper.TwoPi / echoCount);
            Vector2 echoPos = screenPos + new Vector2(MathF.Cos(ang) * orbitR, MathF.Sin(ang) * orbitR * 0.68f);
            float pulse = 0.72f + 0.28f * MathF.Sin(time * 7f + i * 1.4f);
            Color nodeCol = i >= 10 ? p.AmuletRuby : (i >= 6 ? p.AmuletGold : p.ArcaneViolet);

            sb.Draw(bloom, echoPos, null, Emission(nodeCol, 0.72f * pulse * intensity),
                0f, bloom.Size() * 0.5f, (20f * pulse) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(star, echoPos, null, Emission(p.HotCore, 0.85f * pulse * intensity),
                time * 2.5f + i, star.Size() * 0.5f, new Vector2(14f / star.Width, 4.2f / star.Height), SpriteEffects.None, 0f);
            sb.Draw(star, echoPos, null, Emission(p.HotCore, 0.85f * pulse * intensity),
                time * 2.5f + i + MathHelper.PiOver2, star.Size() * 0.5f, new Vector2(14f / star.Width, 4.2f / star.Height), SpriteEffects.None, 0f);
        }
    }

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

        DrawAccretionVortex(
            worldCenter: worldCenter,
            diameterPx: isDesperate ? 540f : 440f,
            intensity: (isDesperate ? 1.35f : 1.10f) * alpha,
            suctionSpeed: isDesperate ? 3.4f : 2.3f,
            darkColor: p.ObsidianVoid,
            primaryColor: isDesperate ? p.AmuletRuby : p.ArcaneViolet,
            coreColor: p.AmuletGold,
            transformMatrix: transformMatrix
        );

        DrawUniverseCollapse(
            worldCenter: worldCenter,
            diameterPx: MathHelper.Lerp(90f, isDesperate ? 390f : 310f, ramp),
            phase: 0.24f + 0.16f * MathF.Sin(time * 5.2f),
            stageScale: isDesperate ? 1.35f : 1.12f,
            tint: Color.Lerp(p.ArcaneViolet, p.AmuletRuby, isDesperate ? 0.65f : 0.30f) * alpha,
            transformMatrix: transformMatrix
        );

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

        DrawSphericalLightningCage(
            sb, screenCenter, baseR * 0.42f, time * 1.85f, 9.7f,
            frontHalf: true, darkColor: p.ObsidianVoid,
            glowColor: isDesperate ? p.AmuletGold : p.ArcaneViolet,
            coreColor: p.HotCore, arcCount: 6, opacity: 0.92f * alpha, thicknessPx: 3.1f
        );
    }

    /// <summary>
    /// Аккуратное свечение глаз и рубинового амулета без пересвеченных белых «фонарей» поверх шляпы.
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
        float eyeScale = 0.88f + 0.24f * amuletPower;

        // Деликатный янтарный ореол ровно на пиксельных глазах
        sb.Draw(bloom, eyeLeftScreen, null, Emission(p.EyeAmber, (0.58f + 0.16f * beat) * opacity),
            0f, bloom.Size() * 0.5f, (13f * eyeScale) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, eyeLeftScreen, null, Emission(p.HotCore, 0.55f * opacity),
            0f, bloom.Size() * 0.5f, (4.2f * eyeScale) / bloom.Width, SpriteEffects.None, 0f);

        sb.Draw(bloom, eyeRightScreen, null, Emission(p.EyeAmber, (0.58f + 0.16f * beat) * opacity),
            0f, bloom.Size() * 0.5f, (13f * eyeScale) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, eyeRightScreen, null, Emission(p.HotCore, 0.55f * opacity),
            0f, bloom.Size() * 0.5f, (4.2f * eyeScale) / bloom.Width, SpriteEffects.None, 0f);

        // Рубиново-золотой амулет на груди
        float amuletScale = 1f + 0.28f * amuletPower + 0.12f * beat;
        sb.Draw(bloom, amuletScreen, null, Emission(p.AmuletRuby, (0.62f + 0.28f * amuletPower) * opacity),
            0f, bloom.Size() * 0.5f, (28f * amuletScale) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, amuletScreen, null, Emission(p.AmuletGold, (0.40f + 0.32f * amuletPower) * opacity),
            0f, bloom.Size() * 0.5f, (16f * amuletScale) / bloom.Width, SpriteEffects.None, 0f);

        if (amuletPower > 0.35f || beat > 0.88f)
        {
            float glint = Math.Clamp((amuletPower - 0.20f) * 0.85f + (beat > 0.88f ? (beat - 0.88f) * 5f : 0f), 0f, 1f);
            DrawSharpCrossFlare(
                screenPos: amuletScreen,
                forwardRotation: time * 0.8f,
                progress: 0.18f,
                maxLengthPx: MathHelper.Lerp(18f, 68f, glint),
                maxThicknessPx: MathHelper.Lerp(2.2f, 5.8f, glint),
                darkColor: p.ObsidianVoid,
                glowColor: p.AmuletRuby,
                coreColor: p.AmuletGold,
                opacity: glint * opacity * 0.88f,
                crossRatio: 0.68f
            );
        }
    }

    internal static void DrawMinaRubyRecallRays(SpriteBatch sb, Vector2 center, int recall, float opacity, Matrix transform, float whitening)
    {
        // This preset uses the packaged bytecode and the shared cache's graphics-thread disposal.
        const string path = "helluvia01/Content/Effects/RadialRays";
        Effect? shader = ModContent.FileExists(path + ".fxb") ? GetShader(path) : null;
        DrawSapphireRaysCore(sb, center, 1040f + recall * 1.6f, 0.13f + recall * 0.003f,
            Color.Lerp(new Color(91, 13, 49), new Color(86, 86, 86), whitening),
            Color.Lerp(new Color(249, 54, 94), Color.White, whitening), Color.Transparent,
            intensity: 0.88f * opacity, rayDensity: 1.27f, coreRadius: 0.13f, transformMatrix: transform,
            fx: shader, innerHole: 0.20f);
    }

    internal static void DrawMinaRubyRecallCharge(SpriteBatch sb, Vector2 center, float radius,
        float length, float opacity, float snap, float fill, float flash, int recall)
    {
        if (opacity <= 0f) return;
        float heat = 1f - MathF.Exp(-snap * 0.38f);
        float pulse = 0.5f + 0.5f * MathF.Cos(recall * MathHelper.TwoPi / 15f);
        float charge = MathF.Sqrt(fill);
        float edge = radius * 0.88f * charge;
        Texture2D bloom = SoftBloomCircle;
        // Translucent pigment instead of additive screen wash keeps the original
        // player pixels visible against the light. The needle cores are brighter.
        sb.Draw(bloom, center, null, Surface(Color.White, (0.65f + 0.08f * heat + 0.03f * pulse) * charge),
            0f, bloom.Size() * 0.5f, edge * 3.8f / bloom.Width, SpriteEffects.None, 0f);
        // The half diamond narrows from its root all the way to a point,
        // unlike a ribbon with only an opacity gradient.
        Texture2D ray = SoftSharpDiamond;
        Rectangle blade = new(ray.Width / 2, 0, ray.Width / 2, ray.Height);
        Vector2 root = new(0f, ray.Height * 0.5f);
        for (int i = 0; i < 12; i++)
        {
            float angle = (i + 0.5f) * MathHelper.TwoPi / 12f;
            int family = Math.Min(i % 6, 5 - i % 6);
            float reach = (radius * (1.1f + 0.27f * family) * charge + edge * 0.37f) * (0.97f + 0.06f * pulse);
            sb.Draw(ray, center, blade, Emission(Color.White, fill * (0.30f + 0.14f * heat + 0.10f * pulse)),
                angle, root, new Vector2(reach / blade.Width, charge * (9f + 5f * family) / blade.Height), SpriteEffects.None, 0f);
        }

        sb.Draw(bloom, center, null, Surface(Color.White, opacity * (0.10f + 0.18f * pulse + 0.12f * heat + 0.20f * flash)),
            0f, bloom.Size() * 0.5f, (38f + 36f * pulse + 28f * heat + 64f * flash) * MathF.Sqrt(opacity) / bloom.Width,
            SpriteEffects.None, 0f);
        DrawSymmetricStar(sb, center, length * (1f + 0.08f * pulse * (1f - flash)),
            (4.6f + 3.6f * pulse + 5f * heat + 20f * flash) * MathF.Sqrt(opacity),
            Color.White, opacity * (0.50f + 0.24f * pulse + 0.24f * heat + 0.75f * flash), translucent: true);
    }

    internal const float MinaRubyInkNominalRadius = 0.77f;

    internal static Texture2D CreateMinaRubyInk(GraphicsDevice device)
    {
        const int side = 512;
        // These strokes change direction across their length and merge into the
        // pool below its edge. They are not angular protrusions of a hard outline.
        ReadOnlySpan<(float origin, float curl, float width, float end, float density)> pulls = stackalloc[]
        {
            (0.04f, 0.68f, 0.26f, 0.98f, 0.91f),
            (1.08f, 0.52f, 0.33f, 0.90f, 0.74f),
            (2.11f, 0.75f, 0.29f, 0.99f, 0.95f),
            (-2.79f, 0.56f, 0.22f, 0.94f, 0.83f),
            (-1.50f, 0.70f, 0.25f, 0.97f, 0.90f),
        };
        var pixels = new Color[side * side];
        for (int y = 0; y < side; y++)
        for (int x = 0; x < side; x++)
        {
            Vector2 p = (new Vector2(x + 0.5f, y + 0.5f) / side - new Vector2(0.5f)) * 2f;
            float r = p.Length();
            if (r < 0.59f) { pixels[x + y * side] = Color.Black; continue; }
            if (r >= 1f) continue;
            float a = p.ToRotation();
            float edge = 0.730f + 0.028f * MathF.Sin(a + 0.52f)
                + 0.034f * MathF.Sin(3f * a + 0.36f) + 0.012f * MathF.Sin(5f * a - 0.56f);
            float feather = 0.082f + 0.032f * (0.5f + 0.5f * MathF.Sin(3f * a - 1.3f));
            float ink = MathHelper.SmoothStep(1f, 0f, 0.5f + (r - edge) / feather);
            foreach (var (origin, curl, width, end, density) in pulls)
            {
                if (r >= end) continue;
                float t = (r - 0.59f) / (end - 0.59f);
                float bend = origin + curl * t * (0.45f + 0.55f * t);
                float delta = MathHelper.WrapAngle(a - bend);
                float taper = width * (1f - 0.82f * t * t);
                float dissolve = MathHelper.SmoothStep(1f, 0f, (t - 0.59f) / 0.41f);
                float body = MathHelper.SmoothStep(1f, 0f, MathF.Abs(delta) / taper);
                // Translucent ink dragged along the outer shoulder, not a separate spike.
                float wisp = MathHelper.SmoothStep(1f, 0f, MathF.Abs(delta + 0.62f * taper) / (0.37f * taper));
                float pigment = dissolve * density * (body + (1f - body) * 0.36f * wisp);
                ink += (1f - ink) * pigment;
            }
            pixels[x + y * side] = Color.Black * ink;
        }
        var texture = new Texture2D(device, side, side);
        texture.SetData(pixels);
        return texture;
    }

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
            radiusPx: 44f * intensity,
            aimRotation: dashAngle,
            spinRotation: time * 9.5f,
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
            progress: 0.12f,
            maxLengthPx: 185f * intensity,
            maxThicknessPx: 14f * intensity,
            darkColor: p.ObsidianVoid,
            glowColor: p.AmuletRuby,
            coreColor: p.HotCore,
            opacity: intensity,
            crossRatio: 0.65f
        );
    }
}