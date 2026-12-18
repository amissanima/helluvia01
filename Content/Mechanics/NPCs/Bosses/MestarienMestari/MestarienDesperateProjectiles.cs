#nullable enable
using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.MestarienMestari;

// ============================================================================
// 1. АТАКА 1: Шейдерный глаз-лазер Конклава (23 луча вокруг босса, узкий карман)
//    Использует DrawOccultWatcherEye + DrawAlchemicalBeam + DrawCrimsonLightning
//    + DrawUltraHDLightningCluster + DrawSharpCrossFlare + DrawRunicArc
// ============================================================================
public sealed class DesperateOrbitEyeLaserProjectile : ModProjectile, IDeferredColoredVisual
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";
    public int ColoredDrawOrder => 14;

    private const int TelegraphTicks = 18;
    private const int ActiveTicks = 10;
    private const int FadeTicks = 8;
    private const int TotalTicks = TelegraphTicks + ActiveTicks + FadeTicks;
    private const float BeamLength = 1900f;
    private const float BeamVisualWidth = 26f;
    private const float BeamHitboxWidth = 14f;

    private int Timer => TotalTicks - Projectile.timeLeft;
    private float AimAngle => Projectile.ai[1];
    private bool IsSoundAnchor => Projectile.ai[2] < 0.5f;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2400;
    }

    public override void SetDefaults()
    {
        Projectile.width = 28;
        Projectile.height = 28;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = TotalTicks;
        Projectile.alpha = 255;
    }

    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        int bossIdx = (int)Projectile.ai[0];
        if (bossIdx >= 0 && bossIdx < Main.maxNPCs && Main.npc[bossIdx].active)
            Projectile.Center = Main.npc[bossIdx].Center + AimAngle.ToRotationVector2() * 215f;

        int t = Timer;

        if (t == TelegraphTicks)
        {
            Vector2 dir = AimAngle.ToRotationVector2();
            Vector2 backDir = -dir;

            // Обратные партиклы отдачи и иглы от каждого глаза
            EffectDrawing.SpawnParallaxNeedleWave(
                epicenterWorld: Projectile.Center,
                count: 5,
                minSpeed: 10f,
                maxSpeed: 26f,
                glowColor: new Color(245, 22, 58),
                coreColor: new Color(255, 232, 210),
                drag: 0.89f,
                minLife: 12,
                maxLife: 22,
                lengthScale: 0.95f,
                coneAngle: AimAngle,
                coneSpread: 0.42f
            );

            if (!Main.dedServ)
            {
                for (int k = 0; k < 5; k++)
                {
                    Vector2 vel = backDir.RotatedByRandom(0.70f) * Main.rand.NextFloat(7f, 18f);
                    Dust d = Dust.NewDustPerfect(
                        Projectile.Center + backDir * 8f,
                        k % 2 == 0 ? DustID.CrimsonTorch : DustID.GoldFlame,
                        vel,
                        Alpha: 25,
                        Scale: Main.rand.NextFloat(1.3f, 2.1f)
                    );
                    d.noGravity = true;
                }
            }

            if (IsSoundAnchor)
            {
                MestarienMestari.PulseCamera(Projectile.Center, dir, 10.5f, 13f, 10);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.08f, Volume = 0.92f }, Main.LocalPlayer.Center);
                    ScreenPostProcessSystem.TriggerFisheye(Main.LocalPlayer.Center, strength: -0.56f, radius: 1.18f, decay: 0.14f);
                    ScreenPostProcessSystem.TriggerNuclearBw(Main.LocalPlayer.Center, strength: 0.68f, contrast: 5.0f, flashBoost: 0.24f, decay: 0.30f);
                    ScreenPostProcessSystem.TriggerPixelSort(Main.LocalPlayer.Center, strength: 0.72f, angle: AimAngle, threshold: 0.20f, streakLength: 0.13f, decay: 0.28f);
                }
            }
        }
        else if (!Main.dedServ && t > TelegraphTicks && t < TelegraphTicks + ActiveTicks && Main.rand.NextBool(3))
        {
            Vector2 dir = AimAngle.ToRotationVector2();
            Vector2 sparkPos = Projectile.Center + dir * Main.rand.NextFloat(60f, 680f);
            Dust d = Dust.NewDustPerfect(sparkPos, DustID.CrimsonTorch, dir * Main.rand.NextFloat(16f, 28f), Alpha: 30, Scale: 1.45f);
            d.noGravity = true;
        }

        Lighting.AddLight(Projectile.Center, new Vector3(1.1f, 0.12f, 0.24f));
    }

    public override bool CanHitPlayer(Player target) => Timer >= TelegraphTicks && Timer < TelegraphTicks + ActiveTicks;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Timer < TelegraphTicks || Timer >= TelegraphTicks + ActiveTicks)
            return false;

        Vector2 start = Projectile.Center;
        Vector2 end = start + AimAngle.ToRotationVector2() * BeamLength;
        float collisionPoint = 0f;
        return Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(),
            targetHitbox.Size(),
            start,
            end,
            BeamHitboxWidth,
            ref collisionPoint
        );
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (MestarienScenePass.IsDeferredToColoredPass)
            return false;

        DrawColoredPass(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix, onWhiteBackdrop: false);
        return false;
    }

    public void DrawColoredPass(SpriteBatch sb, Matrix targetTransform, bool onWhiteBackdrop)
    {
        Vector2 startScreen = Projectile.Center - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        int t = Timer;
        bool firing = t >= TelegraphTicks;

        float open = t < 9
            ? MathHelper.SmoothStep(0f, 1f, t / 9f)
            : (t >= TelegraphTicks + ActiveTicks
                ? Math.Clamp(1f - (t - TelegraphTicks - ActiveTicks) / (float)FadeTicks, 0f, 1f)
                : 1f);
        float chargeT = firing ? 1f : Math.Clamp(t / (float)TelegraphTicks, 0f, 1f);

        Color obsidian = new(14, 2, 8);
        Color primary = new(238, 22, 56);
        Color accent = new(255, 198, 82);
        Color core = new(255, 242, 244);

        Vector2 dir = AimAngle.ToRotationVector2();
        Vector2 endWorld = Projectile.Center + dir * BeamLength;
        Vector2 endScreen = endWorld - Main.screenPosition;

        // 1. Шейдерный/игольчатый телеграф
        if (!firing)
        {
            float pulse = 0.72f + 0.28f * MathF.Sin(time * 42f);
            Texture2D ray = EffectDrawing.ElongatedNeedleRay;
            Vector2 rayOrigin = new(0f, ray.Height * 0.5f);
            float lineThick = MathHelper.Lerp(3.5f, 10.5f, chargeT * chargeT);

            sb.Draw(ray, startScreen, null, EffectDrawing.Emission(Color.Lerp(primary, accent, chargeT), (0.32f + 0.58f * chargeT) * pulse * open),
                AimAngle, rayOrigin, new Vector2(BeamLength / ray.Width, lineThick / ray.Height), SpriteEffects.None, 0f);
            sb.Draw(ray, startScreen, null, EffectDrawing.Emission(core, 0.80f * chargeT * pulse * open),
                AimAngle, rayOrigin, new Vector2(BeamLength / ray.Width, (lineThick * 0.32f) / ray.Height), SpriteEffects.None, 0f);
        }
        // 2. Полноценный fake-3D цилиндр DrawAlchemicalBeam + CrimsonLightning + HD-молнии + вспышка
        else
        {
            float fireProgress = Math.Clamp((t - TelegraphTicks) / (float)(ActiveTicks + FadeTicks), 0f, 1f);
            float beamAlpha = MathF.Pow(1f - fireProgress, 0.72f);
            float beamWidth = BeamVisualWidth * (1f - fireProgress * 0.42f);

            EffectDrawing.DrawAlchemicalBeam(
                sb: sb,
                startWorld: Projectile.Center,
                directionAngle: AimAngle,
                lengthPx: BeamLength,
                widthPx: beamWidth,
                time: time,
                seed: Projectile.whoAmI * 2.37f,
                darkColor: obsidian,
                primaryColor: primary,
                coreColor: core,
                opacity: beamAlpha,
                scrollSpeed: 10.5f,
                drawNozzleBloom: false,
                transformMatrix: targetTransform
            );

            // Молния на каждом втором луче для кинематографичной плотности без падения FPS
            if (Projectile.whoAmI % 2 == 0)
            {
                EffectDrawing.DrawCrimsonLightning(
                    Projectile.Center, endWorld, fireProgress, Projectile.whoAmI * 2.17f,
                    intensity: 0.95f * beamAlpha, blackMode: false, tint: core,
                    transformMatrix: targetTransform
                );
            }
            else
            {
                EffectDrawing.DrawUltraHDLightningCluster(
                    sb, startScreen, endScreen, time * 1.6f + Projectile.whoAmI,
                    opacity: beamAlpha * 0.72f, darkColor: obsidian, crimsonColor: accent, coreColor: core, sagPx: 0f
                );
            }

            Texture2D bloom = EffectDrawing.SoftBloomCircle;
            Texture2D shock = EffectDrawing.SoftShockwaveRing;
            float flashEnv = MathF.Pow(1f - fireProgress, 2.0f);
            float waveEase = 1f - MathF.Pow(1f - fireProgress, 2.5f);

            sb.Draw(bloom, startScreen, null, EffectDrawing.Emission(primary, 0.85f * flashEnv),
                0f, bloom.Size() * 0.5f, MathHelper.Lerp(70f, 190f, waveEase) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(shock, startScreen, null, EffectDrawing.Emission(accent, 0.90f * beamAlpha),
                AimAngle, shock.Size() * 0.5f, MathHelper.Lerp(26f, 150f, waveEase) / shock.Width, SpriteEffects.None, 0f);

            EffectDrawing.DrawSharpCrossFlare(
                startScreen, AimAngle, fireProgress,
                maxLengthPx: 145f, maxThicknessPx: 14f,
                darkColor: obsidian, glowColor: primary, coreColor: core, opacity: beamAlpha, crossRatio: 0.72f
            );
        }

        // 3. Оккультный глаз Конклава поверх основания луча
        EffectDrawing.DrawOccultWatcherEye(
            sb, startScreen,
            sizePx: firing ? 56f : 50f,
            lookAngle: AimAngle,
            openProgress: open,
            chargeProgress: firing ? 1f : chargeT,
            opacity: open,
            darkColor: obsidian,
            crimsonColor: primary,
            goldColor: accent,
            coreColor: core
        );
    }
}

