#nullable enable
using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;
using static helluvia01.Content.NPCs.Bosses.MestarienMestari.GrandMasterTransientVfx;

namespace helluvia01.Content.NPCs.Bosses.MestarienMestari;

public sealed partial class MestarienMestari
{
    public enum AstrolabeSubStage : byte
    {
        Attack1_EyePocketBarrage = 0,
        Attack2_TentacleShrinkAndGreenSeal = 1,
        Attack3_WheelWipeAndGiantEyes = 2,
        Attack4_CenterEyeRapidVolley = 3,
        Attack5_ZoomBlinkAndDualGrid = 4,
        Attack6_SpinningSquareGrid = 5,
        Attack7_AbyssFallCorridor = 6,
        Attack8_NoitaGoldEscape = 7
    }

    // Базовый зум фазы Desperate (80% = отдаление на 20%)
    public const float DesperateBaseZoom = 0.80f;

    // Константы Атаки 1
    private const int Attack1FirstShotTick = 12;
    private const int Attack1ShotInterval = 30;
    private const float Attack1PocketStepRad = 0.2617994f; // 15°

    // Константы Атаки 2
    private const int Attack2ShrinkTicks = 80;
    private const int Attack2GreenSealLimitTicks = 1020; // 17.0 секунд
    private const float Attack2StartRadius = 1420f;     // С учётом зума 0.80
    private const float Attack2EndRadius = 152f;
    public const float Attack2GreenSealRadius = 116f;

    // Константы Атаки 3 (3D-переворот гироскопа стирает ЧБ + 5 гигантских глаз)
    private const int Attack3WipeTicks = 44;
    private const int Attack3FirstEyeTick = 50;
    private const int Attack3EyeInterval = 58;
    private const int Attack3TotalEyes = 5;
    public const float Attack3GyroSweepAngleRad = 2.3561945f; // +135° (из правого верха в левый низ)
    public const float Attack3GyroWipeRadius = 1480f;
    public const float Attack3GyroCameraDist = 2400f;
    private const int Attack2ZoomPullbackTicks = 60; // Ровно 1 секунда отъезда камеры с блюром

    private struct DesperatePhaseState
    {
        public AstrolabeSubStage SubStage;
        public int SubTimer;
        public Vector2 ArenaCenter;
        public float PocketAngle;
        public int VolleyCount;
        public float ShrinkCircleRadius;
        public Vector2 GreenSealPos;
        public int GreenSealTimer;
        public int GreenSealStage; // 0 = первый портал, 1 = телепортированный второй портал
        public float StarCharge;           // 0..1 — накопление энергии сверх-атаки
        public float StarFlashPulse;       // 0..1 — импульс при поглощении звезды
        public float WheelAngle;           // Вращение 3D-гироскопа
        public float WheelWipeProgress;    // 0..1 — 180°-переворот гироскопа в Атаке 3A
        public float CameraZoom;
        public float CorridorScrollPx;     // Пройденная дистанция (Атака 7: вверх 2 экрана, Атака 8: вправо 3 экрана)
        public float GoldWaveTrackX;       // Позиция волны золотой трансформации в Атаке 8
        public int Attack7Timer;           // Таймер Атаки 7 (9с - 1с за каждые 3 Axiom)
        public int Attack7SortCooldown;    // Локальный таймер нарастающего PixelSort
        public int Attack7BwCooldown;      // Локальный таймер нарастающего NuclearBw

        public void Reset(bool preserveArenaCenter = false)
        {
            Vector2 savedCenter = preserveArenaCenter ? ArenaCenter : Vector2.Zero;
            this = default;
            ArenaCenter = savedCenter;
            CameraZoom = DesperateBaseZoom;
        }

        public readonly void Write(BinaryWriter writer)
        {
            writer.Write((byte)SubStage);
            writer.Write(SubTimer);
            writer.WriteVector2(ArenaCenter);
            writer.Write(PocketAngle);
            writer.Write(VolleyCount);
            writer.Write(ShrinkCircleRadius);
            writer.WriteVector2(GreenSealPos);
            writer.Write(GreenSealTimer);
            writer.Write(StarCharge);
            writer.Write(WheelAngle);
            writer.Write(WheelWipeProgress);
            writer.Write(CameraZoom);
            writer.Write(GreenSealStage);
            writer.Write(CorridorScrollPx);
            writer.Write(Attack7Timer);
            writer.Write(GoldWaveTrackX);
        }

        public void Read(BinaryReader reader)
        {
            SubStage = (AstrolabeSubStage)reader.ReadByte();
            SubTimer = reader.ReadInt32();
            ArenaCenter = reader.ReadVector2();
            PocketAngle = reader.ReadSingle();
            VolleyCount = reader.ReadInt32();
            ShrinkCircleRadius = reader.ReadSingle();
            GreenSealPos = reader.ReadVector2();
            GreenSealTimer = reader.ReadInt32();
            StarCharge = reader.ReadSingle();
            WheelAngle = reader.ReadSingle();
            WheelWipeProgress = reader.ReadSingle();
            CameraZoom = reader.ReadSingle();
            GreenSealStage = reader.ReadInt32();
            CorridorScrollPx = reader.ReadSingle();
            Attack7Timer = reader.ReadInt32();
            GoldWaveTrackX = reader.ReadSingle();
        }
    }

    private DesperatePhaseState _desperate = new() { CameraZoom = 1f };

    public bool IsDesperateColoredPassActive =>
        _state == BossPhaseState.Desperate_SaltApotheosis;

    public bool IsDesperateWhiteout =>
        _state == BossPhaseState.Desperate_SaltApotheosis;

    public bool IsDesperatePureBlackBackdrop =>
        _state == BossPhaseState.Desperate_AstrolabeCollapse
        && (_desperate.SubStage == AstrolabeSubStage.Attack2_TentacleShrinkAndGreenSeal
            || (_desperate.SubStage == AstrolabeSubStage.Attack3_WheelWipeAndGiantEyes && _desperate.SubTimer <= Attack3WipeTicks)
            || _desperate.SubStage is AstrolabeSubStage.Attack5_ZoomBlinkAndDualGrid
                or AstrolabeSubStage.Attack6_SpinningSquareGrid
                or AstrolabeSubStage.Attack7_AbyssFallCorridor
                or AstrolabeSubStage.Attack8_NoitaGoldEscape);

   public bool TryGetTheWorkBackdropFlash(out float alpha, out float scrollPx)
    {
        alpha = 0f;
        scrollPx = _desperate.CorridorScrollPx;

        if (_state != BossPhaseState.Desperate_AstrolabeCollapse
            || _desperate.SubStage != AstrolabeSubStage.Attack8_NoitaGoldEscape)
        {
            return false;
        }

        // Изредка (раз в ~2.4 сек) вспыхивает силуэт The Work на 14 тиков под NuclearBw + PixelSort
        int local = _desperate.SubTimer % 144;
        if (local >= 78 && local < 92)
        {
            float t = (local - 78) / 14f;
            alpha = MathF.Sin(t * MathHelper.Pi) * 0.92f;
            return alpha > 0.02f;
        }

        return false;
    }

    public bool IsDesperateAttack8WhiteFlash => TryGetTheWorkBackdropFlash(out float a, out _) && a > 0.45f;
    public Color DesperateBackdropColor => Color.Black;
    public float DesperateGoldWaveTrackX => _desperate.GoldWaveTrackX;

    public bool IsDesperateGreenStarPlayer =>
        _state == BossPhaseState.Desperate_AstrolabeCollapse
        && _desperate.SubStage == AstrolabeSubStage.Attack7_AbyssFallCorridor;
    public Vector2 DesperateArenaCenter => _desperate.ArenaCenter;
    public AstrolabeSubStage DesperateSubStage => _desperate.SubStage;
    public float DesperateShrinkCircleRadius => _desperate.ShrinkCircleRadius;
    public float DesperateGreenSealSecondsLeft => Math.Max(0f, _desperate.GreenSealTimer / 60f);
    public Vector2 DesperateGreenSealPos => _desperate.GreenSealPos;
    public int DesperateGreenSealStage => _desperate.GreenSealStage;
    public float DesperateStarCharge => _desperate.StarCharge;
    public float DesperateStarFlashPulse => _desperate.StarFlashPulse;
    public float DesperateWheelAngle => _desperate.WheelAngle;
    public float DesperateWheelWipeProgress => _desperate.WheelWipeProgress;
    public float DesperateCorridorScrollPx => _desperate.CorridorScrollPx;
    public float DesperateAttack7SecondsLeft => Math.Max(0f, _desperate.Attack7Timer / 60f);
    

    /// <summary>
    /// Возвращает состояние 3 серий мелькающих глаз и инверсии в Атаке 2:
    /// burstIndex = 0..2 (-1 если неактивно), invertedPalette = true (чёрный фон + белые объекты/глаза),
    /// eyeAlpha = 0..1 (2 быстрых мелькания в чёрном режиме + 2 быстрых мелькания в белом режиме).
    /// </summary>
    public void GetAttack2EyeFlickerState(out int burstIndex, out bool invertedPalette, out float eyeAlpha)
    {
        burstIndex = -1;
        invertedPalette = false;
        eyeAlpha = 0f;

        if (_state != BossPhaseState.Desperate_AstrolabeCollapse
            || _desperate.SubStage != AstrolabeSubStage.Attack2_TentacleShrinkAndGreenSeal)
        {
            return;
        }

        int t = _desperate.SubTimer;
        ReadOnlySpan<int> starts = [180, 480, 780];
        const int burstLen = 48;

        for (int i = 0; i < starts.Length; i++)
        {
            int local = t - starts[i];
            if (local >= 0 && local < burstLen)
            {
                burstIndex = i;
                // 0..23: обычный белый фон + 2 быстрых мелькания ЧЁРНЫХ глаз
                // 24..47: инверсия (чёрный фон + белые объекты) + 2 быстрых мелькания БЕЛЫХ глаз
                invertedPalette = local >= 24;
                eyeAlpha = local switch
                {
                    < 8 => 1f,
                    < 13 => 0f,
                    < 20 => 1f,
                    < 24 => 0f,
                    < 32 => 1f,
                    < 37 => 0f,
                    < 45 => 1f,
                    _ => 0f
                };
                return;
            }
        }
    }

    public bool TryGetDesperateCameraLock(out Vector2 center)
    {
        if (_state == BossPhaseState.Desperate_SaltApotheosis)
            return TryGetSaltCameraLock(out center);

        if (_state == BossPhaseState.Desperate_AstrolabeCollapse
            && _desperate.ArenaCenter != Vector2.Zero)
        {
            center = _desperate.ArenaCenter;
            return true;
        }

        center = Vector2.Zero;
        return false;
    }

   public bool TryGetDesperateCameraZoom(out float zoom, out bool snap)
    {
        if (_state is BossPhaseState.Desperate_AstrolabeCollapse or BossPhaseState.Desperate_SaltApotheosis
            && _desperate.CameraZoom > 0.1f)
        {
            zoom = _desperate.CameraZoom;
            snap = (_state == BossPhaseState.Desperate_AstrolabeCollapse
                    && _desperate.SubStage == AstrolabeSubStage.Attack2_TentacleShrinkAndGreenSeal
                    && _desperate.SubTimer <= 2)
                || (_state == BossPhaseState.Desperate_SaltApotheosis
                    && _stateTimer <= 2);
            return true;
        }

        zoom = 1f;
        snap = false;
        return false;
    }
    private Vector2 GetDesperateVisibleHalfSize()
    {
        float zoom = DesperateBaseZoom;
        float screenW = Main.dedServ ? 1920f : Main.screenWidth;
        float screenH = Main.dedServ ? 1080f : Main.screenHeight;
        return new Vector2((screenW * 0.5f) / zoom, (screenH * 0.5f) / zoom);
    }

