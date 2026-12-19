#nullable enable
using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

public sealed partial class MinaTheWitchBoss
{
    // Состояние резких рывков (SnapDash)
    private bool _isSnapDashing;
    private int _snapDashTicks;
    private int _snapDashTotal;
    private Vector2 _snapDashStart;
    private Vector2 _snapDashEnd;

    // Состояние скоростного рывка с ударом ладонью (PalmStrike)
    private int _palmTelegraphTicks;
    private int _palmTelegraphTotal;
    private bool _isPalmStrikeActive;
    private int _palmStrikeTicks;
    private int _palmStrikeRemainingInCombo;
    private Vector2 _palmDashDir;
    private float _palmDashAngle;

    // Мини-медитация во 2-й фазе
    private bool _miniMeditationActive;
    private int _miniMeditationTimer;

    private bool IsMotionLockedToVelocity => _isPalmStrikeActive || _palmTelegraphTicks > 0 || _isSnapDashing;

    private void ResetAttackTransientState()
    {
        _isSnapDashing = false;
        _snapDashTicks = 0;
        _palmTelegraphTicks = 0;
        _isPalmStrikeActive = false;
        _palmStrikeTicks = 0;
        _palmStrikeRemainingInCombo = 0;
        _miniMeditationActive = false;
        _miniMeditationTimer = 0;
        NPC.damage = Balance.BaseContactDamage;
    }

    private void WriteAttackSync(BinaryWriter writer)
    {
        writer.Write(_isSnapDashing);
        writer.Write(_snapDashTicks);
        writer.WriteVector2(_snapDashEnd);
        writer.Write(_palmTelegraphTicks);
        writer.Write(_isPalmStrikeActive);
        writer.Write(_palmStrikeTicks);
        writer.Write(_palmDashAngle);
        writer.Write(_miniMeditationActive);
        writer.Write(_miniMeditationTimer);
    }

    private void ReadAttackSync(BinaryReader reader)
    {
        _isSnapDashing = reader.ReadBoolean();
        _snapDashTicks = reader.ReadInt32();
        _snapDashEnd = reader.ReadVector2();
        _palmTelegraphTicks = reader.ReadInt32();
        _isPalmStrikeActive = reader.ReadBoolean();
        _palmStrikeTicks = reader.ReadInt32();
        _palmDashAngle = reader.ReadSingle();
        _palmDashDir = _palmDashAngle.ToRotationVector2();
        _miniMeditationActive = reader.ReadBoolean();
        _miniMeditationTimer = reader.ReadInt32();
    }

    // =========================================================================
    // 1. ВСТУПИТЕЛЬНЫЙ РИТУАЛ
    // =========================================================================
    private void RunIntroRitual(Player target)
    {
        MinaAudio.PlayGated(ref _cueGate, MinaCue.Intro, _stateTimer, 1, NPC.Center);
        SetAnimState(MinaAnimState.Meditation);
        NPC.Center = Vector2.Lerp(NPC.Center, target.Center + new Vector2(0f, -260f), 0.14f);
        NPC.velocity = Vector2.Zero;

        float progress = _stateTimer / (float)Balance.IntroDurationTicks;
        RequestScreenPostProcess(
            focusWorldPos: NPC.Center,
            focusWarp: MathF.Sin(progress * MathF.PI) * 0.62f,
            fisheye: progress * 0.24f,
            edgeDepth: 0.45f,
            desaturate: 0.26f,
            volumetricFog: 0.48f,
            blindspot: 0f,
            nuclearBwTicks: _stateTimer == 135 ? 6 : 0,
            pixelSortTicks: _stateTimer == 65 ? 8 : 0
        );

        if (_stateTimer == 135)
        {
            SpawnAmuletWardOrbs();
            PulseCamera(NPC.Center, Vector2.UnitY, 14f, 13f, 20);
            EffectDrawing.SpawnParallaxNeedleWave(NPC.Center, 32, 10f, 24f, Visuals.Palette.ArcaneViolet, Visuals.Palette.AmuletGold, lengthScale: 1.2f);
            EffectDrawing.SpawnHoleCollapseLasers(NPC.Center, 12, 150f, 380f);
        }

        if (_stateTimer >= Balance.IntroDurationTicks)
        {
            NPC.dontTakeDamage = false;
            BroadcastLine(GetMinaSpawnLine(_covenantState, _orbProfile.OrbCount), Visuals.Palette.AmuletGold);
            TransitionTo(BossPhaseState.Phase1_HexWaltz);
        }
    }