// ============================================================================
// 2. АТАКА 2 -> 3A: Полноэкранный 3D-ГИРОСКОП вокруг оси босса
//    + 3 серии мелькающих чёрных/белых глаз по всему экрану (как в VerticalLasers)
//    + 180° 3D-переворот в Атаке 3A, стирающий ЧБ прямо за своим ребром
// ============================================================================
public sealed class DesperateFullScreenWheelProjectile : ModProjectile, IDeferredColoredVisual
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";
    public int ColoredDrawOrder => 5;

    private const float GyroOuterRadius = 1040f;
    private const float GyroMidRadius = 760f;
    private const float GyroInnerRadius = 520f;

    private bool _isWiping;
    private float _wheelAngle;
    private float _wipeProgress;
    private float _starCharge;
    private int _age;

    private int _flickerBurstIndex = -1;
    private bool _flickerInverted;
    private float _flickerEyeAlpha;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 4200;
    }

    public override void SetDefaults()
    {
        Projectile.width = 32;
        Projectile.height = 32;
        Projectile.hostile = false;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 1800;
        Projectile.alpha = 255;
    }

    public override bool? CanDamage() => false;
    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        int bossIdx = (int)Projectile.ai[0];
        if (bossIdx < 0 || bossIdx >= Main.maxNPCs
            || !Main.npc[bossIdx].active
            || Main.npc[bossIdx].ModNPC is not MestarienMestari boss)
        {
            Projectile.Kill();
            return;
        }

        bool validStage = boss.DesperateSubStage == MestarienMestari.AstrolabeSubStage.Attack2_TentacleShrinkAndGreenSeal
            || (boss.DesperateSubStage == MestarienMestari.AstrolabeSubStage.Attack3_WheelWipeAndGiantEyes && boss.DesperateWheelWipeProgress < 0.999f);

        if (!validStage)
        {
            Projectile.Kill();
            return;
        }

        _age++;
        Projectile.Center = boss.DesperateArenaCenter;
        _isWiping = boss.DesperateSubStage == MestarienMestari.AstrolabeSubStage.Attack3_WheelWipeAndGiantEyes;
        _wheelAngle = boss.DesperateWheelAngle;
        _wipeProgress = boss.DesperateWheelWipeProgress;
        _starCharge = boss.DesperateStarCharge;

        boss.GetAttack2EyeFlickerState(out _flickerBurstIndex, out _flickerInverted, out _flickerEyeAlpha);

        // Искры вдоль переворачивающегося ребра 3D-гироскопа во время стирания ЧБ
        if (_isWiping && !Main.dedServ)
        {
            const float sweepAngle = MestarienMestari.Attack3GyroSweepAngleRad;
            Vector2 sweepDir = sweepAngle.ToRotationVector2();
            Vector2 perpDir = new(-sweepDir.Y, sweepDir.X);
            float offset = MathHelper.Lerp(-1650f, 1650f, _wipeProgress);
            Vector2 seamCenter = Projectile.Center + sweepDir * offset;

            for (int k = 0; k < 3; k++)
            {
                Vector2 sparkPos = seamCenter + perpDir * Main.rand.NextFloat(-950f, 950f);
                EffectDrawing.SpawnParallaxNeedleWave(
                    epicenterWorld: sparkPos,
                    count: 2,
                    minSpeed: 10f,
                    maxSpeed: 28f,
                    glowColor: k == 0 ? new Color(255, 206, 78) : new Color(245, 22, 58),
                    coreColor: Color.White,
                    drag: 0.90f,
                    minLife: 12,
                    maxLife: 22,
                    lengthScale: 1.15f,
                    coneAngle: sweepAngle,
                    coneSpread: 0.65f
                );
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (MestarienScenePass.IsDeferredToColoredPass)
            return false;

        DrawColoredPass(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix, onWhiteBackdrop: false);
        return false;
    }

    public void DrawColoredPass(SpriteBatch sb, Matrix targetTransform, bool onWhiteBackdrop)
    {
        float appear = Math.Clamp(_age / 22f, 0f, 1f);
        float wipeFade = _isWiping
            ? (1f - MathHelper.SmoothStep(0.84f, 1f, _wipeProgress))
            : 1f;
        float alpha = appear * wipeFade;
        if (alpha <= 0.01f)
            return;

        float charge = Math.Clamp(_starCharge, 0f, 1f);
        float time = Main.GlobalTimeWrappedHourly;

        // 1. Мелькающие глаза по всему экрану (3 серии в Атаке 2)
        if (!_isWiping && _flickerBurstIndex >= 0 && _flickerEyeAlpha > 0.02f)
            DrawAttack2ScreenWideEyes(sb, _flickerBurstIndex, _flickerInverted, _flickerEyeAlpha * alpha, time);

        // 2. Полноценный 3D-ГИРОСКОП из 3 вложенных ритуальных колец
        Texture2D demonicRing = EffectDrawing.DemonicRuneRing;
        Texture2D seraphicRing = EffectDrawing.SeraphicRuneRing;
        Texture2D outerSealTex = ModContent.HasAsset("helluvia01/Content/Assets/Effects/DemonicSealOuterRing")
            ? ModContent.Request<Texture2D>("helluvia01/Content/Assets/Effects/DemonicSealOuterRing").Value
            : demonicRing;
        Texture2D pentagramTex = ModContent.HasAsset("helluvia01/Content/Assets/Effects/DemonicSealPentagram")
            ? ModContent.Request<Texture2D>("helluvia01/Content/Assets/Effects/DemonicSealPentagram").Value
            : seraphicRing;

        // На белом фоне гироскоп рисуем тёмно-багровым с высокой читаемостью (AlphaBlend + Additive блик),
        // а во время инверсии и 3D-переворота — ярким багрово-золотым!
        bool onWhite = !_isWiping && !_flickerInverted;
        Color outerCol = _isWiping
            ? new Color(255, 206, 78)
            : (onWhite ? new Color(175, 12, 38) : new Color(245, 36, 68));
        Color midCol = _isWiping
            ? new Color(245, 28, 60)
            : (onWhite ? new Color(205, 24, 52) : new Color(255, 206, 78));
        Color innerCol = _isWiping
            ? Color.White
            : (onWhite ? new Color(135, 10, 32) : new Color(255, 232, 205));

        float baseAlpha = _isWiping
            ? alpha * 0.96f
            : alpha * MathHelper.Lerp(0.55f, 0.88f, charge);

        float outerPitch, outerYaw, outerRoll, outerSpin;
        float midPitch, midYaw, midRoll, midSpin;
        float innerPitch, innerYaw, innerRoll, innerSpin;

        if (!_isWiping)
        {
            // Атака 2: плавный, воздушный полупрозрачный 3D-гироскоп (НЕ закрывает игрока и звёзды!)
            outerSpin = _wheelAngle * 0.75f;
            outerPitch = _wheelAngle * 0.65f;
            outerYaw = MathF.Sin(_wheelAngle * 0.42f) * 0.68f;
            outerRoll = 0.30f;

            midSpin = -_wheelAngle * 1.05f;
            midPitch = MathF.Cos(_wheelAngle * 0.54f) * 1.05f;
            midYaw = _wheelAngle * 0.80f;
            midRoll = -0.48f;

            innerSpin = _wheelAngle * 1.45f;
            innerPitch = -_wheelAngle * 0.92f;
            innerYaw = -_wheelAngle * 0.58f;
            innerRoll = 0.72f;
        }
        else
        {
            // Атака 3A: ВСЕ кольца строго в одной идеально ровной 3D-плоскости (yaw = 0, единый pitch = flip)
            float flip = _wipeProgress * MathHelper.Pi;
            float diagRoll = MestarienMestari.Attack3GyroSweepAngleRad - MathHelper.PiOver2;

            outerSpin = _wheelAngle * 1.6f;
            outerPitch = flip;
            outerYaw = 0f;
            outerRoll = diagRoll;

            midSpin = -_wheelAngle * 2.1f;
            midPitch = flip;
            midYaw = 0f;
            midRoll = diagRoll;

            innerSpin = _wheelAngle * 2.6f;
            innerPitch = flip;
            innerYaw = 0f;
            innerRoll = diagRoll;
        }

        if (!_isWiping)
        {
            // АТАКА 2: деликатная полупрозрачная геометрия (20–26% альфы, 1 проход), 100% обзор на игрока и звёзды!
            float subtleAlpha = alpha * (onWhite ? 0.22f : 0.34f);
            Color cOuter = onWhite ? new Color(185, 16, 42) : new Color(255, 48, 76);
            Color cMid = onWhite ? new Color(215, 28, 56) : new Color(255, 206, 78);
            Color cInner = onWhite ? new Color(155, 12, 34) : new Color(255, 232, 205);

            EffectDrawing.Draw3DGyroscopeQuad(
                sb, seraphicRing, Projectile.Center, 860f,
                outerSpin, outerPitch, outerYaw, outerRoll,
                cOuter * subtleAlpha, additive: !onWhite, transformMatrix: targetTransform,
                cameraDistance: MestarienMestari.Attack3GyroCameraDist, passes: 1
            );
            EffectDrawing.Draw3DGyroscopeQuad(
                sb, outerSealTex, Projectile.Center, 610f,
                midSpin, midPitch, midYaw, midRoll,
                cMid * (subtleAlpha * 0.92f), additive: !onWhite, transformMatrix: targetTransform,
                cameraDistance: MestarienMestari.Attack3GyroCameraDist, passes: 1
            );
            EffectDrawing.Draw3DGyroscopeQuad(
                sb, pentagramTex, Projectile.Center, 420f,
                innerSpin, innerPitch, innerYaw, innerRoll,
                cInner * (subtleAlpha * 0.95f), additive: !onWhite, transformMatrix: targetTransform,
                cameraDistance: MestarienMestari.Attack3GyroCameraDist, passes: 1
            );
        }
        else
        {
            // АТАКА 3A: идеально ровный, яркий багрово-золотой 3D-круг (без зубчатого DemonicRuneRing и тёмной грязи!)
            float outerDrawR = MestarienMestari.Attack3GyroWipeRadius;
            float midDrawR = outerDrawR * 0.74f;
            float innerDrawR = outerDrawR * 0.52f;
            float wipeAlpha = alpha;

            Color brightScarlet = new(245, 24, 56);
            Color moltenGold = new(255, 204, 72);

            // Чёткий ровный цветной слой (виден на чисто-белом и на чёрном)
            EffectDrawing.Draw3DGyroscopeQuad(
                sb, seraphicRing, Projectile.Center, outerDrawR,
                outerSpin, outerPitch, outerYaw, outerRoll,
                brightScarlet * wipeAlpha, additive: false, transformMatrix: targetTransform,
                cameraDistance: MestarienMestari.Attack3GyroCameraDist, passes: 2
            );
            EffectDrawing.Draw3DGyroscopeQuad(
                sb, outerSealTex, Projectile.Center, midDrawR,
                midSpin, midPitch, midYaw, midRoll,
                brightScarlet * (wipeAlpha * 0.92f), additive: false, transformMatrix: targetTransform,
                cameraDistance: MestarienMestari.Attack3GyroCameraDist, passes: 2
            );
            EffectDrawing.Draw3DGyroscopeQuad(
                sb, pentagramTex, Projectile.Center, innerDrawR,
                innerSpin, innerPitch, innerYaw, innerRoll,
                moltenGold * (wipeAlpha * 0.95f), additive: false, transformMatrix: targetTransform,
                cameraDistance: MestarienMestari.Attack3GyroCameraDist, passes: 2
            );

            // Яркий золотой энергетический блик поверх (чтобы на тёмной стороне круг горел, а не темнел)
            EffectDrawing.Draw3DGyroscopeQuad(
                sb, seraphicRing, Projectile.Center, outerDrawR,
                -outerSpin * 0.6f, outerPitch, outerYaw, outerRoll,
                moltenGold * (wipeAlpha * 0.75f), additive: true, transformMatrix: targetTransform,
                cameraDistance: MestarienMestari.Attack3GyroCameraDist, passes: 1
            );
            EffectDrawing.Draw3DGyroscopeQuad(
                sb, pentagramTex, Projectile.Center, innerDrawR,
                innerSpin, innerPitch, innerYaw, innerRoll,
                Color.White * (wipeAlpha * 0.72f), additive: true, transformMatrix: targetTransform,
                cameraDistance: MestarienMestari.Attack3GyroCameraDist, passes: 1
            );
        }

        // 3. В Атаке 3A: огненная кромка точно на проекции ребра 3D-круга
        if (_isWiping)
        {
            const float sweepAngle = MestarienMestari.Attack3GyroSweepAngleRad;
            Vector2 sweepDir = sweepAngle.ToRotationVector2();
            Vector2 perpDir = new(-sweepDir.Y, sweepDir.X);

            float flip = _wipeProgress * MathHelper.Pi;
            float edgeZ = -MestarienMestari.Attack3GyroWipeRadius * MathF.Sin(flip);
            float denom = Math.Max(0.25f, 1f - edgeZ / MestarienMestari.Attack3GyroCameraDist);
            float offset = (-MestarienMestari.Attack3GyroWipeRadius * MathF.Cos(flip)) / denom;

            Vector2 seamWorld = Projectile.Center + sweepDir * offset;
            Vector2 seamStart = seamWorld - perpDir * 1750f;
            Vector2 seamEnd = seamWorld + perpDir * 1750f;
            float env = MathF.Sin(Math.Clamp(_wipeProgress, 0f, 1f) * MathHelper.Pi);

            EffectDrawing.DrawAlchemicalBeam(
                sb: sb,
                startWorld: seamStart,
                directionAngle: perpDir.ToRotation(),
                lengthPx: 3500f,
                widthPx: MathHelper.Lerp(32f, 64f, env),
                time: time,
                seed: 9.13f,
                darkColor: new Color(18, 2, 8),
                primaryColor: new Color(255, 198, 72),
                coreColor: Color.White,
                opacity: Math.Clamp(env * 1.6f, 0.35f, 1f) * alpha,
                scrollSpeed: 12.0f,
                drawNozzleBloom: false,
                transformMatrix: targetTransform
            );

            EffectDrawing.DrawUltraHDLightningCluster(
                sb, seamStart - Main.screenPosition, seamEnd - Main.screenPosition,
                time * 1.9f, opacity: alpha,
                darkColor: new Color(18, 2, 8), crimsonColor: new Color(245, 24, 58), coreColor: Color.White, sagPx: 0f
            );
        }
    }

    private void DrawAttack2ScreenWideEyes(SpriteBatch sb, int burstIdx, bool whiteEyes, float alpha, float time)
    {
        const int eyeCount = 22;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Texture2D ring = EffectDrawing.SoftShockwaveRing;
        Color eyeDark = new(6, 4, 10);
        Color eyeSilver = new(215, 230, 255);

        for (int i = 0; i < eyeCount; i++)
        {
            float seed = (burstIdx + 1) * 53.7f + (whiteEyes ? 97.3f : 19.1f) + i * 29.3f;
            float hx = MathF.Sin(seed * 12.9898f) * 43758.5453f; hx -= MathF.Floor(hx);
            float hy = MathF.Sin((seed + 4.3f) * 78.233f) * 43758.5453f; hy -= MathF.Floor(hy);
            float hs = MathF.Sin((seed + 8.9f) * 39.425f) * 43758.5453f; hs -= MathF.Floor(hs);

            // Распределяем по всему экрану (с учётом зума 0.80: ~2200 x 1200)
            Vector2 offset = new((hx - 0.5f) * 2180f, (hy - 0.5f) * 1160f);
            if (offset.LengthSquared() < 210f * 210f)
                continue;

            Vector2 eyeWorld = Projectile.Center + offset;
            Vector2 eyeScreen = eyeWorld - Main.screenPosition;
            float lookAng = (Projectile.Center - eyeWorld).ToRotation();
            float eyeSize = MathHelper.Lerp(78f, 146f, hs);

            if (whiteEyes)
            {
                // Режим инверсии: резкие БЕЛЫЕ глаза на чёрном фоне
                EffectDrawing.DrawOccultWatcherEye(
                    sb: sb,
                    screenCenter: eyeScreen,
                    sizePx: eyeSize,
                    lookAngle: lookAng,
                    openProgress: alpha,
                    chargeProgress: 0.95f,
                    opacity: 0.96f * alpha,
                    darkColor: eyeDark,
                    crimsonColor: Color.White,
                    goldColor: eyeSilver,
                    coreColor: Color.White
                );
            }
            else
            {
                // Обычный режим: абсолютно ЧЁРНЫЕ глаза на белом фоне (1:1 со стилем VerticalLasers)
                Vector2 lookDir = lookAng.ToRotationVector2();
                Vector2 pupilScreen = eyeScreen + lookDir * (eyeSize * 0.10f);

                sb.Draw(bloom, eyeScreen, null, EffectDrawing.Surface(new Color(40, 40, 46), 0.45f * alpha),
                    0f, bloom.Size() * 0.5f, (eyeSize * 1.40f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(diamond, eyeScreen, null, EffectDrawing.Surface(Color.Black, alpha),
                    0f, diamond.Size() * 0.5f, new Vector2((eyeSize * 1.28f) / diamond.Width, (eyeSize * 0.58f) / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, eyeScreen, null, EffectDrawing.Surface(new Color(235, 235, 240), alpha),
                    0f, diamond.Size() * 0.5f, new Vector2((eyeSize * 0.94f) / diamond.Width, (eyeSize * 0.35f) / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(bloom, pupilScreen, null, EffectDrawing.Surface(Color.Black, alpha),
                    0f, bloom.Size() * 0.5f, (eyeSize * 0.42f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(diamond, pupilScreen, null, EffectDrawing.Surface(Color.Black, alpha),
                    MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2((eyeSize * 0.44f) / diamond.Width, (eyeSize * 0.14f) / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(ring, pupilScreen, null, EffectDrawing.Surface(new Color(28, 28, 34), 0.85f * alpha),
                    time * 2.4f + i, ring.Size() * 0.5f, (eyeSize * 0.48f) / ring.Width, SpriteEffects.None, 0f);
            }
        }
    }
}

// ============================================================================
// 3. АТАКА 2: 8 настоящих DrawFleshTentacle + шейдерный стягивающийся круг
//    + длинные мягкие рассеивающиеся красные лучи наружу
//    + нарастающий визуал взрывного заряда сверх-атаки от каждой звезды
// ============================================================================
public sealed class DesperateTentacleShrinkCircleProjectile : ModProjectile, IDeferredColoredVisual
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";
    public int ColoredDrawOrder => 7;

    private const float RingHalfThickness = 14f;
    private const int TentacleCount = 8;

    private float _currentRadius = 1180f;
    private float _starCharge;
    private float _starFlash;
    private float _rotation;
    private int _age;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 3000;
    }

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.hostile = false;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 1400;
        Projectile.alpha = 255;
    }

    public override bool? CanDamage() => false;
    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        int bossIdx = (int)Projectile.ai[0];
        if (bossIdx < 0 || bossIdx >= Main.maxNPCs
            || !Main.npc[bossIdx].active
            || Main.npc[bossIdx].ModNPC is not MestarienMestari boss
            || boss.DesperateSubStage != MestarienMestari.AstrolabeSubStage.Attack2_TentacleShrinkAndGreenSeal)
        {
            Projectile.Kill();
            return;
        }

        _age++;
        Projectile.Center = boss.DesperateArenaCenter;
        _currentRadius = boss.DesperateShrinkCircleRadius;
        _starCharge = boss.DesperateStarCharge;
        _starFlash = boss.DesperateStarFlashPulse;
        _rotation += 0.015f + Math.Clamp(_starCharge, 0f, 1f) * 0.025f;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (MestarienScenePass.IsDeferredToColoredPass)
            return false;

        DrawColoredPass(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix, onWhiteBackdrop: false);
        return false;
    }

    public void DrawColoredPass(SpriteBatch sb, Matrix targetTransform, bool onWhiteBackdrop)
    {
        Vector2 screenCenter = Projectile.Center - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        float appear = Math.Clamp(_age / 16f, 0f, 1f);
        float charge = Math.Clamp(_starCharge, 0f, 1f);
        float c2 = charge * charge;

        Color dark = new(14, 2, 8);
        Color deepCrimson = new(175, 14, 38);
        Color vividCrimson = new(245, 24, 58);
        Color gold = new(255, 206, 76);
        Color white = new(255, 250, 244);

        Texture2D ribbon = EffectDrawing.SoftBeamRibbon;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D needle = EffectDrawing.ElongatedNeedleRay;
        Texture2D shock = EffectDrawing.SoftShockwaveRing;
        Vector2 needleOrigin = new(0f, needle.Height * 0.5f);

        // ---------------------------------------------------------------------
        // 1. ДЛИННЫЕ МЯГКИЕ РАССЕИВАЮЩИЕСЯ КРАСНЫЕ ЛУЧИ СТРОГО НАРУЖУ ОТ КРУГА БОССА
        // ---------------------------------------------------------------------
        EffectDrawing.DrawRingOutwardRays(
            sb, Projectile.Center, _currentRadius, RingHalfThickness, _rotation,
            intensity: (0.85f + charge * 0.65f) * appear,
            outerColor: vividCrimson, innerColor: gold, transformMatrix: targetTransform
        );

        // Длинные мягкие лучи-конусы, расходящиеся от внешней кромки круга во все стороны
        const int outwardRayCount = 16;
        for (int r = 0; r < outwardRayCount; r++)
        {
            float ang = _rotation * 0.65f + r * (MathHelper.TwoPi / outwardRayCount);
            float shimmer = 0.72f + 0.28f * MathF.Sin(time * 4.5f + r * 1.9f);
            float rayLen = MathHelper.Lerp(340f, 640f, (r % 2 == 0 ? 1f : 0.68f) * (0.65f + 0.35f * charge)) * shimmer;
            float rayThick = MathHelper.Lerp(42f, 88f, charge) * (r % 2 == 0 ? 1f : 0.72f);
            Vector2 edgePos = screenCenter + ang.ToRotationVector2() * (_currentRadius + RingHalfThickness * 0.7f);

            sb.Draw(needle, edgePos, null, EffectDrawing.Emission(deepCrimson, (0.34f + 0.22f * charge) * shimmer * appear),
                ang, needleOrigin, new Vector2(rayLen / needle.Width, (rayThick * 1.65f) / needle.Height), SpriteEffects.None, 0f);
            sb.Draw(needle, edgePos, null, EffectDrawing.Emission(vividCrimson, (0.38f + 0.28f * charge) * shimmer * appear),
                ang, needleOrigin, new Vector2((rayLen * 0.82f) / needle.Width, rayThick / needle.Height), SpriteEffects.None, 0f);
            sb.Draw(needle, edgePos, null, EffectDrawing.Emission(Color.Lerp(vividCrimson, gold, charge), (0.28f + 0.34f * charge) * shimmer * appear),
                ang, needleOrigin, new Vector2((rayLen * 0.56f) / needle.Width, (rayThick * 0.38f) / needle.Height), SpriteEffects.None, 0f);
        }

        // Мягкое кольцевое рассеивание вокруг внешней кромки (как в GrandMasterTentacleRingProjectile)
        const int glowSegments = 20;
        for (int layer = 0; layer < 2; layer++)
        {
            float spreadW = 110f + layer * 130f + charge * 70f;
            float layerR = _currentRadius + RingHalfThickness + spreadW * 0.46f;
            float segLen = (MathHelper.TwoPi * layerR / glowSegments) * 1.42f;
            float layerAlpha = (0.28f + 0.16f * charge) * (1f - layer * 0.35f) * appear;

            for (int s = 0; s < glowSegments; s++)
            {
                float ang = _rotation * 0.35f + s * (MathHelper.TwoPi / glowSegments);
                Vector2 glowPos = screenCenter + ang.ToRotationVector2() * layerR;
                sb.Draw(ribbon, glowPos, null, EffectDrawing.Emission(vividCrimson, layerAlpha),
                    ang + MathHelper.PiOver2, ribbon.Size() * 0.5f,
                    new Vector2(segLen / ribbon.Width, spreadW / ribbon.Height), SpriteEffects.None, 0f);
            }
        }

        // ---------------------------------------------------------------------
        // 2. НАРАСТАЮЩИЙ ВИЗУАЛ СВЕРХ-АТАКИ ВНУТРИ КРУГА ОТ ПОГЛОЩЁННЫХ ЗВЁЗД
        // ---------------------------------------------------------------------
        if (charge > 0.01f)
        {
            float jitterAmp = c2 * 7.5f;
            Vector2 unstableCenter = Projectile.Center + Main.rand.NextVector2Circular(jitterAmp, jitterAmp);
            Vector2 unstableScreen = unstableCenter - Main.screenPosition;

            // Аккреционный вихрь всасывания энергии звёзд
            EffectDrawing.DrawAccretionVortex(
                worldCenter: unstableCenter,
                diameterPx: MathHelper.Lerp(170f, 380f, charge) + _starFlash * 45f,
                intensity: 0.75f + charge * 1.45f + _starFlash * 0.65f,
                suctionSpeed: 3.5f + charge * 9.5f,
                darkColor: dark,
                primaryColor: vividCrimson,
                coreColor: Color.Lerp(gold, white, charge),
                transformMatrix: targetTransform
            );

            EffectDrawing.DrawVortexSuctionArms(
                sb: sb,
                centerScreen: unstableScreen,
                time: time * (3.2f + charge * 7.5f),
                armCount: 6 + (int)(charge * 4f),
                outerRadiusPx: Math.Max(95f, _currentRadius * 1.05f),
                innerRadiusPx: 14f,
                twistRadians: 2.6f + charge * 1.4f,
                maxThicknessPx: 5.5f + charge * 5.5f,
                darkColor: dark,
                glowColor: vividCrimson,
                coreColor: Color.Lerp(gold, white, charge),
                opacity: Math.Clamp(charge * 1.35f, 0f, 1f)
            );

            // Нарастающий коллапс сверхновой (UniverseCollapse.fx: фаза сжатия 0.06 -> 0.48)
            EffectDrawing.DrawUniverseCollapse(
                worldCenter: unstableCenter,
                diameterPx: MathHelper.Lerp(130f, 360f, charge),
                phase: MathHelper.Lerp(0.06f, 0.48f, charge),
                stageScale: 0.85f + charge * 0.75f,
                tint: Color.White * Math.Clamp(charge * 1.4f, 0f, 1f),
                transformMatrix: targetTransform
            );

            // Два встречных слоя перегруженных RadialRays
            EffectDrawing.DrawSapphireRays(
                sb, unstableScreen,
                diameterPx: MathHelper.Lerp(210f, 590f, charge) + _starFlash * 90f,
                rotation: time * (1.2f + charge * 3.8f),
                outerColor: deepCrimson, innerColor: vividCrimson, coreColor: white,
                intensity: (0.65f + charge * 1.65f + _starFlash * 0.85f),
                rayDensity: 1.25f + charge * 1.15f,
                coreRadius: 0.16f,
                transformMatrix: targetTransform
            );

            // Трескучие HD-молнии от обода к перегруженному боссу
            if (charge > 0.18f)
            {
                int boltCount = 3 + (int)(charge * 5f);
                for (int b = 0; b < boltCount; b++)
                {
                    float bAng = -_rotation * 1.4f + b * (MathHelper.TwoPi / boltCount);
                    Vector2 rimPt = screenCenter + bAng.ToRotationVector2() * _currentRadius;
                    EffectDrawing.DrawUltraHDLightningCluster(
                        sb, rimPt, unstableScreen, time * (1.2f + charge * 1.5f) + b * 0.37f,
                        opacity: Math.Clamp((charge - 0.15f) * 1.25f, 0f, 1f),
                        darkColor: dark, crimsonColor: b % 2 == 0 ? vividCrimson : gold, coreColor: white, sagPx: 0f
                    );
                }
            }

            // Импульсное кольцо при поглощении каждой звезды
            if (_starFlash > 0.02f)
            {
                float ringDiam = MathHelper.Lerp(_currentRadius * 2.2f, 36f, 1f - _starFlash);
                sb.Draw(shock, unstableScreen, null, EffectDrawing.Emission(white, _starFlash * 0.95f),
                    -time * 6f, shock.Size() * 0.5f, ringDiam / shock.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, unstableScreen, null, EffectDrawing.Emission(gold, _starFlash * 0.72f),
                    0f, bloom.Size() * 0.5f, (260f * _starFlash) / bloom.Width, SpriteEffects.None, 0f);
            }
        }

        // ---------------------------------------------------------------------
        // 3. ШЕЙДЕРНЫЙ СТЯГИВАЮЩИЙСЯ АЛХИМИЧЕСКИЙ КРУГ (ExactHazardRing + DemonicHexSeal)
        // ---------------------------------------------------------------------
        EffectDrawing.DrawExactHazardRing(
            sb, Projectile.Center, _currentRadius, RingHalfThickness,
            _rotation, appear, armed: true, dark,
            Color.Lerp(vividCrimson, white, _starFlash * 0.45f), gold, targetTransform
        );
        EffectDrawing.DrawExactHazardRing(
            sb, Projectile.Center, _currentRadius + RingHalfThickness, 2.5f,
            -_rotation * 1.6f, appear * 0.92f, armed: true, dark, gold, white, targetTransform
        );
        EffectDrawing.DrawExactHazardRing(
            sb, Projectile.Center, Math.Max(12f, _currentRadius - RingHalfThickness), 2.5f,
            -_rotation * 1.6f, appear * 0.92f, armed: true, dark, gold, white, targetTransform
        );

        EffectDrawing.DrawDemonicHexSeal(
            sb, screenCenter, _currentRadius, _rotation * 0.85f,
            0.78f * appear, vividCrimson, gold,
            blackOuterRing: false, includePentagram: false, transformMatrix: targetTransform
        );

        EffectDrawing.DrawRunicArc(
            sb, screenCenter, "COAGULA ",
            _currentRadius + 24f, -_rotation * 1.25f,
            19f, 3.2f, Color.Black, vividCrimson, gold, 0.92f * appear,
            fullCircle: true, outwardRaysIntensity: 0.45f
        );

        // ---------------------------------------------------------------------
        // 4. 8 НАСТОЯЩИХ ЩУПАЛЕЦ ИЗ ПЛОТИ (EffectDrawing.DrawFleshTentacle + ScrollRibbon.fx)
        // ---------------------------------------------------------------------
        const int curvePts = 14;
        Span<Vector2> curve = stackalloc Vector2[curvePts];

        for (int a = 0; a < TentacleCount; a++)
        {
            float angle = _rotation + a * (MathHelper.TwoPi / TentacleCount);
            Vector2 dir = angle.ToRotationVector2();
            Vector2 normal = new(-dir.Y, dir.X);
            float swayAmp = MathHelper.Lerp(16f, 34f, Math.Clamp(_currentRadius / 900f, 0f, 1f));

            for (int i = 0; i < curvePts; i++)
            {
                float u = i / (float)(curvePts - 1);
                float wave = MathF.Sin(u * MathHelper.TwoPi * 1.2f - time * 6.0f + a * 1.85f) * swayAmp * MathF.Sin(u * MathHelper.Pi);
                curve[i] = Projectile.Center + dir * (_currentRadius * u) + normal * wave;
            }

            EffectDrawing.DrawFleshTentacle(
                sb: sb,
                worldPoints: curve,
                baseWidthPx: 28f,
                tipWidthPx: 13f,
                time: time,
                seed: Projectile.whoAmI * 1.7f + a * 3.1f,
                opacity: appear,
                drawLatchClaw: true,
                transformMatrix: targetTransform
            );
        }
    }
}

// ============================================================================
// 4. АТАКА 2: Слетающиеся к боссу звёзды (замедленные, со шлейфом;
//    снаружи круга MaskedBw делает их чисто-чёрными на белом;
//    при попадании в круг босса заряжают сверх-атаку!)
// ============================================================================
public sealed class DesperateConvergingStarProjectile : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";

    private int BossIndex => (int)Projectile.ai[0];
    private float ScaleFactor => Projectile.ai[1] > 0.1f ? Projectile.ai[1] : 1f;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 8;
        ProjectileID.Sets.TrailingMode[Type] = 2;
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;
    }

    public override void SetDefaults()
    {
        Projectile.width = 20;
        Projectile.height = 20;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 420;
    }

    public override void AI()
    {
        int bossIdx = BossIndex;
        if (bossIdx < 0 || bossIdx >= Main.maxNPCs
            || !Main.npc[bossIdx].active
            || Main.npc[bossIdx].ModNPC is not MestarienMestari boss
            || boss.DesperateSubStage != MestarienMestari.AstrolabeSubStage.Attack2_TentacleShrinkAndGreenSeal)
        {
            Projectile.Kill();
            return;
        }

        Vector2 targetCenter = boss.DesperateArenaCenter;
        Vector2 toCenter = targetCenter - Projectile.Center;
        float dist = toCenter.Length();

        // Как только звезда влетает в круг босса (после того как он стянулся) — поглощается и заряжает сверх-атаку!
        float absorbRadius = Math.Clamp(boss.DesperateShrinkCircleRadius, 72f, 210f);
        if (dist <= absorbRadius)
        {
            boss.NotifyDesperateStarAbsorbed(Projectile.Center);
            Projectile.Kill();
            return;
        }

        Vector2 dir = toCenter / dist;
        // Комфортная, чуть более медленная скорость с плавным ускорением к центру
        float desiredSpeed = MathHelper.Lerp(8.8f, 4.4f, Math.Clamp(dist / 980f, 0f, 1f));
        Projectile.velocity = Vector2.Lerp(Projectile.velocity, dir * desiredSpeed, 0.06f);
        Projectile.rotation += 0.075f * ScaleFactor;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        // Только острые лучи без шлейфа и SoftBloomCircle — MaskedBw вырезает идеально острую звезду без хвоста!
        SpriteBatch sb = Main.spriteBatch;
        Vector2 pos = Projectile.Center - Main.screenPosition;
        Texture2D ray = EffectDrawing.PointedStarRay;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;

        float s = ScaleFactor;
        float pulse = 0.94f + 0.06f * MathF.Sin(Main.GlobalTimeWrappedHourly * 12f + Projectile.whoAmI);

        sb.Draw(ray, pos, null, Color.White, Projectile.rotation, ray.Size() * 0.5f,
            new Vector2((58f * s * pulse) / ray.Width, (14f * s) / ray.Height), SpriteEffects.None, 0f);
        sb.Draw(ray, pos, null, Color.White, Projectile.rotation + MathHelper.PiOver2, ray.Size() * 0.5f,
            new Vector2((58f * s * pulse) / ray.Width, (14f * s) / ray.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, pos, null, Color.White, Projectile.rotation + MathHelper.PiOver4, diamond.Size() * 0.5f,
            new Vector2((24f * s) / diamond.Width, (24f * s) / diamond.Height), SpriteEffects.None, 0f);

        return false;
    }
}

// ============================================================================
// 5. АТАКА 2: Дальний зелёный алхимический круг поверх ЧБ
//    - Внутри исключительно ЧЁРНЫЙ
//    - Шейдерный обод (ExactHazardRing + DemonicHexSeal + DemonicRuneRing + RunicArc)
//    - Длинные мягкие рассеивающиеся ЗЕЛЁНЫЕ лучи строго наружу
//    - Таймер 12.0 -> 0.0 над персонажем
// ============================================================================
public sealed class DesperateGreenSafeSealProjectile : ModProjectile, IDeferredColoredVisual
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";
    public int ColoredDrawOrder => 12;

    private float SealRadius => Projectile.ai[1] > 10f ? Projectile.ai[1] : MestarienMestari.Attack2GreenSealRadius;
    private float _secondsLeft = 20f;
    private float _rotation;
    private int _age;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2200;
    }

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.hostile = false;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 1360;
        Projectile.alpha = 255;
    }

    public override bool? CanDamage() => false;
    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        int bossIdx = (int)Projectile.ai[0];
        if (bossIdx < 0 || bossIdx >= Main.maxNPCs
            || !Main.npc[bossIdx].active
            || Main.npc[bossIdx].ModNPC is not MestarienMestari boss
            || boss.DesperateSubStage != MestarienMestari.AstrolabeSubStage.Attack2_TentacleShrinkAndGreenSeal)
        {
            Projectile.Kill();
            return;
        }

        _age++;
        if (boss.DesperateGreenSealPos != Vector2.Zero && Vector2.DistanceSquared(Projectile.Center, boss.DesperateGreenSealPos) > 16f)
        {
            Projectile.Center = boss.DesperateGreenSealPos;
            _age = 1; // Плавно проявиться в новом дальнем углу
        }
        _secondsLeft = boss.DesperateGreenSealSecondsLeft;
        _rotation += 0.026f;

        if (!Main.dedServ && _age % 3 == 0)
        {
            float ang = Main.rand.NextFloat(MathHelper.TwoPi);
            Vector2 outDir = ang.ToRotationVector2();
            Dust d = Dust.NewDustPerfect(
                Projectile.Center + outDir * (SealRadius + 4f),
                Main.rand.NextBool() ? DustID.CursedTorch : DustID.GreenTorch,
                outDir * Main.rand.NextFloat(4f, 11f),
                Alpha: 30,
                Scale: Main.rand.NextFloat(1.2f, 1.9f)
            );
            d.noGravity = true;
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (MestarienScenePass.IsDeferredToColoredPass)
            return false;

        DrawColoredPass(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix, onWhiteBackdrop: true);
        return false;
    }

    public void DrawColoredPass(SpriteBatch sb, Matrix targetTransform, bool onWhiteBackdrop)
    {
        Vector2 screenCenter = Projectile.Center - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        float appear = Math.Clamp(_age / 18f, 0f, 1f);
        float pulse = 1f + 0.03f * MathF.Sin(time * 9f);
        float r = SealRadius * pulse;

        Color darkEmerald = new(4, 34, 14);
        Color deepGreen = new(16, 175, 62);
        Color neonGreen = new(46, 255, 104);
        Color paleCore = new(218, 255, 212);

        Texture2D needle = EffectDrawing.ElongatedNeedleRay;
        Texture2D ribbon = EffectDrawing.SoftBeamRibbon;
        Texture2D runeRing = EffectDrawing.DemonicRuneRing;
        Vector2 needleOrigin = new(0f, needle.Height * 0.5f);

        // 1. Длинные мягкие рассеивающиеся ЗЕЛЁНЫЕ лучи строго НАРУЖУ от круга
        EffectDrawing.DrawRingOutwardRays(
            sb, Projectile.Center, r, 7f, _rotation,
            intensity: 1.05f * appear,
            outerColor: deepGreen, innerColor: neonGreen, transformMatrix: targetTransform
        );

        const int rayCount = 12;
        for (int i = 0; i < rayCount; i++)
        {
            float ang = -_rotation * 0.75f + i * (MathHelper.TwoPi / rayCount);
            float shimmer = 0.75f + 0.25f * MathF.Sin(time * 5.2f + i * 2.1f);
            float rayLen = (i % 2 == 0 ? 390f : 265f) * shimmer;
            float rayThick = (i % 2 == 0 ? 52f : 34f) * shimmer;
            Vector2 edgePos = screenCenter + ang.ToRotationVector2() * (r + 5f);

            sb.Draw(needle, edgePos, null, EffectDrawing.Emission(deepGreen, 0.42f * shimmer * appear),
                ang, needleOrigin, new Vector2(rayLen / needle.Width, (rayThick * 1.5f) / needle.Height), SpriteEffects.None, 0f);
            sb.Draw(needle, edgePos, null, EffectDrawing.Emission(neonGreen, 0.48f * shimmer * appear),
                ang, needleOrigin, new Vector2((rayLen * 0.80f) / needle.Width, rayThick / needle.Height), SpriteEffects.None, 0f);
            sb.Draw(needle, edgePos, null, EffectDrawing.Emission(paleCore, 0.34f * shimmer * appear),
                ang, needleOrigin, new Vector2((rayLen * 0.52f) / needle.Width, (rayThick * 0.35f) / needle.Height), SpriteEffects.None, 0f);
        }

        // Мягкое внешнее зелёное свечение по ободу (не затекает в чёрное нутро)
        const int glowSegs = 18;
        float spreadW = 92f;
        float layerR = r + 6f + spreadW * 0.48f;
        float segLen = (MathHelper.TwoPi * layerR / glowSegs) * 1.42f;
        for (int s = 0; s < glowSegs; s++)
        {
            float ang = _rotation * 0.4f + s * (MathHelper.TwoPi / glowSegs);
            Vector2 glowPos = screenCenter + ang.ToRotationVector2() * layerR;
            sb.Draw(ribbon, glowPos, null, EffectDrawing.Emission(neonGreen, 0.32f * appear),
                ang + MathHelper.PiOver2, ribbon.Size() * 0.5f,
                new Vector2(segLen / ribbon.Width, spreadW / ribbon.Height), SpriteEffects.None, 0f);
        }

        // 2. Внутренняя область — ИСКЛЮЧИТЕЛЬНО ЧЁРНАЯ
        EffectDrawing.DrawSolidCircle(sb, screenCenter, r - 3f, Color.Black * appear);

        // 3. Шейдерный зелёный алхимический обод и печати поверх ЧБ
        EffectDrawing.DrawDemonicHexSeal(
            sb, screenCenter, r * 0.96f, _rotation * 1.15f,
            0.82f * appear, neonGreen, paleCore,
            blackOuterRing: false, includePentagram: true, transformMatrix: targetTransform
        );

        sb.Draw(runeRing, screenCenter, null, EffectDrawing.Emission(neonGreen, 0.88f * appear),
            -_rotation * 1.45f, runeRing.Size() * 0.5f, ((r + 5f) * 2.08f) / runeRing.Width, SpriteEffects.None, 0f);

        EffectDrawing.DrawExactHazardRing(
            sb, Projectile.Center, r, 7.5f,
            _rotation, appear, armed: true, darkEmerald, neonGreen, paleCore, targetTransform
        );

        EffectDrawing.DrawRunicArc(
            sb, screenCenter, "SANCTUM ",
            r + 20f, -_rotation * 1.5f,
            15f, 2.6f, Color.Black, deepGreen, neonGreen, 0.95f * appear,
            fullCircle: true, outwardRaysIntensity: 0.40f
        );

        // 4. Таймер обратного отсчёта (12.0 -> 0.0) прямо над персонажем
        Player lp = Main.LocalPlayer;
        if (lp is not null && lp.active && !lp.dead)
        {
            string timerText = _secondsLeft.ToString("0.0");
            DynamicSpriteFont font = FontAssets.DeathText.Value;
            Vector2 textSize = font.MeasureString(timerText);
            bool urgent = _secondsLeft <= 3.0f;
            float scale = 0.74f + (urgent ? 0.14f * (0.5f + 0.5f * MathF.Sin(time * 24f)) : 0f);
            Color textColor = urgent
                ? Color.Lerp(new Color(255, 55, 55), new Color(255, 235, 80), 0.5f + 0.5f * MathF.Sin(time * 22f))
                : neonGreen;

            Vector2 drawPos = lp.Top - Main.screenPosition + new Vector2(0f, -48f);
            Utils.DrawBorderStringFourWay(
                sb, font, timerText, drawPos.X, drawPos.Y,
                textColor, Color.Black, textSize * 0.5f, scale
            );
        }
    }
}

// ============================================================================
// 6. АТАКА 3B: Кинематографичный гигантский шейдерный глаз (5 атак)
//    - Полный набор EffectDrawing: DrawOccultWatcherEye + DrawPerspectiveAlchemicalCircle
//      + DrawAccretionVortex + DrawSapphireRays + DrawDemonicHexSeal + DrawAlchemicalBeam
//      + DrawCrimsonLightning + DrawUltraHDLightningCluster + DrawSharpCrossFlare
//    - Прямой угол (±10°): полуширина 78px, лок 14 тиков -> резкий рывок перпендикулярно ВСЕГДА уходит
//    - Диагональ (~45°): полуширина раздувается до 218px, лок 9 тиков -> почти гарантированный хит
// ============================================================================
public sealed class DesperateCardinalGiantEyeProjectile : ModProjectile, IDeferredColoredVisual
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";
    public int ColoredDrawOrder => 16;

    private const int TrackTicks = 34;     // Было 28 (+6 тиков зарядки)
    private const int FireTicks = 14;
    private const int FadeTicks = 9;
    private const float BeamLength = 2350f;

    private int _age;
    private float _aimAngle;
    private float _diagFactor;
    private float _beamHalfWidth = 64f;    // Было 78f
    private int _lockDuration = 20;        // Было 14
    private bool _locked;

    private int TargetIndex => (int)Projectile.ai[0];

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 3000;
    }

    public override void SetDefaults()
    {
        Projectile.width = 56;
        Projectile.height = 56;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 115;
        Projectile.alpha = 255;
    }

    public override bool ShouldUpdatePosition() => false;

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(_age);
        writer.Write(_aimAngle);
        writer.Write(_diagFactor);
        writer.Write(_beamHalfWidth);
        writer.Write(_lockDuration);
        writer.Write(_locked);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        _age = reader.ReadInt32();
        _aimAngle = reader.ReadSingle();
        _diagFactor = reader.ReadSingle();
        _beamHalfWidth = reader.ReadSingle();
        _lockDuration = reader.ReadInt32();
        _locked = reader.ReadBoolean();
    }

    private void RecomputeAngleGeometry(float angle)
    {
        _aimAngle = angle;
        float diagRaw = MathF.Abs(MathF.Sin(2f * angle));
        _diagFactor = MathHelper.SmoothStep(0.28f, 0.86f, diagRaw);
        _beamHalfWidth = MathHelper.Lerp(64f, 178f, _diagFactor);              // Было 78..218 (~на 18% уже)
        _lockDuration = (int)MathF.Round(MathHelper.Lerp(20f, 13f, _diagFactor)); // Было 14..9 (+4..6 тиков телеграфа)
    }

    public override void AI()
    {
        _age++;

        int targetIdx = TargetIndex;
        Player? target = targetIdx >= 0 && targetIdx < Main.maxPlayers && Main.player[targetIdx].active
            ? Main.player[targetIdx]
            : null;

        if (_age <= TrackTicks)
        {
            if (target is not null)
            {
                float rawAngle = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX).ToRotation();
                RecomputeAngleGeometry(rawAngle);
            }

            if (!Main.dedServ && Main.rand.NextBool(2))
            {
                Vector2 offset = Main.rand.NextVector2CircularEdge(140f, 140f);
                Dust d = Dust.NewDustPerfect(
                    Projectile.Center + offset,
                    _diagFactor > 0.45f ? DustID.CrimsonTorch : DustID.GoldFlame,
                    -offset / 11f,
                    Alpha: 25,
                    Scale: Main.rand.NextFloat(1.4f, 2.3f)
                );
                d.noGravity = true;
            }

            if (_age == TrackTicks)
            {
                _locked = true;
                Projectile.netUpdate = true;
                if (!Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item29 with { Pitch = _diagFactor > 0.5f ? -0.35f : 0.45f, Volume = 1.0f }, Projectile.Center);
            }
            return;
        }

        int fireStart = TrackTicks + _lockDuration;
        int fireEnd = fireStart + FireTicks;
        int totalEnd = fireEnd + FadeTicks;

        if (_age == fireStart)
        {
            Vector2 dir = _aimAngle.ToRotationVector2();
            Color waveGlow = Color.Lerp(new Color(255, 198, 72), new Color(245, 22, 58), _diagFactor);

            MestarienMestari.PulseCamera(Projectile.Center, dir, 21f + 10.5f * _diagFactor, 15f, 20);
            EffectDrawing.SpawnParallaxNeedleWave(
                Projectile.Center, 36, 13f, 38f,
                waveGlow, Color.White, drag: 0.90f, minLife: 18, maxLife: 32,
                lengthScale: 1.55f, coneAngle: _aimAngle, coneSpread: 0.78f
            );

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = _diagFactor > 0.5f ? -0.48f : -0.18f, Volume = 1.25f }, Projectile.Center);
                ScreenPostProcessSystem.TriggerFisheye(Projectile.Center, strength: -(0.50f + 0.26f * _diagFactor), radius: 1.25f, decay: 0.085f);
                ScreenPostProcessSystem.TriggerPixelSort(Projectile.Center, strength: 1.0f, angle: _aimAngle, threshold: 0.10f, streakLength: 0.27f, decay: 0.11f);
                ScreenPostProcessSystem.TriggerNuclearBw(Projectile.Center, strength: 1.0f, contrast: 7.0f, flashBoost: 0.36f, decay: 0.16f);
                ScreenPostProcessSystem.RequestSoftScreenFlash(waveGlow, peakAlpha: 0.26f, fadeInTicks: 2, fadeOutTicks: 15, worldCenter: Projectile.Center);

                for (int k = 0; k < 22; k++)
                {
                    Vector2 vel = (-dir).RotatedByRandom(0.85f) * Main.rand.NextFloat(9f, 24f);
                    Dust d = Dust.NewDustPerfect(
                        Projectile.Center,
                        k % 2 == 0 ? DustID.GoldFlame : DustID.CrimsonTorch,
                        vel, Alpha: 20, Scale: Main.rand.NextFloat(1.5f, 2.5f)
                    );
                    d.noGravity = true;
                }
            }
        }
        else if (!Main.dedServ && _age > fireStart && _age < fireEnd)
        {
            Vector2 dir = _aimAngle.ToRotationVector2();
            Vector2 perp = new(-dir.Y, dir.X);
            for (int k = 0; k < 4; k++)
            {
                Vector2 p = Projectile.Center + dir * Main.rand.NextFloat(40f, 1100f)
                    + perp * Main.rand.NextFloat(-_beamHalfWidth, _beamHalfWidth);
                Dust d = Dust.NewDustPerfect(p, _diagFactor > 0.45f ? DustID.CrimsonTorch : DustID.GoldFlame,
                    dir * Main.rand.NextFloat(22f, 36f), Alpha: 25, Scale: Main.rand.NextFloat(1.4f, 2.3f));
                d.noGravity = true;
            }
        }

        if (_age >= totalEnd)
            Projectile.Kill();
    }

    public override bool CanHitPlayer(Player target)
    {
        int fireStart = TrackTicks + _lockDuration;
        return _age >= fireStart && _age < fireStart + FireTicks;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        int fireStart = TrackTicks + _lockDuration;
        if (_age < fireStart || _age >= fireStart + FireTicks)
            return false;

        Vector2 dir = _aimAngle.ToRotationVector2();
        Vector2 perp = new(-dir.Y, dir.X);
        Vector2 rel = targetHitbox.Center.ToVector2() - Projectile.Center;

        float along = Vector2.Dot(rel, dir);
        if (along < -24f || along > BeamLength)
            return false;

        float playerHalfExtent = MathF.Abs(perp.X) * (targetHitbox.Width * 0.5f)
            + MathF.Abs(perp.Y) * (targetHitbox.Height * 0.5f);

        float grace = MathHelper.Lerp(8f, 0f, _diagFactor);
        float perpDist = MathF.Abs(Vector2.Dot(rel, perp));
        return perpDist <= (_beamHalfWidth + playerHalfExtent - grace);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (MestarienScenePass.IsDeferredToColoredPass)
            return false;

        DrawColoredPass(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix, onWhiteBackdrop: false);
        return false;
    }

    public void DrawColoredPass(SpriteBatch sb, Matrix targetTransform, bool onWhiteBackdrop)
    {
        Vector2 startScreen = Projectile.Center - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        Vector2 dir = _aimAngle.ToRotationVector2();
        Vector2 perp = new(-dir.Y, dir.X);
        Vector2 endWorld = Projectile.Center + dir * BeamLength;
        Vector2 endScreen = endWorld - Main.screenPosition;

        int fireStart = TrackTicks + _lockDuration;
        int fireEnd = fireStart + FireTicks;
        bool firing = _age >= fireStart;

        float open = _age < 12
            ? MathHelper.SmoothStep(0f, 1f, _age / 12f)
            : (_age >= fireEnd ? Math.Clamp(1f - (_age - fireEnd) / (float)FadeTicks, 0f, 1f) : 1f);
        float chargeT = firing ? 1f : Math.Clamp(_age / (float)fireStart, 0f, 1f);

        Color obsidian = new(16, 2, 8);
        Color primary = Color.Lerp(new Color(255, 186, 52), new Color(245, 20, 52), _diagFactor);
        Color accent = Color.Lerp(new Color(255, 224, 118), new Color(255, 92, 68), _diagFactor);
        Color core = new(255, 250, 240);

        Texture2D ribbon = EffectDrawing.SoftBeamRibbon;
        Texture2D ray = EffectDrawing.ElongatedNeedleRay;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D shock = EffectDrawing.SoftShockwaveRing;
        Vector2 rayOrigin = new(0f, ray.Height * 0.5f);

        // 1. Телеграф точной ширины зоны поражения (ElongatedNeedleRay + SoftBeamRibbon)
        if (!firing)
        {
            float lockProgress = _locked ? (_age - TrackTicks) / (float)Math.Max(1, _lockDuration) : 0f;
            float pulse = _locked ? (0.80f + 0.20f * MathF.Sin(time * 48f)) : (0.72f + 0.28f * MathF.Sin(time * 18f));
            float fillAlpha = (_locked ? MathHelper.Lerp(0.18f, 0.36f, lockProgress) : (0.12f + 0.12f * _diagFactor)) * pulse * open;

            // Мягкая внутренняя полоса зоны поражения 1:1 к хитбоксу
            sb.Draw(ribbon, startScreen, null, EffectDrawing.Emission(primary, fillAlpha),
                _aimAngle, new Vector2(0f, ribbon.Height * 0.5f),
                new Vector2(BeamLength / ribbon.Width, (_beamHalfWidth * 2.15f) / ribbon.Height), SpriteEffects.None, 0f);

            // Резкие рельсы границ хитбокса
            float railThick = _locked ? 11f : 6.5f;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 railStart = startScreen + perp * (side * _beamHalfWidth);
                sb.Draw(ray, railStart, null, EffectDrawing.Emission(_locked ? core : accent, (0.65f + 0.35f * chargeT) * pulse * open),
                    _aimAngle, rayOrigin, new Vector2(BeamLength / ray.Width, railThick / ray.Height), SpriteEffects.None, 0f);
            }

            // Сходящиеся к центру линии обратного отсчёта при фиксации
            if (_locked)
            {
                float inward = _beamHalfWidth * (1f - lockProgress);
                for (int side = -1; side <= 1; side += 2)
                {
                    sb.Draw(ray, startScreen + perp * (side * inward), null, EffectDrawing.Emission(core, 0.90f * open),
                        _aimAngle, rayOrigin, new Vector2(BeamLength / ray.Width, 6f / ray.Height), SpriteEffects.None, 0f);
                }
            }
        }
        // 2. Мощный шейдерный fake-3D цилиндр DrawAlchemicalBeam + CrimsonLightning + HD-молнии по краям
        else
        {
            float fireT = Math.Clamp((_age - fireStart) / (float)(FireTicks + FadeTicks), 0f, 1f);
            float beamScale = _age < fireEnd
                ? Math.Clamp((_age - fireStart + 2) / 4f, 0.45f, 1f)
                : Math.Clamp(1f - (_age - fireEnd) / (float)FadeTicks, 0f, 1f);
            float beamAlpha = beamScale;

            // DrawAlchemicalBeam даёт ядро ~1.42x widthPx, поэтому делим полную ширину на 1.42 для совпадения 1:1 с хитбоксом
            float shaderWidth = (_beamHalfWidth * 2f / 1.42f) * beamScale;

            EffectDrawing.DrawAlchemicalBeam(
                sb: sb,
                startWorld: Projectile.Center + dir * 10f,
                directionAngle: _aimAngle,
                lengthPx: BeamLength,
                widthPx: shaderWidth,
                time: time,
                seed: Projectile.whoAmI * 3.91f,
                darkColor: obsidian,
                primaryColor: primary,
                coreColor: core,
                opacity: beamAlpha,
                scrollSpeed: 11.2f,
                drawNozzleBloom: false,
                transformMatrix: targetTransform
            );

            EffectDrawing.DrawCrimsonLightning(
                Projectile.Center, endWorld, fireT, Projectile.whoAmI * 2.71f,
                intensity: (1.4f + 0.7f * _diagFactor) * beamAlpha,
                blackMode: false, tint: core, transformMatrix: targetTransform
            );

            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 edgeShift = perp * (side * _beamHalfWidth * 0.85f * beamScale);
                EffectDrawing.DrawUltraHDLightningCluster(
                    sb, startScreen + edgeShift, endScreen + edgeShift,
                    time * 1.7f + side, opacity: 0.88f * beamAlpha,
                    darkColor: obsidian, crimsonColor: accent, coreColor: core, sagPx: 0f
                );
            }

            EffectDrawing.DrawSharpCrossFlare(
                startScreen, _aimAngle, fireT,
                maxLengthPx: 320f + 120f * _diagFactor, maxThicknessPx: 30f,
                darkColor: obsidian, glowColor: primary, coreColor: core, opacity: beamAlpha, crossRatio: 0.82f
            );
        }

        // 3. Кинематографичный 2.5D портал-ускоритель + аккреционный вихрь + гигантский глаз поверх стыка
        float portalR = MathHelper.Lerp(78f, 128f, open) * (1f + 0.25f * _diagFactor);

        EffectDrawing.DrawAccretionVortex(
            worldCenter: Projectile.Center,
            diameterPx: portalR * 2.35f,
            intensity: (0.95f + 0.65f * chargeT) * open,
            suctionSpeed: 5.5f + 5.0f * chargeT,
            darkColor: obsidian, primaryColor: primary, coreColor: core,
            transformMatrix: targetTransform
        );

        EffectDrawing.DrawSapphireRays(
            sb, startScreen, portalR * 3.6f, time * 1.4f + Projectile.whoAmI,
            obsidian, primary, core, (0.95f + 0.85f * chargeT) * open,
            rayDensity: 1.55f, coreRadius: 0.18f, transformMatrix: targetTransform
        );

        EffectDrawing.DrawPerspectiveAlchemicalCircle(
            sb, startScreen, portalR, _aimAngle, time * 2.6f, open,
            obsidian, primary, accent, foreshorten: 0.36f,
            flashProgress: firing ? Math.Clamp(1f - (_age - fireStart) / 14f, 0f, 1f) : 0f,
            isFrontRing: false
        );

        EffectDrawing.DrawOccultWatcherEye(
            sb, startScreen,
            sizePx: (132f + 38f * _diagFactor) * (firing ? 1.12f : 1f),
            lookAngle: _aimAngle,
            openProgress: open,
            chargeProgress: _locked ? 1f : chargeT * 0.75f,
            opacity: open,
            darkColor: obsidian, crimsonColor: primary, goldColor: accent, coreColor: core
        );

        if (firing)
        {
            float beamScale = _age < fireEnd ? 1f : Math.Clamp(1f - (_age - fireEnd) / (float)FadeTicks, 0f, 1f);
            EffectDrawing.DrawPerspectiveAlchemicalCircle(
                sb, startScreen + dir * 28f, portalR * 0.85f * beamScale, _aimAngle, -time * 3.4f, open,
                obsidian, accent, core, foreshorten: 0.36f, flashProgress: 0f, isFrontRing: true
            );

            float waveT = Math.Clamp((_age - fireStart) / 18f, 0f, 1f);
            if (waveT < 1f)
            {
                sb.Draw(bloom, startScreen, null, EffectDrawing.Emission(core, (1f - waveT) * 0.90f),
                    0f, bloom.Size() * 0.5f, MathHelper.Lerp(90f, 320f, waveT) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(shock, startScreen, null, EffectDrawing.Emission(primary, (1f - waveT) * 0.95f),
                    _aimAngle, shock.Size() * 0.5f, MathHelper.Lerp(50f, 340f, waveT) / shock.Width, SpriteEffects.None, 0f);
            }
        }
        else
        {
            EffectDrawing.DrawRunicArc(
                sb, startScreen, _diagFactor > 0.45f ? "SEVER " : "AXIS ",
                portalR * 1.08f, time * 1.9f + Projectile.whoAmI,
                19f, 3.2f, obsidian, primary, accent, 0.92f * open,
                fullCircle: true, outwardRaysIntensity: 0.50f
            );
        }
    }
}
// ============================================================================
// 1B. АТАКА 1: Концентрические овальные тёмно-алые шейдерные лазеры вокруг босса
//     ai[0] = boss whoAmI, ai[1] = 0 (внутренний овал 430x305) / 1 (внешний овал 695x485)
// ============================================================================
public sealed class DesperateOvalLaserRingProjectile : ModProjectile, IDeferredColoredVisual
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";
    public int ColoredDrawOrder => 11; // Под радиальными лучами, чтобы тёмно-алые овалы задавали чёткий коридор

    private const int TelegraphTicks = 52;
    private const float HitboxHalfThickness = 15f;

    private bool IsOuter => Projectile.ai[1] > 0.5f;
    private float RadiusX => IsOuter ? 695f : 430f;
    private float RadiusY => IsOuter ? 485f : 305f;

    private int _age;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 3000;
    }

    public override void SetDefaults()
    {
        Projectile.width = 32;
        Projectile.height = 32;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 600;
        Projectile.alpha = 255;
    }

    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        int bossIdx = (int)Projectile.ai[0];
        if (bossIdx < 0 || bossIdx >= Main.maxNPCs
            || !Main.npc[bossIdx].active
            || Main.npc[bossIdx].ModNPC is not MestarienMestari boss
            || boss.DesperateSubStage != MestarienMestari.AstrolabeSubStage.Attack1_EyePocketBarrage)
        {
            Projectile.Kill();
            return;
        }

        _age++;
        Projectile.Center = boss.DesperateArenaCenter;

        if (_age == TelegraphTicks && !IsOuter && !Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.35f, Volume = 0.95f }, Projectile.Center);
            MestarienMestari.PulseCamera(Projectile.Center, Vector2.UnitY, 9f, 12f, 12);
        }

        if (!Main.dedServ && _age >= TelegraphTicks && _age % 2 == 0)
        {
            float ang = Main.rand.NextFloat(MathHelper.TwoPi);
            Vector2 pos = Projectile.Center + new Vector2(MathF.Cos(ang) * RadiusX, MathF.Sin(ang) * RadiusY);
            Vector2 tangent = new Vector2(-MathF.Sin(ang) * RadiusX, MathF.Cos(ang) * RadiusY).SafeNormalize(Vector2.UnitX) * (IsOuter ? -1f : 1f);
            Dust d = Dust.NewDustPerfect(pos, DustID.CrimsonTorch, tangent * Main.rand.NextFloat(6f, 13f), Alpha: 35, Scale: Main.rand.NextFloat(1.3f, 2.0f));
            d.noGravity = true;
        }
    }

    public override bool CanHitPlayer(Player target) => _age >= TelegraphTicks;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (_age < TelegraphTicks)
            return false;

        Vector2 p = targetHitbox.Center.ToVector2() - Projectile.Center;
        float rx = RadiusX;
        float ry = RadiusY;

        // Точная оценка расстояния от точки до контура эллипса через нормализованный градиент
        float nx = p.X / rx;
        float ny = p.Y / ry;
        float normLen = MathF.Sqrt(nx * nx + ny * ny);
        if (normLen < 0.1f)
            return false;

        Vector2 grad = new(p.X / (rx * rx), p.Y / (ry * ry));
        float gradLen = grad.Length();
        if (gradLen <= 0.0001f)
            return false;

        float approxDist = MathF.Abs(normLen - 1f) * normLen / gradLen;
        float playerRadius = Math.Min(targetHitbox.Width, targetHitbox.Height) * 0.40f;
        return approxDist <= HitboxHalfThickness + playerRadius;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (MestarienScenePass.IsDeferredToColoredPass)
            return false;

        DrawColoredPass(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix, onWhiteBackdrop: false);
        return false;
    }

    public void DrawColoredPass(SpriteBatch sb, Matrix targetTransform, bool onWhiteBackdrop)
    {
        float time = Main.GlobalTimeWrappedHourly;
        bool armed = _age >= TelegraphTicks;
        float appear = Math.Clamp(_age / 14f, 0f, 1f);
        float igniteT = armed ? Math.Clamp((_age - TelegraphTicks) / 10f, 0f, 1f) : 0f;

        // Глубокий тёмно-алый / артериальный спектр (темнее и контрастнее ярких радиальных лазеров)
        Color abyssDark = new(12, 1, 4);
        Color deepBlood = new(118, 6, 20);
        Color arterialScarlet = new(215, 16, 42);
        Color hotEdge = new(255, 118, 128);

        const int segs = 72;
        Span<Vector2> loopPts = stackalloc Vector2[segs + 1];
        float rx = RadiusX;
        float ry = RadiusY;

        for (int i = 0; i <= segs; i++)
        {
            float ang = (i / (float)segs) * MathHelper.TwoPi;
            loopPts[i] = Projectile.Center + new Vector2(MathF.Cos(ang) * rx, MathF.Sin(ang) * ry);
        }

        if (!armed)
        {
            float charge = _age / (float)TelegraphTicks;
            float pulse = 0.72f + 0.28f * MathF.Sin(time * (16f + charge * 26f));
            EffectDrawing.DrawCurvedRibbonMesh(
                worldPoints: loopPts,
                maxWidthPx: MathHelper.Lerp(8f, 18f, charge),
                darkColor: abyssDark,
                primaryColor: deepBlood,
                coreColor: arterialScarlet,
                scrollSpeed: IsOuter ? -2.2f : 2.2f,
                turbulence: 0.45f,
                opacity: (0.28f + 0.48f * charge) * pulse * appear,
                taperStart: false,
                taperEnd: false,
                transformMatrix: targetTransform
            );
            return;
        }

        // 1. Плотная тёмная обсидианово-кровавая шейдерная лента (ScrollRibbon.fx)
        float widthBase = MathHelper.Lerp(16f, 44f, igniteT) * (0.95f + 0.05f * MathF.Sin(time * 20f));
        EffectDrawing.DrawCurvedRibbonMesh(
            worldPoints: loopPts,
            maxWidthPx: widthBase * 1.45f,
            darkColor: abyssDark,
            primaryColor: abyssDark,
            coreColor: deepBlood,
            scrollSpeed: IsOuter ? -3.4f : 3.4f,
            turbulence: 0.55f,
            opacity: 0.94f,
            taperStart: false,
            taperEnd: false,
            transformMatrix: targetTransform
        );

        // 2. Артериально-алый энергетический поток поверх тёмной основы
        EffectDrawing.DrawCurvedRibbonMesh(
            worldPoints: loopPts,
            maxWidthPx: widthBase,
            darkColor: deepBlood,
            primaryColor: arterialScarlet,
            coreColor: hotEdge,
            scrollSpeed: IsOuter ? -6.8f : 6.8f,
            turbulence: 0.92f,
            opacity: 0.96f,
            taperStart: false,
            taperEnd: false,
            transformMatrix: targetTransform
        );

        // 3. Трескучие багровые разряды HD-молний вдоль овального контура
        const int arcCount = 12;
        float tickSeed = MathF.Floor(time * 18f);
        for (int a = 0; a < arcCount; a++)
        {
            int idx0 = (a * segs) / arcCount;
            int idx1 = ((a + 1) * segs) / arcCount;
            Vector2 p0 = loopPts[idx0] - Main.screenPosition;
            Vector2 p1 = loopPts[idx1] - Main.screenPosition;

            EffectDrawing.DrawUltraHDLightning(
                sb: sb,
                startScreenPos: p0,
                endScreenPos: p1,
                seed: tickSeed * 3.1f + a * 11.7f + (IsOuter ? 41f : 0f),
                thicknessPx: 3.4f,
                maxDisplacementPx: 14f,
                opacity: 0.78f * igniteT,
                darkShadowColor: abyssDark,
                primaryGlowColor: arterialScarlet,
                coreColor: hotEdge,
                spawnBranches: false
            );
        }
    }
}

