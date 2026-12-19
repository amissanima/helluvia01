#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using helluvia01.Content.Mechanics.TinkerWands.Data;
using helluvia01.Content.Mechanics.TinkerWands.Engine;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    // Cap only optional mesh passes, never a projectile head, hit boundary or warning.
    private static int _wandRibbonsRemaining;
    internal static void BeginWandDrawPass() => _wandRibbonsRemaining = 24;
    private static bool TryReserveWandRibbon()
    {
        if (_wandRibbonsRemaining <= 0) return false;
        _wandRibbonsRemaining--;
        return true;
    }

    // =========================================================================
    // 1. BLACK HOLE — ГОРИЗОНТ СОБЫТИЙ, АККРЕЦИЯ И РЕЛЯТИВИСТСКИЕ ДЖЕТЫ
    // =========================================================================
    public static void DrawNoitaBlackHole(
        SpriteBatch sb,
        Vector2 worldCenter,
        Vector2 velocity,
        float ageTicks,
        float progressRatio,
        bool isAccelerating)
    {
        if (Main.dedServ)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 screenCenter = worldCenter - Main.screenPosition;

        float fadeIn = MathHelper.SmoothStep(0f, 1f, Math.Clamp(ageTicks / 10f, 0f, 1f));
        float endCollapse = progressRatio > 0.90f
            ? 1f - MathHelper.SmoothStep(0f, 1f, (progressRatio - 0.90f) / 0.10f) * 0.45f
            : 1f;
        float scaleMult = (isAccelerating ? 1.24f : 1.0f) * fadeIn * endCollapse;
        float breath = 0.95f + 0.05f * MathF.Sin(time * 14f);

        Color pitchBlack = new(3, 0, 6);
        Color deepVoid = new(56, 8, 118);
        Color electricViolet = new(175, 58, 255);
        Color magentaRim = new(245, 72, 210);
        Color hotWhite = new(255, 240, 255);

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D star = PointedStarRay;

        float coreRadius = 32f * scaleMult * breath;
        float vortexDiam = 250f * scaleMult * breath;

        // 1. Глубокая тень поглощения света (намеренно скрадывает обзор вокруг сингулярности)
        sb.Draw(bloom, screenCenter, null, Surface(pitchBlack, 0.92f * fadeIn),
            0f, bloom.Size() * 0.5f, (vortexDiam * 1.38f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, screenCenter, null, Emission(deepVoid, 0.72f * fadeIn),
            0f, bloom.Size() * 0.5f, (vortexDiam * 1.15f) / bloom.Width, SpriteEffects.None, 0f);

        // 2. Агрессивные радиальные лучи поглощения (RadialRays)
        DrawSapphireRays(
            sb, screenCenter,
            diameterPx: vortexDiam * 1.35f,
            rotation: -time * 1.8f,
            outerColor: deepVoid,
            innerColor: electricViolet,
            coreColor: magentaRim,
            intensity: 0.95f * fadeIn,
            rayDensity: 1.55f,
            coreRadius: 0.18f
        );

        // 3. Шейдерный вихрь всасывания (AccretionVortex.fx) + схлопывание пространства (UniverseCollapse.fx)
        DrawAccretionVortex(
            worldCenter: worldCenter,
            diameterPx: vortexDiam,
            intensity: 1.35f * fadeIn,
            suctionSpeed: isAccelerating ? 3.2f : 2.0f,
            darkColor: pitchBlack,
            primaryColor: electricViolet,
            coreColor: hotWhite
        );

        DrawUniverseCollapse(
            worldCenter: worldCenter,
            diameterPx: vortexDiam * 0.76f,
            phase: 0.34f + 0.08f * MathF.Sin(time * 9f),
            stageScale: 1.15f,
            tint: new Color(210, 120, 255) * (0.85f * fadeIn)
        );

        // 4. Задняя полусфера сферических молний и 6 втягивающихся рукавов
        DrawVortexSuctionArms(
            sb, screenCenter, time,
            armCount: 6,
            outerRadiusPx: vortexDiam * 0.46f,
            innerRadiusPx: coreRadius * 0.7f,
            twistRadians: 2.9f,
            maxThicknessPx: 6.2f * scaleMult,
            darkColor: pitchBlack,
            glowColor: electricViolet,
            coreColor: hotWhite,
            opacity: 0.92f * fadeIn
        );

        DrawSphericalLightningCage(
            sb, screenCenter, coreRadius * 1.32f, time * 1.5f, 4.7f,
            frontHalf: false, darkColor: pitchBlack, glowColor: magentaRim, coreColor: hotWhite,
            arcCount: 5, opacity: 0.85f * fadeIn, thicknessPx: 2.8f
        );

       // 5. Релятивистский аккреционный диск с честным 3D-вращением вдоль орбиты (Draw3DGyroscopeQuad)
        float moveAngle = velocity.LengthSquared() > 0.04f ? velocity.ToRotation() : 0f;
        float diskTilt = moveAngle + MathHelper.PiOver2;
        float diskRadius = vortexDiam * 0.48f;
        float diskPitch = 1.24f; // Наклон 3D-плоскости (~71°), формирует тот же вытянутый овал
        float spinSpeed = isAccelerating ? 6.8f : 4.2f;

        // Тёмная подложка диска + 3 разноскоростных вращающихся 3D-слоя (вихрь, шипы, белое ядро)
        Draw3DGyroscopeQuad(
            sb, SoftVortexSwirl, worldCenter,
            radiusPx: diskRadius * 1.12f,
            spinZ: time * (spinSpeed * 0.75f),
            pitchX: diskPitch, yawY: 0f, rollAfterZ: diskTilt,
            tint: pitchBlack * (0.85f * fadeIn),
            additive: false
        );
        Draw3DGyroscopeQuad(
            sb, SoftVortexSwirl, worldCenter,
            radiusPx: diskRadius * 1.06f,
            spinZ: time * spinSpeed,
            pitchX: diskPitch, yawY: 0f, rollAfterZ: diskTilt,
            tint: electricViolet * (0.95f * fadeIn),
            additive: true, passes: 2
        );
        Draw3DGyroscopeQuad(
            sb, SapphireRingRayBurst, worldCenter,
            radiusPx: diskRadius * 1.14f,
            spinZ: -time * (spinSpeed * 0.65f),
            pitchX: diskPitch, yawY: 0f, rollAfterZ: diskTilt,
            tint: magentaRim * (0.82f * fadeIn),
            additive: true
        );
        Draw3DGyroscopeQuad(
            sb, SoftVortexSwirl, worldCenter,
            radiusPx: diskRadius * 0.84f,
            spinZ: time * (spinSpeed * 1.45f) + 1.2f,
            pitchX: diskPitch, yawY: 0f, rollAfterZ: diskTilt,
            tint: hotWhite * (0.78f * fadeIn),
            additive: true
        );

        // Тонкий световой контур кромки поверх 3D-диска
        Vector2 diskScale = new((vortexDiam * 0.92f) / shock.Width, (vortexDiam * 0.28f) / shock.Height);
        sb.Draw(shock, screenCenter, null, Emission(electricViolet, 0.55f * fadeIn),
            diskTilt, shock.Size() * 0.5f, diskScale, SpriteEffects.None, 0f);

        // Полярные джеты при разгоне Accelerating Shot
        if (isAccelerating)
        {
            float speedRatio = Math.Clamp(velocity.Length() / 18f, 0.35f, 1.4f);
            float jetLen = 190f * scaleMult * speedRatio;
            sb.Draw(star, screenCenter, null, Emission(magentaRim, 0.88f * fadeIn),
                diskTilt, star.Size() * 0.5f, new Vector2(jetLen / star.Width, (24f * scaleMult) / star.Height), SpriteEffects.None, 0f);
            sb.Draw(star, screenCenter, null, Emission(hotWhite, 0.95f * fadeIn),
                diskTilt, star.Size() * 0.5f, new Vector2((jetLen * 0.72f) / star.Width, (8.5f * scaleMult) / star.Height), SpriteEffects.None, 0f);
        }

        // 6. Абсолютно чёрное ядро горизонта событий + тонкая фотонная сфера + передние молнии
        DrawSolidCircle(sb, screenCenter, coreRadius, pitchBlack);

        DrawExactHazardRing(
            sb, worldCenter,
            radiusPx: coreRadius * 1.08f,
            halfThicknessPx: 4.5f * scaleMult,
            rotation: time * 3.8f,
            alpha: 0.95f * fadeIn,
            armed: true,
            darkColor: pitchBlack,
            primaryColor: magentaRim,
            accentColor: hotWhite
        );

        DrawSphericalLightningCage(
            sb, screenCenter, coreRadius * 1.24f, time * 1.5f, 4.7f,
            frontHalf: true, darkColor: pitchBlack, glowColor: electricViolet, coreColor: hotWhite,
            arcCount: 5, opacity: 0.95f * fadeIn, thicknessPx: 3.1f
        );

        Lighting.AddLight(worldCenter, new Vector3(0.85f, 0.25f, 1.35f) * fadeIn);
    }

    // =========================================================================
    // 2. OMEGA SAWBLADE — ОККУЛЬТНЫЙ ДИСК КАЗНИ + СМЕРТЕЛЬНЫЙ ТРОС ВОЗВРАТА
    // =========================================================================
    public static void DrawNoitaOmegaSawblade(
        SpriteBatch sb,
        Vector2 worldCenter,
        Vector2 velocity,
        float rotation,
        int state,
        float stateTimer,
        Vector2 ownerWorldCenter,
        bool isHeavy,
        bool isBloodlust)
    {
        if (Main.dedServ)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 screenCenter = worldCenter - Main.screenPosition;
        bool isLunge = state == 1;
        bool isReturn = state == 2;

        Color pitchBlack = new(10, 1, 4);
        Color darkBlood = new(125, 8, 22);
        Color vividCrimson = isReturn ? new Color(255, 18, 42) : new Color(235, 36, 58);
        Color hotEdge = isReturn ? new Color(255, 235, 220) : new Color(255, 165, 120);

        float scaleBoost = (isHeavy || isBloodlust ? 1.18f : 1.0f) * (isReturn ? 1.16f : 1.0f);
        float bladeDiam = 108f * scaleBoost;

        Texture2D bloom = SoftBloomCircle;
        Texture2D hexBlade = CursedHexSeal;     // 12 острых зубьев пилы
        Texture2D demonicSaw = DemonicRuneRing; // 16 брутальных шипов
        Texture2D swirl = SoftVortexSwirl;

        // 1. В фазе возврата ("NOITA'D") рисуем кровавую линию-приговор от пилы прямо к игроку!
        if (isReturn)
        {
            // Only the first 20 return ticks steer; after that, telegraph the true flight path.
            Vector2 ownerScreen = stateTimer <= 20f ? ownerWorldCenter - Main.screenPosition
                : screenCenter + velocity.SafeNormalize(Vector2.UnitX) * Math.Clamp(velocity.Length() * 9f, 130f, 590f);
            DrawUltraHDLightningCluster(
                sb, screenCenter, ownerScreen,
                time: time * 1.4f,
                opacity: 0.92f,
                darkColor: pitchBlack,
                crimsonColor: vividCrimson,
                coreColor: hotEdge,
                sagPx: 0f
            );

            DrawAccretionVortex(
                worldCenter: worldCenter,
                diameterPx: bladeDiam * 2.1f,
                intensity: 1.25f,
                suctionSpeed: 3.4f,
                darkColor: pitchBlack,
                primaryColor: vividCrimson,
                coreColor: hotEdge
            );
            DrawRunicArc(
                sb, screenCenter,
                word: "NOITA OMEGA ",
                radiusPx: bladeDiam * 0.76f,
                centerAngle: -time * 3.8f,
                glyphSizePx: 14f,
                thicknessPx: 2.4f,
                darkColor: pitchBlack,
                glowColor: vividCrimson,
                coreColor: hotEdge,
                opacity: 0.92f,
                fullCircle: true,
                outwardRaysIntensity: 0.55f
            );
        }

        // 2. Тёмная дымка + агрессивные RadialRays под диском
        sb.Draw(bloom, screenCenter, null, Surface(pitchBlack, 0.88f),
            0f, bloom.Size() * 0.5f, (bladeDiam * 1.65f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, screenCenter, null, Emission(darkBlood, isReturn ? 0.95f : 0.65f),
            0f, bloom.Size() * 0.5f, (bladeDiam * 1.50f) / bloom.Width, SpriteEffects.None, 0f);

        DrawSapphireRays(
            sb, screenCenter,
            diameterPx: bladeDiam * (isReturn ? 2.25f : 1.55f),
            rotation: -rotation * 0.45f,
            outerColor: darkBlood,
            innerColor: vividCrimson,
            coreColor: hotEdge,
            intensity: isReturn ? 1.35f : 0.78f,
            rayDensity: 1.45f,
            coreRadius: 0.16f
        );

        // 3. Размытый вихрь вращения + Motion-blur шлейф зубьев
        float hexScale = bladeDiam / hexBlade.Width;
        float demonicScale = (bladeDiam * 1.06f) / demonicSaw.Width;

        sb.Draw(swirl, screenCenter, null, Emission(vividCrimson, isReturn ? 0.85f : 0.58f),
            rotation * 1.35f, swirl.Size() * 0.5f, (bladeDiam * 1.25f) / swirl.Width, SpriteEffects.None, 0f);

        DrawSpriteMotionBlurTrail(
            sb, hexBlade, screenCenter,
            velocityOffset: velocity * 0.85f,
            rotation: rotation,
            angularDelta: isReturn ? 0.85f : 0.48f,
            origin: hexBlade.Size() * 0.5f,
            scale: hexScale,
            glowColor: vividCrimson,
            opacity: isReturn ? 0.72f : 0.48f,
            taps: 6
        );

        // 4. Основное металлическо-оккультное тело пилы (двойные контр-вращающиеся зубчатые диски)
        sb.Draw(demonicSaw, screenCenter, null, Surface(pitchBlack, 0.98f),
            -rotation * 0.85f, demonicSaw.Size() * 0.5f, demonicScale * 1.04f, SpriteEffects.None, 0f);
        sb.Draw(demonicSaw, screenCenter, null, Emission(vividCrimson, 0.95f),
            -rotation * 0.85f, demonicSaw.Size() * 0.5f, demonicScale, SpriteEffects.None, 0f);

        sb.Draw(hexBlade, screenCenter, null, Surface(pitchBlack, 0.96f),
            rotation, hexBlade.Size() * 0.5f, hexScale * 1.05f, SpriteEffects.None, 0f);
        sb.Draw(hexBlade, screenCenter, null, Emission(vividCrimson, 1.0f),
            rotation, hexBlade.Size() * 0.5f, hexScale, SpriteEffects.None, 0f);
        sb.Draw(hexBlade, screenCenter, null, Emission(hotEdge, isReturn ? 0.95f : 0.72f),
            rotation + 0.14f, hexBlade.Size() * 0.5f, hexScale * 0.94f, SpriteEffects.None, 0f);

        // 5. Центральная 9-конечная звезда резни
        DrawProceduralNinePointStar(
            sb, screenCenter,
            spinAngle: rotation * 1.5f,
            brokenRayMask: 0,
            scale: 0.58f * scaleBoost,
            isLastStand: isReturn
        );

        // 6. Предупреждающая вспышка-крест на рывке перед возвратом (фаза 1)
        if (isLunge)
        {
            float lungeT = Math.Clamp(stateTimer / 15f, 0f, 1f);
            DrawSharpCrossFlare(
                screenPos: screenCenter,
                forwardRotation: rotation * 0.5f,
                progress: lungeT * 0.65f,
                maxLengthPx: 210f * scaleBoost,
                maxThicknessPx: 14f,
                darkColor: pitchBlack,
                glowColor: vividCrimson,
                coreColor: Color.White,
                opacity: 1f,
                crossRatio: 0.72f
            );
        }

        Lighting.AddLight(worldCenter, new Vector3(1.45f, 0.16f, 0.28f) * (isReturn ? 1.4f : 0.95f));
    }

    // =========================================================================
    // 3. LUMINOUS DRILL — 2.5D ПОРТАЛ-УСКОРИТЕЛЬ + ШЕЙДЕРНЫЙ ГИПЕРЛАЗЕР
    // =========================================================================
    public static void DrawNoitaLuminousDrill(
        SpriteBatch sb,
        Vector2 startWorld,
        float directionAngle,
        float lengthPx,
        float lifeProgress,
        bool isPingPong,
        bool isHeavy,
        bool isCrit)
    {
        if (Main.dedServ || lengthPx <= 4f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        float env = MathF.Sin(Math.Clamp(lifeProgress, 0.04f, 0.96f) * MathHelper.Pi);
        float opacity = Math.Clamp(env * 1.35f, 0f, 1f);
        if (opacity <= 0.02f)
            return;

        Vector2 startScreen = startWorld - Main.screenPosition;
        Vector2 dir = directionAngle.ToRotationVector2();
        Vector2 endWorld = startWorld + dir * lengthPx;
        Vector2 endScreen = endWorld - Main.screenPosition;

        Color darkColor = isHeavy ? new Color(24, 2, 10) : new Color(4, 24, 34);
        Color primaryColor = isHeavy ? new Color(255, 42, 85) : new Color(42, 238, 255);
        Color coreColor = isCrit ? new Color(255, 252, 210) : new Color(225, 255, 255);

        float beamWidth = (isPingPong ? 30f : 20f) * (isHeavy ? 1.25f : 1.0f) * (0.65f + 0.35f * env);
        float portalRadius = isPingPong ? 54f : 34f;

        // 1. Задний 2.5D алхимический круг-ускоритель у сопла
        DrawPerspectiveAlchemicalCircle(
            sb, startScreen,
            radiusPx: portalRadius,
            aimRotation: directionAngle,
            spinRotation: time * 5.2f,
            opacity: opacity * 0.95f,
            darkColor: darkColor,
            primaryColor: primaryColor,
            coreColor: coreColor,
            foreshorten: 0.36f,
            flashProgress: 1f - lifeProgress,
            isFrontRing: false
        );

        // Dark pigment stays visible on bright backgrounds. The core follows the collision segment;
        // only the bloom and lightning are allowed to grow and fade independently.
        var pixel = Terraria.GameContent.TextureAssets.MagicPixel.Value;
        var sourcePixel = new Rectangle(0, 0, 1, 1);
        sb.Draw(pixel, startScreen, sourcePixel, Surface(darkColor, 0.58f), directionAngle,
            new Vector2(0f, 0.5f), new Vector2(lengthPx, 22f), SpriteEffects.None, 0f);

        // 2. Основной шейдерный цилиндр лазера (AlchemicalAcidBeam.fx)
        DrawAlchemicalBeam(
            sb, startWorld,
            directionAngle: directionAngle,
            lengthPx: lengthPx,
            widthPx: beamWidth,
            time: time,
            seed: startWorld.X * 0.03f,
            darkColor: darkColor,
            primaryColor: primaryColor,
            coreColor: coreColor,
            opacity: opacity,
            scrollSpeed: isPingPong ? 10.5f : 7.5f,
            drawNozzleBloom: false
        );

        // 3. Ослепляющий внутренний стержень (ElongatedNeedleRay) + высокочастотная молния вдоль луча
        Texture2D needle = ElongatedNeedleRay;
        Vector2 needleOrig = new(0f, needle.Height * 0.5f);
        sb.Draw(needle, startScreen, null, Emission(coreColor, 0.98f * opacity),
            directionAngle, needleOrig, new Vector2((lengthPx * 1.02f) / needle.Width, (beamWidth * 0.85f) / needle.Height), SpriteEffects.None, 0f);

        DrawUltraHDLightning(
            sb, startScreen, endScreen,
            seed: MathF.Floor(time * 32f) * 3.1f + lengthPx * 0.1f,
            thicknessPx: isPingPong ? 3.8f : 2.6f,
            maxDisplacementPx: isPingPong ? 18f : 10f,
            opacity: opacity * 0.92f,
            darkShadowColor: darkColor,
            primaryGlowColor: primaryColor,
            coreColor: Color.White,
            spawnBranches: isPingPong
        );

        // 4. Переднее фокусирующее кольцо поверх луча + прожигающая вспышка на кончике
        DrawPerspectiveAlchemicalCircle(
            sb, startScreen + dir * (isPingPong ? 28f : 16f),
            radiusPx: portalRadius,
            aimRotation: directionAngle,
            spinRotation: -time * 6.5f,
            opacity: opacity,
            darkColor: darkColor,
            primaryColor: primaryColor,
            coreColor: coreColor,
            foreshorten: 0.36f,
            flashProgress: 0f,
            isFrontRing: true
        );

        DrawSapphireRays(
            sb, endScreen,
            diameterPx: (isPingPong ? 150f : 96f) * opacity,
            rotation: time * 4.5f,
            outerColor: darkColor,
            innerColor: primaryColor,
            coreColor: coreColor,
            intensity: 1.15f * opacity,
            rayDensity: 1.3f
        );

        DrawSharpCrossFlare(
            screenPos: endScreen,
            forwardRotation: directionAngle,
            progress: lifeProgress * 0.65f,
            maxLengthPx: isPingPong ? 135f : 82f,
            maxThicknessPx: isPingPong ? 10f : 6.5f,
            darkColor: darkColor,
            glowColor: primaryColor,
            coreColor: Color.White,
            opacity: opacity,
            crossRatio: 0.55f
        );

        Lighting.AddLight(startWorld + dir * (lengthPx * 0.5f), primaryColor.ToVector3() * (1.25f * opacity));
    }

    // =========================================================================
    // 4. CIRCLE OF VIGOUR — АЛХИМИЧЕСКИЙ КРУГ ИСЦЕЛЕНИЯ И СТОЛП СВЕТА
    // =========================================================================
    public static void DrawNoitaCircleOfVigour(
        SpriteBatch sb,
        Vector2 worldCenter,
        float radiusPx,
        float lifeProgress,
        bool isNolla)
    {
        if (Main.dedServ)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 screenCenter = worldCenter - Main.screenPosition;
        float fade = isNolla
            ? MathF.Pow(1f - Math.Clamp(lifeProgress, 0f, 1f), 1.25f)
            : MathF.Sin(Math.Clamp(lifeProgress, 0.02f, 0.98f) * MathHelper.Pi);
        float alpha = Math.Clamp(fade * 1.4f, 0f, 1f);
        if (alpha <= 0.02f)
            return;

        Color darkEmerald = new(6, 36, 22);
        Color vividEmerald = new(64, 255, 165);
        Color radiantGold = new(220, 255, 200);

        float curRadius = isNolla
            ? MathHelper.Lerp(radiusPx * 0.45f, radiusPx * 1.35f, 1f - MathF.Pow(1f - lifeProgress, 2.4f))
            : radiusPx;

        // 1. Восходящий объёмный столб света (VolumetricRays.fx)
        DrawGodRayPillar(
            worldBasePos: worldCenter + new Vector2(0f, curRadius * 0.35f),
            heightPx: isNolla ? 290f : 220f,
            baseWidthPx: curRadius * 1.4f,
            directionAngle: -MathHelper.PiOver2,
            spreadAngle: 0.18f,
            rayDensity: 12f,
            darkColor: darkEmerald,
            primaryColor: vividEmerald,
            coreColor: radiantGold,
            intensity: 0.72f * alpha
        );

        // 2. Внутреннее серафимское руническое кольцо + точный шейдерный обод ExactHazardRing.fx
        Texture2D runeRing = SeraphicRuneRing;
        float runeScale = (curRadius * 1.72f) / runeRing.Width;
        sb.Draw(runeRing, screenCenter, null, Surface(darkEmerald, 0.55f * alpha),
            -time * 0.9f, runeRing.Size() * 0.5f, runeScale * 1.02f, SpriteEffects.None, 0f);
        sb.Draw(runeRing, screenCenter, null, Emission(vividEmerald, 0.85f * alpha),
            -time * 0.9f, runeRing.Size() * 0.5f, runeScale, SpriteEffects.None, 0f);

        DrawExactHazardRing(
            sb, worldCenter,
            radiusPx: curRadius,
            halfThicknessPx: isNolla ? 6.5f : 4.2f,
            rotation: time * 1.4f,
            alpha: alpha,
            armed: true,
            darkColor: darkEmerald,
            primaryColor: vividEmerald,
            accentColor: radiantGold
        );

        // 3. Бегущее по периметру руническое заклинание жизни
        DrawRunicArc(
            sb, screenCenter,
            word: "VIGOUR VITA SANCTUM ",
            radiusPx: curRadius * 0.82f,
            centerAngle: time * 0.85f,
            glyphSizePx: 14f,
            thicknessPx: 2.1f,
            darkColor: darkEmerald,
            glowColor: vividEmerald,
            coreColor: radiantGold,
            opacity: alpha * 0.92f,
            fullCircle: true,
            outwardRaysIntensity: isNolla ? 0.85f : 0.45f
        );

        if (isNolla)
        {
            DrawSharpCrossFlare(
                screenPos: screenCenter,
                forwardRotation: 0f,
                progress: lifeProgress,
                maxLengthPx: 220f,
                maxThicknessPx: 14f,
                darkColor: darkEmerald,
                glowColor: vividEmerald,
                coreColor: Color.White,
                opacity: alpha,
                crossRatio: 0.75f
            );
        }

        Lighting.AddLight(worldCenter, new Vector3(0.30f, 1.25f, 0.78f) * alpha);
    }

    // =========================================================================
    // 5. УНИВЕРСАЛЬНЫЙ РЕНДЕР ВСЕХ СНАРЯДОВ И МОДИФИКАТОРОВ + SCROLLRIBBON
    // =========================================================================
    public static void DrawNoitaSpellProjectile(
        SpriteBatch sb,
        Vector2 worldCenter,
        Vector2 velocity,
        ReadOnlySpan<Vector2> trailWorldPoints,
        CompiledShot shot,
        int ageTicks)
    {
        if (Main.dedServ)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 screenCenter = worldCenter - Main.screenPosition;
        float speed = velocity.Length();
        float rot = speed > 0.05f ? velocity.ToRotation() : 0f;

        // Подбираем палитру по заклинанию и приоритетным модификаторам
        SpellDefinition? def = SpellRegistry.Get(shot.SpellId);
        Color primary = def?.AccentColor ?? new Color(185, 110, 255);
        Color dark = new(16, 4, 24);
        Color core = new(255, 246, 255);

        if (shot.FriendlyFire) // Bloodlust
        {
            dark = new Color(14, 1, 4);
            primary = new Color(235, 18, 42);
            core = new Color(255, 195, 200);
        }
        else if (shot.IsHeavyVisual) // Heavy Shot
        {
            dark = new Color(22, 2, 8);
            primary = Color.Lerp(primary, new Color(245, 45, 72), 0.72f);
            core = new Color(255, 215, 200);
        }
        else if (shot.SpellId == SpellId.BouncingBurst)
        {
            // Bouncing Burst раскаляется от изумрудного до солнечно-белого с ростом скорости!
            float heat = Math.Clamp((speed - 10f) / 28f, 0f, 1f);
            dark = new Color(8, 28, 12);
            primary = Color.Lerp(new Color(85, 255, 130), new Color(255, 225, 85), heat);
            core = Color.White;
        }
        else if (shot.IsExplosive)
        {
            primary = Color.Lerp(primary, new Color(255, 120, 35), 0.55f);
            core = new Color(255, 245, 195);
        }
        else if (shot.IsHoming)
        {
            primary = Color.Lerp(primary, new Color(255, 95, 225), 0.45f);
        }

        // Особый рендер для Chainsaw — мини-пила с резким алым слэшем
        if (shot.SpellId == SpellId.Chainsaw)
        {
            Texture2D hex = CursedHexSeal;
            float sawDiam = shot.IsHeavyVisual ? 64f : 48f;
            float spin = time * 26f + ageTicks * 0.9f;

            sb.Draw(hex, screenCenter, null, Surface(dark, 0.92f), spin, hex.Size() * 0.5f, (sawDiam * 1.08f) / hex.Width, SpriteEffects.None, 0f);
            sb.Draw(hex, screenCenter, null, Emission(primary, 1.0f), spin, hex.Size() * 0.5f, sawDiam / hex.Width, SpriteEffects.None, 0f);
            DrawSharpCrossFlare(screenCenter, rot, 0.18f, sawDiam * 1.55f, 8f, dark, primary, Color.White, 0.92f, 0.45f);
            return;
        }

        // Особый рендер для летящего SmallTeleportBolt — мини-разлом пространства
        if (shot.SpellId == SpellId.SmallTeleportBolt)
        {
            DrawDimensionalTear(
                worldCenter, rot,
                lengthPx: 54f, widthPx: 22f,
                openProgress: 1f, seed: ageTicks * 0.2f,
                abyssColor: new Color(4, 18, 22),
                nebulaColor: new Color(40, 225, 180),
                rimColor: new Color(180, 255, 235),
                intensity: 1.15f
            );
            DrawSapphireRays(sb, screenCenter, 72f, time * 5f, new Color(10, 45, 40), primary, Color.White, 0.95f, 1.2f);
            return;
        }

      float overloadBoost = 1f + Math.Min(shot.VisualOverloadTier, 4) * 0.14f;
        float sizeMult = (shot.IsHeavyVisual ? 1.42f : 1.0f)
            * (shot.FriendlyFire || shot.IsBloodToPower ? 1.18f : 1.0f)
            * overloadBoost
            * (shot.IsLarpaCopy ? 0.68f : 1.0f);

        // 0. Полноценное шейдерное поле урона DamageField (ровно по реальному радиусу хитбокса!)
        if (shot.DamageFieldStacks > 0 && !shot.IsLarpaCopy)
        {
            float fieldRadius = 110f + Math.Min(shot.DamageFieldStacks, 8) * 14f;
            Color fieldDark = new(24, 4, 28);
            Color fieldPrimary = shot.IsBloodToPower ? new Color(245, 28, 68) : new Color(255, 78, 175);
            Color fieldCore = new(255, 225, 245);

            Texture2D swirlTex = SoftVortexSwirl;
            sb.Draw(swirlTex, screenCenter, null, Emission(fieldPrimary, 0.34f),
                time * 3.2f, swirlTex.Size() * 0.5f, (fieldRadius * 2.02f) / swirlTex.Width, SpriteEffects.None, 0f);

            DrawExactHazardRing(
                sb, worldCenter,
                radiusPx: fieldRadius,
                halfThicknessPx: 3.8f + Math.Min(shot.DamageFieldStacks, 6) * 0.45f,
                rotation: time * 2.4f,
                alpha: 0.78f,
                armed: true,
                darkColor: fieldDark,
                primaryColor: fieldPrimary,
                accentColor: fieldCore
            );
        }

        // 1. Сплошной шейдерный шлейф ScrollRibbon.fx (+ встречная яркая жила при перегрузке DivideBy / BloodToPower!)
        if (trailWorldPoints.Length >= 3 && TryReserveWandRibbon())
        {
            float ribbonWidth = (shot.IsAccelerating ? 22f : 16f) * sizeMult;
            DrawCurvedRibbonMesh(
                worldPoints: trailWorldPoints,
                maxWidthPx: ribbonWidth,
                darkColor: dark,
                primaryColor: primary,
                coreColor: core,
                scrollSpeed: shot.IsAccelerating ? 5.6f : 3.2f,
                turbulence: shot.IsSpiralArc || shot.HasChaosLarpa ? 1.35f : 0.80f,
                opacity: shot.IsLarpaCopy ? 0.72f : 0.96f,
                taperStart: false,
                taperEnd: true,
                startWidthScale: 1.0f,
                endWidthScale: 0.14f
            );

            if (shot.VisualOverloadTier >= 2 && !shot.IsLarpaCopy && TryReserveWandRibbon())
            {
                DrawCurvedRibbonMesh(
                    worldPoints: trailWorldPoints,
                    maxWidthPx: ribbonWidth * 0.52f,
                    darkColor: primary,
                    primaryColor: core,
                    coreColor: Color.White,
                    scrollSpeed: -8.2f,
                    turbulence: 1.15f,
                    opacity: 0.88f,
                    taperStart: false,
                    taperEnd: true,
                    startWidthScale: 0.9f,
                    endWidthScale: 0.08f
                );
            }
        }

        Texture2D bloom = SoftBloomCircle;
        Texture2D star = PointedStarRay;
        Texture2D shard = SoftSharpDiamond;
        Texture2D shock = SoftShockwaveRing;

        // 2. Тёмная подложка + яркий ореол головы снаряда
        float headDiam = 38f * sizeMult;
        sb.Draw(bloom, screenCenter, null, Surface(dark, 0.85f),
            0f, bloom.Size() * 0.5f, (headDiam * 1.45f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, screenCenter, null, Emission(primary, 0.92f),
            0f, bloom.Size() * 0.5f, (headDiam * 1.25f) / bloom.Width, SpriteEffects.None, 0f);

        // Вытянутое энергетическое копьё вдоль скорости
        float spearLen = Math.Clamp(34f + speed * 2.1f, 34f, 125f) * sizeMult;
        float spearThick = (shot.IsPiercing ? 11f : 15f) * sizeMult;
        sb.Draw(star, screenCenter, null, Surface(dark, 0.88f),
            rot, star.Size() * 0.5f, new Vector2((spearLen * 1.12f) / star.Width, (spearThick * 1.55f) / star.Height), SpriteEffects.None, 0f);
        sb.Draw(star, screenCenter, null, Emission(primary, 1.0f),
            rot, star.Size() * 0.5f, new Vector2(spearLen / star.Width, spearThick / star.Height), SpriteEffects.None, 0f);
        sb.Draw(star, screenCenter, null, Emission(core, 1.0f),
            rot, star.Size() * 0.5f, new Vector2((spearLen * 0.78f) / star.Width, (spearThick * 0.42f) / star.Height), SpriteEffects.None, 0f);

        // 3. Визуальные сигнатуры активных модификаторов (читаются прямо в полете!)
        if (shot.IsHeavyVisual || shot.FriendlyFire)
        {
            DrawSapphireRays(sb, screenCenter, headDiam * 2.2f, time * 4f, dark, primary, core, 0.88f, 1.25f);
        }

        if (shot.IsMatterEater)
        {
            // Кольцо пожирания материи
            sb.Draw(shock, screenCenter, null, Emission(new Color(145, 255, 95), 0.88f),
                time * 8f, shock.Size() * 0.5f, (headDiam * 1.35f) / shock.Width, SpriteEffects.None, 0f);
        }

        if (shot.CritChanceBonus > 0 || shot.TriggerPayload.Count > 0)
        {
            // Острый крестообразный блик крита / заряженного триггера
            Color flareCol = shot.TriggerPayload.Count > 0 ? new Color(255, 110, 235) : new Color(255, 70, 85);
            sb.Draw(shard, screenCenter, null, Emission(flareCol, 0.92f),
                rot + MathHelper.PiOver2, shard.Size() * 0.5f, new Vector2((headDiam * 1.45f) / shard.Width, (5.5f * sizeMult) / shard.Height), SpriteEffects.None, 0f);
            sb.Draw(shard, screenCenter, null, Emission(Color.White, 0.95f),
                rot + MathHelper.PiOver2, shard.Size() * 0.5f, new Vector2((headDiam * 1.05f) / shard.Width, (2.2f * sizeMult) / shard.Height), SpriteEffects.None, 0f);
        }

        if (shot.IsHoming && ageTicks % 2 == 0)
        {
            sb.Draw(shock, screenCenter, null, Emission(new Color(255, 120, 230), 0.55f),
                -time * 6f, shock.Size() * 0.5f, (headDiam * 1.05f) / shock.Width, SpriteEffects.None, 0f);
        }
        if (shot.VisualOverloadTier >= 3 && !shot.IsLarpaCopy)
        {
            DrawSphericalLightningCage(
                sb, screenCenter, headDiam * 0.72f, time * 1.9f, ageTicks * 0.17f,
                frontHalf: true, darkColor: dark, glowColor: primary, coreColor: core,
                arcCount: 3, opacity: 0.85f, thicknessPx: 2.2f
            );
        }

        Lighting.AddLight(worldCenter, primary.ToVector3() * (0.65f * sizeMult));
    }

    // =========================================================================
    // 6. ВСПОМОГАТЕЛЬНЫЕ ВСПЫШКИ ДЛЯ СИСТЕМЫ МИРОВЫХ ЭФФЕКТОВ
    // =========================================================================
    public static void DrawNoitaBlinkRift(
        SpriteBatch sb,
        Vector2 fromWorld,
        Vector2 toWorld,
        float progress)
    {
        if (Main.dedServ || progress >= 1f)
            return;

        float fade = MathF.Pow(1f - progress, 1.35f);
        Vector2 fromScreen = fromWorld - Main.screenPosition;
        Vector2 toScreen = toWorld - Main.screenPosition;
        Vector2 delta = toWorld - fromWorld;
        float dist = delta.Length();
        float angle = dist > 1f ? delta.ToRotation() : 0f;

        Color darkTeal = new(4, 24, 24);
        Color nollaMint = new(95, 255, 200);
        Color cyanAccent = new(65, 210, 255);

        // Полноразмерный пространственный разрез между точкой старта и приземлением (SeraphicRiftSlash.fxb)
        if (dist > 16f)
        {
            Vector2 midScreen = (fromScreen + toScreen) * 0.5f;
            DrawSeraphicRiftSlash(
                screenCenter: midScreen,
                rotation: angle,
                progress: progress,
                lengthPx: dist * 1.12f,
                thicknessPx: 44f * fade,
                darkColor: darkTeal,
                primaryColor: nollaMint,
                secondaryColor: cyanAccent,
                coreColor: Color.White,
                intensity: 1.25f * fade
            );

            DrawUltraHDLightningCluster(
                sb, fromScreen, toScreen,
                time: Main.GlobalTimeWrappedHourly * 1.8f,
                opacity: fade * 0.92f,
                darkColor: darkTeal,
                crimsonColor: nollaMint,
                coreColor: Color.White,
                sagPx: 0f
            );
        }

        // Два разрыва бездны (AbyssWindow.fx) в точке исчезновения и появления
        DrawDimensionalTear(fromWorld, angle + MathHelper.PiOver2, 110f, 38f, fade, 1.7f, darkTeal, cyanAccent, nollaMint, 1.2f * fade);
        DrawDimensionalTear(toWorld, angle + MathHelper.PiOver2, 130f, 44f, fade, 5.3f, darkTeal, cyanAccent, Color.White, 1.35f * fade);
    }

    public static void DrawNoitaExplosionBurst(
        SpriteBatch sb,
        Vector2 worldCenter,
        float radiusPx,
        float progress,
        Color primaryColor)
    {
        if (Main.dedServ || progress >= 1f)
            return;

        Vector2 screenCenter = worldCenter - Main.screenPosition;
        float ease = 1f - MathF.Pow(1f - progress, 2.5f);
        float fade = MathF.Pow(1f - progress, 1.35f);
        Color dark = new(24, 4, 6);
        Color core = new(255, 248, 225);

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;

        float diam = MathHelper.Lerp(radiusPx * 0.55f, radiusPx * 2.45f, ease);
        sb.Draw(bloom, screenCenter, null, Surface(dark, 0.72f * fade),
            0f, bloom.Size() * 0.5f, (diam * 1.12f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, screenCenter, null, Emission(primaryColor, 0.92f * fade),
            0f, bloom.Size() * 0.5f, (diam * 0.95f) / bloom.Width, SpriteEffects.None, 0f);

        DrawSapphireRays(sb, screenCenter, diam * 1.25f, progress * 2.2f, dark, primaryColor, core, 1.35f * fade, 1.65f);

        sb.Draw(shock, screenCenter, null, Emission(primaryColor, 0.95f * fade),
            progress * 3f, shock.Size() * 0.5f, diam / shock.Width, SpriteEffects.None, 0f);
        sb.Draw(shock, screenCenter, null, Emission(core, 0.85f * fade),
            -progress * 3f, shock.Size() * 0.5f, (diam * 0.88f) / shock.Width, SpriteEffects.None, 0f);

        DrawSharpCrossFlare(screenCenter, progress * 1.2f, progress, diam * 1.15f, 16f * fade, dark, primaryColor, Color.White, fade, 0.72f);
    }
}