    /// <summary>
    /// Жёсткий барьер по границам видимого экрана (с учётом зума 80%): игрок не может покинуть арену.
    /// </summary>
    private void EnforceDesperateScreenBounds()
    {
        if (_desperate.ArenaCenter == Vector2.Zero)
            return;

        Vector2 half = GetDesperateVisibleHalfSize();
        float minX = _desperate.ArenaCenter.X - (half.X - 28f);
        float maxX = _desperate.ArenaCenter.X + (half.X - 28f);
        float minY = _desperate.ArenaCenter.Y - (half.Y - 34f);
        float maxY = _desperate.ArenaCenter.Y + (half.Y - 34f);

        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (!p.active || p.dead)
                continue;

            if (Vector2.Distance(p.Center, _desperate.ArenaCenter) > 3600f)
                continue;

            bool clamped = false;
            Vector2 pos = p.Center;

            if (pos.X < minX)
            {
                pos.X = minX;
                if (p.velocity.X < 0f) p.velocity.X = 0f;
                clamped = true;
            }
            else if (pos.X > maxX)
            {
                pos.X = maxX;
                if (p.velocity.X > 0f) p.velocity.X = 0f;
                clamped = true;
            }

            if (pos.Y < minY)
            {
                pos.Y = minY;
                if (p.velocity.Y < 0f) p.velocity.Y = 0f;
                clamped = true;
            }
            else if (pos.Y > maxY)
            {
                pos.Y = maxY;
                if (p.velocity.Y > 0f) p.velocity.Y = 0f;
                clamped = true;
            }

            if (clamped)
            {
                p.Center = pos;
                p.RemoveAllGrapplingHooks();
            }
        }
    }

    /// <summary>
    /// Попадание звезды в круг босса в Атаке 2:
    /// минимальная тряска, но мощный выброс ЧЁРНЫХ (или белых при инверсии) ParallaxNeedle во все стороны!
    /// </summary>
    internal void NotifyDesperateStarAbsorbed(Vector2 hitWorldPos)
    {
        if (_state != BossPhaseState.Desperate_AstrolabeCollapse
            || _desperate.SubStage != AstrolabeSubStage.Attack2_TentacleShrinkAndGreenSeal)
        {
            return;
        }

        _desperate.StarCharge = Math.Clamp(_desperate.StarCharge + 0.032f, 0f, 1.35f);
        _desperate.StarFlashPulse = 1.0f;

        float c = Math.Clamp(_desperate.StarCharge, 0f, 1f);
        GetAttack2EyeFlickerState(out _, out bool inverted, out _);

        Color needleGlow = inverted ? Color.White : Color.Black;
        Color needleCore = inverted ? new Color(220, 225, 240) : new Color(18, 2, 6);

        // Плотный взрыв острых чёрных игл наружу из круга босса
        EffectDrawing.SpawnParallaxNeedleWave(
            epicenterWorld: _desperate.ArenaCenter,
            count: 14 + (int)(c * 12f),
            minSpeed: 12f,
            maxSpeed: 32f + c * 14f,
            glowColor: needleGlow,
            coreColor: needleCore,
            drag: 0.90f,
            minLife: 18,
            maxLife: 32,
            lengthScale: 1.05f + c * 0.55f
        );

        // Дополнительный направленный всплеск в точке входа звезды
        Vector2 inwardDir = (_desperate.ArenaCenter - hitWorldPos).SafeNormalize(Vector2.UnitY);
        EffectDrawing.SpawnParallaxNeedleWave(
            epicenterWorld: hitWorldPos,
            count: 8,
            minSpeed: 10f,
            maxSpeed: 24f,
            glowColor: needleGlow,
            coreColor: needleCore,
            drag: 0.89f,
            minLife: 14,
            maxLife: 24,
            lengthScale: 0.95f,
            coneAngle: (-inwardDir).ToRotation(),
            coneSpread: 1.15f
        );

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item105 with
            {
                Pitch = MathHelper.Lerp(-0.35f, 0.55f, c),
                Volume = 0.40f + c * 0.40f
            }, _desperate.ArenaCenter);

            // Тряска почти убрана (лёгкая дрожь только при высоком заряде)
            if (c > 0.35f)
                PulseCamera(_desperate.ArenaCenter, inwardDir, 1.2f + c * 1.6f, 10f, 4);
        }
    }

    private void AdvanceAstrolabeSubStage(AstrolabeSubStage next)
    {
        _desperate.SubStage = next;
        _desperate.SubTimer = 0;
        _desperate.VolleyCount = 0;
        NPC.netUpdate = true;
    }

    // =========================================================================
    // АКТ I: DESPERATE — ASTROLABE COLLAPSE
    // =========================================================================
    private void RunDesperateAstrolabe(Player target)
    {
        _stance = AnimationStance.HexConclavePose;
        NPC.dontTakeDamage = true;

        if (_stateTimer == 1)
        {
            _desperate.Reset();
            _desperate.ArenaCenter = NPC.Center;
            _desperate.SubStage = AstrolabeSubStage.Attack1_EyePocketBarrage;
            _desperate.SubTimer = 0;
            _desperate.CameraZoom = DesperateBaseZoom;

            for (int i = 0; i < Main.maxPlayers; i++)
            {
                Player p = Main.player[i];
                if (!p.active || p.dead)
                    continue;

                float ang = (p.Center - _desperate.ArenaCenter).LengthSquared() > 64f
                    ? (p.Center - _desperate.ArenaCenter).ToRotation()
                    : 0f;
                Vector2 safeTrackPos = _desperate.ArenaCenter + new Vector2(MathF.Cos(ang) * 560f, MathF.Sin(ang) * 395f);
                if (Vector2.Distance(p.Center, safeTrackPos) > 130f)
                    GrandMasterAntiCheeseSystem.RelocatePlayerByBoss(p, safeTrackPos);
            }

            _desperate.PocketAngle = (target.Center - _desperate.ArenaCenter).SafeNormalize(Vector2.UnitX).ToRotation();
            NPC.netUpdate = true;

            PulseCamera(_desperate.ArenaCenter, Vector2.UnitY, 20f, 15f, 24);
            EffectDrawing.SpawnParallaxNeedleWave(_desperate.ArenaCenter, 42, 10f, 28f, Visuals.ScarletEmission, Visuals.BlindingCore, lengthScale: 1.35f);

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.35f, Volume = 1.15f }, _desperate.ArenaCenter);
                ScreenPostProcessSystem.TriggerNuclearBw(_desperate.ArenaCenter, strength: 1.0f, contrast: 5.8f, flashBoost: 0.30f, decay: 0.14f);
                ScreenPostProcessSystem.TriggerPixelSort(_desperate.ArenaCenter, strength: 0.95f, angle: 0f, threshold: 0.14f, streakLength: 0.22f, decay: 0.14f);
                ScreenPostProcessSystem.TriggerFisheye(_desperate.ArenaCenter, strength: -0.52f, radius: 1.15f, decay: 0.09f);
            }
        }

        _desperate.SubTimer++;
        if (_desperate.StarFlashPulse > 0f)
            _desperate.StarFlashPulse = Math.Max(0f, _desperate.StarFlashPulse - 0.10f);
        
        // Всегда держим зум 80% (кроме Атаки 5, где будет зум в глаз) и барьер экрана
        bool customZoomStage = _desperate.SubStage == AstrolabeSubStage.Attack5_ZoomBlinkAndDualGrid
            || (_desperate.SubStage == AstrolabeSubStage.Attack2_TentacleShrinkAndGreenSeal && _desperate.SubTimer <= Attack2ZoomPullbackTicks);
        if (!customZoomStage)
            _desperate.CameraZoom = DesperateBaseZoom;

        EnforceDesperateScreenBounds();

        if (IsDesperatePureBlackBackdrop)
        {
            Lighting.AddLight(NPC.Center, 1.35f, 1.35f, 1.35f);
            for (int i = 0; i < Main.maxPlayers; i++)
            {
                Player p = Main.player[i];
                if (p.active && !p.dead && Vector2.DistanceSquared(p.Center, _desperate.ArenaCenter) < 2800f * 2800f)
                    Lighting.AddLight(p.Center, 1.35f, 1.35f, 1.35f);
            }
        }

        switch (_desperate.SubStage)
        {
            case AstrolabeSubStage.Attack1_EyePocketBarrage:
                RunAstrolabeAttack1_EyePocketBarrage(target);
                break;
            case AstrolabeSubStage.Attack2_TentacleShrinkAndGreenSeal:
                RunAstrolabeAttack2_TentacleShrinkAndGreenSeal(target);
                break;
            case AstrolabeSubStage.Attack3_WheelWipeAndGiantEyes:
                RunAstrolabeAttack3_WheelWipeAndGiantEyes(target);
                break;
            case AstrolabeSubStage.Attack4_CenterEyeRapidVolley:
                RunAstrolabeAttack4_CenterEyeRapidVolley(target);
                break;
            case AstrolabeSubStage.Attack5_ZoomBlinkAndDualGrid:
                RunAstrolabeAttack5_ZoomBlinkAndDualGrid(target);
                break;
            case AstrolabeSubStage.Attack6_SpinningSquareGrid:
                RunAstrolabeAttack6_SpinningSquareGrid(target);
                break;
            case AstrolabeSubStage.Attack7_AbyssFallCorridor:
                RunAstrolabeAttack7_AbyssFallCorridor(target);
                break;
            case AstrolabeSubStage.Attack8_NoitaGoldEscape:
                RunAstrolabeAttack8_NoitaGoldEscape(target);
                break;
        }
    }

    // -------------------------------------------------------------------------
    // АТАКА 1: 23 шейдерных глаза-лазера (узкий карман 30°), обратный Fisheye,
    // VolumetricFog, FocusWarp, куча ParallaxNeedle и партиклов
    // -------------------------------------------------------------------------
    private void RunAstrolabeAttack1_EyePocketBarrage(Player target)
    {
        NPC.Center = Vector2.Lerp(NPC.Center, _desperate.ArenaCenter, 0.25f);
        NPC.velocity = Vector2.Zero;

        int t = _desperate.SubTimer;
       
        float ramp = Math.Clamp(t / 24f, 0f, 1f);
        float breath = 0.5f + 0.5f * MathF.Sin(t * 0.11f);

        RequestScreenPostProcess(
            focusWorldPos: _desperate.ArenaCenter,
            focusWarp: (0.28f + 0.14f * breath) * ramp,
            fisheye: 0f,
            edgeDepth: 0.68f * ramp,
            desaturate: 0f,
            volumetricFog: 0f,
            blindspot: (0.14f + 0.08f * breath) * ramp
        );

        if (!Main.dedServ)
        {
            Player local = Main.LocalPlayer;
            Vector2 vel = local.active ? local.velocity : target.velocity;
            float speedFactor = Math.Clamp(vel.Length() / 13f, 0f, 1.4f);
            Vector2 velUv = Vector2.Clamp(vel * 0.0012f, new Vector2(-0.024f), new Vector2(0.024f));

            ScreenPostProcessSystem.RequestVolumetricFog(VolumetricFogParams.Create(
                worldCenter: _desperate.ArenaCenter,
                density: 0.68f * ramp,
                darkColor: new Color(26, 2, 8),
                scatterColor: new Color(215, 20, 48),
                turbulence: 1.15f,
                clearRadius: 0.28f,
                underMaskedBw: false
            ));

            ScreenPostProcessSystem.RequestNineLivesPostProcess(new NineLivesPostProcessParams
            {
                Active = true,
                PlayerWorldCenter = _desperate.ArenaCenter,
                VelocityUv = velUv,
                ReverseFisheyeStrength = -(0.46f + 0.09f * breath) * ramp,
                MotionBlurStrength = (0.04f + speedFactor * 0.22f) * ramp,
                RadialBlurStrength = (0.06f + 0.06f * breath) * ramp,
                FogDensity = 0f,
                FogTurbulence = 1.0f,
                FogClearRadius = 0.28f,
                FogDarkColor = new Color(26, 2, 8),
                FogScatterColor = new Color(215, 20, 48),
                BlurClearWorldCenter = local.active ? local.Center : target.Center,
                BlurClearRadius = 0.14f
            });

            if (t % 2 == 0)
            {
                float randAng = Main.rand.NextFloat(MathHelper.TwoPi);
                Vector2 dir = randAng.ToRotationVector2();
                EffectDrawing.SpawnParallaxNeedleWave(
                    epicenterWorld: _desperate.ArenaCenter + dir * 95f,
                    count: 3,
                    minSpeed: 12f,
                    maxSpeed: 28f,
                    glowColor: new Color(245, 22, 58),
                    coreColor: new Color(255, 224, 180),
                    drag: 0.90f,
                    minLife: 14,
                    maxLife: 24,
                    lengthScale: 1.05f,
                    coneAngle: randAng,
                    coneSpread: 0.55f
                );

                for (int d = 0; d < 3; d++)
                {
                    Vector2 sparkDir = Main.rand.NextVector2Unit();
                    Dust dust = Dust.NewDustPerfect(
                        _desperate.ArenaCenter + sparkDir * Main.rand.NextFloat(40f, 160f),
                        d == 0 ? DustID.GoldFlame : DustID.CrimsonTorch,
                        sparkDir * Main.rand.NextFloat(8f, 19f),
                        Alpha: 25,
                        Scale: Main.rand.NextFloat(1.3f, 2.2f)
                    );
                    dust.noGravity = true;
                }
            }
        }

        if (t == 1)
        {
            BroadcastLine("Hold the razor aperture. Follow the turning gaze.", Visuals.MoltenGold);
            SpawnAttack1OvalLaserRings();
        }

        if (t >= Attack1FirstShotTick && (t - Attack1FirstShotTick) % Attack1ShotInterval == 0)
        {
            int beat = (t - Attack1FirstShotTick) / Attack1ShotInterval;

            if (beat == 10)
            {
                EffectDrawing.SpawnParallaxNeedleWave(_desperate.ArenaCenter, 44, 10f, 30f, Visuals.ScarletEmission, Visuals.BlindingCore, lengthScale: 1.4f);
                PulseCamera(_desperate.ArenaCenter, Vector2.UnitY, 20f, 15f, 22);
                if (!Main.dedServ)
                {
                    ScreenPostProcessSystem.TriggerNuclearBw(_desperate.ArenaCenter, strength: 1.0f, contrast: 6.4f, flashBoost: 0.35f, decay: 0.12f);
                    ScreenPostProcessSystem.TriggerPixelSort(_desperate.ArenaCenter, strength: 1.0f, angle: 0f, threshold: 0.12f, streakLength: 0.24f, decay: 0.12f);
                }

                AdvanceAstrolabeSubStage(AstrolabeSubStage.Attack2_TentacleShrinkAndGreenSeal);
                return;
            }

            if (beat >= 1 && beat <= 5)
                _desperate.PocketAngle = MathHelper.WrapAngle(_desperate.PocketAngle + Attack1PocketStepRad);
            else if (beat >= 6 && beat <= 9)
                _desperate.PocketAngle = MathHelper.WrapAngle(_desperate.PocketAngle - Attack1PocketStepRad);

            SpawnAttack1PocketEyeRing(_desperate.PocketAngle);
            _desperate.VolleyCount = beat + 1;
            NPC.netUpdate = true;
        }
    }

    private void SpawnAttack1PocketEyeRing(float pocketAngle)
    {
        PlayOneShotAnimation(BossAnimState.HandCast);
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        const int totalSlots = 24;
        const float safeHalfAngle = 0.20f;
        const float eyeRadius = 215f;
        int projType = ModContent.ProjectileType<DesperateOrbitEyeLaserProjectile>();
        int damage = GetScaledProjectileDamage(1.30f);

        GrandMasterTransientVfx.SpawnRunicCastHalo(NPC.GetSource_FromAI(), _desperate.ArenaCenter, GrandMasterCastWord.Astrolabe, radiusPx: 225f, rotation: pocketAngle);

        bool soundAssigned = false;
        for (int i = 0; i < totalSlots; i++)
        {
            float slotAngle = pocketAngle + i * (MathHelper.TwoPi / totalSlots);
            float diff = MathF.Abs(MathHelper.WrapAngle(slotAngle - pocketAngle));
            if (diff < safeHalfAngle)
                continue;

            Vector2 spawnPos = _desperate.ArenaCenter + slotAngle.ToRotationVector2() * eyeRadius;
            Projectile.NewProjectile(
                NPC.GetSource_FromAI(),
                spawnPos,
                Vector2.Zero,
                projType,
                damage,
                0f,
                Main.myPlayer,
                ai0: NPC.whoAmI,
                ai1: slotAngle,
                ai2: soundAssigned ? 1f : 0f
            );
            soundAssigned = true;
        }
    }
    private void SpawnAttack1OvalLaserRings()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        int ovalType = ModContent.ProjectileType<DesperateOvalLaserRingProjectile>();
        int damage = GetScaledProjectileDamage(1.35f);

        // Внутренний и внешний тёмно-алые овалы (как на разметке): создают чёткую кольцевую дорожку вокруг босса
        Projectile.NewProjectile(NPC.GetSource_FromAI(), _desperate.ArenaCenter, Vector2.Zero, ovalType, damage, 0f, Main.myPlayer, ai0: NPC.whoAmI, ai1: 0f);
        Projectile.NewProjectile(NPC.GetSource_FromAI(), _desperate.ArenaCenter, Vector2.Zero, ovalType, damage, 0f, Main.myPlayer, ai0: NPC.whoAmI, ai1: 1f);
    }

    // -------------------------------------------------------------------------
    // АТАКА 2: 3D-гироскоп на весь экран, 8 DrawFleshTentacle, 12 секунд,
    // дальний зелёный круг (с учётом зума 80%), 3 серии мелькающих глаз + инверсия
    // -------------------------------------------------------------------------
    private void RunAstrolabeAttack2_TentacleShrinkAndGreenSeal(Player target)
    {
        NPC.Center = Vector2.Lerp(NPC.Center, _desperate.ArenaCenter, 0.25f);
        NPC.velocity = Vector2.Zero;

        int t = _desperate.SubTimer;
         // Резкий зум на босса (1.55x) и плавный отъезд в 0.80x ровно за 1 секунду (60 тиков) с Motion/Radial Blur
        if (t <= Attack2ZoomPullbackTicks)
        {
            float zT = Math.Clamp((t - 1) / (float)(Attack2ZoomPullbackTicks - 1), 0f, 1f);
            float easeOut = 1f - MathF.Pow(1f - zT, 3f);
            _desperate.CameraZoom = MathHelper.Lerp(1.55f, DesperateBaseZoom, easeOut);

            if (!Main.dedServ && t < Attack2ZoomPullbackTicks)
            {
                float blurEnv = MathF.Pow(1f - zT, 1.55f);
                Player local = Main.LocalPlayer;
                ScreenPostProcessSystem.RequestNineLivesPostProcess(new NineLivesPostProcessParams
                {
                    Active = true,
                    PlayerWorldCenter = _desperate.ArenaCenter,
                    VelocityUv = Vector2.Zero,
                    ReverseFisheyeStrength = 0f,
                    MotionBlurStrength = 0f,
                    RadialBlurStrength = 0.62f * blurEnv,
                    FogDensity = 0f,
                    FogTurbulence = 0f,
                    FogClearRadius = 1f,
                    FogDarkColor = Color.Black,
                    FogScatterColor = Color.Black,
                    BlurClearWorldCenter = local.active ? local.Center : target.Center,
                    BlurClearRadius = 0.10f
                });
            }
        }
        else
        {
            _desperate.CameraZoom = DesperateBaseZoom;
        }

        if (t == 1)
        {
            _desperate.ShrinkCircleRadius = Attack2StartRadius;
            _desperate.GreenSealTimer = Attack2GreenSealLimitTicks;
            _desperate.StarCharge = 0f;
            _desperate.StarFlashPulse = 0f;
            _desperate.WheelAngle = 0f;
            _desperate.WheelWipeProgress = 0f;

            _desperate.GreenSealStage = 0;
            _desperate.GreenSealPos = PickFarGreenSealPosition(target.Center);

            BroadcastLine("THE SALT CLAIMS THE SCREEN! REACH THE GREEN SANCTUM IN 17 SECONDS!", new Color(70, 255, 115));

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                Projectile.NewProjectile(
                    NPC.GetSource_FromAI(),
                    _desperate.ArenaCenter,
                    Vector2.Zero,
                    ModContent.ProjectileType<DesperateFullScreenWheelProjectile>(),
                    0,
                    0f,
                    Main.myPlayer,
                    ai0: NPC.whoAmI
                );

                Projectile.NewProjectile(
                    NPC.GetSource_FromAI(),
                    _desperate.ArenaCenter,
                    Vector2.Zero,
                    ModContent.ProjectileType<DesperateTentacleShrinkCircleProjectile>(),
                    0,
                    0f,
                    Main.myPlayer,
                    ai0: NPC.whoAmI
                );

                Projectile.NewProjectile(
                    NPC.GetSource_FromAI(),
                    _desperate.GreenSealPos,
                    Vector2.Zero,
                    ModContent.ProjectileType<DesperateGreenSafeSealProjectile>(),
                    0,
                    0f,
                    Main.myPlayer,
                    ai0: NPC.whoAmI,
                    ai1: Attack2GreenSealRadius
                );
            }

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item103 with { Pitch = -0.35f, Volume = 1.15f }, _desperate.ArenaCenter);

            NPC.netUpdate = true;
        }

        float chargeNorm = Math.Clamp(_desperate.StarCharge, 0f, 1f);
        _desperate.WheelAngle += 0.020f + chargeNorm * 0.022f;

        float shrinkT = Math.Clamp(t / (float)Attack2ShrinkTicks, 0f, 1f);
        float easedShrink = shrinkT * shrinkT * (3f - 2f * shrinkT);
        _desperate.ShrinkCircleRadius = MathHelper.Lerp(Attack2StartRadius, Attack2EndRadius, easedShrink);

        // 3 серии мелькания глаз + инверсии (чёрный <-> белый)
        GetAttack2EyeFlickerState(out int burstIdx, out bool invertedPalette, out _);

        if (!Main.dedServ)
        {
            if (t == 180 || t == 480 || t == 780)
                SoundEngine.PlaySound(SoundID.Item103 with { Pitch = 0.55f, Volume = 0.85f }, _desperate.ArenaCenter);
            else if (t == 180 + 24 || t == 480 + 24 || t == 780 + 24)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.35f, Volume = 0.90f }, _desperate.ArenaCenter);
                ScreenPostProcessSystem.TriggerPixelSort(_desperate.ArenaCenter, strength: 0.90f, angle: 0f, threshold: 0.14f, streakLength: 0.20f, decay: 0.24f);
            }

            Color bgCol = invertedPalette ? Color.Black : Color.White;
            Color fgCol = invertedPalette ? Color.White : Color.Black;

            ScreenPostProcessSystem.RequestMaskedBw(MaskedBwParams.CircleSilhouette(
                centerWorld: _desperate.ArenaCenter,
                radiusPx: _desperate.ShrinkCircleRadius,
                bgColor: bgCol,
                fgColor: fgCol,
                invert: true,
                intensity: 1f,
                threshold: 0.018f,
                contrast: 26f,
                featherPx: 5f
            ));

            if (chargeNorm > 0.02f)
            {
                float curve = chargeNorm * chargeNorm;
                ScreenPostProcessSystem.RequestFocusWarp(
                    worldCenter: _desperate.ArenaCenter,
                    strength: 0.24f + curve * 1.10f + _desperate.StarFlashPulse * 0.35f,
                    powerScale: MathHelper.Lerp(0.18f, 0.45f, curve),
                    maxRadius: MathHelper.Lerp(0.22f, 0.54f, curve),
                    chroma: MathHelper.Lerp(0.002f, 0.011f, curve),
                    rise: 0.55f,
                    fall: 0.12f
                );

                if (chargeNorm > 0.55f && t % 52 == 0)
                {
                    ScreenPostProcessSystem.TriggerPixelSort(
                        _desperate.ArenaCenter,
                        strength: 0.55f + chargeNorm * 0.35f,
                        angle: _desperate.WheelAngle,
                        threshold: 0.14f,
                        streakLength: 0.16f + chargeNorm * 0.08f,
                        decay: 0.26f
                    );
                }
            }
        }

        // Спавн звёзд с краёв видимого экрана (с учётом зума 0.80)
        if (t >= 12 && t % 7 == 0 && Main.netMode != NetmodeID.MultiplayerClient)
            SpawnAttack2ConvergingStars(count: _orbProfile.OrbCount >= 6 ? 3 : 2);

        if (_desperate.GreenSealTimer > 0)
            _desperate.GreenSealTimer--;

        bool entered = t >= 18 && Vector2.Distance(target.Center, _desperate.GreenSealPos) <= Attack2GreenSealRadius - 6f;
        if (entered)
        {
            Vector2 oldSealPos = _desperate.GreenSealPos;

            // Первый вход: портал телепортируется 1 раз в противоположный дальний угол арены!
            if (_desperate.GreenSealStage == 0)
            {
                _desperate.GreenSealStage = 1;
                _desperate.GreenSealPos = PickFarGreenSealPosition(oldSealPos);
                // Гарантируем честный запас минимум 4.5 секунды на второй перелёт
                if (_desperate.GreenSealTimer < 270)
                    _desperate.GreenSealTimer = 270;
                NPC.netUpdate = true;

                EffectDrawing.SpawnParallaxNeedleWave(oldSealPos, 28, 10f, 26f, new Color(48, 255, 104), Color.White, lengthScale: 1.25f);
                EffectDrawing.SpawnParallaxNeedleWave(_desperate.GreenSealPos, 24, 9f, 22f, new Color(48, 255, 104), Color.White, lengthScale: 1.15f);
                PulseCamera(_desperate.GreenSealPos, Vector2.UnitY, 10f, 12f, 12);

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.45f, Volume = 1.05f }, oldSealPos);
                    ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(70, 255, 120), peakAlpha: 0.24f, fadeInTicks: 2, fadeOutTicks: 14, worldCenter: oldSealPos);
                    ScreenPostProcessSystem.TriggerPixelSort(oldSealPos, strength: 0.75f, angle: 0f, threshold: 0.14f, streakLength: 0.18f, decay: 0.22f);
                }

                BroadcastLine("THE SANCTUM SHIFTS! CATCH IT AGAIN!", new Color(70, 255, 115));
                return;
            }

            // Второй вход: закрываем Атаку 2 и запускаем 3D-переворот гироскопа (Атака 3)
            CleanupAttack2Projectiles(keepFullScreenWheel: true);
            _desperate.WheelWipeProgress = 0f;

            PulseCamera(_desperate.ArenaCenter, Vector2.UnitY, 18f, 15f, 20);
            EffectDrawing.SpawnParallaxNeedleWave(oldSealPos, 32, 10f, 26f, new Color(48, 255, 96), Color.White, lengthScale: 1.30f);

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.20f, Volume = 1.10f }, oldSealPos);
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.20f, Volume = 1.15f }, _desperate.ArenaCenter);
                ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(80, 255, 130), peakAlpha: 0.34f, fadeInTicks: 2, fadeOutTicks: 18, worldCenter: oldSealPos);
            }

            AdvanceAstrolabeSubStage(AstrolabeSubStage.Attack3_WheelWipeAndGiantEyes);
            return;
        }

        if (_desperate.GreenSealTimer <= 0)
        {
            for (int i = 0; i < Main.maxPlayers; i++)
            {
                Player p = Main.player[i];
                if (!p.active || p.dead)
                    continue;

                if (Vector2.Distance(p.Center, _desperate.GreenSealPos) > Attack2GreenSealRadius)
                {
                    if (p.whoAmI == Main.myPlayer)
                    {
                        ScreenPostProcessSystem.TriggerPureInvert(18);
                        p.KillMe(
                            PlayerDeathReason.ByCustomReason(
                                NetworkText.FromLiteral($"{p.name} was annihilated by the Star-Charged Conclave.")
                            ),
                            9999.0,
                            0
                        );
                    }
                }
            }

            CleanupAttack2Projectiles(keepFullScreenWheel: true);
            _desperate.WheelWipeProgress = 0f;
            AdvanceAstrolabeSubStage(AstrolabeSubStage.Attack3_WheelWipeAndGiantEyes);
        }
    }

    private Vector2 PickFarGreenSealPosition(Vector2 avoidWorldPos)
    {
        Vector2 half = GetDesperateVisibleHalfSize();
        Vector2 rel = avoidWorldPos - _desperate.ArenaCenter;
        float sideX = rel.X >= 0f ? -1f : 1f;
        float sideY = rel.Y >= 0f ? -1f : 1f;
        if (MathF.Abs(rel.Y) < 55f)
            sideY = Main.rand.NextBool() ? 1f : -1f;

        float maxX = Math.Max(580f, half.X - Attack2GreenSealRadius - 65f);
        float maxY = Math.Max(310f, half.Y - Attack2GreenSealRadius - 55f);

        return _desperate.ArenaCenter + new Vector2(
            sideX * Main.rand.NextFloat(maxX * 0.84f, maxX),
            sideY * Main.rand.NextFloat(maxY * 0.72f, maxY)
        );
    }

    private void SpawnAttack2ConvergingStars(int count)
    {
        int starType = ModContent.ProjectileType<DesperateConvergingStarProjectile>();
        int damage = GetScaledProjectileDamage(1.15f);
        Vector2 half = GetDesperateVisibleHalfSize();
        float edgeX = half.X + 45f;
        float edgeY = half.Y + 45f;

        for (int i = 0; i < count; i++)
        {
            int edge = Main.rand.Next(4);
            Vector2 spawnOffset = edge switch
            {
                0 => new Vector2(Main.rand.NextFloat(-edgeX, edgeX), -edgeY),
                1 => new Vector2(Main.rand.NextFloat(-edgeX, edgeX), edgeY),
                2 => new Vector2(-edgeX, Main.rand.NextFloat(-edgeY, edgeY)),
                _ => new Vector2(edgeX, Main.rand.NextFloat(-edgeY, edgeY))
            };

            Vector2 spawnPos = _desperate.ArenaCenter + spawnOffset;
            Vector2 toBoss = (_desperate.ArenaCenter - spawnPos).SafeNormalize(Vector2.UnitY);
            Vector2 initialVel = toBoss.RotatedBy(Main.rand.NextFloat(-0.06f, 0.06f)) * Main.rand.NextFloat(3.4f, 4.9f);

            Projectile.NewProjectile(
                NPC.GetSource_FromAI(),
                spawnPos,
                initialVel,
                starType,
                damage,
                0f,
                Main.myPlayer,
                ai0: NPC.whoAmI,
                ai1: Main.rand.NextFloat(0.88f, 1.28f),
                ai2: Main.rand.Next(6)
            );
        }
    }

    private void CleanupAttack2Projectiles(bool keepFullScreenWheel)
    {
        int tentacleType = ModContent.ProjectileType<DesperateTentacleShrinkCircleProjectile>();
        int sealType = ModContent.ProjectileType<DesperateGreenSafeSealProjectile>();
        int starType = ModContent.ProjectileType<DesperateConvergingStarProjectile>();
        int wheelType = ModContent.ProjectileType<DesperateFullScreenWheelProjectile>();

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active)
                continue;

            if (p.type == tentacleType || p.type == sealType || p.type == starType || (!keepFullScreenWheel && p.type == wheelType))
                p.Kill();
        }
    }

    // -------------------------------------------------------------------------
    // АТАКА 3: 3D-переворот гироскопа на 180° стирает ЧБ (с правого верха в левый низ)
    // -> 5 шейдерных гигантских глаз с математикой прямого vs диагонального угла
    // -------------------------------------------------------------------------
    private void RunAstrolabeAttack3_WheelWipeAndGiantEyes(Player target)
    {
        int t = _desperate.SubTimer;

        if (t == 1)
        {
            _desperate.WheelWipeProgress = 0f;
            _desperate.VolleyCount = 0;

            if (!Main.dedServ)
            {
                ScreenPostProcessSystem.TriggerPixelSort(_desperate.ArenaCenter, strength: 1.0f, angle: Attack3GyroSweepAngleRad, threshold: 0.12f, streakLength: 0.24f, decay: 0.12f);
                ScreenPostProcessSystem.TriggerFisheye(_desperate.ArenaCenter, strength: -0.45f, radius: 1.15f, decay: 0.10f);
            }
        }

        // Фаза 3A (тики 1..44): 3D-переворот гироскопа на 180° стирает ЧБ по диагонали
        if (t <= Attack3WipeTicks)
        {
            NPC.Center = Vector2.Lerp(NPC.Center, _desperate.ArenaCenter, 0.22f);
            NPC.velocity = Vector2.Zero;

            float progress = Math.Clamp(t / (float)Attack3WipeTicks, 0f, 1f);
            float eased = progress * progress * (3f - 2f * progress);
            _desperate.WheelWipeProgress = eased;
            _desperate.WheelAngle += 0.085f;

            // Точная 3D-проекция переднего ребра переворачивающегося гироскопа (1:1 с Draw3DGyroscopeQuad)
            float flip = eased * MathHelper.Pi;
            float edgeZ = -Attack3GyroWipeRadius * MathF.Sin(flip);
            float denom = Math.Max(0.25f, 1f - edgeZ / Attack3GyroCameraDist);
            float signedOffsetPx = (-Attack3GyroWipeRadius * MathF.Cos(flip)) / denom;
            if (!Main.dedServ)
            {
                ScreenPostProcessSystem.RequestMaskedBw(MaskedBwParams.DiagonalWipeSilhouette(
                    originWorld: _desperate.ArenaCenter,
                    sweepAngleRad: Attack3GyroSweepAngleRad,
                    signedOffsetPx: signedOffsetPx,
                    bgColor: Color.White,
                    fgColor: Color.Black,
                    invert: true,
                    intensity: 1f,
                    threshold: 0.018f,
                    contrast: 26f,
                    featherPx: 18f
                ));

                ScreenPostProcessSystem.RequestFocusWarp(
                    worldCenter: _desperate.ArenaCenter,
                    strength: MathF.Sin(progress * MathHelper.Pi) * 0.72f,
                    powerScale: 0.30f,
                    maxRadius: 0.65f,
                    chroma: 0.008f,
                    rise: 0.75f,
                    fall: 0.12f
                );
            }
            return;
        }

        // Фаза 3B: 5 атак гигантского шейдерного глаза
        NPC.Center = Vector2.Lerp(NPC.Center, _desperate.ArenaCenter, 0.10f);
        NPC.velocity *= 0.85f;

        RequestScreenPostProcess(
            focusWorldPos: target.Center,
            focusWarp: 0.12f,
            fisheye: 0f,
            edgeDepth: 0.48f,
            desaturate: 0f,
            volumetricFog: 0f,
            blindspot: 0.08f
        );

        if (!Main.dedServ)
        {
            ScreenPostProcessSystem.RequestVolumetricFog(VolumetricFogParams.Create(
                worldCenter: target.Center,
                density: 0.42f,
                darkColor: new Color(24, 2, 8),
                scatterColor: new Color(195, 18, 46),
                turbulence: 1.0f,
                clearRadius: 0.32f,
                underMaskedBw: false
            ));
        }

        if (t == Attack3FirstEyeTick - 4)
            BroadcastLine("Force the gaze onto a true axis—never let it cut the diagonal!", Visuals.MoltenGold);

        if (_desperate.VolleyCount < Attack3TotalEyes
            && t >= Attack3FirstEyeTick
            && (t - Attack3FirstEyeTick) % Attack3EyeInterval == 0)
        {
            SpawnAttack3CardinalGiantEye(target, _desperate.VolleyCount);
            _desperate.VolleyCount++;
            NPC.netUpdate = true;
        }

        int endTick = Attack3FirstEyeTick + (Attack3TotalEyes - 1) * Attack3EyeInterval + 66;
        if (t >= endTick)
            AdvanceAstrolabeSubStage(AstrolabeSubStage.Attack4_CenterEyeRapidVolley);
    }

    private void SpawnAttack3CardinalGiantEye(Player target, int shotIndex)
    {
        PlayOneShotAnimation(BossAnimState.HandCast);
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        ReadOnlySpan<float> baseAngles =
        [
            0f,
            MathHelper.Pi,
            -MathHelper.PiOver2,
            0f,
            MathHelper.PiOver2
        ];

        float spawnAngle = baseAngles[shotIndex % baseAngles.Length] + Main.rand.NextFloat(-0.24f, 0.24f);
        Vector2 spawnPos = target.Center + spawnAngle.ToRotationVector2() * 380f;

        GrandMasterTransientVfx.SpawnRunicCastHalo(NPC.GetSource_FromAI(), spawnPos, GrandMasterCastWord.Pierce, radiusPx: 165f);

        Projectile.NewProjectile(
            NPC.GetSource_FromAI(),
            spawnPos,
            Vector2.Zero,
            ModContent.ProjectileType<DesperateCardinalGiantEyeProjectile>(),
            GetScaledProjectileDamage(1.85f),
            0f,
            Main.myPlayer,
            ai0: target.whoAmI,
            ai1: NPC.whoAmI,
            ai2: shotIndex
        );
    }

    // -------------------------------------------------------------------------
    // АТАКА 4: Глаз спавнится прямо в центре босса и даёт 8 очень быстрых залпов
    // в игрока (требует дистанции и высокой вертикальной скорости полёта)
    // -------------------------------------------------------------------------
    private void RunAstrolabeAttack4_CenterEyeRapidVolley(Player target)
    {
        NPC.Center = Vector2.Lerp(NPC.Center, _desperate.ArenaCenter, 0.24f);
        NPC.velocity = Vector2.Zero;

        int t = _desperate.SubTimer;
        float ramp = Math.Clamp(t / 18f, 0f, 1f);

        RequestScreenPostProcess(
            focusWorldPos: _desperate.ArenaCenter,
            focusWarp: 0.22f * ramp,
            fisheye: 0f,
            edgeDepth: 0.58f * ramp,
            desaturate: 0f,
            volumetricFog: 0f,
            blindspot: 0.14f * ramp
        );

        if (!Main.dedServ)
        {
            Player local = Main.LocalPlayer;
            Vector2 vel = local.active ? local.velocity : target.velocity;
            float speedFactor = Math.Clamp(vel.Length() / 13f, 0f, 1.4f);

            ScreenPostProcessSystem.RequestVolumetricFog(VolumetricFogParams.Create(
                worldCenter: _desperate.ArenaCenter,
                density: 0.52f * ramp,
                darkColor: new Color(24, 2, 8),
                scatterColor: new Color(215, 22, 52),
                turbulence: 1.15f,
                clearRadius: 0.30f,
                underMaskedBw: false
            ));

            ScreenPostProcessSystem.RequestNineLivesPostProcess(new NineLivesPostProcessParams
            {
                Active = true,
                PlayerWorldCenter = _desperate.ArenaCenter,
                VelocityUv = Vector2.Clamp(vel * 0.0010f, new Vector2(-0.020f), new Vector2(0.020f)),
                ReverseFisheyeStrength = -0.34f * ramp,
                MotionBlurStrength = speedFactor * 0.16f * ramp,
                RadialBlurStrength = 0.08f * ramp,
                FogDensity = 0f,
                FogTurbulence = 1.0f,
                FogClearRadius = 0.30f,
                FogDarkColor = new Color(24, 2, 8),
                FogScatterColor = new Color(215, 22, 52),
                BlurClearWorldCenter = local.active ? local.Center : target.Center,
                BlurClearRadius = 0.15f
            });
        }

        if (t == 1)
        {
            BroadcastLine("ASCEND OR BE SEVERED! EIGHT RAPID VERDICTS!", Visuals.ScarletEmission);
            PlayOneShotAnimation(BossAnimState.SealChannel);
            PulseCamera(_desperate.ArenaCenter, Vector2.UnitY, 16f, 14f, 16);

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                GrandMasterTransientVfx.SpawnRunicCastHalo(NPC.GetSource_FromAI(), _desperate.ArenaCenter, GrandMasterCastWord.Pierce, radiusPx: 235f);
                Projectile.NewProjectile(
                    NPC.GetSource_FromAI(),
                    _desperate.ArenaCenter,
                    Vector2.Zero,
                    ModContent.ProjectileType<DesperateCenterRapidEyeProjectile>(),
                    GetScaledProjectileDamage(1.65f),
                    0f,
                    Main.myPlayer,
                    ai0: target.whoAmI,
                    ai1: NPC.whoAmI
                );
            }

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.35f, Volume = 1.15f }, _desperate.ArenaCenter);
                ScreenPostProcessSystem.TriggerFisheye(_desperate.ArenaCenter, strength: -0.48f, radius: 1.15f, decay: 0.10f);
            }
        }

        // Ждём завершения всех 8 залпов (24 тика открытия + 8 * 19 тиков + 18 тиков паузы = 194 тика)
        if (t >= DesperateCenterRapidEyeProjectile.TotalAttack4Ticks)
            AdvanceAstrolabeSubStage(AstrolabeSubStage.Attack5_ZoomBlinkAndDualGrid);
    }

    // -------------------------------------------------------------------------
    // АТАКА 5: Зум камеры в центральный глаз -> моргание -> откат камеры ->
    // мир становится ЧЁРНО-КРАСНЫМ (фон чёрный, игрок и снаряды красные) ->
    // 4 двойных цикла: квадратная сетка лазеров -> мгновенно диагональная сетка
    // -------------------------------------------------------------------------
    private void RunAstrolabeAttack5_ZoomBlinkAndDualGrid(Player target)
    {
        NPC.Center = Vector2.Lerp(NPC.Center, _desperate.ArenaCenter, 0.28f);
        NPC.velocity = Vector2.Zero;

        const int ZoomInEnd = 24;
        const int BlinkClosedTick = 33;
        const int BlinkOpenEnd = 44;
        const int ZoomOutEnd = 68;
        const int GridStartTick = 68;
        const int DoubleWaveStep = 82;   // Спокойный читаемый ритм
        const int DiagDelayAfterSquare = 34;
        const int TotalDoubleWaves = 7;
        const int Attack5TotalDuration = GridStartTick + TotalDoubleWaves * DoubleWaveStep + 24;

        int t = _desperate.SubTimer;

        // 1. Спавн моргающего глаза в центре босса на 1-м тике
        if (t == 1)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                Projectile.NewProjectile(
                    NPC.GetSource_FromAI(),
                    _desperate.ArenaCenter,
                    Vector2.Zero,
                    ModContent.ProjectileType<DesperateAttack5BlinkEyeProjectile>(),
                    0,
                    0f,
                    Main.myPlayer,
                    ai0: NPC.whoAmI,
                    ai1: target.whoAmI
                );
            }

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item103 with { Pitch = -0.45f, Volume = 1.05f }, _desperate.ArenaCenter);
        }

        // 2. Хореография зума камеры: наезд в глаз (0.80 -> 2.35) -> пауза на моргании -> отъезд (2.35 -> 0.80)
        if (t <= ZoomInEnd)
        {
            float zT = Math.Clamp(t / (float)ZoomInEnd, 0f, 1f);
            float ease = zT * zT * (3f - 2f * zT);
            _desperate.CameraZoom = MathHelper.Lerp(DesperateBaseZoom, 2.35f, ease);
        }
        else if (t <= BlinkOpenEnd)
        {
            _desperate.CameraZoom = 2.35f;
        }
        else if (t <= ZoomOutEnd)
        {
            float outT = (t - BlinkOpenEnd) / (float)(ZoomOutEnd - BlinkOpenEnd);
            float easeOut = 1f - MathF.Pow(1f - outT, 3f);
            _desperate.CameraZoom = MathHelper.Lerp(2.35f, DesperateBaseZoom, easeOut);

            if (!Main.dedServ && t < ZoomOutEnd)
            {
                float blurEnv = MathF.Pow(1f - outT, 1.5f);
                Player local = Main.LocalPlayer;
                ScreenPostProcessSystem.RequestNineLivesPostProcess(new NineLivesPostProcessParams
                {
                    Active = true,
                    PlayerWorldCenter = _desperate.ArenaCenter,
                    VelocityUv = Vector2.Zero,
                    ReverseFisheyeStrength = -0.36f * blurEnv,
                    MotionBlurStrength = 0f,
                    RadialBlurStrength = 0.52f * blurEnv,
                    FogDensity = 0f,
                    FogTurbulence = 0f,
                    FogClearRadius = 1f,
                    FogDarkColor = Color.Black,
                    FogScatterColor = Color.Black,
                    BlurClearWorldCenter = local.active ? local.Center : target.Center,
                    BlurClearRadius = 0.14f
                });
            }
        }
        else
        {
            _desperate.CameraZoom = DesperateBaseZoom;
        }

        // 3. Момент полного закрытия века: щелчок и переключение всего мира в ЧЁРНО-КРАСНЫЙ силуэт
        if (t == BlinkClosedTick)
        {
            BroadcastLine("THE CRIMSON LATTICE AWAKENS!", Visuals.ScarletEmission);
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                Projectile.NewProjectile(
                    NPC.GetSource_FromAI(),
                    _desperate.ArenaCenter,
                    Vector2.Zero,
                    ModContent.ProjectileType<DesperateAttack5AmbientGlyphsProjectile>(),
                    0,
                    0f,
                    Main.myPlayer,
                    ai0: NPC.whoAmI
                );
            }
            PulseCamera(_desperate.ArenaCenter, Vector2.UnitY, 22f, 15f, 22);
            EffectDrawing.SpawnParallaxNeedleWave(_desperate.ArenaCenter, 44, 12f, 34f, new Color(255, 22, 48), Color.White, lengthScale: 1.45f);

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Roar with { Pitch = -0.35f, Volume = 1.15f }, _desperate.ArenaCenter);
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.45f, Volume = 1.20f }, _desperate.ArenaCenter);
                ScreenPostProcessSystem.TriggerPixelSort(_desperate.ArenaCenter, strength: 1.0f, angle: 0f, threshold: 0.10f, streakLength: 0.28f, decay: 0.12f);
                ScreenPostProcessSystem.TriggerNuclearBw(_desperate.ArenaCenter, strength: 1.0f, contrast: 7.5f, flashBoost: 0.30f, decay: 0.14f);
                ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(255, 20, 44), peakAlpha: 0.45f, fadeInTicks: 2, fadeOutTicks: 18, worldCenter: _desperate.ArenaCenter);
            }
        }

        // 4. Полноэкранный ЧЁРНО-КРАСНЫЙ режим: фон #000000, игрок и все сущности ярко-красные #FF1A36
        if (!Main.dedServ && t >= BlinkClosedTick)
        {
            ScreenPostProcessSystem.RequestMaskedBw(MaskedBwParams.FullScreenSilhouette(
                bgColor: Color.Black,
                fgColor: new Color(255, 24, 52),
                intensity: 1f,
                threshold: 0.018f,
                contrast: 26f
            ));
        }

        // 5. Двойная сетка лазеров: Квадратная (0°/90°) -> почти мгновенно Диагональная (±45°)
        if (t >= GridStartTick && Main.netMode != NetmodeID.MultiplayerClient)
        {
            int gridElapsed = t - GridStartTick;
            int cycleIdx = gridElapsed / DoubleWaveStep;
            int local = gridElapsed % DoubleWaveStep;

            if (cycleIdx < TotalDoubleWaves)
            {
                if (local == 0)
                    SpawnAttack5LaserGrid(target, isDiagonal: false, cycleIdx);
                else if (local == DiagDelayAfterSquare)
                    SpawnAttack5LaserGrid(target, isDiagonal: true, cycleIdx);
            }
        }

        if (t >= Attack5TotalDuration)
        {
            _desperate.CameraZoom = DesperateBaseZoom;
            AdvanceAstrolabeSubStage(AstrolabeSubStage.Attack6_SpinningSquareGrid);
        }
        // if (t >= Attack5TotalDuration)
        // {
        //     _desperate.CameraZoom = DesperateBaseZoom;

        //     if (!Main.dedServ)
        //     {
        //         ScreenPostProcessSystem.TriggerNuclearBw(_desperate.ArenaCenter, strength: 1.0f, contrast: 7.0f, flashBoost: 0.38f, decay: 0.10f);
        //         ScreenPostProcessSystem.TriggerPixelSort(_desperate.ArenaCenter, strength: 1.0f, angle: MathHelper.PiOver4, threshold: 0.10f, streakLength: 0.30f, decay: 0.10f);
        //         ScreenPostProcessSystem.RequestSoftScreenFlash(Color.White, peakAlpha: 0.72f, fadeInTicks: 2, fadeOutTicks: 26, worldCenter: _desperate.ArenaCenter);
        //     }

        //     if (_orbProfile.UnlocksSaltApotheosis)
        //     {
        //         BroadcastLine("Eleven axioms humming in unison... Behold the Salt of the Firmament!", Visuals.BlindingCore);
        //         TransitionTo(BossPhaseState.Desperate_SaltApotheosis);
        //     }
        //     else
        //     {
        //         TransitionTo(BossPhaseState.DeathSupernova);
        //     }
        // }
    }

    private void SpawnAttack5LaserGrid(Player target, bool isDiagonal, int cycleIdx)
    {
        PlayOneShotAnimation(BossAnimState.HandCast);

        const float spacing = 245f;
        const int halfLines = 6; // 13 линий на ось -> гарантированно перекрывает всю 80%-арену
        int projType = ModContent.ProjectileType<DesperateRedGridLaserProjectile>();
        int damage = GetScaledProjectileDamage(1.50f);

        float baseAngle = isDiagonal ? MathHelper.PiOver4 : 0f;
        // Смещаем фазу сетки относительно игрока, чтобы каждый цикл заставлял ловить тайминг движения
        float phaseA = Main.rand.NextFloat(-spacing * 0.45f, spacing * 0.45f);
        float phaseB = Main.rand.NextFloat(-spacing * 0.45f, spacing * 0.45f);

        bool soundAssigned = false;
        for (int axis = 0; axis < 2; axis++)
        {
            float angle = baseAngle + axis * MathHelper.PiOver2;
            Vector2 dir = angle.ToRotationVector2();
            Vector2 perp = new(-dir.Y, dir.X);
            float phase = axis == 0 ? phaseA : phaseB;

            for (int i = -halfLines; i <= halfLines; i++)
            {
                Vector2 lineCenter = _desperate.ArenaCenter + perp * (i * spacing + phase);
                Vector2 startPos = lineCenter - dir * 1850f;

                Projectile.NewProjectile(
                    NPC.GetSource_FromAI(),
                    startPos,
                    Vector2.Zero,
                    projType,
                    damage,
                    0f,
                    Main.myPlayer,
                    ai0: angle,
                    ai1: isDiagonal ? 1f : 0f,
                    ai2: soundAssigned ? 1f : 0f
                );
                soundAssigned = true;
            }
        }
    }

    internal void DebugForcePhase(BossPhaseState targetState, Player target, int? overrideOrbCount = null)
    {
        if (!_initialized)
        {
            InitializeEncounter(target);
            _initialized = true;
        }

        int? effectiveOrbs = overrideOrbCount;
        if (!effectiveOrbs.HasValue && targetState == BossPhaseState.Desperate_SaltApotheosis && !_orbProfile.UnlocksSaltApotheosis)
            effectiveOrbs = 12;

        if (effectiveOrbs.HasValue)
        {
            int clamped = Math.Clamp(effectiveOrbs.Value, 0, 15);
            _orbProfile = GrandMasterOrbScaleProfile.FromOrbCount(clamped);
            NPC.lifeMax = (int)(Balance.BaseMaxLife * _orbProfile.HealthMultiplier);
        }

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.ModProjectile?.Mod == Mod)
                p.Kill();
        }

        _readyToDie = false;
        _phase3HpFloorAnnounced = false;

        bool pastPhase1 = targetState is BossPhaseState.Phase2Transition_AlchemicalRings
            or BossPhaseState.Phase2_UnboundWandcraft
            or BossPhaseState.Phase25_SunkenConclave
            or BossPhaseState.Ultimate1_SauvanYdin
            or BossPhaseState.Ultimate2_ThousandEyes
            or BossPhaseState.Phase3_SovereignConclave
            or BossPhaseState.Desperate_AstrolabeCollapse
            or BossPhaseState.Desperate_SaltApotheosis
            or BossPhaseState.DeathSupernova;

        bool pastPhase2 = targetState is BossPhaseState.Ultimate2_ThousandEyes
            or BossPhaseState.Phase3_SovereignConclave
            or BossPhaseState.Desperate_AstrolabeCollapse
            or BossPhaseState.Desperate_SaltApotheosis
            or BossPhaseState.DeathSupernova;

        bool isDesperateOrDeath = targetState is BossPhaseState.Desperate_AstrolabeCollapse
            or BossPhaseState.Desperate_SaltApotheosis
            or BossPhaseState.DeathSupernova;

        _phase2Announced = pastPhase1;
        _phase25Triggered = pastPhase2 || targetState == BossPhaseState.Phase25_SunkenConclave;
        _ultimate2Triggered = pastPhase2;
        _phase3AllAttacksCompleted = isDesperateOrDeath;
        _desperateTriggered = isDesperateOrDeath;

        NPC.life = targetState switch
        {
            BossPhaseState.IntroRitual or BossPhaseState.Phase1_MeasuredConclave => NPC.lifeMax,
            BossPhaseState.Phase2Transition_AlchemicalRings or BossPhaseState.Phase2_UnboundWandcraft
                or BossPhaseState.Phase25_SunkenConclave or BossPhaseState.Ultimate1_SauvanYdin => GetPhase2FloorLife(),
            BossPhaseState.Ultimate2_ThousandEyes or BossPhaseState.Phase3_SovereignConclave => GetPhase2EndFloorLife(),
            BossPhaseState.Desperate_AstrolabeCollapse or BossPhaseState.Desperate_SaltApotheosis => GetDesperateFloorLife(),
            BossPhaseState.DeathSupernova => 1,
            _ => NPC.lifeMax
        };

        NPC.Center = targetState == BossPhaseState.Desperate_AstrolabeCollapse
            ? target.Center + new Vector2(-420f, 0f)
            : target.Center + new Vector2(0f, -340f);
        NPC.velocity = Vector2.Zero;

        TransitionTo(targetState);

        if (targetState == BossPhaseState.Phase2Transition_AlchemicalRings)
            SpawnAlchemicalHazardRings();

        if (targetState == BossPhaseState.Desperate_SaltApotheosis)
            _desperate.ArenaCenter = target.Center;

        NPC.netUpdate = true;
    }
    // -------------------------------------------------------------------------
    // АТАКА 6: Вращающаяся и движущаяся квадратная сетка (направление вращения
    // зависит от стороны игрока) с лёгким MotionBlur (не на перса),
    // спустя 3 секунды — весь экран втягивается в игрока -> Атака 7
    // -------------------------------------------------------------------------
    private void RunAstrolabeAttack6_SpinningSquareGrid(Player target)
    {
        NPC.Center = Vector2.Lerp(NPC.Center, _desperate.ArenaCenter, 0.25f);
        NPC.velocity = Vector2.Zero;

        const int GridTelegraphTicks = 26;
        const int GridSpinDuration = 180; // Ровно 3.0 секунды
        const int ImplosionStartTick = GridTelegraphTicks + GridSpinDuration; // 206
        const int ImplosionDuration = 38;
        const int TotalAttack6Ticks = ImplosionStartTick + ImplosionDuration; // 244

        int t = _desperate.SubTimer;

        if (t == 1)
        {
            BroadcastLine("HOLD YOUR ALTITUDE INSIDE THE TURNING CAGE!", Visuals.ScarletEmission);
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                Projectile.NewProjectile(
                    NPC.GetSource_FromAI(),
                    target.Center,
                    Vector2.Zero,
                    ModContent.ProjectileType<DesperateSpinningSquareGridProjectile>(),
                    GetScaledProjectileDamage(1.55f),
                    0f,
                    Main.myPlayer,
                    ai0: NPC.whoAmI,
                    ai1: target.whoAmI
                );
            }
        }

        // Сохраняем красно-чёрную палитру до финального срыва в Атаку 7
        if (!Main.dedServ)
        {
            ScreenPostProcessSystem.RequestMaskedBw(MaskedBwParams.FullScreenSilhouette(
                bgColor: Color.Black,
                fgColor: new Color(255, 24, 52),
                intensity: 1f,
                threshold: 0.018f,
                contrast: 26f
            ));

            Player local = Main.LocalPlayer;
            Vector2 playerPos = local.active ? local.Center : target.Center;

            if (t >= GridTelegraphTicks && t < ImplosionStartTick)
            {
                // Небольшой MotionBlur во время вращения сетки — строго с чистой зоной на персонаже!
                float spinSign = playerPos.X >= _desperate.ArenaCenter.X ? 1f : -1f;
                Vector2 tangDir = new Vector2(0f, spinSign * 0.014f);

                ScreenPostProcessSystem.RequestNineLivesPostProcess(new NineLivesPostProcessParams
                {
                    Active = true,
                    PlayerWorldCenter = _desperate.ArenaCenter,
                    VelocityUv = tangDir,
                    ReverseFisheyeStrength = -0.18f,
                    MotionBlurStrength = 0.24f,
                    RadialBlurStrength = 0.09f,
                    FogDensity = 0f,
                    FogTurbulence = 0f,
                    FogClearRadius = 1f,
                    FogDarkColor = Color.Black,
                    FogScatterColor = Color.Black,
                    BlurClearWorldCenter = playerPos,
                    BlurClearRadius = 0.14f
                });
            }
            else if (t >= ImplosionStartTick)
            {
                // Спустя 3 секунды: ВЕСЬ экран втягивается в точку игрока!
                float impT = Math.Clamp((t - ImplosionStartTick) / (float)ImplosionDuration, 0f, 1f);
                float curve = impT * impT;

                if (t == ImplosionStartTick)
                {
                    SoundEngine.PlaySound(SoundID.Item105 with { Pitch = -0.45f, Volume = 1.15f }, playerPos);
                    PulseCamera(playerPos, Vector2.UnitY, 14f, 14f, 16);
                }

                ScreenPostProcessSystem.RequestWorldSpaceWarp(
                    worldCenter: playerPos,
                    strength: MathHelper.Lerp(0.45f, 2.45f, curve),
                    powerScale: MathHelper.Lerp(0.24f, 0.72f, curve),
                    maxRadius: MathHelper.Lerp(0.65f, 1.45f, curve),
                    chroma: MathHelper.Lerp(0.004f, 0.022f, curve),
                    rise: 0.90f,
                    fall: 0.10f
                );

                ScreenPostProcessSystem.TriggerFisheye(
                    worldCenter: playerPos,
                    strength: MathHelper.Lerp(0.18f, 0.85f, curve),
                    radius: 1.35f,
                    decay: 0.14f
                );

                ScreenPostProcessSystem.RequestNineLivesPostProcess(new NineLivesPostProcessParams
                {
                    Active = true,
                    PlayerWorldCenter = playerPos,
                    VelocityUv = Vector2.Zero,
                    ReverseFisheyeStrength = 0f,
                    MotionBlurStrength = 0f,
                    RadialBlurStrength = MathHelper.Lerp(0.18f, 0.88f, curve),
                    FogDensity = 0f,
                    FogTurbulence = 0f,
                    FogClearRadius = 1f,
                    FogDarkColor = Color.Black,
                    FogScatterColor = Color.Black,
                    BlurClearWorldCenter = playerPos,
                    BlurClearRadius = 0.08f
                });

                if (t == TotalAttack6Ticks - 3)
                {
                    ScreenPostProcessSystem.TriggerNuclearBw(playerPos, strength: 1.0f, contrast: 7.5f, flashBoost: 0.35f, decay: 0.14f);
                    ScreenPostProcessSystem.TriggerPixelSort(playerPos, strength: 1.0f, angle: MathHelper.PiOver2, threshold: 0.10f, streakLength: 0.32f, decay: 0.14f);
                }
            }
        }

        if (t >= TotalAttack6Ticks)
            AdvanceAstrolabeSubStage(AstrolabeSubStage.Attack7_AbyssFallCorridor);
    }

   // -------------------------------------------------------------------------
    // АТАКА 7: Старт внизу в центре -> игрок сам взлетает вверх по плавному
    // S-коридору на 2 экрана до зелёного SANCTUM сверху.
    // Лимит: 14 секунд (иначе мгновенная смерть). Чем меньше времени — тем чаще
    // и сильнее PixelSort, и тем ядрёнее и чаще NuclearBw (без мельтешения).
    // -------------------------------------------------------------------------
    private int GetAttack7TimeLimitTicks() =>
        Math.Max(270, 540 - (_orbProfile.OrbCount / 3) * 60); // 9с база, -1с за каждые 3 Axiom (пол 4.5с)
    private void RunAstrolabeAttack7_AbyssFallCorridor(Player target)
    {
        Vector2 half = GetDesperateVisibleHalfSize();
        float maxScrollPx = DesperateAbyssFallCorridorProjectile.ComputeMaxScrollPx(half.Y);

        // Уводим тело босса за верхний край, чтобы не мешал коридору
        NPC.Center = _desperate.ArenaCenter + new Vector2(0f, -half.Y - 520f);
        NPC.velocity = Vector2.Zero;

        int timeLimitTicks = GetAttack7TimeLimitTicks();
        int t = _desperate.SubTimer;

        if (t == 1)
        {
            _desperate.CorridorScrollPx = 0f;
            _desperate.Attack7Timer = timeLimitTicks;
            _desperate.Attack7SortCooldown = 78;
            _desperate.Attack7BwCooldown = 165;
            NPC.netUpdate = true;

            BroadcastLine($"ASCEND THE ABYSS! REACH THE SANCTUM ABOVE IN {timeLimitTicks / 60} SECONDS!", new Color(70, 255, 115));

            // Телепортируем игрока ВНИЗ В ЦЕНТР экрана
            Vector2 bottomStart = _desperate.ArenaCenter + new Vector2(0f, half.Y * 0.68f);
            for (int i = 0; i < Main.maxPlayers; i++)
            {
                Player p = Main.player[i];
                if (!p.active || p.dead || Vector2.Distance(p.Center, _desperate.ArenaCenter) > 3600f)
                    continue;

                GrandMasterAntiCheeseSystem.RelocatePlayerByBoss(p, bottomStart);
                p.velocity = Vector2.Zero;
            }

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                Projectile.NewProjectile(
                    NPC.GetSource_FromAI(),
                    _desperate.ArenaCenter,
                    Vector2.Zero,
                    ModContent.ProjectileType<DesperateAbyssFallCorridorProjectile>(),
                    GetScaledProjectileDamage(1.50f),
                    0f,
                    Main.myPlayer,
                    ai0: NPC.whoAmI,
                    ai1: target.whoAmI
                );
            }

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.30f, Volume = 1.15f }, _desperate.ArenaCenter);
                ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(48, 255, 96), peakAlpha: 0.28f, fadeInTicks: 2, fadeOutTicks: 16, worldCenter: bottomStart);
            }
        }

        // Поддерживаем запас полёта крыльев, чтобы любой билд без бесконечного полёта мог взлететь на 2 экрана
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (!p.active || p.dead || Vector2.Distance(p.Center, _desperate.ArenaCenter) > 3600f)
                continue;

            if (p.wingTimeMax > 0)
                p.wingTime = Math.Max(p.wingTime, Math.Min(p.wingTimeMax, 45f));
            p.fallStart = (int)(p.position.Y / 16f);
        }

        // Виртуальный 2-экранный подъём, полностью управляемый взлётом игрока (нативная физика полёта без ударов о потолок мира)
        float upperPivotY = _desperate.ArenaCenter.Y + half.Y * 0.04f;
        float lowerPivotY = _desperate.ArenaCenter.Y + half.Y * 0.46f;
        float scrollDelta = 0f;

        if (target.Center.Y < upperPivotY && _desperate.CorridorScrollPx < maxScrollPx)
        {
            scrollDelta = Math.Min(upperPivotY - target.Center.Y, maxScrollPx - _desperate.CorridorScrollPx);
            _desperate.CorridorScrollPx += scrollDelta;
        }
        else if (target.Center.Y > lowerPivotY && _desperate.CorridorScrollPx > 0f)
        {
            scrollDelta = -Math.Min(target.Center.Y - lowerPivotY, _desperate.CorridorScrollPx);
            _desperate.CorridorScrollPx += scrollDelta;
        }

        if (MathF.Abs(scrollDelta) > 0.01f)
        {
            for (int i = 0; i < Main.maxPlayers; i++)
            {
                Player p = Main.player[i];
                if (!p.active || p.dead || Vector2.Distance(p.Center, _desperate.ArenaCenter) > 3600f)
                    continue;

                p.Center = new Vector2(p.Center.X, p.Center.Y + scrollDelta);
            }
        }

        if (_desperate.Attack7Timer > 0)
            _desperate.Attack7Timer--;

        float urgency = Math.Clamp(1f - _desperate.Attack7Timer / (float)timeLimitTicks, 0f, 1f);
        float urgency2 = urgency * urgency;

        // Глубина (натянутые бока + втянутый центр) + нарастающие PixelSort и NuclearBw по мере истечения 14 секунд
        if (!Main.dedServ)
        {
            Player local = Main.LocalPlayer;
            Vector2 playerPos = local.active ? local.Center : target.Center;
            float ramp = Math.Clamp(t / 18f, 0f, 1f);

            ScreenPostProcessSystem.TriggerEdgeDepth(
                worldCenter: _desperate.ArenaCenter,
                strength: (1.12f + 0.25f * urgency) * ramp,
                radius: 1.24f,
                decay: 0.26f
            );

            float speedBlur = Math.Clamp(MathF.Abs(scrollDelta) / 14f, 0f, 1f);
            ScreenPostProcessSystem.RequestNineLivesPostProcess(new NineLivesPostProcessParams
            {
                Active = true,
                PlayerWorldCenter = _desperate.ArenaCenter,
                VelocityUv = new Vector2(0f, 0.012f * speedBlur * ramp),
                ReverseFisheyeStrength = -(0.34f + 0.14f * urgency) * ramp,
                MotionBlurStrength = (0.10f + 0.20f * speedBlur) * ramp,
                RadialBlurStrength = (0.06f + 0.08f * urgency) * ramp,
                FogDensity = 0f,
                FogTurbulence = 0f,
                FogClearRadius = 1f,
                FogDarkColor = Color.Black,
                FogScatterColor = Color.Black,
                BlurClearWorldCenter = playerPos,
                BlurClearRadius = 0.14f
            });

            // 1. Нарастающий PixelSort: чем меньше времени, тем чаще (88 -> 20 тиков) и сильнее
            if (--_desperate.Attack7SortCooldown <= 0)
            {
                _desperate.Attack7SortCooldown = Math.Max(20, (int)MathHelper.Lerp(88f, 20f, urgency2));
                float sortAngle = Main.rand.NextBool() ? MathHelper.PiOver2 : Main.rand.NextFloat(-0.35f, 0.35f);
                ScreenPostProcessSystem.TriggerPixelSort(
                    worldCenter: playerPos,
                    strength: MathHelper.Lerp(0.55f, 1.0f, urgency),
                    angle: sortAngle,
                    threshold: MathHelper.Lerp(0.20f, 0.08f, urgency),
                    streakLength: MathHelper.Lerp(0.14f, 0.36f, urgency),
                    decay: MathHelper.Lerp(0.24f, 0.11f, urgency)
                );
            }

            // 2. Нарастающий NuclearBw: становится ядрёнее и чаще, но не чаще раза в ~1.15 сек (без мигания)
            if (--_desperate.Attack7BwCooldown <= 0)
            {
                _desperate.Attack7BwCooldown = Math.Max(68, (int)MathHelper.Lerp(178f, 68f, urgency));
                ScreenPostProcessSystem.TriggerNuclearBw(
                    worldCenter: playerPos,
                    strength: MathHelper.Lerp(0.48f, 1.0f, urgency),
                    contrast: MathHelper.Lerp(4.2f, 9.6f, urgency),
                    flashBoost: MathHelper.Lerp(0.12f, 0.42f, urgency),
                    decay: MathHelper.Lerp(0.17f, 0.085f, urgency)
                );
            }
        }

        // Проверка входа в верхний зелёный круг SANCTUM
        Vector2 sanctumPos = DesperateAbyssFallCorridorProjectile.ComputeSanctumWorldPos(_desperate.ArenaCenter, _desperate.CorridorScrollPx, half.Y);
        bool reachedSanctum = t >= 20 && Vector2.Distance(target.Center, sanctumPos) <= DesperateAbyssFallCorridorProjectile.SanctumRadius;

        if (reachedSanctum)
        {
            FinishAttack7AndTransition(sanctumPos);
            return;
        }

        // Если 14 секунд истекли — мгновенная смерть
        if (_desperate.Attack7Timer <= 0)
        {
            for (int i = 0; i < Main.maxPlayers; i++)
            {
                Player p = Main.player[i];
                if (!p.active || p.dead || Vector2.Distance(p.Center, _desperate.ArenaCenter) > 3600f)
                    continue;

                if (p.whoAmI == Main.myPlayer)
                {
                    ScreenPostProcessSystem.TriggerPureInvert(18);
                    p.KillMe(
                        PlayerDeathReason.ByCustomReason(
                            NetworkText.FromLiteral($"{p.name} was consumed by the Abyssal Conduit.")
                        ),
                        9999.0,
                        0
                    );
                }
            }

            FinishAttack7AndTransition(_desperate.ArenaCenter);
        }
    }

   private void FinishAttack7AndTransition(Vector2 fxPos)
    {
        NPC.Center = _desperate.ArenaCenter;
        NPC.velocity = Vector2.Zero;

        int corrType = ModContent.ProjectileType<DesperateAbyssFallCorridorProjectile>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            if (Main.projectile[i].active && Main.projectile[i].type == corrType)
                Main.projectile[i].Kill();
        }

        EffectDrawing.SpawnParallaxNeedleWave(fxPos, 46, 12f, 34f, new Color(255, 206, 62), Color.White, lengthScale: 1.45f);
        PulseCamera(fxPos, Vector2.UnitY, 20f, 15f, 22);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.15f, Volume = 1.15f }, fxPos);
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.25f, Volume = 1.20f }, fxPos);
            ScreenPostProcessSystem.TriggerNuclearBw(fxPos, strength: 1.0f, contrast: 7.0f, flashBoost: 0.38f, decay: 0.12f);
            ScreenPostProcessSystem.TriggerPixelSort(fxPos, strength: 1.0f, angle: 0f, threshold: 0.10f, streakLength: 0.28f, decay: 0.12f);
            ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(255, 212, 74), peakAlpha: 0.58f, fadeInTicks: 2, fadeOutTicks: 22, worldCenter: fxPos);
        }

        AdvanceAstrolabeSubStage(AstrolabeSubStage.Attack8_NoitaGoldEscape);
    }
    // -------------------------------------------------------------------------
    // АТАКА 8 (ФИНАЛ): THE WORK — ЗОЛОТАЯ ТРАНСМУТАЦИЯ (Noita)
    // Изогнутая медленная золотая волна с вечным PixelSort назад, золотыми монетами,
    // потоком золотых ParallaxNeedle, угловыми лазерами и редкими вспышками The Work
    // -------------------------------------------------------------------------
    private void RunAstrolabeAttack8_NoitaGoldEscape(Player target)
    {
        Vector2 half = GetDesperateVisibleHalfSize();
        float maxScrollX = DesperateNoitaGoldEscapeProjectile.ComputeMaxScrollPx(half.X);

        NPC.Center = _desperate.ArenaCenter + new Vector2(half.X + 480f, -half.Y - 380f);
        NPC.velocity = Vector2.Zero;

        int t = _desperate.SubTimer;

        if (t == 1)
        {
            _desperate.CorridorScrollPx = 0f;
            _desperate.GoldWaveTrackX = -170f;
            _desperate.VolleyCount = 0;
            NPC.netUpdate = true;

            BroadcastLine("THE WORK COMPLETES. OUTRUN THE GOLDEN TRANSMUTATION!", new Color(255, 212, 68));

            Vector2 leftStart = _desperate.ArenaCenter + new Vector2(-half.X * 0.36f, 0f);
            for (int i = 0; i < Main.maxPlayers; i++)
            {
                Player p = Main.player[i];
                if (!p.active || p.dead || Vector2.Distance(p.Center, _desperate.ArenaCenter) > 3600f)
                    continue;

                GrandMasterAntiCheeseSystem.RelocatePlayerByBoss(p, leftStart);
                p.velocity = new Vector2(3.5f, 0f);
            }

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                Projectile.NewProjectile(
                    NPC.GetSource_FromAI(),
                    _desperate.ArenaCenter,
                    Vector2.Zero,
                    ModContent.ProjectileType<DesperateNoitaGoldEscapeProjectile>(),
                    GetScaledProjectileDamage(1.50f),
                    0f,
                    Main.myPlayer,
                    ai0: NPC.whoAmI,
                    ai1: target.whoAmI
                );
            }

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Roar with { Pitch = -0.35f, Volume = 1.15f }, _desperate.ArenaCenter);
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.10f, Volume = 1.15f }, _desperate.ArenaCenter);
            }
        }

        // Поддерживаем крылья на 3 экрана
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (!p.active || p.dead || Vector2.Distance(p.Center, _desperate.ArenaCenter) > 3600f)
                continue;

            if (p.wingTimeMax > 0)
                p.wingTime = Math.Max(p.wingTime, Math.Min(p.wingTimeMax, 45f));
            p.fallStart = (int)(p.position.Y / 16f);
        }

        // 3-экранный скролл ВПРАВО по мере полёта игрока
        float rightPivotX = _desperate.ArenaCenter.X + half.X * 0.02f;
        float scrollDeltaX = 0f;

        if (target.Center.X > rightPivotX && _desperate.CorridorScrollPx < maxScrollX)
        {
            scrollDeltaX = Math.Min(target.Center.X - rightPivotX, maxScrollX - _desperate.CorridorScrollPx);
            _desperate.CorridorScrollPx += scrollDeltaX;

            for (int i = 0; i < Main.maxPlayers; i++)
            {
                Player p = Main.player[i];
                if (!p.active || p.dead || Vector2.Distance(p.Center, _desperate.ArenaCenter) > 3600f)
                    continue;

                p.Center = new Vector2(p.Center.X - scrollDeltaX, p.Center.Y);
            }
        }

        // Золотая середина: уверенное давление без мгновенного обгона
        float orbRatio = Math.Clamp(_orbProfile.OrbCount / 12f, 0f, 1f);
        float waveRamp = Math.Clamp(t / 42f, 0f, 1f);
        float waveSpeed = MathHelper.Lerp(6.7f, 8.1f, orbRatio) * waveRamp;
        _desperate.GoldWaveTrackX += waveSpeed;

        // Мягко держим волну в поле зрения, если игрок сильно рванул вперёд
        float minVisibleTrackX = _desperate.CorridorScrollPx - 105f;
        if (t > 42 && _desperate.GoldWaveTrackX < minVisibleTrackX)
            _desperate.GoldWaveTrackX = MathHelper.Lerp(_desperate.GoldWaveTrackX, minVisibleTrackX, 0.045f);

        float waveCenterWorldX = DesperateNoitaGoldEscapeProjectile.ComputeWaveBaseWorldX(_desperate.ArenaCenter, _desperate.GoldWaveTrackX, _desperate.CorridorScrollPx, half.X);
        float distPlayerToWave = target.Center.X - DesperateNoitaGoldEscapeProjectile.ComputeWaveWorldXAtY(_desperate.ArenaCenter, target.Center.Y, _desperate.GoldWaveTrackX, _desperate.CorridorScrollPx, half.X, half.Y);
        float proximity = Math.Clamp(1f - distPlayerToWave / 360f, 0f, 1f);

        // Пост-процесс: вечный PixelSort назад (влево) + редкие вспышки The Work под ядрёным NuclearBw!
        if (!Main.dedServ)
        {
            Player local = Main.LocalPlayer;
            Vector2 playerPos = local.active ? local.Center : target.Center;
            float ramp = Math.Clamp(t / 18f, 0f, 1f);
            bool workFlash = TryGetTheWorkBackdropFlash(out float workAlpha, out _);

            // 1. Вечный PixelSort строго НАЗАД (влево, MathHelper.Pi) на золотую волну!
            //    Во время вспышки The Work усиливается, размывая детали PNG в абстрактный силуэт
            float sortStrength = workFlash ? Math.Max(0.88f, 0.64f + workAlpha * 0.32f) : (0.44f + proximity * 0.28f);
            float sortThreshold = workFlash ? 0.16f : 0.46f;
            float sortStreak = workFlash ? 0.24f : (0.11f + proximity * 0.07f);

            ScreenPostProcessSystem.TriggerPixelSort(
                worldCenter: new Vector2(waveCenterWorldX, _desperate.ArenaCenter.Y),
                strength: sortStrength * ramp,
                angle: MathHelper.Pi,
                threshold: sortThreshold,
                streakLength: sortStreak,
                decay: 0.42f
            );

            // 2. Ядрёный NuclearBw во время редкой вспышки The Work (силуэт различим, детали — нет)
            if (workFlash)
            {
                ScreenPostProcessSystem.TriggerNuclearBw(
                    worldCenter: _desperate.ArenaCenter,
                    strength: Math.Clamp(workAlpha * 1.15f, 0f, 1f),
                    contrast: 8.6f,
                    flashBoost: 0.22f,
                    decay: 0.38f
                );

                if (t % 144 == 78)
                    SoundEngine.PlaySound(SoundID.Item103 with { Pitch = -0.30f, Volume = 0.72f }, playerPos);
            }

            // 3. Звон монет и лёгкий FocusWarp при приближении волны к игроку
            if (proximity > 0.25f)
            {
                ScreenPostProcessSystem.RequestFocusWarp(
                    worldCenter: new Vector2(waveCenterWorldX, target.Center.Y),
                    strength: proximity * 0.55f,
                    powerScale: 0.24f,
                    maxRadius: 0.34f,
                    chroma: 0.005f,
                    rise: 0.45f,
                    fall: 0.14f
                );

                if (t % Math.Max(14, (int)MathHelper.Lerp(34f, 14f, proximity)) == 0)
                    SoundEngine.PlaySound(SoundID.Coins with { Pitch = -0.35f + proximity * 0.45f, Volume = 0.45f + proximity * 0.45f }, playerPos);
            }

            ScreenPostProcessSystem.TriggerEdgeDepth(
                worldCenter: _desperate.ArenaCenter,
                strength: 0.78f * ramp,
                radius: 1.28f,
                decay: 0.26f
            );

            float speedBlur = Math.Clamp(scrollDeltaX / 15f, 0f, 1f);
            ScreenPostProcessSystem.RequestNineLivesPostProcess(new NineLivesPostProcessParams
            {
                Active = true,
                PlayerWorldCenter = _desperate.ArenaCenter,
                VelocityUv = new Vector2(-0.011f * speedBlur * ramp, 0f),
                ReverseFisheyeStrength = -0.22f * ramp,
                MotionBlurStrength = (0.06f + 0.16f * speedBlur) * ramp,
                RadialBlurStrength = 0.04f * ramp,
                FogDensity = 0f,
                FogTurbulence = 0f,
                FogClearRadius = 1f,
                FogDarkColor = Color.Black,
                FogScatterColor = Color.Black,
                BlurClearWorldCenter = playerPos,
                BlurClearRadius = 0.15f
            });
        }

        // Препятствия на пути: ритмичные золотые лазеры (~раз в 0.5 сек) + редкие звёзды
        if (Main.netMode != NetmodeID.MultiplayerClient && t >= 24)
        {
            if (t % 36 == 0)
            {
                float minY = _desperate.ArenaCenter.Y - (DesperateNoitaGoldEscapeProjectile.CorridorHalfHeight - 40f);
                float maxY = _desperate.ArenaCenter.Y + (DesperateNoitaGoldEscapeProjectile.CorridorHalfHeight - 40f);
                Vector2 starSpawn = new(_desperate.ArenaCenter.X + half.X + 70f, Main.rand.NextFloat(minY, maxY));

                Projectile.NewProjectile(
                    NPC.GetSource_FromAI(),
                    starSpawn,
                    new Vector2(-Main.rand.NextFloat(6.6f, 9.0f), Main.rand.NextFloat(-0.6f, 0.6f)),
                    ModContent.ProjectileType<ConclaveCrimsonStarProjectile>(),
                    GetScaledProjectileDamage(1.10f),
                    0f,
                    Main.myPlayer,
                    ai0: _desperate.ArenaCenter.X,
                    ai1: half.X + 160f,
                    ai2: 10f + Main.rand.NextFloat(0.88f, 1.22f)
                );
            }

            int laserInterval = Math.Max(24, 30 - _orbProfile.OrbCount / 4);
            if ((t - 24) % laserInterval == 0)
                SpawnAttack8GoldenLasers(target, _desperate.VolleyCount++);
        }

        // Зловещий щелчок в момент появления секретных вспышек "GO BACK" (тик 48) и "DO NOT BE AFRAID" (тик 288) при 12+ Axiom
        if (!Main.dedServ && HasSecretApotheosisOrbs && (t == 48 || t == 288))
            SoundEngine.PlaySound(SoundID.Item103 with { Pitch = -0.65f, Volume = 1.15f }, target.Center);

        // Проверка: догнала ли изогнутая дуга золотой волны игрока
        if (t >= 34)
        {
            for (int i = 0; i < Main.maxPlayers; i++)
            {
                Player p = Main.player[i];
                if (!p.active || p.dead || Vector2.Distance(p.Center, _desperate.ArenaCenter) > 3600f)
                    continue;

                float waveAtPlayerY = DesperateNoitaGoldEscapeProjectile.ComputeWaveWorldXAtY(
                    _desperate.ArenaCenter, p.Center.Y, _desperate.GoldWaveTrackX, _desperate.CorridorScrollPx, half.X, half.Y
                );

                if (p.Center.X <= waveAtPlayerY + 8f)
                {
                    // СЕКРЕТНЫЙ ТРИГГЕР (12+ Axiom): золотой взрыв вместо смерти -> финал в Deathium-лабиринте!
                    if (HasSecretApotheosisOrbs)
                    {
                        TriggerSecretGoldAbsorptionTransition(p.Center);
                        return;
                    }

                    if (p.whoAmI == Main.myPlayer)
                    {
                        ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(255, 212, 62), peakAlpha: 0.85f, fadeInTicks: 1, fadeOutTicks: 24, worldCenter: p.Center);
                        ScreenPostProcessSystem.TriggerPureInvert(14);
                        p.KillMe(
                            PlayerDeathReason.ByCustomReason(
                                NetworkText.FromLiteral($"{p.name} was transmuted into eternal gold.")
                            ),
                            9999.0,
                            0
                        );
                    }
                }
            }
        }

        // Финиш после 3 экранов: игрок залетает в зелёный SANCTUM справа -> смерть босса!
        Vector2 sanctumPos = DesperateNoitaGoldEscapeProjectile.ComputeSanctumWorldPos(_desperate.ArenaCenter, _desperate.CorridorScrollPx, half.X);
        if (t >= 25 && Vector2.Distance(target.Center, sanctumPos) <= DesperateNoitaGoldEscapeProjectile.SanctumRadius)
            FinishDesperateAstrolabe(sanctumPos);
    }

    private void SpawnAttack8GoldenLasers(Player target, int waveIdx)
    {
        int projType = ModContent.ProjectileType<DesperateRedGridLaserProjectile>();
        int damage = GetScaledProjectileDamage(1.35f);

        void SpawnLineThrough(Vector2 point, float angleRad, bool soundAnchor)
        {
            Vector2 dir = angleRad.ToRotationVector2();
            Projectile.NewProjectile(
                NPC.GetSource_FromAI(),
                point - dir * 1850f,
                Vector2.Zero,
                projType,
                damage,
                0f,
                Main.myPlayer,
                ai0: angleRad,
                ai1: 2f,
                ai2: soundAnchor ? 0f : 1f
            );
        }

        float corrH = DesperateNoitaGoldEscapeProjectile.CorridorHalfHeight - 52f;
        float clampedTargetY = Math.Clamp(target.Center.Y, _desperate.ArenaCenter.Y - corrH, _desperate.ArenaCenter.Y + corrH);
        int pattern = waveIdx % 4;

        switch (pattern)
        {
            case 0: // 2 наклонных луча впереди по коридору
            {
                float diagAng = Main.rand.NextBool() ? 0.65f : -0.65f;
                SpawnLineThrough(new Vector2(target.Center.X + 240f, _desperate.ArenaCenter.Y), diagAng, soundAnchor: true);
                SpawnLineThrough(new Vector2(target.Center.X + 580f, _desperate.ArenaCenter.Y), diagAng, soundAnchor: false);
                break;
            }
            case 1: // Угловой X-перекрёст впереди (легко обойти сверху или снизу)
            {
                float crossX = target.Center.X + 360f + Main.rand.NextFloat(-45f, 45f);
                float crossY = MathHelper.Lerp(clampedTargetY, _desperate.ArenaCenter.Y, 0.35f);
                SpawnLineThrough(new Vector2(crossX, crossY), 0.72f, soundAnchor: true);
                SpawnLineThrough(new Vector2(crossX, crossY), -0.72f, soundAnchor: false);
                break;
            }
            case 2: // Вертикальный луч + диагональный срез дальше по ходу
            {
                float vx = target.Center.X + 300f + Main.rand.NextFloat(-45f, 45f);
                SpawnLineThrough(new Vector2(vx, _desperate.ArenaCenter.Y), MathHelper.PiOver2, soundAnchor: true);
                SpawnLineThrough(new Vector2(vx + 340f, _desperate.ArenaCenter.Y), Main.rand.NextBool() ? 0.95f : -0.95f, soundAnchor: false);
                break;
            }
            default: // Горизонтальный луч по высоте игрока + одиночный наклонный срез впереди
            {
                SpawnLineThrough(new Vector2(_desperate.ArenaCenter.X, clampedTargetY), 0f, soundAnchor: true);
                SpawnLineThrough(new Vector2(target.Center.X + 460f, _desperate.ArenaCenter.Y), Main.rand.NextBool() ? 0.58f : -0.58f, soundAnchor: false);
                break;
            }
        }
    }

    private void SpawnAttack8RandomNeedle(Vector2 half)
    {
        int needleType = ModContent.ProjectileType<GrandMasterArcaneNeedle>();
        int damage = GetScaledProjectileDamage(1.05f);
        float corrH = DesperateNoitaGoldEscapeProjectile.CorridorHalfHeight;

        // Случайная точка на верхней, нижней или правой границе -> выстрел в случайную точку коридора
        int side = Main.rand.Next(3);
        Vector2 spawnPos = side switch
        {
            0 => new Vector2(_desperate.ArenaCenter.X + Main.rand.NextFloat(-half.X * 0.2f, half.X * 0.9f), _desperate.ArenaCenter.Y - corrH - 40f),
            1 => new Vector2(_desperate.ArenaCenter.X + Main.rand.NextFloat(-half.X * 0.2f, half.X * 0.9f), _desperate.ArenaCenter.Y + corrH + 40f),
            _ => new Vector2(_desperate.ArenaCenter.X + half.X + 40f, _desperate.ArenaCenter.Y + Main.rand.NextFloat(-corrH + 30f, corrH - 30f))
        };

        Vector2 randomDest = _desperate.ArenaCenter + new Vector2(
            Main.rand.NextFloat(-half.X * 0.45f, half.X * 0.55f),
            Main.rand.NextFloat(-corrH + 45f, corrH - 45f)
        );
        Vector2 dir = (randomDest - spawnPos).SafeNormalize(-Vector2.UnitX);

        Projectile.NewProjectile(
            NPC.GetSource_FromAI(),
            spawnPos,
            dir * 9.8f,
            needleType,
            damage,
            0f,
            Main.myPlayer,
            ai0: 1f // Контрастный ало-золотой дротик
        );
    }

    private void FinishDesperateAstrolabe(Vector2 fxPos)
    {
        NPC.Center = _desperate.ArenaCenter;
        NPC.velocity = Vector2.Zero;

        int escapeType = ModContent.ProjectileType<DesperateNoitaGoldEscapeProjectile>();
        int gridLaserType = ModContent.ProjectileType<DesperateRedGridLaserProjectile>();
        int starType = ModContent.ProjectileType<ConclaveCrimsonStarProjectile>();
        int needleType = ModContent.ProjectileType<GrandMasterArcaneNeedle>();

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && (p.type == escapeType || p.type == gridLaserType || p.type == starType || p.type == needleType))
                p.Kill();
        }

        EffectDrawing.SpawnParallaxNeedleWave(fxPos, 54, 14f, 40f, new Color(255, 212, 68), Color.White, lengthScale: 1.55f);
        PulseCamera(fxPos, Vector2.UnitY, 24f, 16f, 28);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.20f, Volume = 1.20f }, fxPos);
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.35f, Volume = 1.25f }, fxPos);
            ScreenPostProcessSystem.TriggerNuclearBw(fxPos, strength: 1.0f, contrast: 7.5f, flashBoost: 0.42f, decay: 0.09f);
            ScreenPostProcessSystem.TriggerPixelSort(fxPos, strength: 1.0f, angle: 0f, threshold: 0.10f, streakLength: 0.32f, decay: 0.09f);
            ScreenPostProcessSystem.RequestSoftScreenFlash(Color.White, peakAlpha: 0.78f, fadeInTicks: 2, fadeOutTicks: 28, worldCenter: fxPos);
        }

        if (_orbProfile.UnlocksSaltApotheosis)
        {
            BroadcastLine("The Work is undone... The Throne of Ash crumbles.", Visuals.MoltenGold);
        TransitionTo(BossPhaseState.DeathSupernova);
        }
    }
    