// ============================================================================
// 7. АТАКА 4: Центральный глаз в боссе — 8 очень быстрых залпов в игрока
//    Игрок обязан держать дистанцию и высокую вертикальную скорость полёта
// ============================================================================
public sealed class DesperateCenterRapidEyeProjectile : ModProjectile, IDeferredColoredVisual
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";
    public int ColoredDrawOrder => 17;

    public const int OpenTicks = 24;
    public const int ShotCount = 8;
    public const int ShotTrackTicks = 6;   // Быстрый доворот на игрока
    public const int ShotLockTicks = 6;    // Жёсткий лок угла -> рывок вверх/вниз на дистанции уходит чисто
    public const int ShotFireTicks = 7;    // Молниеносный удар лазером
    public const int ShotCycleTicks = ShotTrackTicks + ShotLockTicks + ShotFireTicks; // 19 тиков на залп
    public const int TotalAttack4Ticks = OpenTicks + ShotCount * ShotCycleTicks + 18; // 194 тика

    private const float BeamLength = 2400f;
    private const float BeamVisualWidth = 56f;
    private const float BeamHitboxWidth = 34f;

    private int _age;
    private float _aimAngle;
    private int _currentShotIndex = -1;
    private bool _locked;

    private int TargetIndex => (int)Projectile.ai[0];
    private int BossIndex => (int)Projectile.ai[1];

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 3200;
    }

    public override void SetDefaults()
    {
        Projectile.width = 84;
        Projectile.height = 84;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = TotalAttack4Ticks + 10;
        Projectile.alpha = 255;
    }

    public override bool ShouldUpdatePosition() => false;

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(_age);
        writer.Write(_aimAngle);
        writer.Write(_currentShotIndex);
        writer.Write(_locked);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        _age = reader.ReadInt32();
        _aimAngle = reader.ReadSingle();
        _currentShotIndex = reader.ReadInt32();
        _locked = reader.ReadBoolean();
    }

    public override void AI()
    {
        int bossIdx = BossIndex;
        if (bossIdx < 0 || bossIdx >= Main.maxNPCs
            || !Main.npc[bossIdx].active
            || Main.npc[bossIdx].ModNPC is not MestarienMestari boss
            || boss.DesperateSubStage != MestarienMestari.AstrolabeSubStage.Attack4_CenterEyeRapidVolley)
        {
            Projectile.Kill();
            return;
        }

        _age++;
        Projectile.Center = boss.DesperateArenaCenter;

        int targetIdx = TargetIndex;
        Player? target = targetIdx >= 0 && targetIdx < Main.maxPlayers && Main.player[targetIdx].active
            ? Main.player[targetIdx]
            : null;

        // 1. Раскрытие глаза в центре босса (0..23 тик)
        if (_age < OpenTicks)
        {
            if (target is not null)
                _aimAngle = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX).ToRotation();
            return;
        }

        int volleyElapsed = _age - OpenTicks;
        int shotIdx = volleyElapsed / ShotCycleTicks;
        if (shotIdx >= ShotCount)
        {
            _locked = false;
            return;
        }

        int local = volleyElapsed % ShotCycleTicks;
        _currentShotIndex = shotIdx;

        // 2. Быстрое наведение (тики 0..5 цикла)
        if (local < ShotTrackTicks)
        {
            _locked = false;
            if (target is not null)
                _aimAngle = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX).ToRotation();
        }
        // 3. Фиксация угла (тик 6)
        else if (local == ShotTrackTicks)
        {
            _locked = true;
            Projectile.netUpdate = true;
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.25f + shotIdx * 0.08f, Volume = 0.85f }, Projectile.Center);
        }
        // 4. Момент выстрела (тик 12)
        else if (local == ShotTrackTicks + ShotLockTicks)
        {
            Vector2 dir = _aimAngle.ToRotationVector2();
            bool isFinaleShot = shotIdx == ShotCount - 1;

            MestarienMestari.PulseCamera(Projectile.Center, dir, isFinaleShot ? 22f : 12.5f, 14f, isFinaleShot ? 16 : 9);

            EffectDrawing.SpawnParallaxNeedleWave(
                epicenterWorld: Projectile.Center,
                count: isFinaleShot ? 34 : 18,
                minSpeed: 14f,
                maxSpeed: 38f,
                glowColor: isFinaleShot ? new Color(255, 206, 76) : new Color(245, 22, 58),
                coreColor: Color.White,
                drag: 0.90f,
                minLife: 14,
                maxLife: 24,
                lengthScale: isFinaleShot ? 1.50f : 1.15f,
                coneAngle: _aimAngle,
                coneSpread: 0.55f
            );

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.15f + shotIdx * 0.06f, Volume = 1.10f }, Projectile.Center);
                ScreenPostProcessSystem.TriggerFisheye(Projectile.Center, strength: isFinaleShot ? -0.58f : -0.34f, radius: 1.18f, decay: 0.14f);
                ScreenPostProcessSystem.TriggerPixelSort(Projectile.Center, strength: isFinaleShot ? 1.0f : 0.88f, angle: _aimAngle, threshold: 0.12f, streakLength: isFinaleShot ? 0.28f : 0.20f, decay: 0.18f);

                if (shotIdx % 2 == 1 || isFinaleShot)
                {
                    ScreenPostProcessSystem.TriggerNuclearBw(
                        worldCenter: Projectile.Center,
                        strength: isFinaleShot ? 1.0f : 0.72f,
                        contrast: isFinaleShot ? 7.2f : 5.6f,
                        flashBoost: 0.30f,
                        decay: 0.24f
                    );
                }

                for (int k = 0; k < 14; k++)
                {
                    Vector2 vel = dir.RotatedByRandom(0.45f) * Main.rand.NextFloat(14f, 32f);
                    Dust d = Dust.NewDustPerfect(Projectile.Center, k % 2 == 0 ? DustID.CrimsonTorch : DustID.GoldFlame, vel, Alpha: 20, Scale: Main.rand.NextFloat(1.4f, 2.3f));
                    d.noGravity = true;
                }
            }
        }

        Lighting.AddLight(Projectile.Center, new Vector3(1.4f, 0.20f, 0.35f));
    }

    private bool IsCurrentlyFiring(out float fireT)
    {
        fireT = 0f;
        if (_age < OpenTicks)
            return false;

        int volleyElapsed = _age - OpenTicks;
        int shotIdx = volleyElapsed / ShotCycleTicks;
        if (shotIdx >= ShotCount)
            return false;

        int local = volleyElapsed % ShotCycleTicks;
        int fireStart = ShotTrackTicks + ShotLockTicks;
        if (local < fireStart)
            return false;

        fireT = (local - fireStart) / (float)ShotFireTicks;
        return true;
    }

    public override bool CanHitPlayer(Player target) => IsCurrentlyFiring(out float fireT) && fireT < 0.85f;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (!IsCurrentlyFiring(out float fireT) || fireT >= 0.85f)
            return false;

        Vector2 start = Projectile.Center;
        Vector2 end = start + _aimAngle.ToRotationVector2() * BeamLength;
        float cp = 0f;
        return Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(),
            targetHitbox.Size(),
            start,
            end,
            BeamHitboxWidth,
            ref cp
        );
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (MestarienScenePass.IsDeferredToColoredPass)
            return false;

        DrawColoredPass(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix, onWhiteBackdrop: false);
        return false;
    }

    public void DrawColoredPass(SpriteBatch sb, Matrix targetTransform, bool onWhiteBackdrop)
    {
        Vector2 screenCenter = Projectile.Center - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        float open = Math.Clamp(_age / 14f, 0f, 1f);

        Color obsidian = new(14, 2, 8);
        Color crimson = new(245, 20, 56);
        Color gold = new(255, 204, 74);
        Color core = new(255, 248, 244);

        Texture2D ray = EffectDrawing.ElongatedNeedleRay;
        Texture2D ribbon = EffectDrawing.SoftBeamRibbon;
        Texture2D shock = EffectDrawing.SoftShockwaveRing;
        Vector2 rayOrigin = new(0f, ray.Height * 0.5f);

        Vector2 dir = _aimAngle.ToRotationVector2();
        Vector2 endWorld = Projectile.Center + dir * BeamLength;
        Vector2 endScreen = endWorld - Main.screenPosition;

        bool firing = IsCurrentlyFiring(out float fireT);

        // 1. Алхимическая корона вокруг центрального глаза в боссе
        float haloR = MathHelper.Lerp(110f, 205f, open);
        EffectDrawing.DrawAccretionVortex(
            worldCenter: Projectile.Center,
            diameterPx: haloR * 2.15f,
            intensity: (firing ? 1.45f : 0.95f) * open,
            suctionSpeed: firing ? 8.5f : 5.0f,
            darkColor: obsidian, primaryColor: crimson, coreColor: gold,
            transformMatrix: targetTransform
        );

        EffectDrawing.DrawSapphireRays(
            sb, screenCenter, haloR * 3.1f, time * 1.8f,
            obsidian, crimson, core, (firing ? 1.65f : 0.90f) * open,
            rayDensity: 1.55f, coreRadius: 0.16f, transformMatrix: targetTransform
        );

        EffectDrawing.DrawDemonicHexSeal(
            sb, screenCenter, haloR, time * 1.15f,
            0.88f * open, crimson, gold,
            blackOuterRing: false, includePentagram: true, transformMatrix: targetTransform
        );

        EffectDrawing.DrawRunicArc(
            sb, screenCenter, "VERDICT ",
            haloR * 1.14f, -time * 1.9f,
            22f, 3.6f, obsidian, crimson, gold, 0.90f * open,
            fullCircle: true, outwardRaysIntensity: 0.65f
        );

        // 2. Телеграф или молниеносный шейдерный луч
        if (_age >= OpenTicks && _currentShotIndex < ShotCount)
        {
            if (!firing)
            {
                float pulse = _locked ? (0.82f + 0.18f * MathF.Sin(time * 55f)) : 0.72f;
                float thick = _locked ? 22f : 11f;

                sb.Draw(ribbon, screenCenter, null, EffectDrawing.Emission(crimson, (_locked ? 0.34f : 0.18f) * pulse),
                    _aimAngle, new Vector2(0f, ribbon.Height * 0.5f),
                    new Vector2(BeamLength / ribbon.Width, (BeamHitboxWidth * 1.65f) / ribbon.Height), SpriteEffects.None, 0f);
                sb.Draw(ray, screenCenter, null, EffectDrawing.Emission(_locked ? gold : crimson, 0.88f * pulse),
                    _aimAngle, rayOrigin, new Vector2(BeamLength / ray.Width, thick / ray.Height), SpriteEffects.None, 0f);
                sb.Draw(ray, screenCenter, null, EffectDrawing.Emission(core, (_locked ? 0.96f : 0.55f) * pulse),
                    _aimAngle, rayOrigin, new Vector2(BeamLength / ray.Width, (thick * 0.36f) / ray.Height), SpriteEffects.None, 0f);
            }
            else
            {
                float beamAlpha = MathF.Pow(1f - fireT, 0.65f);
                float curW = BeamVisualWidth * (1f - fireT * 0.38f);

                EffectDrawing.DrawAlchemicalBeam(
                    sb: sb,
                    startWorld: Projectile.Center,
                    directionAngle: _aimAngle,
                    lengthPx: BeamLength,
                    widthPx: curW,
                    time: time,
                    seed: Projectile.whoAmI * 3.1f + _currentShotIndex * 5.7f,
                    darkColor: obsidian,
                    primaryColor: crimson,
                    coreColor: core,
                    opacity: beamAlpha,
                    scrollSpeed: 12.5f,
                    drawNozzleBloom: false,
                    transformMatrix: targetTransform
                );

                EffectDrawing.DrawCrimsonLightning(
                    Projectile.Center, endWorld, fireT, _currentShotIndex * 4.13f,
                    intensity: 1.55f * beamAlpha, blackMode: false, tint: core,
                    transformMatrix: targetTransform
                );

                EffectDrawing.DrawUltraHDLightningCluster(
                    sb, screenCenter, endScreen, time * 1.8f + _currentShotIndex,
                    opacity: 0.92f * beamAlpha, darkColor: obsidian, crimsonColor: gold, coreColor: core, sagPx: 0f
                );

                EffectDrawing.DrawSharpCrossFlare(
                    screenCenter, _aimAngle, fireT,
                    maxLengthPx: 300f, maxThicknessPx: 28f,
                    darkColor: obsidian, glowColor: crimson, coreColor: core, opacity: beamAlpha, crossRatio: 0.80f
                );

                sb.Draw(shock, screenCenter, null, EffectDrawing.Emission(gold, beamAlpha * 0.95f),
                    _aimAngle, shock.Size() * 0.5f, MathHelper.Lerp(60f, 340f, fireT) / shock.Width, SpriteEffects.None, 0f);
            }
        }

        // 3. Гигантский оккультный глаз прямо в центре босса
        EffectDrawing.DrawOccultWatcherEye(
            sb, screenCenter,
            sizePx: 215f * (firing ? 1.12f : 1f),
            lookAngle: _aimAngle,
            openProgress: open,
            chargeProgress: firing || _locked ? 1f : 0.72f,
            opacity: open,
            darkColor: obsidian, crimsonColor: crimson, goldColor: gold, coreColor: core
        );
    }
}
// ============================================================================
// 8. АТАКА 5A: Центральный моргающий глаз (зум -> закрытие века -> Чёрно-Красный мир -> отъезд)
// ============================================================================
public sealed class DesperateAttack5BlinkEyeProjectile : ModProjectile, IDeferredColoredVisual
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";
    public int ColoredDrawOrder => 18;

    private const int BlinkStart = 24;
    private const int BlinkClosed = 33;
    private const int BlinkOpenEnd = 44;
    private const int FadeEnd = 74;

    private int _age;
    private float _lookAngle;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2800;
    }

    public override void SetDefaults()
    {
        Projectile.width = 64;
        Projectile.height = 64;
        Projectile.hostile = false;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = FadeEnd + 6;
        Projectile.alpha = 255;
    }

    public override bool? CanDamage() => false;
    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        int bossIdx = (int)Projectile.ai[0];
        if (bossIdx < 0 || bossIdx >= Main.maxNPCs
            || !Main.npc[bossIdx].active
            || Main.npc[bossIdx].ModNPC is not MestarienMestari boss
            || boss.DesperateSubStage != MestarienMestari.AstrolabeSubStage.Attack5_ZoomBlinkAndDualGrid)
        {
            Projectile.Kill();
            return;
        }

        _age++;
        Projectile.Center = boss.DesperateArenaCenter;

        int targetIdx = (int)Projectile.ai[1];
        if (targetIdx >= 0 && targetIdx < Main.maxPlayers && Main.player[targetIdx].active)
            _lookAngle = (Main.player[targetIdx].Center - Projectile.Center).SafeNormalize(Vector2.UnitX).ToRotation();

        if (_age >= FadeEnd)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (MestarienScenePass.IsDeferredToColoredPass)
            return false;

        DrawColoredPass(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix, onWhiteBackdrop: false);
        return false;
    }

    public void DrawColoredPass(SpriteBatch sb, Matrix targetTransform, bool onWhiteBackdrop)
    {
        Vector2 screenCenter = Projectile.Center - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;

        float fadeOut = _age <= BlinkOpenEnd
            ? 1f
            : Math.Clamp(1f - (_age - BlinkOpenEnd) / (float)(FadeEnd - BlinkOpenEnd), 0f, 1f);
        if (fadeOut <= 0.01f)
            return;

        // Анимация моргания: 0..23 открыт -> 24..33 резко закрывается -> 33..44 резко распахивается
        float openProgress;
        if (_age < BlinkStart)
            openProgress = 1f;
        else if (_age < BlinkClosed)
            openProgress = MathHelper.Lerp(1f, 0.02f, (_age - BlinkStart) / (float)(BlinkClosed - BlinkStart));
        else if (_age < BlinkOpenEnd)
            openProgress = MathHelper.Lerp(0.02f, 1f, (_age - BlinkClosed) / (float)(BlinkOpenEnd - BlinkClosed));
        else
            openProgress = 1f;

        bool postBlink = _age >= BlinkClosed;
        Color obsidian = new(8, 0, 2);
        Color crimson = postBlink ? new Color(255, 18, 42) : new Color(225, 22, 54);
        Color accent = postBlink ? new Color(255, 85, 95) : new Color(255, 202, 74);
        Color core = postBlink ? new Color(255, 215, 220) : Color.White;

        // Аура и радиальные лучи вокруг глаза при зуме
        EffectDrawing.DrawSapphireRays(
            sb, screenCenter, postBlink ? 580f : 420f, time * (postBlink ? 2.4f : 1.1f),
            obsidian, crimson, core, (postBlink ? 1.85f : 0.95f) * fadeOut,
            rayDensity: 1.65f, coreRadius: 0.14f, transformMatrix: targetTransform
        );

        EffectDrawing.DrawOccultWatcherEye(
            sb, screenCenter,
            sizePx: postBlink ? 245f : 220f,
            lookAngle: _lookAngle,
            openProgress: openProgress,
            chargeProgress: postBlink ? 1f : 0.78f,
            opacity: fadeOut,
            darkColor: obsidian,
            crimsonColor: crimson,
            goldColor: accent,
            coreColor: core
        );

        // Вспышка ударной волны в момент распахивания века после моргания
        if (_age >= BlinkClosed && _age < BlinkClosed + 22)
        {
            float wT = (_age - BlinkClosed) / 22f;
            Texture2D shock = EffectDrawing.SoftShockwaveRing;
            sb.Draw(shock, screenCenter, null, EffectDrawing.Emission(crimson, (1f - wT) * 0.98f),
                time * 3f, shock.Size() * 0.5f, MathHelper.Lerp(40f, 520f, wT) / shock.Width, SpriteEffects.None, 0f);
        }
    }
}

