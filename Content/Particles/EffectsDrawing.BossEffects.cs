#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{

private static readonly System.Collections.Generic.Dictionary<char, float[]> RunicAlphabet = new()
    {
        ['A'] = [-0.35f, 0.5f, 0f, -0.5f, 0f, -0.5f, 0.35f, 0.5f, -0.25f, 0.1f, 0.3f, -0.05f],
        ['B'] = [-0.25f, -0.5f, -0.25f, 0.5f, -0.25f, -0.5f, 0.25f, -0.2f, 0.25f, -0.2f, -0.25f, 0f, -0.25f, 0f, 0.3f, 0.3f],
        ['C'] = [0.3f, -0.45f, -0.25f, -0.15f, -0.25f, -0.15f, -0.25f, 0.2f, -0.25f, 0.2f, 0.3f, 0.48f],
        ['D'] = [-0.25f, -0.5f, -0.25f, 0.5f, -0.25f, -0.5f, 0.32f, 0f, 0.32f, 0f, -0.25f, 0.5f],
        ['E'] = [-0.22f, -0.5f, -0.22f, 0.5f, -0.22f, -0.45f, 0.3f, -0.25f, -0.22f, -0.05f, 0.24f, 0.12f, -0.22f, 0.35f, 0.28f, 0.5f],
        ['F'] = [-0.22f, -0.5f, -0.22f, 0.5f, -0.22f, -0.48f, 0.32f, -0.22f, -0.22f, -0.08f, 0.24f, 0.14f],
        ['G'] = [-0.32f, -0.48f, 0.32f, 0.48f, 0.32f, -0.48f, -0.32f, 0.48f],
        ['H'] = [-0.28f, -0.5f, -0.28f, 0.5f, 0.28f, -0.5f, 0.28f, 0.5f, -0.28f, -0.15f, 0.28f, 0.18f],
        ['I'] = [0f, -0.5f, 0f, 0.5f],
        ['J'] = [0.15f, -0.5f, 0.15f, 0.35f, 0.15f, 0.35f, -0.25f, 0.5f, -0.05f, -0.1f, 0.32f, 0.08f],
        ['K'] = [-0.22f, -0.5f, -0.22f, 0.5f, -0.22f, 0f, 0.3f, -0.46f, -0.22f, 0f, 0.3f, 0.46f],
        ['L'] = [-0.2f, -0.5f, -0.2f, 0.5f, -0.2f, -0.5f, 0.3f, -0.18f],
        ['M'] = [-0.32f, -0.5f, -0.32f, 0.5f, 0.32f, -0.5f, 0.32f, 0.5f, -0.32f, -0.48f, 0.32f, 0.05f, 0.32f, -0.48f, -0.32f, 0.05f],
        ['N'] = [0f, -0.5f, 0f, 0.5f, -0.3f, -0.2f, 0.3f, 0.22f],
        ['O'] = [0f, -0.5f, 0.32f, 0f, 0.32f, 0f, 0f, 0.5f, 0f, 0.5f, -0.32f, 0f, -0.32f, 0f, 0f, -0.5f],
        ['P'] = [-0.25f, -0.5f, -0.25f, 0.5f, -0.25f, -0.5f, 0.28f, -0.3f, 0.28f, -0.3f, 0.28f, -0.05f, 0.28f, -0.05f, -0.25f, 0.08f],
        ['Q'] = [0.22f, -0.5f, 0.22f, 0.5f, 0.22f, -0.45f, -0.3f, -0.12f, -0.3f, -0.12f, 0.22f, 0.18f],
        ['R'] = [-0.25f, -0.5f, -0.25f, 0.5f, -0.25f, -0.5f, 0.26f, -0.2f, 0.26f, -0.2f, -0.25f, 0.04f, -0.1f, 0.02f, 0.32f, 0.5f],
        ['S'] = [0.26f, -0.5f, -0.24f, -0.04f, -0.24f, -0.04f, 0.24f, 0.08f, 0.24f, 0.08f, -0.26f, 0.5f],
        ['T'] = [0f, -0.5f, 0f, 0.5f, 0f, -0.5f, -0.34f, -0.16f, 0f, -0.5f, 0.34f, -0.16f],
        ['U'] = [-0.26f, -0.48f, -0.26f, 0.5f, -0.26f, -0.48f, 0.26f, -0.1f, 0.26f, -0.1f, 0.26f, 0.5f],
        ['V'] = [-0.32f, -0.48f, 0f, 0.5f, 0f, 0.5f, 0.32f, -0.48f],
        ['W'] = [-0.24f, -0.5f, -0.24f, 0.5f, -0.24f, -0.48f, 0.3f, -0.14f, 0.3f, -0.14f, -0.24f, 0.16f],
        ['X'] = [0f, -0.5f, 0f, 0.5f, 0f, -0.05f, -0.32f, -0.48f, 0f, -0.05f, 0.32f, -0.48f],
        ['Y'] = [0f, 0.05f, 0f, 0.5f, 0f, 0.05f, -0.32f, -0.48f, 0f, 0.05f, 0.32f, -0.48f, -0.22f, 0.28f, 0.22f, 0.14f],
        ['Z'] = [-0.3f, -0.46f, 0.3f, -0.46f, 0.3f, -0.46f, -0.3f, 0.46f, -0.3f, 0.46f, 0.3f, 0.46f]
    };

    public static Effect? ExactHazardRingShader => GetShader("helluvia01/Content/Effects/ExactHazardRing");
    public static Effect? SolarPlanetFireballShader => GetShader("helluvia01/Content/Effects/SolarPlanetFireball");

    /// <summary>
    /// Рисует алхимическое кольцо с точным радиусом и постоянной толщиной полосы в мировых пикселях (1:1 к хитбоксу).
    /// </summary>
    public static void DrawExactHazardRing(
        SpriteBatch sb,
        Vector2 worldCenter,
        float radiusPx,
        float halfThicknessPx,
        float rotation,
        float alpha,
        bool armed,
        Color darkColor,
        Color primaryColor,
        Color accentColor,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || alpha <= 0.01f || radiusPx <= 2f || halfThicknessPx <= 0.5f)
            return;

        Vector2 screenCenter = worldCenter - Main.screenPosition;
        Effect? shader = ExactHazardRingShader;
        if (shader != null)
        {
            float margin = Math.Max(12f, halfThicknessPx * 1.15f);
            float quadSizePx = (radiusPx + halfThicknessPx + margin) * 2f;
            Matrix activeMatrix = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

            shader.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            shader.Parameters["uRotation"]?.SetValue(rotation);
            shader.Parameters["uQuadSizePx"]?.SetValue(quadSizePx);
            shader.Parameters["uRadiusPx"]?.SetValue(radiusPx);
            shader.Parameters["uHalfThicknessPx"]?.SetValue(halfThicknessPx);
            shader.Parameters["uAlpha"]?.SetValue(Math.Clamp(alpha, 0f, 1f));
            shader.Parameters["uArmed"]?.SetValue(armed ? 1f : 0f);
            shader.Parameters["uDarkColor"]?.SetValue(darkColor.ToVector3());
            shader.Parameters["uPrimaryColor"]?.SetValue(primaryColor.ToVector3());
            shader.Parameters["uAccentColor"]?.SetValue(accentColor.ToVector3());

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

            Texture2D pixel = Terraria.GameContent.TextureAssets.MagicPixel.Value;
            sb.Draw(pixel, screenCenter, null, Color.White, 0f, pixel.Size() * 0.5f,
                 new Vector2(quadSizePx / pixel.Width, quadSizePx / pixel.Height), SpriteEffects.None, 0f);

            sb.End();
            sb.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                Main.DefaultSamplerState,
                DepthStencilState.None,
                Main.Rasterizer,
                null,
                activeMatrix
            );
            return;
        }

        // Фолбэк до компиляции .xnb: точное процедурное кольцо той же толщины
        DrawProceduralRing(sb, SoftSharpDiamond, screenCenter, radiusPx, halfThicknessPx * 2f, Emission(primaryColor, alpha * 0.85f), 72);
    }

    /// <summary>
    /// Рисует сферический огненный шар с 3D-переливом плазмы (SolarPlanetFireball.fx).
    /// </summary>
    public static void DrawSolarPlanetSphere(
        SpriteBatch sb,
        Vector2 worldCenter,
        float diameterPx,
        float charge,
        float seed,
        Color crustColor,
        Color magmaColor,
        Color coreColor,
        float opacity = 1f,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || diameterPx <= 2f)
            return;

        Vector2 screenCenter = worldCenter - Main.screenPosition;
        Effect? shader = SolarPlanetFireballShader;
        if (shader != null)
        {
            Matrix activeMatrix = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

            shader.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            shader.Parameters["uCharge"]?.SetValue(Math.Clamp(charge, 0f, 1f));
            shader.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            shader.Parameters["uSeed"]?.SetValue(seed);
            shader.Parameters["uCrustColor"]?.SetValue(crustColor.ToVector3());
            shader.Parameters["uMagmaColor"]?.SetValue(magmaColor.ToVector3());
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

            Texture2D pixel = Terraria.GameContent.TextureAssets.MagicPixel.Value;
            sb.Draw(pixel, screenCenter, null, Color.White, 0f, pixel.Size() * 0.5f,
                new Vector2(diameterPx / pixel.Width, diameterPx / pixel.Height), SpriteEffects.None, 0f);

            sb.End();
            sb.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                Main.DefaultSamplerState,
                DepthStencilState.None,
                Main.Rasterizer,
                null,
                activeMatrix
            );
            return;
        }

        // Фолбэк до компиляции .xnb
        Texture2D bloom = SoftBloomCircle;
        Texture2D swirl = SoftVortexSwirl;
        float t = Main.GlobalTimeWrappedHourly;
        sb.Draw(bloom, screenCenter, null, Emission(magmaColor, 0.9f * opacity), 0f, bloom.Size() * 0.5f, diameterPx / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(swirl, screenCenter, null, Emission(coreColor, 0.85f * opacity), t * 3f + seed, swirl.Size() * 0.5f, (diameterPx * 0.72f) / swirl.Width, SpriteEffects.None, 0f);
    }
    /// <summary>
    /// Рисует эволюционирующую многослойную алхимическую печать за спиной босса.
    /// Количество слоёв зависит от числа собранных игроком Axiom Orbs.
    /// </summary>
    public static void DrawBossBackdropSanctum(
        SpriteBatch sb,
        Vector2 worldCenter,
        float rotation,
        int orbCount,
        float intensity,
        bool isDesperate = false)
    {
        if (Main.dedServ || intensity <= 0.01f)
            return;

        Vector2 screenPos = worldCenter - Main.screenPosition;
        Color obsidian = new(10, 2, 6);
        Color crimson = new(195, 18, 48);
        Color hexViolet = new(155, 45, 225);
        Color gold = new(255, 205, 70);
        Color core = new(255, 252, 250);

        // В Desperate-фазе добавляем за спиной аккреционный вихрь и 9-конечную звезду
        if (isDesperate)
        {
            DrawAccretionVortex(
                worldCenter: worldCenter,
                diameterPx: 460f,
                intensity: 1.05f * intensity,
                suctionSpeed: 2.1f,
                darkColor: obsidian,
                primaryColor: crimson,
                coreColor: core
            );

            DrawProceduralNinePointStar(
                sb: sb,
                screenCenter: screenPos,
                spinAngle: -rotation * 1.4f,
                brokenRayMask: 0,
                scale: 2.15f,
                isLastStand: orbCount >= 11
            );
        }

        // Базовое багровое кольцо (0+ Orbs)
        Texture2D demonicRing = DemonicRuneRing;
        Vector2 demonicOrigin = demonicRing.Size() * 0.5f;
        sb.Draw(demonicRing, screenPos, null, Surface(obsidian, 0.72f * intensity), rotation * 0.6f, demonicOrigin, 1.35f, SpriteEffects.None, 0f);
        sb.Draw(demonicRing, screenPos, null, Emission(crimson, 0.85f * intensity), rotation * 0.6f, demonicOrigin, 1.35f, SpriteEffects.None, 0f);

        // Кольцо проклятий (4+ Orbs)
        if (orbCount >= 4)
        {
            Texture2D hexSeal = CursedHexSeal;
            Vector2 hexOrigin = hexSeal.Size() * 0.5f;
            sb.Draw(hexSeal, screenPos, null, Emission(hexViolet, 0.75f * intensity), -rotation * 0.85f, hexOrigin, 1.65f, SpriteEffects.None, 0f);
        }

        // Серафический нимб и радиальные лучи (8+ Orbs)
        if (orbCount >= 8)
        {
            Texture2D seraphicRing = SeraphicRuneRing;
            Vector2 seraphicOrigin = seraphicRing.Size() * 0.5f;
            sb.Draw(seraphicRing, screenPos, null, Emission(gold, 0.90f * intensity), rotation * 1.15f, seraphicOrigin, 1.95f, SpriteEffects.None, 0f);
            sb.Draw(seraphicRing, screenPos, null, Emission(core, 0.45f * intensity), rotation * 1.15f, seraphicOrigin, 1.92f, SpriteEffects.None, 0f);

            DrawSapphireRays(
                sb: sb,
                screenPos: screenPos,
                diameterPx: 420f,
                rotation: -rotation * 0.4f,
                outerColor: crimson,
                innerColor: gold,
                coreColor: core,
                intensity: 0.48f * intensity,
                rayDensity: 1.1f
            );
        }
    }
    /// <summary>
    /// Рисует смертельную границу бездны строго снаружи от outerRadiusPx, не перекрывая безопасный коридор внутри.
    /// </summary>
    public static void DrawOuterVoidBoundary(
        SpriteBatch sb,
        Vector2 worldCenter,
        float outerRadiusPx,
        float ringHalfThicknessPx,
        float rotation,
        float alpha,
        bool armed,
        Vector2? localPlayerWorld = null,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || alpha <= 0.01f)
            return;

        Vector2 screenCenter = worldCenter - Main.screenPosition;
        Matrix activeMatrix = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        float time = Main.GlobalTimeWrappedHourly;

        Color pitchBlack = new(4, 0, 6);
        Color deepCrimson = new(135, 10, 28);
        Color vividCrimson = new(245, 22, 56);
        Color hotCore = new(255, 232, 236);

        float edgeRadius = outerRadiusPx + ringHalfThicknessPx;

        // 1. Внешние разломы AbyssWindow.fx (рисуем ДО LinearClamp-слоя, т.к. шейдер сбрасывает SamplerState)
        if (armed)
        {
            const int tearCount = 8;
            float tearRadius = edgeRadius + 46f;
            for (int i = 0; i < tearCount; i++)
            {
                float ang = rotation * 0.45f + i * (MathHelper.TwoPi / tearCount);
                Vector2 tearWorld = worldCenter + ang.ToRotationVector2() * tearRadius;
                float tearPulse = 0.72f + 0.28f * MathF.Sin(time * 4.2f + i * 1.7f);

                DrawDimensionalTear(
                    worldCenter: tearWorld,
                    rotation: ang + MathHelper.PiOver2,
                    lengthPx: 210f * tearPulse,
                    widthPx: 62f * tearPulse,
                    openProgress: alpha * tearPulse,
                    seed: i * 3.17f + 1.5f,
                    abyssColor: pitchBlack,
                    nebulaColor: deepCrimson,
                    rimColor: vividCrimson,
                    intensity: 1.15f * alpha,
                    transformMatrix: activeMatrix
                );
            }
        }

        // Принудительно включаем LinearClamp, чтобы лучи и молнии не пикселили при сильном растяжении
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

        // 2. Плавная тёмная кайма и зубчатые лучи смерти строго наружу (innerHoleRatio == 0.44f)
        Texture2D ringRays = SapphireRingRayBurst;
        float baseScale = (edgeRadius * 2f) / (ringRays.Width * 0.44f);
        float pulse = 1f + 0.035f * MathF.Sin(time * 6.5f);

        sb.Draw(ringRays, screenCenter, null, Surface(pitchBlack, alpha * (armed ? 0.68f : 0.30f)),
            rotation * 0.35f, ringRays.Size() * 0.5f, baseScale * 1.14f * pulse, SpriteEffects.None, 0f);
        sb.Draw(ringRays, screenCenter, null, Emission(deepCrimson, alpha * (armed ? 0.62f : 0.32f)),
            rotation * 0.22f, ringRays.Size() * 0.5f, baseScale * 1.08f * pulse, SpriteEffects.None, 0f);
        sb.Draw(ringRays, screenCenter, null, Emission(armed ? vividCrimson : deepCrimson, alpha * (armed ? 0.85f : 0.40f)),
            -rotation * 0.55f, ringRays.Size() * 0.5f, baseScale * pulse, SpriteEffects.None, 0f);

        if (armed)
        {
            // 3. Яркий двойной электрический контур по внешней кромке кольца
            const int arcNodes = 16;
            float lightningTick = MathF.Floor(time * 20f);
            for (int i = 0; i < arcNodes; i++)
            {
                float a0 = -rotation * 0.6f + i * (MathHelper.TwoPi / arcNodes);
                float a1 = -rotation * 0.6f + (i + 1) * (MathHelper.TwoPi / arcNodes);
                Vector2 p0 = screenCenter + a0.ToRotationVector2() * (edgeRadius + 8f);
                Vector2 p1 = screenCenter + a1.ToRotationVector2() * (edgeRadius + 8f);

                // Основной жирный разряд
                DrawUltraHDLightning(
                    sb: sb,
                    startScreenPos: p0,
                    endScreenPos: p1,
                    seed: lightningTick * 2.3f + i * 11.7f,
                    thicknessPx: 7.2f,
                    maxDisplacementPx: 22f,
                    opacity: alpha,
                    darkShadowColor: pitchBlack,
                    primaryGlowColor: vividCrimson,
                    coreColor: hotCore,
                    spawnBranches: i % 2 == 0
                );

                // Второй быстрый контрастный разряд
                DrawUltraHDLightning(
                    sb: sb,
                    startScreenPos: p0,
                    endScreenPos: p1,
                    seed: lightningTick * 4.7f + i * 19.1f,
                    thicknessPx: 4.0f,
                    maxDisplacementPx: 30f,
                    opacity: alpha * 0.78f,
                    darkShadowColor: pitchBlack,
                    primaryGlowColor: new Color(255, 110, 85),
                    coreColor: Color.White,
                    spawnBranches: false
                );
            }

            // 4. Предупреждение при приближении к краю: цепи/нити + толстая молния
            if (localPlayerWorld is Vector2 playerWorld)
            {
                Vector2 delta = playerWorld - worldCenter;
                float dist = delta.Length();
                float warnStart = outerRadiusPx - 175f;

                if (dist > warnStart && dist < edgeRadius + 260f)
                {
                    float threat = Math.Clamp((dist - warnStart) / 140f, 0.15f, 1f) * alpha;
                    float playerAngle = delta.ToRotation();
                    Vector2 playerScreen = playerWorld - Main.screenPosition;
                    var linkAsset = Texture(ChainLinkSpritePath);

                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector2 anchorScreen = screenCenter + (playerAngle + side * 0.14f).ToRotationVector2() * edgeRadius;
                        if (linkAsset.IsLoaded)
                        {
                            DrawChainTether(sb, linkAsset.Value, anchorScreen, playerScreen, time,
                                sagPx: 14f * (1f - threat), scale: 0.75f, crimsonGlowColor: vividCrimson, opacity: threat * 0.95f);
                        }
                        else
                        {
                            DrawVoidSlackTether(sb, anchorScreen, playerScreen, time, threat * 0.9f, pitchBlack, vividCrimson, sagPx: 12f);
                        }
                    }

                    Vector2 nearestEdge = screenCenter + playerAngle.ToRotationVector2() * edgeRadius;
                    DrawUltraHDLightning(sb, nearestEdge, playerScreen, lightningTick * 3.9f, 6.5f, 20f, threat, pitchBlack, vividCrimson, hotCore, spawnBranches: true);
                    DrawUltraHDLightningCluster(sb, nearestEdge, playerScreen, time, threat, pitchBlack, vividCrimson, hotCore, sagPx: 0f);
                }
            }
        }
    }
    /// <summary>
    /// Рисует мягкие радиальные лучи строго наружу от кромки кольца (не засвечивая пространство внутри).
    /// </summary>
    public static void DrawRingOutwardRays(
        SpriteBatch sb,
        Vector2 worldCenter,
        float radiusPx,
        float halfThicknessPx,
        float rotation,
        float intensity,
        Color outerColor,
        Color innerColor,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || intensity <= 0.01f || radiusPx <= 4f)
            return;

        Vector2 screenCenter = worldCenter - Main.screenPosition;
        Matrix activeMatrix = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Texture2D ringRays = SapphireRingRayBurst;

        // Внутренняя прозрачная граница текстуры лежит на 0.44 от её радиуса — совмещаем её с внешним краем полосы
        float edgeRadius = radiusPx + halfThicknessPx * 0.85f;
        float baseScale = (edgeRadius * 2f) / (ringRays.Width * 0.44f);
        float time = Main.GlobalTimeWrappedHourly;
        float breathe = 1f + 0.025f * MathF.Sin(time * 4.2f + radiusPx * 0.01f);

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

        sb.Draw(
            ringRays,
            screenCenter,
            null,
            Emission(outerColor, intensity * 0.58f),
            rotation * 0.35f,
            ringRays.Size() * 0.5f,
            baseScale * 1.06f * breathe,
            SpriteEffects.None,
            0f
        );
        sb.Draw(
            ringRays,
            screenCenter,
            null,
            Emission(innerColor, intensity * 0.42f),
            -rotation * 0.48f,
            ringRays.Size() * 0.5f,
            baseScale * breathe,
            SpriteEffects.None,
            0f
        );
    }
    /// <summary>
    /// Рисует осмысленное руническое слово по окружности вокруг screenCenter процедурными штрихами.
    /// </summary>
    public static void DrawRunicArc(
        SpriteBatch sb,
        Vector2 screenCenter,
        string word,
        float radiusPx,
        float centerAngle,
        float glyphSizePx,
        float thicknessPx,
        Color darkColor,
        Color glowColor,
        Color coreColor,
        float opacity,
        bool fullCircle = true,
        float arcSpacingMultiplier = 1.05f)
    {
        if (Main.dedServ || opacity <= 0.01f || string.IsNullOrEmpty(word) || radiusPx <= 4f)
            return;

        Texture2D strokeTex = SoftSharpDiamond;
        Vector2 origin = strokeTex.Size() * 0.5f;

        int len = word.Length;
        float stepAngle = fullCircle
            ? MathHelper.TwoPi / Math.Max(1, len)
            : (glyphSizePx * arcSpacingMultiplier) / radiusPx;
        float startAngle = fullCircle
            ? centerAngle
            : centerAngle - stepAngle * (len - 1) * 0.5f;

        for (int i = 0; i < len; i++)
        {
            char ch = char.ToUpperInvariant(word[i]);
            if (ch == ' ' || !RunicAlphabet.TryGetValue(ch, out float[]? segs))
                continue;

            float angle = startAngle + i * stepAngle;
            Vector2 glyphPos = screenCenter + angle.ToRotationVector2() * radiusPx;
            float glyphRot = angle + MathHelper.PiOver2;
            float cos = MathF.Cos(glyphRot);
            float sin = MathF.Sin(glyphRot);

            for (int s = 0; s < segs.Length; s += 4)
            {
                Vector2 a = new(segs[s] * glyphSizePx, segs[s + 1] * glyphSizePx);
                Vector2 b = new(segs[s + 2] * glyphSizePx, segs[s + 3] * glyphSizePx);

                Vector2 ra = new(a.X * cos - a.Y * sin, a.X * sin + a.Y * cos);
                Vector2 rb = new(b.X * cos - b.Y * sin, b.X * sin + b.Y * cos);

                Vector2 mid = glyphPos + (ra + rb) * 0.5f;
                Vector2 diff = rb - ra;
                float segLen = diff.Length();
                if (segLen < 0.5f)
                    continue;

                float segRot = diff.ToRotation();
                float drawLen = segLen * 1.18f; // Небольшой нахлёст, чтобы углы рун были острыми

                sb.Draw(strokeTex, mid, null, Surface(darkColor, 0.90f * opacity), segRot, origin,
                    new Vector2((drawLen + thicknessPx) / strokeTex.Width, (thicknessPx * 2.35f) / strokeTex.Height), SpriteEffects.None, 0f);
                sb.Draw(strokeTex, mid, null, Emission(glowColor, 1.0f * opacity), segRot, origin,
                    new Vector2(drawLen / strokeTex.Width, (thicknessPx * 1.55f) / strokeTex.Height), SpriteEffects.None, 0f);
                sb.Draw(strokeTex, mid, null, Emission(coreColor, 0.92f * opacity), segRot, origin,
                    new Vector2((drawLen * 0.86f) / strokeTex.Width, (thicknessPx * 0.52f) / strokeTex.Height), SpriteEffects.None, 0f);
            }
        }
    }
}