/// <summary>
    /// Запускает конкретную атаку текущей фазы (Фаза 2, Фаза 3 или Astrolabe) для быстрого дебага.
    /// </summary>
    internal bool DebugTriggerAttack(string attackKey, Player target, out string description)
    {
        string key = attackKey.ToLowerInvariant();
        description = string.Empty;

        // ФАЗА 2: Phase2_UnboundWandcraft
        if (_state == BossPhaseState.Phase2_UnboundWandcraft)
        {
            _tentacleArenaCooldown = 0;
            _acidCirclesCooldown = 0;
            _cornerFlameLaserCooldown = 0;
            _polymorphCooldown = 0;
            _orbitBlackHoleCooldown = 0;
            _flamePillarsCooldown = 0;
            _ultimateCooldown = 0;
            _fireballCircleCooldown = 0;
            _stateTimer = 110;

            switch (key)
            {
                case "flame" or "pillars":
                    SpawnAlchemicalFlamePillars(target);
                    description = "Phase 2 -> Alchemical Flame Pillars";
                    return true;
                case "corner" or "lasers":
                    SpawnCornerFlameLasers(target);
                    description = "Phase 2 -> Corner Flame Lasers";
                    return true;
                case "orbit" or "holes":
                    ForceTriggerOrbitingBlackHoles(target);
                    description = "Phase 2 -> 5 Orbiting Black Holes";
                    return true;
                case "rift" or "tentacles":
                    SpawnDimensionalRiftTentacles(target);
                    description = "Phase 2 -> Dimensional Rift Tentacles";
                    return true;
                case "arena" or "drag":
                    StartTentacleDragArena();
                    description = "Phase 2 -> Tentacle Drag Arena";
                    return true;
                case "acid":
                    SpawnAlchemicalAcidCircles(target);
                    description = "Phase 2 -> Alchemical Acid Circles";
                    return true;
                case "poly" or "morph":
                    FirePolymorphOrb(target);
                    description = "Phase 2 -> Polymorph Orb";
                    return true;
                case "tp" or "teleport":
                    StartCinematicTeleport(target);
                    description = "Phase 2 -> Cinematic Teleport + Needle Arc";
                    return true;
                case "deluge":
                    SpawnCrimsonDelugePillars(target);
                    description = "Phase 2 -> Crimson Deluge Pillars";
                    return true;
                case "circle" or "fireballs":
                    StartFireballCircle(target);
                    description = "Phase 2 -> Fireball Circle";
                    return true;
                case "needles" or "arc":
                    FireLevitatingNeedleArc(target, count: 8);
                    description = "Phase 2 -> Levitating Needle Arc";
                    return true;
            }

            return false;
        }

        // ФАЗА 3: Phase3_SovereignConclave
        if (_state == BossPhaseState.Phase3_SovereignConclave)
        {
            _phase3ColossalFireballCooldown = 0;

            switch (key)
            {
                case "corners" or "holes" or "a1":
                    _phase3PatternIndex = 0;
                    _phase3PatternTimer = 0;
                    description = "Phase 3 -> Pattern 1: Corner Black Holes + Limiters";
                    return true;
                case "arbiter" or "circles" or "a2":
                    _phase3PatternIndex = 1;
                    _phase3PatternTimer = 0;
                    description = "Phase 3 -> Pattern 2: 5 Arbiter Safe Circles";
                    return true;
                case "saws" or "portals" or "a3":
                    _phase3PatternIndex = 2;
                    _phase3PatternTimer = 0;
                    description = "Phase 3 -> Pattern 3: Ballistic Portals + Colossal Saws";
                    return true;
                case "stars" or "corridor" or "a4":
                    _phase3PatternIndex = 3;
                    _phase3PatternTimer = 0;
                    description = "Phase 3 -> Pattern 4: Horizontal Star Corridor";
                    return true;
                case "colossal" or "fireball":
                    _phase3PatternTimer = 320;
                    FireColossalFireball(target);
                    description = "Phase 3 -> Colossal Fireball";
                    return true;
                case "sweep" or "laser":
                    _phase3PatternTimer = 260;
                    _phase3SweepTimer = 260;
                    SpawnSweepingVerticalLaser(target, _phase3SweepSide);
                    _phase3SweepSide *= -1f;
                    description = "Phase 3 -> Sweeping Vertical Laser";
                    return true;
                case "dropsaw" or "centersaw":
                    _phase3PatternTimer = 180;
                    _sawDropAnchorX = target.Center.X;
                    SpawnCenterDropSaw(target);
                    description = "Phase 3 -> Center Drop Saw";
                    return true;
                case "lattice":
                    _phase3PatternTimer = 180;
                    _lastLatticeMoveAngle = Main.rand.NextFloat(MathHelper.TwoPi);
                    SpawnLatticeVerdictWave(target, 0);
                    description = "Phase 3 -> Lattice Verdict Wave";
                    return true;
            }

            return false;
        }

        // DESPERATE ASTROLABE: прыжок напрямую в любую из 8 атак (a1..a8)
        if (_state == BossPhaseState.Desperate_AstrolabeCollapse)
        {
            AstrolabeSubStage? subStage = key switch
            {
                "a1" or "eyes" or "ovals" => AstrolabeSubStage.Attack1_EyePocketBarrage,
                "a2" or "bw" or "stars" or "tentacles" => AstrolabeSubStage.Attack2_TentacleShrinkAndGreenSeal,
                "a3" or "giant" or "gyro" => AstrolabeSubStage.Attack3_WheelWipeAndGiantEyes,
                "a4" or "rapid" or "center" => AstrolabeSubStage.Attack4_CenterEyeRapidVolley,
                "a5" or "grid" or "blink" => AstrolabeSubStage.Attack5_ZoomBlinkAndDualGrid,
                "a6" or "spin" or "cage" => AstrolabeSubStage.Attack6_SpinningSquareGrid,
                "a7" or "corridor" or "climb" => AstrolabeSubStage.Attack7_AbyssFallCorridor,
                "a8" or "gold" or "work" or "noita" => AstrolabeSubStage.Attack8_NoitaGoldEscape,
                _ => null
            };

            if (!subStage.HasValue)
                return false;

            _desperate.Reset();
            _desperate.ArenaCenter = NPC.Center;
            _desperate.CameraZoom = DesperateBaseZoom;
            _desperate.PocketAngle = (target.Center - _desperate.ArenaCenter).SafeNormalize(Vector2.UnitX).ToRotation();
            _desperate.SubStage = subStage.Value;
            _desperate.SubTimer = 0;
            _stateTimer = 2;
            NPC.netUpdate = true;

            description = $"Astrolabe -> {subStage.Value}";
            return true;
        }

        return false;
    }
}