// ============================================================================
// 9. АТАКА 5B: Полноэкранный красный лазер двойной сетки (Квадратная -> Диагональная)
//    ai[0] = angleRad, ai[1] = 0 (квадратная) / 1 (диагональная), ai[2] = 0 (источник звука/шейдеров)
// ============================================================================
public sealed class DesperateRedGridLaserProjectile : ModProjectile, IDeferredColoredVisual
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";
    public int ColoredDrawOrder => 15;

   private const int ActiveTicks = 10;
    private const int FadeTicks = 8;

    private const float BeamLength = 3700f;
    private const float BeamVisualWidth = 28f;
    private const float BeamHitboxWidth = 20f;

    private bool IsGoldenEscape => Projectile.ai[1] >= 1.5f;
    private int TelegraphTicks => 28;
    private int TotalTicks => TelegraphTicks + ActiveTicks + FadeTicks;

    private int Elapsed => TotalTicks - Projectile.timeLeft;
    private float BeamAngle => Projectile.ai[0];
    private bool IsDiagonal => !IsGoldenEscape && Projectile.ai[1] > 0.5f;
    private bool IsSoundAnchor => Projectile.ai[2] < 0.5f;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 4200;
    }

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 50;
        Projectile.alpha = 255;
    }

    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        if (Projectile.localAI[0] == 0f)
        {
            Projectile.localAI[0] = 1f;
            Projectile.timeLeft = TotalTicks;
        }

        int e = Elapsed;

        if (e == 1 && IsSoundAnchor && !Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = IsGoldenEscape ? 0.35f : (IsDiagonal ? 0.55f : 0.25f), Volume = 0.85f }, Main.LocalPlayer.Center);

        if (e == TelegraphTicks && IsSoundAnchor)
        {
            Vector2 dir = BeamAngle.ToRotationVector2();
            Vector2 focus = Main.LocalPlayer.active ? Main.LocalPlayer.Center : Projectile.Center;
            Color waveGlow = IsGoldenEscape ? new Color(255, 206, 62) : new Color(255, 22, 48);
            Color waveCore = IsGoldenEscape ? new Color(255, 250, 215) : new Color(255, 195, 200);

            MestarienMestari.PulseCamera(focus, dir, IsGoldenEscape ? 11f : (IsDiagonal ? 14f : 11f), 14f, 10);

            EffectDrawing.SpawnParallaxNeedleWave(
                epicenterWorld: focus,
                count: IsGoldenEscape ? 18 : 26,
                minSpeed: 12f,
                maxSpeed: 32f,
                glowColor: waveGlow,
                coreColor: waveCore,
                drag: 0.90f,
                minLife: 12,
                maxLife: 22,
                lengthScale: 1.20f
            );

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = IsGoldenEscape ? 0.10f : (IsDiagonal ? 0.15f : -0.15f), Volume = 1.0f }, focus);
                ScreenPostProcessSystem.TriggerFisheye(focus, strength: IsGoldenEscape ? -0.28f : (IsDiagonal ? -0.40f : -0.32f), radius: 1.18f, decay: 0.15f);
                ScreenPostProcessSystem.TriggerPixelSort(focus, strength: IsGoldenEscape ? 0.82f : 0.92f, angle: BeamAngle, threshold: 0.13f, streakLength: 0.20f, decay: 0.18f);
                ScreenPostProcessSystem.RequestSoftScreenFlash(waveGlow, peakAlpha: 0.16f, fadeInTicks: 1, fadeOutTicks: 10, worldCenter: focus);
            }
        }
    }
    public override bool CanHitPlayer(Player target) => Elapsed >= TelegraphTicks && Elapsed < TelegraphTicks + ActiveTicks;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Elapsed < TelegraphTicks || Elapsed >= TelegraphTicks + ActiveTicks)
            return false;

        Vector2 start = Projectile.Center;
        Vector2 end = start + BeamAngle.ToRotationVector2() * BeamLength;
        float cp = 0f;
        return Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(),
            targetHitbox.Size(),
            start,
            end,
            BeamHitboxWidth,
            ref cp
        );
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (MestarienScenePass.IsDeferredToColoredPass)
            return false;

        DrawColoredPass(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix, onWhiteBackdrop: false);
        return false;
    }

    public void DrawColoredPass(SpriteBatch sb, Matrix targetTransform, bool onWhiteBackdrop)
    {
        Vector2 startScreen = Projectile.Center - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        int e = Elapsed;

        Color darkBlood = IsGoldenEscape ? new(34, 14, 2) : new(16, 0, 4);
        Color pureRed = IsGoldenEscape ? new(255, 198, 48) : new(255, 18, 44);
        Color brightCrimson = IsGoldenEscape ? new(255, 232, 118) : new(255, 92, 108);
        Color hotCore = IsGoldenEscape ? new(255, 252, 234) : new(255, 224, 228);

        // 1. Чёткий красный телеграф сетки (квадратной или диагональной)
        if (e < TelegraphTicks)
        {
            float charge = e / (float)TelegraphTicks;
            float pulse = 0.70f + 0.30f * MathF.Sin(time * (24f + charge * 36f));
            Texture2D ray = EffectDrawing.ElongatedNeedleRay;
            Vector2 rayOrigin = new(0f, ray.Height * 0.5f);
            float thick = MathHelper.Lerp(3.2f, 11.5f, charge * charge);

            sb.Draw(ray, startScreen, null, EffectDrawing.Emission(pureRed, (0.34f + 0.60f * charge) * pulse),
                BeamAngle, rayOrigin, new Vector2(BeamLength / ray.Width, thick / ray.Height), SpriteEffects.None, 0f);
            sb.Draw(ray, startScreen, null, EffectDrawing.Emission(brightCrimson, 0.85f * charge * pulse),
                BeamAngle, rayOrigin, new Vector2(BeamLength / ray.Width, (thick * 0.32f) / ray.Height), SpriteEffects.None, 0f);
            return;
        }

        // 2. Активный удар сетки: fake-3D цилиндр DrawAlchemicalBeam + красные HD-молнии
        float fireT = Math.Clamp((e - TelegraphTicks) / (float)(ActiveTicks + FadeTicks), 0f, 1f);
        float beamAlpha = MathF.Pow(1f - fireT, 0.72f);
        float curW = BeamVisualWidth * (1f - fireT * 0.45f);

        EffectDrawing.DrawAlchemicalBeam(
            sb: sb,
            startWorld: Projectile.Center,
            directionAngle: BeamAngle,
            lengthPx: BeamLength,
            widthPx: curW,
            time: time,
            seed: Projectile.whoAmI * 2.13f,
            darkColor: darkBlood,
            primaryColor: pureRed,
            coreColor: hotCore,
            opacity: beamAlpha,
            scrollSpeed: 12.0f,
            drawNozzleBloom: false,
            transformMatrix: targetTransform
        );

        // Красные разряды по части линий (для максимальной сочности без просадки FPS на 26 лучах)
        if (Projectile.whoAmI % 3 == 0)
        {
            Vector2 dir = BeamAngle.ToRotationVector2();
            Vector2 camCenter = Main.screenPosition + new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
            float proj = Math.Clamp(Vector2.Dot(camCenter - Projectile.Center, dir), 200f, BeamLength - 200f);
            Vector2 visStart = (Projectile.Center + dir * (proj - 900f)) - Main.screenPosition;
            Vector2 visEnd = (Projectile.Center + dir * (proj + 900f)) - Main.screenPosition;

            EffectDrawing.DrawUltraHDLightning(
                sb, visStart, visEnd,
                seed: MathF.Floor(time * 24f) * 3.7f + Projectile.whoAmI,
                thicknessPx: 3.4f,
                maxDisplacementPx: 18f,
                opacity: 0.88f * beamAlpha,
                darkShadowColor: darkBlood,
                primaryGlowColor: pureRed,
                coreColor: hotCore,
                spawnBranches: false
            );
        }
    }
}
// ============================================================================
// 9B. АТАКА 5–6: Периодически появляющиеся и гаснущие красные алхимические глифы на чёрном фоне
// ============================================================================
public sealed class DesperateAttack5AmbientGlyphsProjectile : ModProjectile, IDeferredColoredVisual
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";
    public int ColoredDrawOrder => 3; // Строго под лазерами

    private int _age;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 3600;
    }

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.hostile = false;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 900;
        Projectile.alpha = 255;
    }

    public override bool? CanDamage() => false;
    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        int bossIdx = (int)Projectile.ai[0];
        if (bossIdx < 0 || bossIdx >= Main.maxNPCs
            || !Main.npc[bossIdx].active
            || Main.npc[bossIdx].ModNPC is not MestarienMestari boss
            || boss.DesperateSubStage is not (MestarienMestari.AstrolabeSubStage.Attack5_ZoomBlinkAndDualGrid
                or MestarienMestari.AstrolabeSubStage.Attack6_SpinningSquareGrid))
        {
            Projectile.Kill();
            return;
        }

        _age++;
        Projectile.Center = boss.DesperateArenaCenter;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (MestarienScenePass.IsDeferredToColoredPass)
            return false;

        DrawColoredPass(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix, onWhiteBackdrop: false);
        return false;
    }

    public void DrawColoredPass(SpriteBatch sb, Matrix targetTransform, bool onWhiteBackdrop)
    {
        // 10 не слишком частых слотов: каждый плавно проявляется и гаснет с собственной фазой (~2.5с цикл)
        const int slotCount = 10;
        const int cycleTicks = 150;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Color deepRed = new(165, 10, 28);
        Color brightRed = new(255, 32, 58);

        for (int i = 0; i < slotCount; i++)
        {
            int shifted = _age + i * 37;
            int cycleNum = shifted / cycleTicks;
            int local = shifted % cycleTicks;

            // Активное окно появления/затухания ~68 тиков, остальное время слот пуст (не перегружает фон)
            if (local >= 68)
                continue;

            float env = MathF.Sin((local / 68f) * MathHelper.Pi);
            float seed = cycleNum * 41.3f + i * 19.7f + 7.1f;
            float hx = MathF.Sin(seed * 12.9898f) * 43758.5453f; hx -= MathF.Floor(hx);
            float hy = MathF.Sin((seed + 5.1f) * 78.233f) * 43758.5453f; hy -= MathF.Floor(hy);
            float hs = MathF.Sin((seed + 9.3f) * 39.425f) * 43758.5453f; hs -= MathF.Floor(hs);

            Texture2D? glyph = EffectDrawing.GetOccultGlyph(cycleNum + i);
            if (glyph == null)
                continue;

            Vector2 worldPos = Projectile.Center + new Vector2((hx - 0.5f) * 2100f, (hy - 0.5f) * 1120f);
            Vector2 screenPos = worldPos - Main.screenPosition;
            float scale = MathHelper.Lerp(0.65f, 1.25f, hs);
            float rot = (hx - 0.5f) * 0.8f + (local / 68f) * (i % 2 == 0 ? 0.35f : -0.35f);

            sb.Draw(bloom, screenPos, null, EffectDrawing.Emission(deepRed, 0.28f * env),
                0f, bloom.Size() * 0.5f, (125f * scale) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(glyph, screenPos, null, EffectDrawing.Emission(brightRed, 0.72f * env),
                rot, glyph.Size() * 0.5f, scale, SpriteEffects.None, 0f);
        }
    }
}