    // =========================================================================
    // 2. ФАЗА 1: Полёт, резкие рывки, удары ладонью и Noita-магия
    // =========================================================================
    private void RunPhase1HexWaltz(Player target)
    {
        if (TickActiveDashOrPalm(target))
            return;

        HoverFloat(target, horizontalOffset: 420f, verticalOffset: 220f, lerpFactor: 0.10f, maxSpeed: 17f);

        int cycle = ScaledTicks(220);
        int local = _stateTimer % cycle;

        if (local == 20)
        {
            StartSnapDash(target, minRadius: 310f, maxRadius: 480f, durationTicks: 18);
        }
        else if (local == 52)
        {
            FireAxiomSparkFan(target, count: _orbProfile.SparkFanCount, spreadRad: 1.05f);
        }
        else if (local == 95)
        {
            StartPalmStrikeCombo(target, comboCount: 1, telegraphTicks: 24);
        }
        else if (local == 145)
        {
            FireMinaBlackHole(target);
        }
        else if (local == 175 && _orbProfile.UnlocksAxiomPrismNodes)
        {
            SpawnAxiomPrismTriangle(target);
        }
        else if (local == 195 && Balance.EnablePolymorphBolt && _attackCycleIndex % 2 == 1)
        {
            FireSparkRingWithGap(target, count: 14, gapCount: 3, speed: 10.2f * _orbProfile.ProjectileSpeedMultiplier);
        }

        if (local == cycle - 1)
            _attackCycleIndex++;
    }

    // =========================================================================
    // 3. ПЕРЕХОД ВО 2-Ю ФАЗУ: ПОЗА МЕДИТАЦИИ И ПОЛНЫЙ АД ВОКРУГ ВЕДЬМЫ
    // =========================================================================
    private void RunPhase2MeditationHell(Player target)
    {
        MinaAudio.PlayGated(ref _cueGate, MinaCue.MeditationStart, _stateTimer, 1, NPC.Center);
        MinaAudio.PlayGated(ref _cueGate, MinaCue.MeditationBurst, _stateTimer, 56, NPC.Center);

        SetAnimState(MinaAnimState.Meditation);
        NPC.dontTakeDamage = true;
        NPC.Center = Vector2.Lerp(NPC.Center, _meditationAnchor, 0.16f);
        NPC.velocity = Vector2.Zero;

        float ramp = Math.Clamp(_stateTimer / 36f, 0f, 1f);
        RequestScreenPostProcess(
            focusWorldPos: NPC.Center,
            focusWarp: 0.36f * ramp,
            fisheye: -0.18f * ramp,
            edgeDepth: 0.65f * ramp,
            desaturate: 0.92f * ramp,
            volumetricFog: 0.68f * ramp,
            blindspot: 0.18f * ramp,
            nuclearBwTicks: _stateTimer == 2 ? 7 : (_stateTimer == 56 ? 6 : 0),
            pixelSortTicks: _stateTimer == 2 ? 10 : (_stateTimer == 180 ? 8 : 0),
            invertTicks: _stateTimer == 56 ? 3 : 0
        );

        // Пульсирующая SDF-маска ЧБ вокруг арены медитации (как в MestarienMestari)
        if (!Main.dedServ && _stateTimer >= 30 && _stateTimer < Balance.MeditationHellDurationTicks - 40)
        {
            float safeR = 680f - MathF.Sin(_stateTimer * 0.03f) * 65f;
            ScreenPostProcessSystem.RequestMaskedBw(MaskedBwParams.Circle(
                centerWorld: NPC.Center,
                radiusPx: safeR,
                intensity: 0.85f * ramp,
                contrast: 5.5f,
                flashBoost: 0.16f,
                invert: true,
                featherPx: 22f
            ));
        }

        // Кольца опасности 1:1 к хитбоксу + взрывы адов-лучей
        if (_stateTimer == 36 && Main.netMode != NetmodeID.MultiplayerClient)
        {
            SpawnMeditationHazardRings();
            PulseCamera(NPC.Center, Vector2.UnitY, 20f, 15f, 26);
        }

        // Вращающиеся 4 алхимических луча от медитирующей ведьмы
        if (_stateTimer == 56 && Main.netMode != NetmodeID.MultiplayerClient)
        {
            SpawnMeditationCrossBeams(beamCount: _orbProfile.OrbCount >= 6 ? 6 : 4);
        }

        // Плотнейшая спираль Noita-искр (масштабируется с Axiom Orbs)
        int spiralStep = Math.Max(6, (int)(12 / _orbProfile.MeditationHazardDensity));
        if (_stateTimer >= 60 && _stateTimer < Balance.MeditationHellDurationTicks - 48
            && _stateTimer % spiralStep == 0 && Main.netMode != NetmodeID.MultiplayerClient)
        {
            int arms = _orbProfile.OrbCount >= 8 ? 5 : 4;
            float baseAng = (_stateTimer - 60) * 0.072f;
            float spd = 9.4f * _orbProfile.ProjectileSpeedMultiplier;
            int projType = ModContent.ProjectileType<MinaArcaneSparkProjectile>();
            int dmg = GetScaledProjectileDamage(0.95f);

            for (int i = 0; i < arms; i++)
            {
                float ang = baseAng + i * (MathHelper.TwoPi / arms);
                Vector2 dir = ang.ToRotationVector2();
                Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center + dir * 48f, dir * spd, projType, dmg, 0f, Main.myPlayer, ai0: i % 2);
            }
        }

