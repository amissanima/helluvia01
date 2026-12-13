#nullable enable
using System;
using helluvia01.Content.Mechanics.Perks;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Graphics;

public sealed class ZenithMeridianVisualSystem : ModSystem, ICinematicScenePass
{
    public int Priority => 32;

    public bool IsActive
    {
        get
        {
            if (Main.dedServ || Main.gameMenu)
                return false;

            Player lp = Main.LocalPlayer;
            if (lp == null || !lp.active || lp.dead)
                return false;

            ZenithMeridianPlayer zp = lp.GetModPlayer<ZenithMeridianPlayer>();
            return zp.HasZenithMeridianPerk && zp.State != ZenithMeridianPlayer.MeridianState.Cooldown;
        }
    }

    public override void Load()
    {
        if (!Main.dedServ)
            ScreenPostProcessSystem.RegisterScenePass(this);
    }

    public override void Unload()
    {
        if (!Main.dedServ)
            ScreenPostProcessSystem.UnregisterScenePass(this);
    }

    public override void PostDrawTiles()
    {
        if (!IsActive || ScreenPostProcessSystem.IsPostProcessingActive)
            return;

        DrawMeridianScene(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix);
    }

    public void DrawColoredOverWorld(
        SpriteBatch sb,
        Matrix targetTransform,
        Matrix screenOffset,
        int canvasWidth,
        int canvasHeight)
    {
        if (!IsActive)
            return;

        DrawMeridianScene(sb, targetTransform);
    }

    private static void DrawMeridianScene(SpriteBatch sb, Matrix transform)
    {
        Player lp = Main.LocalPlayer;
        if (lp == null || !lp.active || lp.dead)
            return;

        ZenithMeridianPlayer zp = lp.GetModPlayer<ZenithMeridianPlayer>();
        if (!zp.HasZenithMeridianPerk || zp.State == ZenithMeridianPlayer.MeridianState.Cooldown)
            return;

        ZenithMeridianVisualProfile visual = ZenithMeridianPerk.DefaultVisualProfile;
        float time = Main.GlobalTimeWrappedHourly;
        bool hasHoriz = zp.HasHorizontalBeam;

        // Вертикальная ось: от поверхности тайлов (impactWorld) вверх в зенит
        Vector2 impactWorld = zp.ImpactWorldPos;
        float dynamicPillarHeight = Math.Max(visual.MinPillarHeightPx, (impactWorld.Y - Main.screenPosition.Y) + 320f);
        Vector2 zenithWorld = impactWorld + new Vector2(0f, -dynamicPillarHeight);

        Vector2 impactScreen = impactWorld - Main.screenPosition;
        Vector2 zenithScreen = zenithWorld - Main.screenPosition;
        Vector2 crossWorld = zp.CrossIntersectionWorldPos;
        Vector2 crossScreen = crossWorld - Main.screenPosition;

        // Горизонтальная ось (для 2-го уровня): от левого края экрана к правому на уровне курсора
        float horizMargin = 220f;
        Vector2 leftHorizonWorld = new(Main.screenPosition.X - horizMargin, zp.BeamFocusWorldY);
        Vector2 rightHorizonWorld = new(Main.screenPosition.X + Main.screenWidth + horizMargin, zp.BeamFocusWorldY);
        float dynamicHorizSpan = rightHorizonWorld.X - leftHorizonWorld.X;

        Vector2 leftHorizonScreen = leftHorizonWorld - Main.screenPosition;
        Vector2 rightHorizonScreen = rightHorizonWorld - Main.screenPosition;

        Color darkEmber = new(24, 3, 6);
        Color solarAmber = new(255, 118, 22);
        Color goldenCorona = new(255, 205, 68);
        Color blindingCore = new(255, 250, 232);

        // Фаза 1: Телеграф
        if (zp.State == ZenithMeridianPlayer.MeridianState.Telegraph)
        {
            float t = zp.TelegraphProgress;
            float alpha = MathHelper.SmoothStep(0f, 1f, Math.Clamp(t / 0.25f, 0f, 1f));

            sb.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                null,
                transform
            );

            Texture2D ribbon = EffectDrawing.SoftBeamRibbon;
            float lineWidth = MathHelper.Lerp(3.5f, 14f, t * t);

            // Вертикальная прицельная линия
            Vector2 vertMidScreen = (impactScreen + zenithScreen) * 0.5f;
            sb.Draw(
                ribbon,
                vertMidScreen,
                null,
                EffectDrawing.Emission(solarAmber, 0.56f * alpha),
                MathHelper.PiOver2,
                ribbon.Size() * 0.5f,
                new Vector2(dynamicPillarHeight / ribbon.Width, lineWidth / ribbon.Height),
                SpriteEffects.None,
                0f
            );

            // Горизонтальная прицельная линия (Ранг 2)
            if (hasHoriz)
            {
                Vector2 horizMidScreen = (leftHorizonScreen + rightHorizonScreen) * 0.5f;
                sb.Draw(
                    ribbon,
                    horizMidScreen,
                    null,
                    EffectDrawing.Emission(solarAmber, 0.52f * alpha),
                    0f,
                    ribbon.Size() * 0.5f,
                    new Vector2(dynamicHorizSpan / ribbon.Width, (lineWidth * 0.9f) / ribbon.Height),
                    SpriteEffects.None,
                    0f
                );

                EffectDrawing.DrawSapphireRays(
                    sb: sb,
                    screenPos: crossScreen,
                    diameterPx: MathHelper.Lerp(170f, 64f, t),
                    rotation: -time * 3.2f,
                    outerColor: darkEmber,
                    innerColor: goldenCorona,
                    coreColor: blindingCore,
                    intensity: (0.45f + 0.55f * t) * alpha,
                    rayDensity: 1.25f,
                    coreRadius: 0.14f,
                    transformMatrix: transform
                );
            }

            float focusDiam = MathHelper.Lerp(190f, 72f, t);
            EffectDrawing.DrawSapphireRays(
                sb: sb,
                screenPos: impactScreen,
                diameterPx: focusDiam,
                rotation: time * 2.8f,
                outerColor: darkEmber,
                innerColor: solarAmber,
                coreColor: goldenCorona,
                intensity: (0.48f + 0.55f * t) * alpha,
                rayDensity: 1.25f,
                coreRadius: 0.15f,
                transformMatrix: transform
            );

            sb.End();
            return;
        }