// ============================================================================
// 10. АТАКА 6: Вращающаяся и движущаяся квадратная сетка лазеров (3 секунды)
//     + финальное втягивание экрана в игрока
// ============================================================================
public sealed class DesperateSpinningSquareGridProjectile : ModProjectile, IDeferredColoredVisual
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";
    public int ColoredDrawOrder => 15;

    private const int TelegraphTicks = 26;
    private const int ActiveSpinTicks = 180; // 3.0 секунды
    private const int ImplosionStart = TelegraphTicks + ActiveSpinTicks; // 206
    private const int ImplosionDuration = 38;
    private const int TotalLife = ImplosionStart + ImplosionDuration;

    private const float CellSize = 275f;
    private const float BeamLength = 3900f;
    private const float BeamVisualWidth = 24f;
    private const float BeamHitboxHalfWidth = 10f;

    private int _age;
    private float _gridAngle;
    private float _angularVel;
    private float _smoothedSide = 1f;
    private Vector2 _startOrigin;
    private Vector2 _gridOrigin;
    private Vector2 _arenaCenter;

    private int BossIndex => (int)Projectile.ai[0];
    private int TargetIndex => (int)Projectile.ai[1];

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 4400;
    }

    public override void SetDefaults()
    {
        Projectile.width = 32;
        Projectile.height = 32;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = TotalLife + 10;
        Projectile.alpha = 255;
    }

    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        int bossIdx = BossIndex;
        if (bossIdx < 0 || bossIdx >= Main.maxNPCs
            || !Main.npc[bossIdx].active
            || Main.npc[bossIdx].ModNPC is not MestarienMestari boss
            || boss.DesperateSubStage != MestarienMestari.AstrolabeSubStage.Attack6_SpinningSquareGrid)
        {
            Projectile.Kill();
            return;
        }

        _arenaCenter = boss.DesperateArenaCenter;
        int targetIdx = TargetIndex;
        Player? target = targetIdx >= 0 && targetIdx < Main.maxPlayers && Main.player[targetIdx].active
            ? Main.player[targetIdx]
            : null;

        if (_age == 0)
        {
            // Фиксируем стартовый центр квадрата строго на игроке — ноль рывка при активации!
            _startOrigin = target is not null ? target.Center : _arenaCenter;
            _gridOrigin = _startOrigin;
            _gridAngle = 0f;
            _angularVel = 0f;
            _smoothedSide = (target is not null && target.Center.X >= _arenaCenter.X) ? 1f : -1f;
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.25f, Volume = 0.95f }, _gridOrigin);
        }

        _age++;
        Projectile.Center = _gridOrigin;

        if (_age == TelegraphTicks && !Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.20f, Volume = 1.15f }, _gridOrigin);
            MestarienMestari.PulseCamera(_gridOrigin, Vector2.UnitY, 14f, 14f, 14);
            ScreenPostProcessSystem.TriggerPixelSort(_gridOrigin, strength: 0.95f, angle: 0f, threshold: 0.12f, streakLength: 0.22f, decay: 0.16f);
        }

        if (_age >= TelegraphTicks && _age < ImplosionStart)
        {
            float spinT = (_age - TelegraphTicks) / (float)ActiveSpinTicks;
            float ramp = MathHelper.SmoothStep(0f, 1f, Math.Clamp((_age - TelegraphTicks) / 30f, 0f, 1f));

            float targetSide = (target is not null && target.Center.X >= _arenaCenter.X) ? 1f : -1f;
            _smoothedSide = MathHelper.Lerp(_smoothedSide, targetSide, 0.04f);

            // Плавное спокойное вращение (без резкого разгона)
            float targetAngVel = _smoothedSide * MathHelper.Lerp(0.0042f, 0.0068f, spinT) * ramp;
            _angularVel = MathHelper.Lerp(_angularVel, targetAngVel, 0.05f);
            _gridAngle = MathHelper.WrapAngle(_gridAngle + _angularVel);

            // Плавная синусоидальная траектория вокруг _startOrigin (на старте смещение = (0, 0)!)
            float phase = spinT * MathHelper.TwoPi;
            Vector2 offset = new(
                MathF.Sin(phase * 0.95f) * 145f * _smoothedSide,
                MathF.Sin(phase * 1.45f) * 120f
            );

            // Мягко держим ячейку внутри видимой арены (не утягивая к центру босса)
            float halfW = (Main.dedServ ? 1920f : Main.screenWidth) * 0.5f / MestarienMestari.DesperateBaseZoom - 175f;
            float halfH = (Main.dedServ ? 1080f : Main.screenHeight) * 0.5f / MestarienMestari.DesperateBaseZoom - 165f;
            Vector2 desiredOrigin = new(
                Math.Clamp(_startOrigin.X + offset.X, _arenaCenter.X - halfW, _arenaCenter.X + halfW),
                Math.Clamp(_startOrigin.Y + offset.Y, _arenaCenter.Y - halfH, _arenaCenter.Y + halfH)
            );

            _gridOrigin = Vector2.Lerp(_gridOrigin, desiredOrigin, 0.12f);
            Projectile.Center = _gridOrigin;
        }
    }

    public override bool CanHitPlayer(Player target) => _age >= TelegraphTicks && _age < ImplosionStart;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (_age < TelegraphTicks || _age >= ImplosionStart)
            return false;

        Vector2 rel = targetHitbox.Center.ToVector2() - _gridOrigin;
        float cos = MathF.Cos(-_gridAngle);
        float sin = MathF.Sin(-_gridAngle);
        Vector2 local = new(rel.X * cos - rel.Y * sin, rel.X * sin + rel.Y * cos);

        // В локальной сетке линии идут на (k + 0.5) * CellSize, а безопасный центр ячейки — на k * CellSize
        static float DistToNearestGridLine(float coord)
        {
            float m = ((coord % CellSize) + CellSize) % CellSize;
            return MathF.Abs(m - CellSize * 0.5f);
        }

        float playerRadius = Math.Min(targetHitbox.Width, targetHitbox.Height) * 0.36f;
        float hitThreshold = BeamHitboxHalfWidth + playerRadius;

        return DistToNearestGridLine(local.X) <= hitThreshold
            || DistToNearestGridLine(local.Y) <= hitThreshold;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (MestarienScenePass.IsDeferredToColoredPass)
            return false;

        DrawColoredPass(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix, onWhiteBackdrop: false);
        return false;
    }

    public void DrawColoredPass(SpriteBatch sb, Matrix targetTransform, bool onWhiteBackdrop)
    {
        float time = Main.GlobalTimeWrappedHourly;
        Color darkBlood = new(16, 0, 4);
        Color pureRed = new(255, 18, 44);
        Color hotCore = new(255, 224, 228);

        // Фаза втягивания всего экрана в игрока (тики 206..244)
        if (_age >= ImplosionStart)
        {
            int targetIdx = TargetIndex;
            Vector2 playerWorld = (targetIdx >= 0 && targetIdx < Main.maxPlayers && Main.player[targetIdx].active)
                ? Main.player[targetIdx].Center
                : _arenaCenter;
            Vector2 playerScreen = playerWorld - Main.screenPosition;

            float impT = Math.Clamp((_age - ImplosionStart) / (float)ImplosionDuration, 0f, 1f);
            float env = MathF.Sin(impT * MathHelper.Pi);

            EffectDrawing.DrawAccretionVortex(
                worldCenter: playerWorld,
                diameterPx: MathHelper.Lerp(680f, 110f, impT * impT),
                intensity: 1.35f + impT * 1.15f,
                suctionSpeed: 6.5f + impT * 9.5f,
                darkColor: darkBlood,
                primaryColor: pureRed,
                coreColor: hotCore,
                transformMatrix: targetTransform
            );

            EffectDrawing.DrawVortexSuctionArms(
                sb: sb,
                centerScreen: playerScreen,
                time: time * (5.5f + impT * 7.5f),
                armCount: 8,
                outerRadiusPx: MathHelper.Lerp(720f, 34f, impT * impT),
                innerRadiusPx: 14f,
                twistRadians: 3.4f,
                maxThicknessPx: 10f,
                darkColor: darkBlood,
                glowColor: pureRed,
                coreColor: hotCore,
                opacity: Math.Clamp(env * 1.4f, 0.35f, 1f)
            );
            return;
        }

        // Отрисовка квадратной сетки (8 линий на каждую из 2 осей вокруг _gridOrigin)
        const int halfIndex = 5; // -5..+4 => 10 линий на ось, сдвиг (i + 0.5) * CellSize
        bool firing = _age >= TelegraphTicks;
        float teleT = Math.Clamp(_age / (float)TelegraphTicks, 0f, 1f);
        float pulse = 0.75f + 0.25f * MathF.Sin(time * 28f);

        Texture2D ray = EffectDrawing.ElongatedNeedleRay;
        Vector2 rayOrigin = new(0f, ray.Height * 0.5f);

        for (int axis = 0; axis < 2; axis++)
        {
            float angle = _gridAngle + axis * MathHelper.PiOver2;
            Vector2 dir = angle.ToRotationVector2();
            Vector2 perp = new(-dir.Y, dir.X);

            for (int i = -halfIndex; i < halfIndex; i++)
            {
                float offset = (i + 0.5f) * CellSize;
                Vector2 lineMid = _gridOrigin + perp * offset;
                Vector2 startWorld = lineMid - dir * (BeamLength * 0.5f);

                if (!firing)
                {
                    Vector2 startScreen = startWorld - Main.screenPosition;
                    float thick = MathHelper.Lerp(3.5f, 11f, teleT * teleT);
                    sb.Draw(ray, startScreen, null, EffectDrawing.Emission(pureRed, (0.35f + 0.60f * teleT) * pulse),
                        angle, rayOrigin, new Vector2(BeamLength / ray.Width, thick / ray.Height), SpriteEffects.None, 0f);
                    sb.Draw(ray, startScreen, null, EffectDrawing.Emission(hotCore, 0.85f * teleT * pulse),
                        angle, rayOrigin, new Vector2(BeamLength / ray.Width, (thick * 0.34f) / ray.Height), SpriteEffects.None, 0f);
                }
                else
                {
                    float ignite = Math.Clamp((_age - TelegraphTicks) / 8f, 0.45f, 1f);
                    EffectDrawing.DrawAlchemicalBeam(
                        sb: sb,
                        startWorld: startWorld,
                        directionAngle: angle,
                        lengthPx: BeamLength,
                        widthPx: BeamVisualWidth * ignite,
                        time: time,
                        seed: axis * 11.3f + i * 2.7f,
                        darkColor: darkBlood,
                        primaryColor: pureRed,
                        coreColor: hotCore,
                        opacity: 0.96f,
                        scrollSpeed: 10.5f,
                        drawNozzleBloom: false,
                        transformMatrix: targetTransform
                    );
                }
            }
        }
    }
}