        // Узлы Axiom и периодические чёрные дыры во время медитации
        if (_stateTimer == 150 || _stateTimer == 280)
            SpawnAxiomPrismTriangle(target);

        if (_stateTimer == 210 && _orbProfile.UnlocksOmegaSawblades)
            SpawnOmegaSawPair(target);

        if (_stateTimer >= Balance.MeditationHellDurationTicks)
        {
            NPC.dontTakeDamage = false;
            PulseCamera(NPC.Center, Vector2.UnitY, 16f, 14f, 22);
            EffectDrawing.SpawnParallaxNeedleWave(NPC.Center, 40, 12f, 30f, Visuals.Palette.AmuletRuby, Visuals.Palette.AmuletGold, lengthScale: 1.4f);
            BroadcastLine("Feel that? That wasn't even half of it!", Visuals.Palette.ArcaneViolet);
            TransitionTo(BossPhaseState.Phase2_UnboundArcana);
        }
    }

    // =========================================================================
    // 4. ФАЗА 2: Двойные рывки, серии ударов ладонью, узлы Axiom, пилы, мини-медитации
    // =========================================================================
    private void RunPhase2UnboundArcana(Player target)
    {
        if (_miniMeditationActive)
        {
            RunMiniMeditation(target);
            return;
        }

        if (TickActiveDashOrPalm(target))
            return;

        HoverFloat(target, horizontalOffset: 380f, verticalOffset: 190f, lerpFactor: 0.13f, maxSpeed: 21f);

        int cycle = ScaledTicks(230);
        int local = _stateTimer % cycle;

        if (local == 15 || local == 72)
        {
            StartSnapDash(target, minRadius: 260f, maxRadius: 430f, durationTicks: 15);
        }
        else if (local == 38)
        {
            StartPalmStrikeCombo(target, comboCount: _orbProfile.PalmComboCount, telegraphTicks: 19);
        }
        else if (local == 102)
        {
            SpawnAxiomPrismTriangle(target);
            FireAxiomSparkFan(target, count: _orbProfile.SparkFanCount + 2, spreadRad: 1.35f);
        }
        else if (local == 140)
        {
            if (_orbProfile.UnlocksOmegaSawblades)
                SpawnOmegaSawPair(target);
            FireMinaBlackHole(target);
        }
        else if (local == 195 && _attackCycleIndex % 2 == 1)
        {
            _miniMeditationActive = true;
            _miniMeditationTimer = 0;
            SetAnimState(MinaAnimState.Meditation, forceRestart: true);
            MinaAudio.PlayOneShot(MinaCue.MeditationStart, NPC.Center);
        }

        if (local == cycle - 1)
            _attackCycleIndex++;
    }

    private void RunMiniMeditation(Player target)
    {
        _miniMeditationTimer++;
        NPC.velocity *= 0.80f;

        RequestScreenPostProcess(
            focusWorldPos: NPC.Center,
            focusWarp: 0.25f,
            fisheye: 0f,
            edgeDepth: 0.45f,
            desaturate: 0.42f,
            volumetricFog: 0.35f,
            blindspot: 0f,
            pixelSortTicks: _miniMeditationTimer == 1 ? 6 : 0
        );

        if (_miniMeditationTimer == 25 && Main.netMode != NetmodeID.MultiplayerClient)
            SpawnMeditationCrossBeams(beamCount: 4);

        if (_miniMeditationTimer % 18 == 0 && Main.netMode != NetmodeID.MultiplayerClient)
            FireSparkRingWithGap(target, count: 16, gapCount: 3, speed: 10.6f * _orbProfile.ProjectileSpeedMultiplier);

        if (_miniMeditationTimer >= Balance.MiniMeditationTicks)
        {
            _miniMeditationActive = false;
            SetAnimState(MinaAnimState.Hover);
        }
    }

    // =========================================================================
    // 5. ФАЗА 2.5 (6+ AXIOM ORBS): Axiom Schism
    // =========================================================================
    private void RunPhase25AxiomSchism(Player target)
    {
        SetAnimState(MinaAnimState.Meditation);
        NPC.dontTakeDamage = true;
        NPC.Center = Vector2.Lerp(NPC.Center, _meditationAnchor, 0.14f);
        NPC.velocity = Vector2.Zero;

        RequestScreenPostProcess(
            focusWorldPos: NPC.Center,
            focusWarp: 0.40f,
            fisheye: -0.22f,
            edgeDepth: 0.68f,
            desaturate: 1.0f,
            volumetricFog: 0.65f,
            blindspot: 0.22f,
            nuclearBwTicks: _stateTimer == 1 ? 7 : 0,
            pixelSortTicks: _stateTimer % 85 == 0 ? 7 : 0
        );

        if (_stateTimer == 20 && Main.netMode != NetmodeID.MultiplayerClient)
            SpawnMeditationCrossBeams(beamCount: 6);

        if (_stateTimer % 48 == 24 && Main.netMode != NetmodeID.MultiplayerClient)
            SpawnAxiomPrismTriangle(target);

        if (_stateTimer % 14 == 0 && Main.netMode != NetmodeID.MultiplayerClient)
            FireSparkRingWithGap(target, count: 18, gapCount: 3, speed: 11.4f * _orbProfile.ProjectileSpeedMultiplier);

        if (_stateTimer >= Balance.Phase25SchismTicks)
        {
            NPC.dontTakeDamage = false;
            TransitionTo(BossPhaseState.Phase2_UnboundArcana);
        }
    }

    // =========================================================================
    // 6. ФИНАЛ (15% HP): Sampo Collapse -> 11+ Orbs: True Axiom Apotheosis
    // =========================================================================
    private void RunDesperateSampoCollapse(Player target)
    {
        MinaAudio.PlayGated(ref _cueGate, MinaCue.DesperateStart, _stateTimer, 1, NPC.Center);

        if (!TickActiveDashOrPalm(target))
        {
            HoverFloat(target, horizontalOffset: 340f, verticalOffset: 170f, lerpFactor: 0.15f, maxSpeed: 23f);

            int mod = _stateTimer % 120;
            if (mod == 10)
                StartSnapDash(target, minRadius: 240f, maxRadius: 380f, durationTicks: 12);
            else if (mod == 28)
                StartPalmStrikeCombo(target, comboCount: 3, telegraphTicks: 16);
            else if (mod == 90)
            {
                SpawnAxiomPrismTriangle(target);
                FireMinaBlackHole(target);
            }
        }

        RequestScreenPostProcess(
            focusWorldPos: NPC.Center,
            focusWarp: 0.35f,
            fisheye: -0.20f,
            edgeDepth: 0.72f,
            desaturate: 0.85f,
            volumetricFog: 0.55f,
            blindspot: 0.24f,
            nuclearBwTicks: _stateTimer == 1 ? 8 : 0,
            pixelSortTicks: _stateTimer % 110 == 0 ? 7 : 0
        );

        if (_stateTimer >= Balance.DesperateDurationTicks)
        {
            if (_orbProfile.UnlocksSampoApotheosis && !_apotheosisTriggered)
            {
                _apotheosisTriggered = true;
                _meditationAnchor = target.Center;
                TransitionTo(BossPhaseState.Desperate_TrueAxiomApotheosis);
                BroadcastLine("ELEVEN ORBS... THEN BURN INSIDE THE RED STONE!", Visuals.Palette.AmuletGold);
            }
            else
            {
                TransitionTo(BossPhaseState.DeathSupernova);
            }
        }
    }

    private void RunDesperateTrueAxiomApotheosis(Player target)
    {
        SetAnimState(MinaAnimState.Meditation);
        NPC.Center = Vector2.Lerp(NPC.Center, _meditationAnchor, 0.16f);
        NPC.velocity = Vector2.Zero;

        RequestScreenPostProcess(
            focusWorldPos: NPC.Center,
            focusWarp: 0.45f,
            fisheye: -0.28f,
            edgeDepth: 0.82f,
            desaturate: 1.0f,
            volumetricFog: 0.72f,
            blindspot: 0.28f,
            nuclearBwTicks: _stateTimer % 95 == 0 ? 6 : 0,
            pixelSortTicks: _stateTimer % 70 == 0 ? 8 : 0,
            invertTicks: _stateTimer == 1 ? 4 : 0
        );

        if (_stateTimer == 20 && Main.netMode != NetmodeID.MultiplayerClient)
        {
            SpawnMeditationHazardRings();
            SpawnMeditationCrossBeams(beamCount: 8);
        }

        if (_stateTimer % 10 == 0 && Main.netMode != NetmodeID.MultiplayerClient)
            FireSparkRingWithGap(target, count: 22, gapCount: 4, speed: 12.2f);

        if (_stateTimer % 75 == 40 && Main.netMode != NetmodeID.MultiplayerClient)
            SpawnAxiomPrismTriangle(target);

        if (_stateTimer >= Balance.TrueApotheosisTicks)
            TransitionTo(BossPhaseState.DeathSupernova);
    }

    // =========================================================================
    // 7. ФИНАЛЬНЫЙ ВЗРЫВ СВЕРХНОВОЙ
    // =========================================================================
    private void RunDeathSupernova()
    {
        NPC.dontTakeDamage = true;
        NPC.damage = 0;
        NPC.velocity = Vector2.Zero;

        MinaAudio.PlayGated(ref _cueGate, MinaCue.Supernova, _stateTimer, 16, NPC.Center);
        RequestScreenPostProcess(
            NPC.Center, 0.95f, 0.65f, 1.0f, 0.85f, 0.45f, 0f,
            nuclearBwTicks: _stateTimer == 16 ? 8 : 0,
            pixelSortTicks: _stateTimer == 16 ? 10 : 0
        );

        if (_stateTimer == 16)
        {
            EffectDrawing.SpawnParallaxNeedleWave(NPC.Center, 48, 12f, 28f, Visuals.Palette.AmuletGold, Visuals.Palette.HotCore, lengthScale: 1.45f);
            EffectDrawing.SpawnHoleCollapseLasers(NPC.Center, 18, 220f, 540f);
            PulseCamera(NPC.Center, Vector2.UnitY, 22f, 16f, 34);
        }

        if (_stateTimer >= DeathSupernovaDuration)
        {
            _readyToDie = true;
            NPC.dontTakeDamage = false;
            if (Main.netMode != NetmodeID.MultiplayerClient)
                NPC.StrikeInstantKill();
        }
    }

    // =========================================================================
    // ДВИЖЕНИЕ: Парение, резкий Snap-Dash и скоростной удар ладонью (Palm-Strike)
    // =========================================================================
    private void HoverFloat(Player target, float horizontalOffset, float verticalOffset, float lerpFactor, float maxSpeed)
    {
        SetAnimState(MinaAnimState.Hover);
        float side = MathF.Sin(_stateTimer * 0.025f) >= 0f ? 1f : -1f;
        Vector2 desired = target.Center + new Vector2(horizontalOffset * side, -verticalOffset + MathF.Cos(_stateTimer * 0.055f) * 38f);
        Vector2 delta = desired - NPC.Center;
        if (delta.Length() > maxSpeed)
            delta = Vector2.Normalize(delta) * maxSpeed;

        NPC.velocity = Vector2.Lerp(NPC.velocity, delta, lerpFactor);
    }

    private void StartSnapDash(Player target, float minRadius, float maxRadius, int durationTicks)
    {
        float ang = Main.rand.NextFloat(MathHelper.TwoPi);
        float dist = Main.rand.NextFloat(minRadius, maxRadius);
        Vector2 dest = target.Center + ang.ToRotationVector2() * dist;
        if (dest.Y > target.Center.Y + 260f)
            dest.Y = target.Center.Y - Main.rand.NextFloat(120f, 240f);

        _isSnapDashing = true;
        _snapDashStart = NPC.Center;
        _snapDashEnd = dest;
        _snapDashTicks = 0;
        _snapDashTotal = Math.Max(10, durationTicks);

        NPC.spriteDirection = dest.X >= NPC.Center.X ? 1 : -1;
        SetAnimFrameDirect(MinaAnimState.SnapDash, 0);
        MinaAudio.PlayOneShot(MinaCue.SnapDash, NPC.Center);

        if (Main.netMode != NetmodeID.MultiplayerClient)
            MinaTransientVfxProjectile.SpawnBlinkRift(NPC.GetSource_FromAI(), _snapDashStart, _snapDashEnd);

        NPC.netUpdate = true;
    }

    private void StartPalmStrikeCombo(Player target, int comboCount, int telegraphTicks)
    {
        _palmStrikeRemainingInCombo = Math.Max(0, comboCount - 1);
        BeginSinglePalmStrike(target, telegraphTicks);
    }

    private void BeginSinglePalmStrike(Player target, int telegraphTicks)
    {
        _palmTelegraphTicks = Math.Max(10, telegraphTicks);
        _palmTelegraphTotal = _palmTelegraphTicks;
        _isPalmStrikeActive = false;
        _palmStrikeTicks = 0;

        Vector2 predicted = target.Center + target.velocity * 10f;
        _palmDashDir = (predicted - NPC.Center).SafeNormalize(Vector2.UnitX);
        _palmDashAngle = _palmDashDir.ToRotation();
        NPC.spriteDirection = _palmDashDir.X >= 0f ? 1 : -1;
        NPC.velocity *= 0.2f;

        SetAnimFrameDirect(MinaAnimState.PalmStrike, 0);
        MinaAudio.PlayOneShot(MinaCue.PalmWindup, NPC.Center);
        NPC.netUpdate = true;
    }

    private bool TickActiveDashOrPalm(Player target)
    {
        // 1. Обработка резкого рывка (SnapDash)
        if (_isSnapDashing)
        {
            _snapDashTicks++;
            float t = Math.Clamp(_snapDashTicks / (float)_snapDashTotal, 0f, 1f);

            // Очень резкая кривая перемещения: пауза-замах -> молниеносный перелёт -> жёсткое торможение
            if (t < 0.20f)
            {
                SetAnimFrameDirect(MinaAnimState.SnapDash, 0);
                NPC.velocity *= 0.65f;
            }
            else if (t < 0.72f)
            {
                float moveT = (t - 0.20f) / 0.52f;
                float ease = 1f - MathF.Pow(1f - moveT, 4f);
                NPC.Center = Vector2.Lerp(_snapDashStart, _snapDashEnd, ease);
                SetAnimFrameDirect(MinaAnimState.SnapDash, moveT < 0.35f ? 1 : 2);
                NPC.rotation = MathHelper.Clamp((_snapDashEnd.X - _snapDashStart.X) * 0.0005f, -0.25f, 0.25f);
            }
            else
            {
                SetAnimFrameDirect(MinaAnimState.SnapDash, 3);
                NPC.velocity *= 0.5f;
                NPC.rotation = MathHelper.Lerp(NPC.rotation, 0f, 0.35f);
            }

            if (_snapDashTicks >= _snapDashTotal)
            {
                _isSnapDashing = false;
                NPC.velocity = Vector2.Zero;
                NPC.rotation = 0f;
                EffectDrawing.SpawnParallaxNeedleWave(NPC.Center, 16, 8f, 18f, Visuals.Palette.ArcaneViolet, Visuals.Palette.HotCore, lengthScale: 0.9f);
                SetAnimState(MinaAnimState.Hover);
            }
            return true;
        }

        // 2. Телеграф перед рывком с атакой ладонью (подстраивается только в первую половину телеграфа)
        if (_palmTelegraphTicks > 0)
        {
            _palmTelegraphTicks--;
            float chargeT = 1f - _palmTelegraphTicks / (float)Math.Max(1, _palmTelegraphTotal);

            if (chargeT < 0.55f)
            {
                Vector2 predicted = target.Center + target.velocity * 8f;
                _palmDashDir = (predicted - NPC.Center).SafeNormalize(Vector2.UnitX);
                _palmDashAngle = _palmDashDir.ToRotation();
                NPC.spriteDirection = _palmDashDir.X >= 0f ? 1 : -1;
            }

            // Небольшой отход назад перед броском (squash/anticipation)
            NPC.velocity = -_palmDashDir * (1.8f * (1f - chargeT));
            SetAnimFrameDirect(MinaAnimState.PalmStrike, chargeT < 0.65f ? 0 : 1);

            if (_palmTelegraphTicks == 0)
            {
                _isPalmStrikeActive = true;
                _palmStrikeTicks = 0;
                float speed = 44f * _orbProfile.DashSpeedMultiplier;
                NPC.velocity = _palmDashDir * speed;
                NPC.damage = Balance.BasePalmStrikeDamage;
                SetAnimFrameDirect(MinaAnimState.PalmStrike, 2);

                MinaAudio.PlayOneShot(MinaCue.PalmImpact, NPC.Center);
                PulseCamera(NPC.Center, _palmDashDir, 18f, 16f, 18);
                EffectDrawing.SpawnParallaxNeedleWave(NPC.Center, 28, 12f, 34f, Visuals.Palette.AmuletRuby, Visuals.Palette.AmuletGold, lengthScale: 1.35f, coneAngle: _palmDashAngle + MathHelper.Pi, coneSpread: 0.9f);

                if (!Main.dedServ)
                {
                    ScreenPostProcessSystem.TriggerFisheye(NPC.Center, strength: -0.36f, radius: 1.05f, decay: 0.14f);
                    ScreenPostProcessSystem.TriggerEdgeDepth(NPC.Center, strength: 0.55f, radius: 1.2f, decay: 0.16f);
                    ScreenPostProcessSystem.TriggerPixelSort(NPC.Center, strength: 0.92f, angle: _palmDashAngle, threshold: 0.14f, streakLength: 0.24f, decay: 0.18f);
                    ScreenPostProcessSystem.TriggerNuclearBw(NPC.Center, strength: 0.72f, contrast: 5.5f, flashBoost: 0.26f, decay: 0.28f);
                }

                if (Main.netMode != NetmodeID.MultiplayerClient)
                    MinaTransientVfxProjectile.SpawnPalmRiftSlash(NPC.GetSource_FromAI(), NPC.Center + _palmDashDir * 140f, _palmDashAngle, lengthPx: 620f);
            }
            return true;
        }

        // 3. Активный полёт рывком ладонью вперёд
        if (_isPalmStrikeActive)
        {
            _palmStrikeTicks++;
            const int rushEnd = 16;
            const int recoverEnd = 28;

            if (_palmStrikeTicks <= rushEnd)
            {
                SetAnimFrameDirect(MinaAnimState.PalmStrike, 2);
                // Оставляет тонкий наклон по оси атаки (зеркалим для направления вправо/влево)
                float tilt = NPC.spriteDirection == 1 ? _palmDashAngle : MathHelper.WrapAngle(_palmDashAngle - MathHelper.Pi);
                NPC.rotation = MathHelper.Clamp(tilt * 0.45f, -0.55f, 0.55f);

                if (_palmStrikeTicks % 3 == 0 && !Main.dedServ)
                {
                    Dust d = Dust.NewDustPerfect(NPC.Center + Main.rand.NextVector2Circular(26f, 26f),
                        DustID.PurpleTorch, -_palmDashDir * Main.rand.NextFloat(4f, 10f), Alpha: 25, Scale: 1.8f);
                    d.noGravity = true;
                }
            }
            else
            {
                SetAnimFrameDirect(MinaAnimState.PalmStrike, 3);
                NPC.velocity *= 0.74f;
                NPC.rotation = MathHelper.Lerp(NPC.rotation, 0f, 0.30f);

                if (_palmStrikeTicks == rushEnd + 1)
                {
                    NPC.damage = Balance.BaseContactDamage;
                    // Финальная вспышка-взрыв от торможения после удара ладонью
                    if (Main.netMode != NetmodeID.MultiplayerClient)
                        MinaTransientVfxProjectile.SpawnRubyExplosion(NPC.GetSource_FromAI(), NPC.Center + _palmDashDir * 36f, 160f);
                    if (!Main.dedServ && _palmStrikeRemainingInCombo == 0)
                        ScreenPostProcessSystem.TriggerBlackFlash(NPC.Center, _palmDashAngle, 0.85f, 14);
                }
            }

            if (_palmStrikeTicks >= recoverEnd)
            {
                _isPalmStrikeActive = false;
                NPC.damage = Balance.BaseContactDamage;
                NPC.rotation = 0f;

                if (_palmStrikeRemainingInCombo > 0)
                {
                    _palmStrikeRemainingInCombo--;
                    BeginSinglePalmStrike(target, telegraphTicks: _state == BossPhaseState.Desperate_SampoCollapse ? 14 : 17);
                }
                else
                {
                    SetAnimState(MinaAnimState.Hover);
                }
            }
            return true;
        }

        return false;
    }

    private void DrawPalmStrikeTelegraph(SpriteBatch sb, Vector2 screenPos)
    {
        float charge = 1f - _palmTelegraphTicks / (float)Math.Max(1, _palmTelegraphTotal);
        Vector2 startScreen = NPC.Center - screenPos;
        Vector2 perp = new(-_palmDashDir.Y, _palmDashDir.X);
        float len = 1050f;
        float halfW = MathHelper.Lerp(42f, 22f, charge);
        float pulse = 0.75f + 0.25f * MathF.Sin(Main.GlobalTimeWrappedHourly * 40f);

        Texture2D ribbon = EffectDrawing.SoftBeamRibbon;
        Texture2D ray = EffectDrawing.ElongatedNeedleRay;
        Vector2 rayOrig = new(0f, ray.Height * 0.5f);

        sb.Draw(ribbon, startScreen, null, EffectDrawing.Emission(Visuals.Palette.AmuletRuby, (0.16f + 0.24f * charge) * pulse),
            _palmDashAngle, new Vector2(0f, ribbon.Height * 0.5f), new Vector2(len / ribbon.Width, (halfW * 2.2f) / ribbon.Height), SpriteEffects.None, 0f);

        for (int s = -1; s <= 1; s += 2)
        {
            Vector2 railPos = startScreen + perp * (s * halfW);
            sb.Draw(ray, railPos, null, EffectDrawing.Emission(Visuals.Palette.AmuletGold, (0.55f + 0.45f * charge) * pulse),
                _palmDashAngle, rayOrig, new Vector2(len / ray.Width, 6f / ray.Height), SpriteEffects.None, 0f);
        }
    }

    // =========================================================================
    // СПАВНЕРЫ СНАРЯДОВ (Noita + намек на Axiom Orb)
    // =========================================================================
    private void SpawnAmuletWardOrbs()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        int type = ModContent.ProjectileType<MinaAmuletWardOrbProjectile>();
        for (int i = 0; i < _orbProfile.AmuletWardCount; i++)
            Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, Vector2.Zero, type, 0, 0f, Main.myPlayer, NPC.whoAmI, i);
    }

    private void FireAxiomSparkFan(Player target, int count, float spreadRad)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        Vector2 baseDir = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX);
        float speed = 11.5f * _orbProfile.ProjectileSpeedMultiplier;
        int dmg = GetScaledProjectileDamage(0.95f);
        int type = ModContent.ProjectileType<MinaArcaneSparkProjectile>();

        for (int i = 0; i < count; i++)
        {
            float t = count == 1 ? 0.5f : i / (float)(count - 1);
            float ang = MathHelper.Lerp(-spreadRad * 0.5f, spreadRad * 0.5f, t);
            Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, baseDir.RotatedBy(ang) * speed, type, dmg, 0f, Main.myPlayer, ai0: i % 2);
        }
    }

    private void FireSparkRingWithGap(Player target, int count, int gapCount, float speed)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        int safeStart = Main.rand.Next(0, count);
        float baseAngle = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX).ToRotation();
        int dmg = GetScaledProjectileDamage(0.95f);
        int type = ModContent.ProjectileType<MinaArcaneSparkProjectile>();

        for (int i = 0; i < count; i++)
        {
            int dist = (i - safeStart + count) % count;
            if (dist < gapCount)
                continue;

            float ang = baseAngle + i * (MathHelper.TwoPi / count);
            Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, ang.ToRotationVector2() * speed, type, dmg, 0f, Main.myPlayer, ai0: i % 2);
        }
    }

    private void FireMinaBlackHole(Player target)
    {
        MinaAudio.PlayOneShot(MinaCue.BlackHoleCast, NPC.Center);
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        Vector2 dir = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX);
        int count = _orbProfile.UnlocksRecursiveSplit ? 2 : 1;
        int dmg = GetScaledProjectileDamage(1.15f);
        int type = ModContent.ProjectileType<MinaBlackHoleProjectile>();

        for (int i = 0; i < count; i++)
        {
            float offsetAng = count == 1 ? 0f : (i == 0 ? -0.35f : 0.35f);
            Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center + dir * 32f, dir.RotatedBy(offsetAng) * 5.6f, type, dmg, 0f, Main.myPlayer, ai0: target.whoAmI, ai1: _orbProfile.OrbCount);
        }
    }

    private void SpawnAxiomPrismTriangle(Player target)
    {
        MinaAudio.PlayOneShot(MinaCue.AxiomNodeLock, NPC.Center);
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        int type = ModContent.ProjectileType<MinaAxiomPrismNodeProjectile>();
        int dmg = GetScaledProjectileDamage(1.25f);
        float baseRot = Main.rand.NextFloat(MathHelper.TwoPi);
        float r = 340f;

        Vector2 p0 = target.Center + baseRot.ToRotationVector2() * r;
        Vector2 p1 = target.Center + (baseRot + MathHelper.TwoPi / 3f).ToRotationVector2() * r;
        Vector2 p2 = target.Center + (baseRot + MathHelper.TwoPi * 2f / 3f).ToRotationVector2() * r;

        // Каждый узел целится в следующий по часовой стрелке — собирается треугольный лазерный приговор
        Projectile.NewProjectile(NPC.GetSource_FromAI(), p0, Vector2.Zero, type, dmg, 0f, Main.myPlayer, p1.X, p1.Y, _orbProfile.OrbCount);
        Projectile.NewProjectile(NPC.GetSource_FromAI(), p1, Vector2.Zero, type, dmg, 0f, Main.myPlayer, p2.X, p2.Y, _orbProfile.OrbCount);
        Projectile.NewProjectile(NPC.GetSource_FromAI(), p2, Vector2.Zero, type, dmg, 0f, Main.myPlayer, p0.X, p0.Y, _orbProfile.OrbCount);
    }

    private void SpawnMeditationHazardRings()
    {
        int type = ModContent.ProjectileType<MinaHazardRingProjectile>();
        int dmg = GetScaledProjectileDamage(1.25f);
        ReadOnlySpan<float> radii = [180f, 385f, 595f];
        for (int i = 0; i < radii.Length; i++)
            Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, Vector2.Zero, type, dmg, 0f, Main.myPlayer, NPC.whoAmI, radii[i], i);
    }

    private void SpawnMeditationCrossBeams(int beamCount)
    {
        int type = ModContent.ProjectileType<MinaMeditationBeamProjectile>();
        int dmg = GetScaledProjectileDamage(1.35f);
        for (int i = 0; i < beamCount; i++)
        {
            float ang = i * (MathHelper.TwoPi / beamCount);
            Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, Vector2.Zero, type, dmg, 0f, Main.myPlayer, NPC.whoAmI, ang, i == 0 ? 0f : 1f);
        }
    }

    private void SpawnOmegaSawPair(Player target)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        int type = ModContent.ProjectileType<MinaOmegaSawProjectile>();
        int dmg = GetScaledProjectileDamage(1.30f);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 dir = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX).RotatedBy(side * 0.55f);
            Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, dir * 13f, type, dmg, 0f, Main.myPlayer, NPC.whoAmI, target.whoAmI);
        }
    }
}