        // Фаза 2: Активный столб (и второй горизонтальный луч на 2-м уровне)
        float env = zp.ActiveEnvelope;
        if (env <= 0.01f)
            return;

        float widthPulse = 0.95f + 0.07f * MathF.Sin(time * 42f);
        float beamVelocityTilt = MathHelper.Clamp((zp.BeamWorldX - zp.LastBeamWorldX) * 0.0045f, -0.06f, 0.06f);
        float horizVelocityTilt = MathHelper.Clamp((zp.BeamFocusWorldY - zp.LastBeamFocusWorldY) * 0.0032f, -0.045f, 0.045f);
        float activeVertWidth = visual.PillarBaseWidthPx * widthPulse;
        float activeHorizThickness = visual.HorizontalBeamThicknessPx * widthPulse;

        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            transform
        );

        // 2а. Портальные разрывы (зенит + левый и правый горизонт на 2-м уровне)
        EffectDrawing.DrawDimensionalTear(
            worldCenter: zenithWorld + new Vector2(0f, 40f),
            rotation: 0f,
            lengthPx: activeVertWidth * 2.6f * env,
            widthPx: 64f * env,
            openProgress: env,
            seed: 4.1f,
            abyssColor: new Color(18, 2, 6),
            nebulaColor: new Color(210, 48, 18),
            rimColor: goldenCorona,
            intensity: 1.20f * env,
            transformMatrix: transform
        );

        if (hasHoriz)
        {
            EffectDrawing.DrawDimensionalTear(
                worldCenter: leftHorizonWorld + new Vector2(180f, 0f),
                rotation: MathHelper.PiOver2,
                lengthPx: activeHorizThickness * 2.4f * env,
                widthPx: 56f * env,
                openProgress: env,
                seed: 6.4f,
                abyssColor: new Color(18, 2, 6),
                nebulaColor: new Color(210, 48, 18),
                rimColor: goldenCorona,
                intensity: 1.15f * env,
                transformMatrix: transform
            );

            EffectDrawing.DrawDimensionalTear(
                worldCenter: rightHorizonWorld - new Vector2(180f, 0f),
                rotation: MathHelper.PiOver2,
                lengthPx: activeHorizThickness * 2.4f * env,
                widthPx: 56f * env,
                openProgress: env,
                seed: 8.9f,
                abyssColor: new Color(18, 2, 6),
                nebulaColor: new Color(210, 48, 18),
                rimColor: goldenCorona,
                intensity: 1.15f * env,
                transformMatrix: transform
            );
        }

        // 2б. Объёмные световые потоки VolumetricRays.fxb (вертикальный + горизонтальный на 2-м уровне)
        EffectDrawing.DrawGodRayPillar(
            worldBasePos: impactWorld + new Vector2(0f, 16f),
            heightPx: dynamicPillarHeight,
            baseWidthPx: activeVertWidth * env,
            directionAngle: -MathHelper.PiOver2 + beamVelocityTilt,
            spreadAngle: visual.PillarSpreadAngle,
            rayDensity: visual.PillarRayDensity,
            darkColor: darkEmber,
            primaryColor: solarAmber,
            coreColor: blindingCore,
            intensity: 1.45f * env,
            transformMatrix: transform
        );

        if (hasHoriz)
        {
            EffectDrawing.DrawGodRayPillar(
                worldBasePos: leftHorizonWorld,
                heightPx: dynamicHorizSpan,
                baseWidthPx: activeHorizThickness * env,
                directionAngle: horizVelocityTilt,
                spreadAngle: 0.035f,
                rayDensity: visual.PillarRayDensity,
                darkColor: darkEmber,
                primaryColor: solarAmber,
                coreColor: blindingCore,
                intensity: 1.32f * env,
                transformMatrix: transform
            );
        }

        // 2в. Раскалённые ядра обоих лучей
        Texture2D beamRibbon = EffectDrawing.SoftBeamRibbon;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;

        DrawBeamCoreLayers(
            sb: sb,
            ribbon: beamRibbon,
            centerScreen: (impactScreen + zenithScreen) * 0.5f,
            lengthPx: dynamicPillarHeight,
            widthPx: activeVertWidth,
            rotation: MathHelper.PiOver2 + beamVelocityTilt,
            env: env,
            darkEmber: darkEmber,
            solarAmber: solarAmber,
            blindingCore: blindingCore
        );

        if (hasHoriz)
        {
            DrawBeamCoreLayers(
                sb: sb,
                ribbon: beamRibbon,
                centerScreen: (leftHorizonScreen + rightHorizonScreen) * 0.5f,
                lengthPx: dynamicHorizSpan,
                widthPx: activeHorizThickness,
                rotation: horizVelocityTilt,
                env: env,
                darkEmber: darkEmber,
                solarAmber: solarAmber,
                blindingCore: blindingCore
            );
        }

        // 2г. Радиальные лучи и вспышки в точке удара о тайлы и в перекрестии
        sb.Draw(
            bloom,
            impactScreen,
            null,
            EffectDrawing.Emission(solarAmber, 0.62f * env),
            0f,
            bloom.Size() * 0.5f,
            (visual.ImpactRadialDiameterPx * 1.42f) / bloom.Width,
            SpriteEffects.None,
            0f
        );

        EffectDrawing.DrawSapphireRays(
            sb: sb,
            screenPos: impactScreen,
            diameterPx: visual.ImpactRadialDiameterPx * env * widthPulse,
            rotation: time * 1.45f,
            outerColor: darkEmber,
            innerColor: solarAmber,
            coreColor: blindingCore,
            intensity: 1.55f * env,
            rayDensity: 1.45f,
            coreRadius: 0.18f,
            transformMatrix: transform
        );

        EffectDrawing.DrawSapphireRays(
            sb: sb,
            screenPos: impactScreen,
            diameterPx: visual.ImpactRadialDiameterPx * 0.76f * env,
            rotation: -time * 2.35f + 0.7f,
            outerColor: solarAmber,
            innerColor: goldenCorona,
            coreColor: blindingCore,
            intensity: 1.35f * env,
            rayDensity: 1.95f,
            coreRadius: 0.14f,
            transformMatrix: transform
        );

        if (hasHoriz)
        {
            // Яркий крестовой узел в точке пересечения вертикального и горизонтального лучей
            sb.Draw(
                bloom,
                crossScreen,
                null,
                EffectDrawing.Emission(goldenCorona, 0.58f * env),
                0f,
                bloom.Size() * 0.5f,
                (visual.IntersectionRadialDiameterPx * 1.3f) / bloom.Width,
                SpriteEffects.None,
                0f
            );

            EffectDrawing.DrawSapphireRays(
                sb: sb,
                screenPos: crossScreen,
                diameterPx: visual.IntersectionRadialDiameterPx * env * widthPulse,
                rotation: time * 2.15f,
                outerColor: darkEmber,
                innerColor: goldenCorona,
                coreColor: blindingCore,
                intensity: 1.50f * env,
                rayDensity: 1.65f,
                coreRadius: 0.16f,
                transformMatrix: transform
            );

            EffectDrawing.DrawSapphireRays(
                sb: sb,
                screenPos: leftHorizonScreen + new Vector2(180f, 0f),
                diameterPx: visual.ZenithRadialDiameterPx * 0.88f * env,
                rotation: time * 1.4f,
                outerColor: darkEmber,
                innerColor: solarAmber,
                coreColor: blindingCore,
                intensity: 1.15f * env,
                rayDensity: 1.25f,
                coreRadius: 0.14f,
                transformMatrix: transform
            );

            EffectDrawing.DrawSapphireRays(
                sb: sb,
                screenPos: rightHorizonScreen - new Vector2(180f, 0f),
                diameterPx: visual.ZenithRadialDiameterPx * 0.88f * env,
                rotation: -time * 1.4f,
                outerColor: darkEmber,
                innerColor: solarAmber,
                coreColor: blindingCore,
                intensity: 1.15f * env,
                rayDensity: 1.25f,
                coreRadius: 0.14f,
                transformMatrix: transform
            );
        }

        // RadialRays в верхней точке разрыва зенита
        EffectDrawing.DrawSapphireRays(
            sb: sb,
            screenPos: zenithScreen + new Vector2(0f, 40f),
            diameterPx: visual.ZenithRadialDiameterPx * env,
            rotation: -time * 1.2f,
            outerColor: darkEmber,
            innerColor: goldenCorona,
            coreColor: blindingCore,
            intensity: 1.25f * env,
            rayDensity: 1.30f,
            coreRadius: 0.16f,
            transformMatrix: transform
        );

        // Перспективная печать выжигания прямо на поверхности тайлов
        EffectDrawing.DrawOccultPentagramSeal(
            sb: sb,
            screenCenter: impactScreen,
            radiusPx: visual.GroundSealRadiusPx * env,
            aimRotation: MathHelper.PiOver2,
            spinRotation: time * 2.1f,
            opacity: 0.88f * env,
            darkColor: darkEmber,
            crimsonColor: solarAmber,
            coreColor: blindingCore,
            flashProgress: Math.Clamp(1f - zp.ActiveProgress * 4.5f, 0f, 1f)
        );

        // Электрические разряды солнечной плазмы вдоль вертикального и горизонтального лучей
        float boltTick = MathF.Floor(time * 24f);
        EffectDrawing.DrawUltraHDLightning(
            sb: sb,
            startScreenPos: zenithScreen + new Vector2(0f, 40f),
            endScreenPos: impactScreen,
            seed: boltTick * 4.37f,
            thicknessPx: 3.6f * env,
            maxDisplacementPx: ZenithMeridianPerk.DefaultProfile.BeamHalfWidthPx * 0.82f,
            opacity: 0.85f * env,
            darkShadowColor: darkEmber,
            primaryGlowColor: solarAmber,
            coreColor: blindingCore,
            spawnBranches: true
        );

        if (hasHoriz)
        {
            EffectDrawing.DrawUltraHDLightning(
                sb: sb,
                startScreenPos: leftHorizonScreen + new Vector2(180f, 0f),
                endScreenPos: rightHorizonScreen - new Vector2(180f, 0f),
                seed: boltTick * 7.19f + 13.5f,
                thicknessPx: 3.2f * env,
                maxDisplacementPx: ZenithMeridianPerk.DefaultProfile.HorizontalBeamHalfHeightPx * 0.80f,
                opacity: 0.82f * env,
                darkShadowColor: darkEmber,
                primaryGlowColor: solarAmber,
                coreColor: blindingCore,
                spawnBranches: true
            );
        }

        sb.End();
    }

    private static void DrawBeamCoreLayers(
        SpriteBatch sb,
        Texture2D ribbon,
        Vector2 centerScreen,
        float lengthPx,
        float widthPx,
        float rotation,
        float env,
        Color darkEmber,
        Color solarAmber,
        Color blindingCore)
    {
        Vector2 origin = ribbon.Size() * 0.5f;

        sb.Draw(
            ribbon,
            centerScreen,
            null,
            EffectDrawing.Emission(darkEmber, 0.42f * env),
            rotation,
            origin,
            new Vector2(lengthPx / ribbon.Width, (widthPx * 1.18f) / ribbon.Height),
            SpriteEffects.None,
            0f
        );

        sb.Draw(
            ribbon,
            centerScreen,
            null,
            EffectDrawing.Emission(solarAmber, 0.82f * env),
            rotation,
            origin,
            new Vector2(lengthPx / ribbon.Width, (widthPx * 0.88f) / ribbon.Height),
            SpriteEffects.None,
            0f
        );

        sb.Draw(
            ribbon,
            centerScreen,
            null,
            EffectDrawing.Emission(blindingCore, 0.96f * env),
            rotation,
            origin,
            new Vector2(lengthPx / ribbon.Width, (widthPx * 0.42f) / ribbon.Height),
            SpriteEffects.None,
            0f
        );
    }
}