// ============================================================================
// 11. АТАКА 7: 2 экрана подъёма ВВЕРХ по плавному S-коридору из красных лазеров
//     - Игрок телепортируется вниз в центр и сам взлетает вверх до зелёного SANCTUM
//     - Плавные мягкие повороты (SmoothStep на входе и выходе, без резких изломов)
//     - Непрерывный гладкий рассеивающийся свет наружу (DrawOutwardCorridorGlowMesh)
//     - 14-секундный таймер над игроком
// ============================================================================
public sealed class DesperateAbyssFallCorridorProjectile : ModProjectile, IDeferredColoredVisual
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";
    public int ColoredDrawOrder => 10;

    public const float SanctumRadius = 118f;
    private const float CorridorHalfWidth = 122f; // Узкий, но плавный и честный коридор
    private const float WaveAmplitudeX = 138f;    // Плавные, не резкие повороты
    private const float WaveLengthY = 1880f;      // Длинная мягкая S-волна

    private int _age;
    private Vector2 _arenaCenter;
    private float _scrollPx;
    private float _secondsLeft = 14f;

    private int BossIndex => (int)Projectile.ai[0];
    private int TargetIndex => (int)Projectile.ai[1];

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 4400;
    }

    public override void SetDefaults()
    {
        Projectile.width = 32;
        Projectile.height = 32;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 960;
        Projectile.alpha = 255;
    }

    public override bool ShouldUpdatePosition() => false;

    public static float ComputeMaxScrollPx(float visibleHalfH) => visibleHalfH * 4.0f; // Ровно 2 полных экрана

    private static float ComputeSanctumTrackY(float visibleHalfH) =>
        ComputeMaxScrollPx(visibleHalfH) + visibleHalfH * 1.56f;

    /// <summary>
    /// Мировая координата X центра плавного S-коридора для заданной мировой высоты worldY.
    /// trackY = 0 внизу при старте и растёт ВВЕРХ по мере взлёта игрока.
    /// </summary>
    public static float ComputeCorridorCenterX(Vector2 arenaCenter, float worldY, float scrollPx, float visibleHalfH)
    {
        float trackY = (arenaCenter.Y + visibleHalfH - worldY) + scrollPx;
        float sanctumTrackY = ComputeSanctumTrackY(visibleHalfH);

        // C1-гладкий выход из прямого старта внизу и гладкий заход в SANCTUM наверху (ноль резких углов)
        float introBlend = MathHelper.SmoothStep(0f, 1f, Math.Clamp((trackY - visibleHalfH * 0.45f) / 560f, 0f, 1f));
        float outroBlend = 1f - MathHelper.SmoothStep(0f, 1f, Math.Clamp((trackY - (sanctumTrackY - 640f)) / 560f, 0f, 1f));
        float envelope = introBlend * outroBlend;

        float phase = ((trackY - visibleHalfH * 0.45f) / WaveLengthY) * MathHelper.TwoPi;
        return arenaCenter.X + MathF.Sin(phase) * WaveAmplitudeX * envelope;
    }

    public static Vector2 ComputeSanctumWorldPos(Vector2 arenaCenter, float scrollPx, float visibleHalfH)
    {
        float sanctumTrackY = ComputeSanctumTrackY(visibleHalfH);
        float worldY = arenaCenter.Y + visibleHalfH + scrollPx - sanctumTrackY;
        return new Vector2(arenaCenter.X, worldY);
    }

    public override void AI()
    {
        int bossIdx = BossIndex;
        if (bossIdx < 0 || bossIdx >= Main.maxNPCs
            || !Main.npc[bossIdx].active
            || Main.npc[bossIdx].ModNPC is not MestarienMestari boss
            || boss.DesperateSubStage != MestarienMestari.AstrolabeSubStage.Attack7_AbyssFallCorridor)
        {
            Projectile.Kill();
            return;
        }

        _age++;
        _arenaCenter = boss.DesperateArenaCenter;
        _scrollPx = boss.DesperateCorridorScrollPx;
        _secondsLeft = boss.DesperateAttack7SecondsLeft;
        Projectile.Center = _arenaCenter;

        // Поток красных ParallaxNeedle, срывающихся вниз мимо взлетающего игрока
        if (!Main.dedServ && _age % 3 == 0)
        {
            float visibleHalfH = (Main.dedServ ? 1080f : Main.screenHeight) * 0.5f / MestarienMestari.DesperateBaseZoom;
            float side = (_age / 3) % 2 == 0 ? -1f : 1f;
            float spawnY = _arenaCenter.Y - visibleHalfH - 40f;
            float centerX = ComputeCorridorCenterX(_arenaCenter, spawnY, _scrollPx, visibleHalfH);
            Vector2 edgePos = new(centerX + side * (CorridorHalfWidth + Main.rand.NextFloat(26f, 210f)), spawnY);

            EffectDrawing.SpawnParallaxNeedleWave(
                epicenterWorld: edgePos,
                count: 2,
                minSpeed: 14f,
                maxSpeed: 30f,
                glowColor: new Color(245, 22, 54),
                coreColor: new Color(255, 224, 228),
                drag: 0.96f,
                minLife: 18,
                maxLife: 30,
                lengthScale: 1.25f,
                coneAngle: MathHelper.PiOver2,
                coneSpread: 0.14f
            );
        }
    }

    public override bool CanHitPlayer(Player target) => _age >= 24;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (_age < 24)
            return false;

        float visibleHalfH = (Main.dedServ ? 1080f : Main.screenHeight) * 0.5f / MestarienMestari.DesperateBaseZoom;
        Vector2 pCenter = targetHitbox.Center.ToVector2();

        // Внутри зоны финишного круга SANCTUM стенами не бьём
        Vector2 sanctumPos = ComputeSanctumWorldPos(_arenaCenter, _scrollPx, visibleHalfH);
        if (Vector2.Distance(pCenter, sanctumPos) <= SanctumRadius + 18f)
            return false;

        float centerX = ComputeCorridorCenterX(_arenaCenter, pCenter.Y, _scrollPx, visibleHalfH);
        float pRadius = Math.Min(targetHitbox.Width, targetHitbox.Height) * 0.34f;
        return MathF.Abs(pCenter.X - centerX) > (CorridorHalfWidth - pRadius);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (MestarienScenePass.IsDeferredToColoredPass)
            return false;

        DrawColoredPass(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix, onWhiteBackdrop: false);
        return false;
    }

    public void DrawColoredPass(SpriteBatch sb, Matrix targetTransform, bool onWhiteBackdrop)
    {
        float time = Main.GlobalTimeWrappedHourly;
        float appear = Math.Clamp(_age / 14f, 0f, 1f);
        float visibleHalfH = (Main.dedServ ? 1080f : Main.screenHeight) * 0.5f / MestarienMestari.DesperateBaseZoom;

        Color darkBlood = new(16, 2, 6);
        Color deepCrimson = new(165, 12, 34);
        Color pureRed = new(245, 20, 52);
        Color hotCore = new(255, 226, 230);

        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D starRay = EffectDrawing.PointedStarRay;

        int targetIdx = TargetIndex;
        Vector2 playerWorld = (targetIdx >= 0 && targetIdx < Main.maxPlayers && Main.player[targetIdx].active)
            ? Main.player[targetIdx].Center
            : _arenaCenter;

        // ---------------------------------------------------------------------
        // 1. БОКОВЫЕ ГЛАЗА И ЗВЁЗДЫ (плавно уплывают вниз по мере взлёта вверх)
        // ---------------------------------------------------------------------
        float spanY = visibleHalfH * 2.5f;

        const int sideStarCount = 26;
        for (int s = 0; s < sideStarCount; s++)
        {
            float side = (s % 2 == 0) ? -1f : 1f;
            float seed = s * 23.7f + 4.1f;
            float hx = MathF.Sin(seed * 12.9898f) * 43758.5453f; hx -= MathF.Floor(hx);
            float hy = MathF.Sin((seed + 3.9f) * 78.233f) * 43758.5453f; hy -= MathF.Floor(hy);
            float depth = 0.65f + (s % 3) * 0.35f;

            float yWrapped = (((hy * spanY + _scrollPx * depth) % spanY) + spanY) % spanY - spanY * 0.5f;
            float worldY = _arenaCenter.Y + yWrapped;
            float corrX = ComputeCorridorCenterX(_arenaCenter, worldY, _scrollPx, visibleHalfH);
            float worldX = corrX + side * (CorridorHalfWidth + 150f + hx * 740f);

            Vector2 starScreen = new Vector2(worldX, worldY) - Main.screenPosition;
            float starScale = (0.65f + (s % 4) * 0.25f) * depth;
            float twinkle = 0.70f + 0.30f * MathF.Sin(time * 8f + s * 1.7f);

            sb.Draw(bloom, starScreen, null, EffectDrawing.Emission(pureRed, 0.38f * twinkle * appear),
                0f, bloom.Size() * 0.5f, (72f * starScale) / bloom.Width, SpriteEffects.None, 0f);
            EffectDrawing.DrawBlackCrimsonStar(
                sb, starScreen, time * 0.9f * side + s,
                mainLengthPx: 42f * starScale * twinkle,
                crossLengthPx: 42f * starScale * twinkle,
                thicknessPx: 5.5f * starScale,
                intensity: 0.92f * appear,
                outerGlowColor: pureRed,
                rimColor: hotCore
            );
            sb.Draw(starRay, starScreen, null, EffectDrawing.Emission(Color.White, 0.85f * twinkle * appear),
                0f, starRay.Size() * 0.5f, new Vector2((32f * starScale) / starRay.Width, (7f * starScale) / starRay.Height), SpriteEffects.None, 0f);
        }

        const int sideEyeCount = 12;
        for (int e = 0; e < sideEyeCount; e++)
        {
            float side = (e % 2 == 0) ? -1f : 1f;
            float seed = e * 47.3f + 9.7f;
            float hx = MathF.Sin(seed * 12.9898f) * 43758.5453f; hx -= MathF.Floor(hx);
            float hy = MathF.Sin((seed + 7.1f) * 78.233f) * 43758.5453f; hy -= MathF.Floor(hy);

            float yWrapped = (((hy * spanY + _scrollPx * 0.85f) % spanY) + spanY) % spanY - spanY * 0.5f;
            float worldY = _arenaCenter.Y + yWrapped;
            float corrX = ComputeCorridorCenterX(_arenaCenter, worldY, _scrollPx, visibleHalfH);
            float worldX = corrX + side * (CorridorHalfWidth + 205f + hx * 540f);

            Vector2 eyeWorld = new(worldX, worldY);
            float lookAng = (playerWorld - eyeWorld).SafeNormalize(Vector2.UnitX).ToRotation();
            float eyeSize = MathHelper.Lerp(68f, 116f, hx);

            EffectDrawing.DrawOccultWatcherEye(
                sb, eyeWorld - Main.screenPosition, eyeSize, lookAng,
                openProgress: appear, chargeProgress: 0.85f, opacity: 0.90f * appear,
                darkColor: darkBlood, crimsonColor: pureRed, goldColor: new Color(255, 165, 120), coreColor: hotCore
            );
        }

        // ---------------------------------------------------------------------
        // 2. ПЛАВНЫЕ КРАСНЫЕ ЛАЗЕРЫ + НЕПРЕРЫВНЫЙ ГЛАДКИЙ СВЕТ НАРУЖУ + ГЛИФЫ
        // ---------------------------------------------------------------------
        const int ptsCount = 56;
        Span<Vector2> leftWall = stackalloc Vector2[ptsCount];
        Span<Vector2> rightWall = stackalloc Vector2[ptsCount];

        float topWorldY = _arenaCenter.Y - visibleHalfH - 180f;
        float botWorldY = _arenaCenter.Y + visibleHalfH + 180f;

        for (int i = 0; i < ptsCount; i++)
        {
            float u = i / (float)(ptsCount - 1);
            float wy = MathHelper.Lerp(topWorldY, botWorldY, u);
            float cx = ComputeCorridorCenterX(_arenaCenter, wy, _scrollPx, visibleHalfH);
            leftWall[i] = new Vector2(cx - CorridorHalfWidth, wy);
            rightWall[i] = new Vector2(cx + CorridorHalfWidth, wy);
        }

        for (int sideIdx = 0; sideIdx < 2; sideIdx++)
        {
            float side = sideIdx == 0 ? -1f : 1f;
            ReadOnlySpan<Vector2> wall = sideIdx == 0 ? leftWall : rightWall;

            // 2a. Идеально гладкий рассеивающийся красный свет СТРОГО НАРУЖУ (ноль прямоугольников и шипов!)
            EffectDrawing.DrawOutwardCorridorGlowMesh(
                sb: sb,
                worldPoints: wall,
                outwardSignX: side,
                totalWidthPx: 460f,
                glowColor: pureRed,
                opacity: appear,
                transformMatrix: targetTransform
            );

            // 2b. Плавное шейдерное тело красного лазера (ScrollRibbon.fx)
            EffectDrawing.DrawCurvedRibbonMesh(
                worldPoints: wall,
                maxWidthPx: 44f,
                darkColor: darkBlood,
                primaryColor: deepCrimson,
                coreColor: pureRed,
                scrollSpeed: 5.2f,
                turbulence: 0.65f,
                opacity: 0.96f * appear,
                taperStart: false,
                taperEnd: false,
                transformMatrix: targetTransform
            );
            EffectDrawing.DrawCurvedRibbonMesh(
                worldPoints: wall,
                maxWidthPx: 20f,
                darkColor: pureRed,
                primaryColor: pureRed,
                coreColor: hotCore,
                scrollSpeed: 9.0f,
                turbulence: 0.90f,
                opacity: 0.98f * appear,
                taperStart: false,
                taperEnd: false,
                transformMatrix: targetTransform
            );

            // 2c. Острая внутренняя кромка из HD-молний
            for (int i = 0; i < ptsCount - 4; i += 4)
            {
                EffectDrawing.DrawUltraHDLightning(
                    sb,
                    wall[i] - Main.screenPosition,
                    wall[Math.Min(ptsCount - 1, i + 4)] - Main.screenPosition,
                    seed: MathF.Floor(time * 20f) * 2.9f + i * 7.3f + sideIdx * 31f,
                    thicknessPx: 3.2f,
                    maxDisplacementPx: 9f,
                    opacity: 0.86f * appear,
                    darkShadowColor: darkBlood,
                    primaryGlowColor: pureRed,
                    coreColor: hotCore,
                    spawnBranches: false
                );
            }

            // 2d. Алхимические глифы вдоль длины лазеров (уходят вниз по мере подъёма вверх)
            const float glyphStepY = 132f;
            float phaseOffset = _scrollPx % glyphStepY;
            int glyphCount = (int)((botWorldY - topWorldY) / glyphStepY) + 2;
            int baseIdx = (int)(_scrollPx / glyphStepY);

            for (int g = 0; g < glyphCount; g++)
            {
                float wy = topWorldY + g * glyphStepY + phaseOffset;
                float cx = ComputeCorridorCenterX(_arenaCenter, wy, _scrollPx, visibleHalfH);
                Vector2 gPos = new Vector2(cx + side * (CorridorHalfWidth + 46f), wy) - Main.screenPosition;

                Texture2D? glyphTex = EffectDrawing.GetOccultGlyph(baseIdx - g + sideIdx * 3);
                if (glyphTex == null)
                    continue;

                float gPulse = 0.72f + 0.28f * MathF.Sin(time * 7f + g * 1.4f + sideIdx);
                sb.Draw(glyphTex, gPos, null, EffectDrawing.Emission(pureRed, 0.85f * gPulse * appear),
                    side * 0.22f, glyphTex.Size() * 0.5f, 0.58f, SpriteEffects.None, 0f);
                sb.Draw(glyphTex, gPos, null, EffectDrawing.Emission(hotCore, 0.45f * gPulse * appear),
                    side * 0.22f, glyphTex.Size() * 0.5f, 0.48f, SpriteEffects.None, 0f);
            }
        }

        // ---------------------------------------------------------------------
        // 3. ЗЕЛЁНЫЙ АЛХИМИЧЕСКИЙ КРУГ SANCTUM НАВЕРХУ 2-ГО ЭКРАНА
        // ---------------------------------------------------------------------
        Vector2 sanctumWorld = ComputeSanctumWorldPos(_arenaCenter, _scrollPx, visibleHalfH);
        if (sanctumWorld.Y >= topWorldY - 260f && sanctumWorld.Y <= botWorldY + 260f)
        {
            Vector2 sanctumScreen = sanctumWorld - Main.screenPosition;
            float pulse = 1f + 0.035f * MathF.Sin(time * 10f);
            float r = SanctumRadius * pulse;

            Color darkEmerald = new(4, 34, 14);
            Color deepGreen = new(16, 175, 62);
            Color neonGreen = new(46, 255, 104);
            Color paleCore = new(218, 255, 212);

            EffectDrawing.DrawRingOutwardRays(
                sb, sanctumWorld, r, 8f, time * 1.6f,
                intensity: 1.25f * appear,
                outerColor: deepGreen, innerColor: neonGreen, transformMatrix: targetTransform
            );

            EffectDrawing.DrawSolidCircle(sb, sanctumScreen, r - 3f, Color.Black * appear);

            EffectDrawing.DrawDemonicHexSeal(
                sb, sanctumScreen, r * 0.96f, time * 1.8f,
                0.90f * appear, neonGreen, paleCore,
                blackOuterRing: false, includePentagram: true, transformMatrix: targetTransform
            );

            Texture2D runeRing = EffectDrawing.DemonicRuneRing;
            sb.Draw(runeRing, sanctumScreen, null, EffectDrawing.Emission(neonGreen, 0.92f * appear),
                -time * 2.1f, runeRing.Size() * 0.5f, ((r + 6f) * 2.08f) / runeRing.Width, SpriteEffects.None, 0f);

            EffectDrawing.DrawExactHazardRing(
                sb, sanctumWorld, r, 8f, time * 1.4f,
                appear, armed: true, darkEmerald, neonGreen, paleCore, targetTransform
            );

            EffectDrawing.DrawRunicArc(
                sb, sanctumScreen, "SANCTUM ",
                r + 22f, -time * 1.9f,
                16f, 2.8f, Color.Black, deepGreen, neonGreen, 0.96f * appear,
                fullCircle: true, outwardRaysIntensity: 0.45f
            );
        }

        // ---------------------------------------------------------------------
        // 4. ТАЙМЕР 14.0 -> 0.0 НАД ЗЕЛЁНОЙ ЗВЕЗДОЙ-ИГРОКОМ
        // ---------------------------------------------------------------------
        Player lp = Main.LocalPlayer;
        if (lp is not null && lp.active && !lp.dead)
        {
            string timerText = _secondsLeft.ToString("0.0");
            DynamicSpriteFont font = FontAssets.DeathText.Value;
            Vector2 textSize = font.MeasureString(timerText);
            bool urgent = _secondsLeft <= 4.0f;
            float scale = 0.72f + (urgent ? 0.14f * (0.5f + 0.5f * MathF.Sin(time * 24f)) : 0f);
            Color textColor = urgent
                ? Color.Lerp(new Color(255, 45, 55), new Color(255, 235, 80), 0.5f + 0.5f * MathF.Sin(time * 22f))
                : new Color(46, 255, 104);

            Vector2 drawPos = lp.Top - Main.screenPosition + new Vector2(0f, -46f);
            Utils.DrawBorderStringFourWay(
                sb, font, timerText, drawPos.X, drawPos.Y,
                textColor, Color.Black, textSize * 0.5f, scale
            );
        }
    }
}
// ============================================================================
// 12. АТАКА 8 (ФИНАЛ): THE WORK — ПОБЕГ ОТ ЗОЛОТОЙ ТРАНСФОРМАЦИИ МИРА (Noita)
//     - Процедурная архитектура храма The Work в параллаксе (чернеет на белом инверте)
//     - Верхний и нижний золотые лазеры горизонтального коридора
//     - Догоняющая слева волна превращения всего мира в чистое золото
//     - Спустя 3 экрана справа появляется зелёный SANCTUM -> финальная смерть босса
// ============================================================================
// 12. АТАКА 8 (ФИНАЛ): THE WORK — ПОБЕГ ОТ ЗОЛОТОЙ ТРАНСМУТАЦИИ (Noita)
//     - Изогнутая параболическая дуга золотой волны + сплошная золотая заливка слева
//     - 120 физических 3D-вращающихся золотых монет, вылетающих из волны
//     - Плотный поток золотых ParallaxNeedle каждый тик по всей дуге
//     - Печать Сампо внутри волны + распадающиеся золотые кристаллы воздуха
// ============================================================================
public sealed class DesperateNoitaGoldEscapeProjectile : ModProjectile, IDeferredColoredVisual
{
    private struct FlyingGoldCoin
    {
        public bool Active;
        public Vector2 WorldPos;
        public Vector2 Velocity;
        public float Spin;
        public float SpinSpeed;
        public float Scale;
        public int Age;
        public int MaxAge;
    }

    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";
    public int ColoredDrawOrder => 4;

    public const float CorridorHalfHeight = 258f;
    public const float SanctumRadius = 122f;
    private const float WallThickness = 74f; // Чёткая стена без ослепляющего пересвета в центре
    private const float WallHalfThickness = WallThickness * 0.5f;
    private const float WaveArcLagPx = 215f; // Изогнутость волны по бокам (центр выгнут вперёд, края плавно отстают)

    private readonly FlyingGoldCoin[] _coins = new FlyingGoldCoin[140];
    private int _coinCursor;

    private int _age;
    private Vector2 _arenaCenter;
    private float _scrollPx;
    private float _waveTrackX;
    private float _smoothedScrollSpeed;
    private int TargetIndex => (int)Projectile.ai[1];
    private bool _whiteFlash;

    private int BossIndex => (int)Projectile.ai[0];

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 4400;
    }

    public override void SetDefaults()
    {
        Projectile.width = 32;
        Projectile.height = 32;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 2400;
        Projectile.alpha = 255;
    }

    public override bool ShouldUpdatePosition() => false;

    public static float ComputeMaxScrollPx(float visibleHalfW) => visibleHalfW * 6.0f; // 3 полных экрана

    public static float ComputeWaveBaseWorldX(Vector2 arenaCenter, float waveTrackX, float scrollPx, float visibleHalfW) =>
        (arenaCenter.X - visibleHalfW) + waveTrackX - scrollPx;

    /// <summary>
    /// Точная координата X изогнутого гребня волны на заданной высоте worldY (1:1 для рендера и хитбокса).
    /// </summary>
    public static float ComputeWaveWorldXAtY(
        Vector2 arenaCenter, float worldY, float waveTrackX, float scrollPx, float visibleHalfW, float visibleHalfH)
    {
        float baseX = ComputeWaveBaseWorldX(arenaCenter, waveTrackX, scrollPx, visibleHalfW);
        float normY = Math.Clamp((worldY - arenaCenter.Y) / Math.Max(200f, visibleHalfH), -1.25f, 1.25f);
        // Плавная дуга: центр выгнут вперёд, верх и низ элегантно загнуты назад
        return baseX - WaveArcLagPx * (normY * normY);
    }

    public static Vector2 ComputeSanctumWorldPos(Vector2 arenaCenter, float scrollPx, float visibleHalfW)
    {
        float sanctumTrackX = ComputeMaxScrollPx(visibleHalfW) + visibleHalfW * 1.50f;
        float worldX = (arenaCenter.X - visibleHalfW) + sanctumTrackX - scrollPx;
        return new Vector2(worldX, arenaCenter.Y);
    }

    private void SpawnFlyingCoin(Vector2 worldPos)
    {
        _coins[_coinCursor] = new FlyingGoldCoin
        {
            Active = true,
            WorldPos = worldPos,
            Velocity = new Vector2(Main.rand.NextFloat(8.5f, 23.5f), Main.rand.NextFloat(-7.5f, 4.5f)),
            Spin = Main.rand.NextFloat(MathHelper.TwoPi),
            SpinSpeed = Main.rand.NextFloat(0.24f, 0.52f) * (Main.rand.NextBool() ? 1f : -1f),
            Scale = Main.rand.NextFloat(0.85f, 1.55f),
            Age = 0,
            MaxAge = Main.rand.Next(38, 72)
        };
        _coinCursor = (_coinCursor + 1) % _coins.Length;
    }

    private void UpdateFlyingCoins(float scrollDelta)
    {
        for (int i = 0; i < _coins.Length; i++)
        {
            if (!_coins[i].Active)
                continue;

            ref FlyingGoldCoin c = ref _coins[i];
            c.Age++;
            if (c.Age >= c.MaxAge)
            {
                c.Active = false;
                continue;
            }

            c.WorldPos += c.Velocity;
            c.WorldPos.X -= scrollDelta;
            c.Velocity.X *= 0.985f;
            c.Velocity.Y += 0.22f; // Реалистичная баллистическая дуга разлёта золотых монет
            c.Spin += c.SpinSpeed;
        }
    }

    public override void AI()
    {
        int bossIdx = BossIndex;
        if (bossIdx < 0 || bossIdx >= Main.maxNPCs
            || !Main.npc[bossIdx].active
            || Main.npc[bossIdx].ModNPC is not MestarienMestari boss
            || boss.DesperateSubStage != MestarienMestari.AstrolabeSubStage.Attack8_NoitaGoldEscape)
        {
            Projectile.Kill();
            return;
        }

        _age++;
        float prevScroll = _scrollPx;
        _arenaCenter = boss.DesperateArenaCenter;
        _scrollPx = boss.DesperateCorridorScrollPx;
        _waveTrackX = boss.DesperateGoldWaveTrackX;
        _whiteFlash = boss.IsDesperateAttack8WhiteFlash;
        Projectile.Center = _arenaCenter;

        float scrollDelta = _age > 1 ? (_scrollPx - prevScroll) : 0f;
        _smoothedScrollSpeed = MathHelper.Lerp(_smoothedScrollSpeed, scrollDelta, 0.16f);
        UpdateFlyingCoins(scrollDelta);

        if (Main.dedServ)
            return;

        float visibleHalfW = Main.screenWidth * 0.5f / MestarienMestari.DesperateBaseZoom;
        float visibleHalfH = Main.screenHeight * 0.5f / MestarienMestari.DesperateBaseZoom;
        float baseWaveX = ComputeWaveBaseWorldX(_arenaCenter, _waveTrackX, _scrollPx, visibleHalfW);

        if (baseWaveX > _arenaCenter.X - visibleHalfW - 140f)
        {
            // 1. Вылетающие монеты стартуют из толщи волны (-135..+10px), не рисуя контур по краю
            for (int m = 0; m < 4; m++)
            {
                float wy = _arenaCenter.Y + Main.rand.NextFloat(-visibleHalfH * 0.92f, visibleHalfH * 0.92f);
                float wx = ComputeWaveWorldXAtY(_arenaCenter, wy, _waveTrackX, _scrollPx, visibleHalfW, visibleHalfH);
                SpawnFlyingCoin(new Vector2(wx + Main.rand.NextFloat(-135f, 10f), wy));
            }

            // 2. Золотые ParallaxNeedle вырываются из разной глубины волны
            for (int n = 0; n < 3; n++)
            {
                float wy = _arenaCenter.Y + Main.rand.NextFloat(-visibleHalfH * 0.95f, visibleHalfH * 0.95f);
                float wx = ComputeWaveWorldXAtY(_arenaCenter, wy, _waveTrackX, _scrollPx, visibleHalfW, visibleHalfH);

                EffectDrawing.SpawnParallaxNeedleWave(
                    epicenterWorld: new Vector2(wx + Main.rand.NextFloat(-150f, 10f), wy),
                    count: 4,
                    minSpeed: 14f,
                    maxSpeed: 38f,
                    glowColor: n == 0 ? new Color(255, 224, 96) : new Color(255, 186, 32),
                    coreColor: new Color(255, 252, 228),
                    drag: 0.91f,
                    minLife: 16,
                    maxLife: 30,
                    lengthScale: 1.35f,
                    coneAngle: 0f,
                    coneSpread: 0.95f
                );
            }

            // 3. Золотая пыльца трансмутации (широкий разброс по X)
            for (int k = 0; k < 6; k++)
            {
                float wy = _arenaCenter.Y + Main.rand.NextFloat(-visibleHalfH, visibleHalfH);
                float wx = ComputeWaveWorldXAtY(_arenaCenter, wy, _waveTrackX, _scrollPx, visibleHalfW, visibleHalfH);
                Dust d = Dust.NewDustPerfect(
                    new Vector2(wx + Main.rand.NextFloat(-160f, 20f), wy),
                    k % 2 == 0 ? DustID.GoldFlame : DustID.GoldCoin,
                    new Vector2(Main.rand.NextFloat(10f, 26f), Main.rand.NextFloat(-4f, 4f)),
                    Alpha: 20,
                    Scale: Main.rand.NextFloat(1.4f, 2.5f)
                );
                d.noGravity = true;
            }
        }
    }

    public override bool CanHitPlayer(Player target) => _age >= 24;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (_age < 24)
            return false;

        Vector2 pCenter = targetHitbox.Center.ToVector2();
        float pRadius = Math.Min(targetHitbox.Width, targetHitbox.Height) * 0.36f;
        float relY = MathF.Abs(pCenter.Y - _arenaCenter.Y);
        return relY + pRadius > CorridorHalfHeight;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (MestarienScenePass.IsDeferredToColoredPass)
            return false;

        DrawColoredPass(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix, onWhiteBackdrop: false);
        return false;
    }

    public void DrawColoredPass(SpriteBatch sb, Matrix targetTransform, bool onWhiteBackdrop)
    {
        float time = Main.GlobalTimeWrappedHourly;
        float appear = Math.Clamp(_age / 16f, 0f, 1f);
        float visibleHalfW = (Main.dedServ ? 1920f : Main.screenWidth) * 0.5f / MestarienMestari.DesperateBaseZoom;
        float visibleHalfH = (Main.dedServ ? 1080f : Main.screenHeight) * 0.5f / MestarienMestari.DesperateBaseZoom;

        Color darkAmber = new(34, 14, 2);
        Color deepBronze = new(126, 62, 6);
        Color moltenGold = new(255, 198, 42);
        Color warmGold = new(255, 228, 118);
        Color pureCore = new(255, 252, 232);

        Texture2D ribbon = EffectDrawing.SoftBeamRibbon;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D swirl = EffectDrawing.SoftVortexSwirl;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Texture2D demonic = EffectDrawing.DemonicRuneRing;
        Texture2D shock = EffectDrawing.SoftShockwaveRing;
        Texture2D starRay = EffectDrawing.PointedStarRay;

        int targetIdx = TargetIndex;
        Vector2 playerWorld = (targetIdx >= 0 && targetIdx < Main.maxPlayers && Main.player[targetIdx].active)
            ? Main.player[targetIdx].Center
            : _arenaCenter;

        // Комбинированный скролл: реагирует на реальный полёт игрока + лёгкий фоновый поток, чтобы сцена жила
        float worldFlowX = _scrollPx + _age * 3.8f;
        float spanW = visibleHalfW * 2.5f;

        // ---------------------------------------------------------------------
        // 0. ОЩУЩЕНИЕ ПОЛЁТА ВПЕРЁД: ГЛАЗА И ГЛИФЫ СВЕРХУ/СНИЗУ ЗА ЛАЗЕРАМИ,
        //    РЕДКИЕ БЕЛЫЕ ГЛИФЫ ПО СЕРЕДИНЕ И СКОРОСТНЫЕ ЛИНИИ ВЕТРА (SPEEDLINES)
        // ---------------------------------------------------------------------
        // 0a. Оккультные глаза и крупные золотые глифы СВЕРХУ и СНИЗУ за пределами коридора
        const int outerEyeCount = 10;
        for (int e = 0; e < outerEyeCount; e++)
        {
            float side = (e % 2 == 0) ? -1f : 1f; // -1 = сверху над лазером, +1 = снизу под лазером
            float seed = e * 43.1f + 7.3f;
            float hx = MathF.Sin(seed * 12.9898f) * 43758.5453f; hx -= MathF.Floor(hx);
            float hy = MathF.Sin((seed + 5.7f) * 78.233f) * 43758.5453f; hy -= MathF.Floor(hy);

            float xWrapped = (((hx * spanW - worldFlowX * 0.90f) % spanW) + spanW) % spanW - spanW * 0.5f;
            float worldX = _arenaCenter.X + xWrapped;
            float worldY = _arenaCenter.Y + side * (CorridorHalfHeight + WallThickness + 68f + hy * Math.Max(110f, visibleHalfH - CorridorHalfHeight - WallThickness - 90f));

            Vector2 eyeWorld = new(worldX, worldY);
            float lookAng = (playerWorld - eyeWorld).SafeNormalize(Vector2.UnitY).ToRotation();
            float eyeSize = MathHelper.Lerp(66f, 114f, hy);

            EffectDrawing.DrawOccultWatcherEye(
                sb, eyeWorld - Main.screenPosition, eyeSize, lookAng,
                openProgress: appear, chargeProgress: 0.88f, opacity: 0.90f * appear,
                darkColor: darkAmber, crimsonColor: moltenGold, goldColor: warmGold, coreColor: pureCore
            );
        }

        const int outerGlyphCount = 18;
        for (int g = 0; g < outerGlyphCount; g++)
        {
            Texture2D? glyphTex = EffectDrawing.GetOccultGlyph(g);
            if (glyphTex == null)
                continue;

            float side = (g % 2 == 0) ? -1f : 1f;
            float seed = g * 29.7f + 3.1f;
            float hx = MathF.Sin(seed * 12.9898f) * 43758.5453f; hx -= MathF.Floor(hx);
            float hy = MathF.Sin((seed + 6.3f) * 78.233f) * 43758.5453f; hy -= MathF.Floor(hy);
            float parallax = 0.65f + (g % 3) * 0.25f;

            float xWrapped = (((hx * spanW - worldFlowX * parallax) % spanW) + spanW) % spanW - spanW * 0.5f;
            float worldX = _arenaCenter.X + xWrapped;
            float worldY = _arenaCenter.Y + side * (CorridorHalfHeight + WallThickness + 45f + hy * Math.Max(120f, visibleHalfH - CorridorHalfHeight - WallThickness - 60f));

            Vector2 gScreen = new Vector2(worldX, worldY) - Main.screenPosition;
            float scale = (0.55f + (g % 3) * 0.26f);
            float rot = time * 0.45f * side + g;

            sb.Draw(bloom, gScreen, null, EffectDrawing.Emission(moltenGold, 0.28f * appear),
                0f, bloom.Size() * 0.5f, (95f * scale) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(glyphTex, gScreen, null, EffectDrawing.Emission(warmGold, 0.72f * appear),
                rot, glyphTex.Size() * 0.5f, scale, SpriteEffects.None, 0f);
        }

        // 0b. Редкие белые глифы ПО СЕРЕДИНЕ коридора (явный ориентир скорости полёта, не мешают обзору)
        const int midWhiteGlyphCount = 8;
        for (int m = 0; m < midWhiteGlyphCount; m++)
        {
            Texture2D? glyphTex = EffectDrawing.GetOccultGlyph(m + 1);
            if (glyphTex == null)
                continue;

            float seed = m * 61.3f + 11.7f;
            float hx = MathF.Sin(seed * 12.9898f) * 43758.5453f; hx -= MathF.Floor(hx);
            float hy = MathF.Sin((seed + 4.9f) * 78.233f) * 43758.5453f; hy -= MathF.Floor(hy);

            float xWrapped = (((hx * spanW - worldFlowX * 0.72f) % spanW) + spanW) % spanW - spanW * 0.5f;
            float worldX = _arenaCenter.X + xWrapped;
            float worldY = _arenaCenter.Y + (hy - 0.5f) * (CorridorHalfHeight * 1.55f);
            Vector2 gScreen = new Vector2(worldX, worldY) - Main.screenPosition;

            float scale = 0.46f + (m % 3) * 0.16f;
            float pulse = 0.65f + 0.35f * MathF.Sin(time * 3.8f + m * 1.9f);
            Color midCol = _whiteFlash
                ? EffectDrawing.Surface(Color.Black, 0.45f * appear)
                : EffectDrawing.Emission(Color.White, 0.26f * pulse * appear);

            sb.Draw(glyphTex, gScreen, null, midCol,
                time * 0.25f * (m % 2 == 0 ? 1f : -1f), glyphTex.Size() * 0.5f, scale, SpriteEffects.None, 0f);
        }

        // 0c. Скоростные горизонтальные линии (speedlines) в коридоре — ускоряются при разгоне игрока!
        float speedFactor = Math.Clamp(_smoothedScrollSpeed / 12f, 0.22f, 1.35f);
        const int speedLineCount = 16;
        for (int s = 0; s < speedLineCount; s++)
        {
            float seed = s * 17.9f + 2.3f;
            float hx = MathF.Sin(seed * 12.9898f) * 43758.5453f; hx -= MathF.Floor(hx);
            float hy = MathF.Sin((seed + 8.1f) * 78.233f) * 43758.5453f; hy -= MathF.Floor(hy);

            float lineFlow = worldFlowX * (1.35f + (s % 3) * 0.35f) + time * 420f * speedFactor;
            float xWrapped = (((hx * spanW - lineFlow) % spanW) + spanW) % spanW - spanW * 0.5f;
            float worldX = _arenaCenter.X + xWrapped;
            float worldY = _arenaCenter.Y + (hy - 0.5f) * (CorridorHalfHeight * 1.82f);
            Vector2 lScreen = new Vector2(worldX, worldY) - Main.screenPosition;

            float len = MathHelper.Lerp(75f, 230f, speedFactor) * (0.7f + (s % 3) * 0.25f);
            float thick = 2.2f + (s % 2) * 1.4f;
            Color lineCol = (s % 3 == 0) ? Color.White : warmGold;

            sb.Draw(diamond, lScreen, null, EffectDrawing.Emission(lineCol, (0.20f + 0.28f * speedFactor) * appear),
                0f, diamond.Size() * 0.5f, new Vector2(len / diamond.Width, thick / diamond.Height), SpriteEffects.None, 0f);
        }

        // ---------------------------------------------------------------------
        // 1. ВЕРХНИЙ И НИЖНИЙ ЗОЛОТЫЕ ЛАЗЕРЫ ГОРИЗОНТАЛЬНОГО КОРИДОРА
        // ---------------------------------------------------------------------
        float beamLen = visibleHalfW * 2.5f;
        float startX = _arenaCenter.X - beamLen * 0.5f;

        for (int side = -1; side <= 1; side += 2)
        {
            float wallCenterY = _arenaCenter.Y + side * (CorridorHalfHeight + WallHalfThickness);
            float innerEdgeY = _arenaCenter.Y + side * CorridorHalfHeight;

            for (int layer = 0; layer < 2; layer++)
            {
                float spreadH = WallThickness * (1.2f + layer * 1.15f);
                float pushOut = WallHalfThickness + spreadH * 0.48f + layer * 16f;
                float layerAlpha = (0.28f - layer * 0.10f) * appear;
                Vector2 glowPos = new Vector2(_arenaCenter.X, wallCenterY + side * pushOut) - Main.screenPosition;

                sb.Draw(ribbon, glowPos, null, EffectDrawing.Emission(moltenGold, layerAlpha),
                    0f, ribbon.Size() * 0.5f, new Vector2(beamLen / ribbon.Width, spreadH / ribbon.Height), SpriteEffects.None, 0f);
            }

            EffectDrawing.DrawAlchemicalBeam(
                sb: sb,
                startWorld: new Vector2(startX, wallCenterY),
                directionAngle: 0f,
                lengthPx: beamLen,
                widthPx: WallThickness,
                time: time,
                seed: side < 0 ? 4.13f : 8.71f,
                darkColor: darkAmber,
                primaryColor: moltenGold,
                coreColor: pureCore,
                opacity: 0.94f * appear,
                scrollSpeed: 8.8f,
                drawNozzleBloom: false,
                transformMatrix: targetTransform
            );

            Vector2 leftEdge = new Vector2(_arenaCenter.X - visibleHalfW - 80f, innerEdgeY) - Main.screenPosition;
            Vector2 rightEdge = new Vector2(_arenaCenter.X + visibleHalfW + 80f, innerEdgeY) - Main.screenPosition;
            EffectDrawing.DrawUltraHDLightningCluster(
                sb, leftEdge, rightEdge, time * 1.35f + side,
                opacity: 0.85f * appear, darkColor: darkAmber, crimsonColor: moltenGold, coreColor: pureCore, sagPx: 0f
            );

            const float glyphStep = 156f;
            float gOff = worldFlowX % glyphStep;
            int gCount = (int)(beamLen / glyphStep) + 2;
            int gBase = (int)(worldFlowX / glyphStep);

            for (int g = 0; g < gCount; g++)
            {
                float gx = startX + g * glyphStep - gOff;
                Vector2 gScreen = new Vector2(gx, wallCenterY + side * 6f) - Main.screenPosition;
                Texture2D? glyphTex = EffectDrawing.GetOccultGlyph(gBase + g + (side > 0 ? 2 : 0));
                if (glyphTex == null)
                    continue;

                sb.Draw(glyphTex, gScreen, null, EffectDrawing.Emission(pureCore, 0.78f * appear),
                    0f, glyphTex.Size() * 0.5f, 0.54f, SpriteEffects.None, 0f);
            }
        }

        // ---------------------------------------------------------------------
        // 2. ЗЕЛЁНЫЙ SANCTUM В КОНЦЕ 3-ГО ЭКРАНА СПРАВА
        // ---------------------------------------------------------------------
        Vector2 sanctumWorld = ComputeSanctumWorldPos(_arenaCenter, _scrollPx, visibleHalfW);
        if (sanctumWorld.X <= _arenaCenter.X + visibleHalfW + 320f)
        {
            Vector2 sanctumScreen = sanctumWorld - Main.screenPosition;
            float pulse = 1f + 0.035f * MathF.Sin(time * 10f);
            float r = SanctumRadius * pulse;

            Color darkEmerald = new(4, 34, 14);
            Color deepGreen = new(16, 175, 62);
            Color neonGreen = new(46, 255, 104);
            Color paleCore = new(218, 255, 212);

            EffectDrawing.DrawRingOutwardRays(
                sb, sanctumWorld, r, 8f, time * 1.6f,
                intensity: 1.30f * appear,
                outerColor: deepGreen, innerColor: neonGreen, transformMatrix: targetTransform
            );
            EffectDrawing.DrawSolidCircle(sb, sanctumScreen, r - 3f, Color.Black * appear);
            EffectDrawing.DrawDemonicHexSeal(
                sb, sanctumScreen, r * 0.96f, time * 1.8f,
                0.92f * appear, neonGreen, paleCore,
                blackOuterRing: false, includePentagram: true, transformMatrix: targetTransform
            );
            sb.Draw(demonic, sanctumScreen, null, EffectDrawing.Emission(neonGreen, 0.94f * appear),
                -time * 2.1f, demonic.Size() * 0.5f, ((r + 6f) * 2.08f) / demonic.Width, SpriteEffects.None, 0f);
            EffectDrawing.DrawExactHazardRing(
                sb, sanctumWorld, r, 8f, time * 1.4f,
                appear, armed: true, darkEmerald, neonGreen, paleCore, targetTransform
            );
            EffectDrawing.DrawRunicArc(
                sb, sanctumScreen, "SANCTUM ",
                r + 22f, -time * 1.9f,
                16f, 2.8f, Color.Black, deepGreen, neonGreen, 0.96f * appear,
                fullCircle: true, outwardRaysIntensity: 0.45f
            );
        }

     // ---------------------------------------------------------------------
        // 3. ЛАКОНИЧНАЯ ИЗОГНУТАЯ ВОЛНА РАССЕИВАЮЩЕГОСЯ ЗОЛОТОГО СВЕТА
        // ---------------------------------------------------------------------
        float baseWaveX = ComputeWaveBaseWorldX(_arenaCenter, _waveTrackX, _scrollPx, visibleHalfW);
        float leftScreenEdgeX = _arenaCenter.X - visibleHalfW - 260f;

        if (baseWaveX > leftScreenEdgeX)
        {
            const int arcPts = 36;
            Span<Vector2> frontier = stackalloc Vector2[arcPts];
            float topY = _arenaCenter.Y - visibleHalfH - 180f;
            float botY = _arenaCenter.Y + visibleHalfH + 180f;

            for (int i = 0; i < arcPts; i++)
            {
                float u = i / (float)(arcPts - 1);
                float wy = MathHelper.Lerp(topY, botY, u);
                float wx = ComputeWaveWorldXAtY(_arenaCenter, wy, _waveTrackX, _scrollPx, visibleHalfW, visibleHalfH);
                float ripple = MathF.Sin(u * 9f - time * 5.5f) * 8f + MathF.Cos(u * 15f + time * 4.0f) * 4f;
                frontier[i] = new Vector2(wx + ripple, wy);
            }

            // 3a. Бесшовная золотая заливка, плавно растворяющаяся в прозрачность на ширине 340px
            EffectDrawing.DrawCurvedWaveFillMesh(
                sb: sb,
                frontierWorld: frontier,
                leftEdgeWorldX: leftScreenEdgeX,
                crestColor: warmGold,
                bodyGoldColor: moltenGold,
                deepGoldColor: new Color(214, 144, 18),
                opacity: 0.96f * appear,
                transformMatrix: targetTransform,
                softLeadingEdge: true,
                softEdgeWidthPx: 340f
            );

            // 3b. Течения расплавленного золота, кипящие кольца и редкие глифы ВНУТРИ толщи волны
            float waveInteriorWidth = Math.Max(80f, baseWaveX - leftScreenEdgeX);

          

            // 2) Мягкие вихри и кипящие кольца трансмутации
            for (int v = 0; v < 5; v++)
            {
                float vY = MathHelper.Lerp(topY + 140f, botY - 140f, v / 4f) + MathF.Sin(time * 1.8f + v * 1.5f) * 38f;
                float edgeAtY = ComputeWaveWorldXAtY(_arenaCenter, vY, _waveTrackX, _scrollPx, visibleHalfW, visibleHalfH);
                Vector2 vScreen = new Vector2(edgeAtY - (145f + (v % 2) * 145f), vY) - Main.screenPosition;

                sb.Draw(swirl, vScreen, null, EffectDrawing.Emission(warmGold, 0.24f * appear),
                    time * (v % 2 == 0 ? 1.1f : -0.9f) + v, swirl.Size() * 0.5f, 440f / swirl.Width, SpriteEffects.None, 0f);
            }

            const int boilRingCount = 6;
            for (int b = 0; b < boilRingCount; b++)
            {
                float cycle = (time * (0.48f + (b % 3) * 0.14f) + b * 0.37f) % 1f;
                float seed = b * 43.7f + MathF.Floor(time * (0.48f + (b % 3) * 0.14f) + b * 0.37f) * 19.1f;
                float hx = MathF.Sin(seed * 12.9898f) * 43758.5453f; hx -= MathF.Floor(hx);
                float hy = MathF.Sin((seed + 5.1f) * 78.233f) * 43758.5453f; hy -= MathF.Floor(hy);

                float wy = MathHelper.Lerp(topY + 120f, botY - 120f, hy);
                float edgeAtY = ComputeWaveWorldXAtY(_arenaCenter, wy, _waveTrackX, _scrollPx, visibleHalfW, visibleHalfH);
                float wx = edgeAtY - (120f + hx * Math.Min(waveInteriorWidth, 520f));
                if (wx < leftScreenEdgeX)
                    continue;

                float easeOut = 1f - MathF.Pow(1f - cycle, 2.2f);
                float ringAlpha = MathF.Sin(cycle * MathHelper.Pi) * 0.32f * appear;
                float diam = MathHelper.Lerp(32f, 240f, easeOut);
                Vector2 rScreen = new Vector2(wx, wy) - Main.screenPosition;

                sb.Draw(shock, rScreen, null, EffectDrawing.Emission(pureCore, ringAlpha),
                    time * 1.6f + b, shock.Size() * 0.5f, diam / shock.Width, SpriteEffects.None, 0f);
            }

            // 3) Редкие короткие алхимические разряды глубоко внутри золота
            if (waveInteriorWidth > 220f)
            {
                float arcTick = MathF.Floor(time * 10f);
                for (int a = 0; a < 4; a++)
                {
                    float aSeed = arcTick * 11.3f + a * 29.7f;
                    float hy = MathF.Sin(aSeed * 12.9898f) * 43758.5453f; hy -= MathF.Floor(hy);
                    float hx = MathF.Sin((aSeed + 3.1f) * 78.233f) * 43758.5453f; hx -= MathF.Floor(hx);

                    float wy = MathHelper.Lerp(topY + 150f, botY - 150f, hy);
                    float edgeAtY = ComputeWaveWorldXAtY(_arenaCenter, wy, _waveTrackX, _scrollPx, visibleHalfW, visibleHalfH);
                    float startXArc = edgeAtY - (140f + hx * Math.Min(waveInteriorWidth - 150f, 440f));
                    if (startXArc < leftScreenEdgeX + 40f)
                        continue;

                    Vector2 p0 = new Vector2(startXArc, wy) - Main.screenPosition;
                    Vector2 p1 = p0 + new Vector2(Main.rand.NextFloat(-55f, 55f), Main.rand.NextFloat(-135f, 135f));

                    EffectDrawing.DrawUltraHDLightning(
                        sb, p0, p1,
                        seed: aSeed,
                        thicknessPx: 2.4f,
                        maxDisplacementPx: 18f,
                        opacity: 0.36f * appear,
                        darkShadowColor: deepBronze,
                        primaryGlowColor: warmGold,
                        coreColor: pureCore,
                        spawnBranches: false
                    );
                }
            }

            // 4) Редкие тающие светлые глифы внутри волны
            const int waveGlyphCount = 10;
            for (int wg = 0; wg < waveGlyphCount; wg++)
            {
                Texture2D? glyphTex = EffectDrawing.GetOccultGlyph(wg);
                if (glyphTex == null)
                    continue;

                float seed = wg * 37.3f + 5.3f;
                float hx = MathF.Sin(seed * 12.9898f) * 43758.5453f; hx -= MathF.Floor(hx);
                float hy = MathF.Sin((seed + 3.7f) * 78.233f) * 43758.5453f; hy -= MathF.Floor(hy);

                float wy = MathHelper.Lerp(topY + 110f, botY - 110f, hy);
                float edgeAtY = ComputeWaveWorldXAtY(_arenaCenter, wy, _waveTrackX, _scrollPx, visibleHalfW, visibleHalfH);
                float driftBack = (hx + time * 0.18f) % 1f;
                float wx = edgeAtY - (85f + driftBack * Math.Min(waveInteriorWidth, 580f));
                if (wx < leftScreenEdgeX)
                    continue;

                Vector2 gScreen = new Vector2(wx, wy) - Main.screenPosition;
                float scale = 0.52f + (wg % 3) * 0.22f;
                float env = MathF.Sin(driftBack * MathHelper.Pi);

                sb.Draw(glyphTex, gScreen, null, EffectDrawing.Emission(pureCore, 0.34f * env * appear),
                    time * 0.45f * (wg % 2 == 0 ? 1f : -1f) + wg, glyphTex.Size() * 0.5f, scale, SpriteEffects.None, 0f);
            }

            // 3c. Монеты (золотые + раскалённые платиновые) и металлические звёздочки-блики внутри волны
            Texture2D goldCoinTex = TextureAssets.Coin[2].Value;
            Texture2D platCoinTex = TextureAssets.Coin[3].Value;
            int goldFrameH = goldCoinTex.Height / 8;
            int platFrameH = platCoinTex.Height / 8;
            Vector2 goldOrigin = new(goldCoinTex.Width * 0.5f, goldFrameH * 0.5f);
            Vector2 platOrigin = new(platCoinTex.Width * 0.5f, platFrameH * 0.5f);
            const int interiorCoinCount = 48;

            for (int ic = 0; ic < interiorCoinCount; ic++)
            {
                float seed = ic * 27.91f + 3.7f;
                float hx = MathF.Sin(seed * 12.9898f) * 43758.5453f; hx -= MathF.Floor(hx);
                float hy = MathF.Sin((seed + 4.3f) * 78.233f) * 43758.5453f; hy -= MathF.Floor(hy);
                float hs = MathF.Sin((seed + 8.7f) * 39.425f) * 43758.5453f; hs -= MathF.Floor(hs);

                float wy = MathHelper.Lerp(topY + 95f, botY - 95f, hy) + MathF.Sin(time * 2.4f + ic) * 16f;
                float edgeAtY = ComputeWaveWorldXAtY(_arenaCenter, wy, _waveTrackX, _scrollPx, visibleHalfW, visibleHalfH);

                float drift = (hx + time * (0.14f + (ic % 3) * 0.05f)) % 1f;
                float wx = edgeAtY - (45f + drift * Math.Min(waveInteriorWidth, 760f));
                if (wx < leftScreenEdgeX)
                    continue;

                float env = MathF.Sin(drift * MathHelper.Pi);
                float scale = MathHelper.Lerp(0.85f, 2.0f, hs);
                int frame = ((int)(time * 16f) + ic * 3) % 8;
                bool isWhiteHot = (ic % 4) == 0;

                Texture2D cTex = isWhiteHot ? platCoinTex : goldCoinTex;
                int cFrameH = isWhiteHot ? platFrameH : goldFrameH;
                Vector2 cOrig = isWhiteHot ? platOrigin : goldOrigin;
                Rectangle src = new(0, frame * cFrameH, cTex.Width, cFrameH);
                Vector2 cScreen = new Vector2(wx, wy) - Main.screenPosition;
                float rot = time * (ic % 2 == 0 ? 1.8f : -1.5f) + ic;
                float glint = 0.5f + 0.5f * MathF.Cos(time * 7f + ic * 2.1f);

                sb.Draw(
                    cTex, cScreen + new Vector2(-2f, 2f), src,
                    EffectDrawing.Surface(darkAmber, 0.42f * env * appear),
                    rot, cOrig, scale * 1.08f, SpriteEffects.None, 0f
                );

                Color coinTint = isWhiteHot
                    ? Color.Lerp(warmGold, pureCore, 0.65f + glint * 0.35f)
                    : Color.Lerp(new Color(185, 108, 18), pureCore, glint * 0.72f);

                sb.Draw(
                    cTex, cScreen, src,
                    coinTint * (0.85f * env * appear),
                    rot, cOrig, scale, SpriteEffects.None, 0f
                );

                // Короткий 4-лучевой металлический блик на пике перелива части монет
                if (ic % 3 == 0 && glint > 0.78f)
                {
                    float sparkT = (glint - 0.78f) / 0.22f;
                    float sparkSpan = (28f + 22f * hs) * sparkT;
                    float sparkThick = 4.5f * sparkT;
                    sb.Draw(starRay, cScreen, null, EffectDrawing.Emission(pureCore, 0.85f * sparkT * env * appear),
                        0f, starRay.Size() * 0.5f, new Vector2(sparkSpan / starRay.Width, sparkThick / starRay.Height), SpriteEffects.None, 0f);
                    sb.Draw(starRay, cScreen, null, EffectDrawing.Emission(pureCore, 0.85f * sparkT * env * appear),
                        MathHelper.PiOver2, starRay.Size() * 0.5f, new Vector2(sparkSpan / starRay.Width, sparkThick / starRay.Height), SpriteEffects.None, 0f);
                }
            }

            // 3d. Воздушное игольчатое рассеивание света (без жёсткого контура DrawOutwardCorridorGlowMesh!)
            EffectDrawing.DrawNeedleLightWaveFront(
                sb: sb,
                frontierWorld: frontier,
                directionSignX: 1f,
                time: time,
                outerGlowColor: moltenGold,
                midColor: warmGold,
                coreColor: pureCore,
                opacity: appear,
                needleCount: 84,
                minLengthPx: 180f,
                maxLengthPx: 500f
            );
        }

        // ---------------------------------------------------------------------
        // 4. 140 ФИЗИЧЕСКИХ 3D-ВРАЩАЮЩИХСЯ ЗОЛОТЫХ МОНЕТ
        // ---------------------------------------------------------------------
        Texture2D coinTex = TextureAssets.Coin[2].Value;
        int frameH = coinTex.Height / 8;
        Vector2 coinOrigin = new(coinTex.Width * 0.5f, frameH * 0.5f);

        for (int i = 0; i < _coins.Length; i++)
        {
            ref readonly FlyingGoldCoin c = ref _coins[i];
            if (!c.Active)
                continue;

            float lifeT = c.Age / (float)c.MaxAge;
            float alpha = MathF.Pow(1f - lifeT, 1.25f) * appear;
            if (alpha <= 0.02f)
                continue;

            Vector2 pos = c.WorldPos - Main.screenPosition;
            int frame = ((c.Age / 3) + i) % 8;
            Rectangle src = new(0, frame * frameH, coinTex.Width, frameH);

            float glint = 0.55f + 0.45f * MathF.Abs(MathF.Cos(c.Spin));
            sb.Draw(bloom, pos, null, EffectDrawing.Emission(moltenGold, 0.42f * glint * alpha),
                0f, bloom.Size() * 0.5f, (26f * c.Scale) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(coinTex, pos, src, Color.Lerp(Color.White, warmGold, 0.35f) * alpha,
                c.Spin * 0.35f, coinOrigin, c.Scale * 1.15f, SpriteEffects.None, 0f);
        }
    }
}