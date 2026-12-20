#nullable enable
using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

public sealed partial class MinaTheWitchBoss
{
    // --- РџР›РђРќРР РћР’Р©РРљ РќР•РџР Р•Р”РЎРљРђР—РЈР•РњР«РҐ Р¦Р•РџРћР§Р•Рљ Р Р«Р’РљРћР’ ---
    private int _feintsRemaining;          // РЎРєРѕР»СЊРєРѕ СЂС‹РІРєРѕРІ РѕСЃС‚Р°Р»РѕСЃСЊ РІ С‚РµРєСѓС‰РµР№ РІРѕР»РЅРµ
    private int _secondWaveFeints;         // Р’С‚РѕСЂР°СЏ РІРѕР»РЅР° СЂС‹РІРєРѕРІ РџРћРЎР›Р• 1-СЃРµРєСѓРЅРґРЅРѕР№ РїР°СѓР·С‹ (0 = РЅРµС‚ 2-Р№ РІРѕР»РЅС‹)
    private int _baitPauseTicks;           // Р”Р»РёС‚РµР»СЊРЅРѕСЃС‚СЊ РїР°СѓР·С‹ РјРµР¶РґСѓ 1-Р№ Рё 2-Р№ РІРѕР»РЅРѕР№ (~55..68 С‚РёРєРѕРІ в‰€ 1 СЃРµРє)
    private int _feintPauseTicks;          // РњРёРєСЂРѕ-РїР°СѓР·Р° РІРЅСѓС‚СЂРё РІРѕР»РЅС‹ (0 РёР»Рё 5..13 С‚РёРєРѕРІ)
    private int _idleSnapCooldown = 48;    // РўР°Р№РјРµСЂ РѕРґРёРЅРѕС‡РЅРѕРіРѕ СЂРµР·РєРѕРіРѕ СЂС‹РІРєР° РІРјРµСЃС‚Рѕ СЃРєСѓС‡РЅРѕРіРѕ РїРѕР»С‘С‚Р° РЅР° РљР”
    private int _lastFeintSlot = -1;

    private bool _isFeintDashing;
    private int _feintDashTicks;
    private int _feintDashTotal;
    private Vector2 _feintStartPos;
    private Vector2 _feintEndPos;
    private float _feintAngle;

    private bool _isSuddenStrikeActive;
    private int _strikeTicks;
    private int _strikeTarget = -1;
    private ulong _strikeSequence;
    private Player? _strikeVictim;
    private Vector2 _strikeDir;
    private float _strikeAngle;
    private int _strikeFollowupCount;
    private bool _palmFallbackCharging;
    private const int FinalPalmPauseTicks = 3;
    internal const int PalmStarLeadTicks = 21; // 350 ms at 60 updates/s, before any pursuit movement.
    internal const int PalmPursuitTicks = 6;
    private const int PalmRecoveryTicks = 11;
    private bool PalmPursuing => _isSuddenStrikeActive && _strikeTicks < PalmPursuitTicks;

    private bool _miniMeditationActive;
    private int _miniMeditationTimer;

    private bool IsMotionLockedToVelocity => _isFeintDashing || _isSuddenStrikeActive || _counterTarget >= 0;

    internal enum DashTell : byte { None, Feint, Palm }
    internal DashTell CurrentDashTell => PalmWarningTicks > 0 || (_isSuddenStrikeActive && _strikeTicks <= PalmPursuitTicks) || CounterPursuing
        ? DashTell.Palm : _isFeintDashing ? DashTell.Feint : DashTell.None;

    // Read the committed countdown, not a predicted feint/attack schedule.
    // Both committed palm and reactive counter share the same full lead time.
    private bool PalmFollowupPause => !_isFeintDashing && _strikeFollowupCount > 0 && _feintsRemaining == 0 &&
        _feintPauseTicks is > 0 and <= FinalPalmPauseTicks;

    internal int PalmWarningTicks => _counterTarget >= 0 && _counterTick < 0 ? -_counterTick :
        PalmFollowupPause ? _feintPauseTicks + PalmStarLeadTicks - FinalPalmPauseTicks : _charge;
    internal float PalmWarningProgress => PalmWarningTicks > 0
        ? 1f - Math.Clamp(PalmWarningTicks / (float)PalmStarLeadTicks, 0f, 1f) : -1f;

    internal float PalmStarFlare
    {
        get
        {
            int untilLaunch = PalmWarningTicks;
            if (untilLaunch > 0)
                return MathHelper.SmoothStep(0.50f, 1f, 1f - untilLaunch / (float)PalmStarLeadTicks);
            // One pulse: build from a readable red onset to launch, then immediately decay.
            return _isSuddenStrikeActive
                ? 1f - MathHelper.SmoothStep(0f, 1f, _strikeTicks / 15f)
                : 0f;
        }
    }

    private static readonly Vector2[] TacticalRingDirections =
    [
        new Vector2(0f, -1f),                       // 0: СЂРµР·РєРѕ Р’Р’Р•Р РҐ
        new Vector2(0f, 1f),                        // 1: СЂРµР·РєРѕ Р’РќРР—
        Vector2.Normalize(new Vector2(1f, -0.82f)), // 2: РґРёР°РіРѕРЅР°Р»СЊ РІРІРµСЂС…-РІРїСЂР°РІРѕ
        Vector2.Normalize(new Vector2(-1f, -0.82f)),// 3: РґРёР°РіРѕРЅР°Р»СЊ РІРІРµСЂС…-РІР»РµРІРѕ
        Vector2.Normalize(new Vector2(1f, 0.72f)),  // 4: РґРёР°РіРѕРЅР°Р»СЊ РІРЅРёР·-РІРїСЂР°РІРѕ
        Vector2.Normalize(new Vector2(-1f, 0.72f)), // 5: РґРёР°РіРѕРЅР°Р»СЊ РІРЅРёР·-РІР»РµРІРѕ
        new Vector2(1f, -0.18f),                    // 6: СЂРµР·РєРёР№ С„Р»Р°РЅРі СЃРїСЂР°РІР°
        new Vector2(-1f, -0.18f)                    // 7: СЂРµР·РєРёР№ С„Р»Р°РЅРі СЃР»РµРІР°
    ];

    private void ResetAttackTransientState()
    {
        _counterTarget = -1;
        _counterTick = 0;
        _charge = _sealCount = 0;
        _palmFallbackCharging = false;
        _weaving = false;
        _feintsRemaining = 0;
        _secondWaveFeints = 0;
        _baitPauseTicks = 0;
        _feintPauseTicks = 0;
        _idleSnapCooldown = 45;
        _isFeintDashing = false;
        _feintDashTicks = 0;
        _isSuddenStrikeActive = false;
        _strikeTicks = 0;
        _strikeTarget = -1;
        _strikeVictim = null;
        _strikeFollowupCount = 0;
        _miniMeditationActive = false;
        _miniMeditationTimer = 0;
        NPC.damage = Balance.BaseContactDamage;
    }

    private void WriteAttackSync(BinaryWriter writer)
    {
        writer.Write(_palmAge);
        writer.Write(_counterTarget);
        writer.Write(_counterTick);
        writer.WriteVector2(_palmOrigin);
        writer.Write(_charge);
        writer.Write(_palmFallbackCharging);
        writer.WriteVector2(_feintStartPos);
        writer.Write(_feintsRemaining);
        writer.Write(_secondWaveFeints);
        writer.Write(_baitPauseTicks);
        writer.Write(_feintPauseTicks);
        writer.Write(_strikeFollowupCount);
        writer.Write(_weaving);
        writer.Write(_sealCount);
        for (int i = 0; i < _sealCount; i++) writer.WriteVector2(_seals[i]);
        writer.Write(_isFeintDashing);
        writer.Write(_feintDashTicks);
        writer.Write(_feintDashTotal);
        writer.WriteVector2(_feintEndPos);
        writer.Write(_feintAngle);
        writer.Write(_isSuddenStrikeActive);
        writer.Write(_strikeTicks);
        writer.Write(_strikeTarget);
        writer.Write(_strikeAngle);
        writer.Write(_miniMeditationActive);
        writer.Write(_miniMeditationTimer);
    }

    private void ReadAttackSync(BinaryReader reader)
    {
        _palmAge = reader.ReadInt32();
        _counterTarget = reader.ReadInt32();
        _counterTick = reader.ReadInt32();
        _palmOrigin = reader.ReadVector2();
        _charge = reader.ReadInt32();
        _palmFallbackCharging = reader.ReadBoolean();
        _feintStartPos = reader.ReadVector2();
        _feintsRemaining = reader.ReadInt32();
        _secondWaveFeints = reader.ReadInt32();
        _baitPauseTicks = reader.ReadInt32();
        _feintPauseTicks = reader.ReadInt32();
        _strikeFollowupCount = reader.ReadInt32();
        _weaving = reader.ReadBoolean();
        _sealCount = reader.ReadInt32();
        for (int i = 0; i < _sealCount; i++) _seals[i] = reader.ReadVector2();
        _isFeintDashing = reader.ReadBoolean();
        _feintDashTicks = reader.ReadInt32();
        _feintDashTotal = reader.ReadInt32();
        _feintEndPos = reader.ReadVector2();
        _feintAngle = reader.ReadSingle();
        _isSuddenStrikeActive = reader.ReadBoolean();
        _strikeTicks = reader.ReadInt32();
        _strikeTarget = reader.ReadInt32();
        _strikeAngle = reader.ReadSingle();
        _strikeDir = _strikeAngle.ToRotationVector2();
        _miniMeditationActive = reader.ReadBoolean();
        _miniMeditationTimer = reader.ReadInt32();
    }

    // =========================================================================
    // 1. Р’РЎРўРЈРџРРўР•Р›Р¬РќР«Р™ Р РРўРЈРђР›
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
            nuclearBwTicks: _stateTimer == 128 ? 6 : 0,
            pixelSortTicks: _stateTimer == 60 ? 8 : 0
        );

        if (_stateTimer == 128)
        {
            SpawnAmuletWardOrbs();
            PulseCamera(NPC.Center, Vector2.UnitY, 14f, 13f, 20);
            EffectDrawing.SpawnParallaxNeedleWave(NPC.Center, 36, 10f, 26f, Visuals.Palette.ArcaneViolet, Visuals.Palette.AmuletGold, lengthScale: 1.25f);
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
    // 2. Р¤РђР—Рђ 1: РќР•РџР Р•Р”РЎРљРђР—РЈР•РњР«Р• РЎР•Р РР Р Р«Р’РљРћР’ + РћР”РРќРћР§РќР«Р• Р Р«Р’РљР РќРђ РљР”
    // =========================================================================
    private void RunPhase1HexWaltz(Player target)
    {
        if (TickSharpDashEngine(target))
            return;

        int cycle = ScaledTicks(195);
        int local = _stateTimer % cycle;
        HoverWithPeriodicReposition(target, 430f, 210f, 0.11f, 17f, allowChain: local != 10);

        if (local == 10)
        {
            // Р§РµСЂРµРґСѓРµРј 3 РЅРµРїСЂРµРґСЃРєР°Р·СѓРµРјС‹С… С‚РёРїР° РїР°С‚С‚РµСЂРЅР°:
            // 0: 2-3 СЂС‹РІРєР° -> РїР°СѓР·Р° ~1 СЃРµРє -> 2-3 СЂС‹РІРєР° -> СѓРґР°СЂ РІ РёРіСЂРѕРєР° (~230ms)
            // 1: С‡РёСЃС‚С‹Р№ Р±Р»РµС„ (2-4 СЂС‹РІРєР° Р‘Р•Р— СѓРґР°СЂР° РІ РёРіСЂРѕРєР° + РјР°РіРёС‡РµСЃРєРёР№ Р·Р°Р»Рї)
            // 2: Р±С‹СЃС‚СЂР°СЏ СЃРµСЂРёСЏ (2-3 СЂС‹РІРєР° -> СЃСЂР°Р·Сѓ СѓРґР°СЂ РІ РёРіСЂРѕРєР° ~230ms)
            int roll = (_attackCycleIndex + Main.rand.Next(0, 2)) % 3;
            if (roll == 0)
            {
                StartSplitBaitDashChain(
                    target,
                    firstWaveFeints: Main.rand.Next(2, 4),
                    baitPauseTicks: Main.rand.Next(52, 68),
                    secondWaveFeints: Main.rand.Next(2, 4),
                    strikesAtEnd: 1
                );
            }
            else if (roll == 1)
            {
                StartFeintChain(target, feintCount: Main.rand.Next(2, 5), strikesAtEnd: 0);
            }
            else
            {
                StartFeintChain(target, feintCount: Main.rand.Next(2, 4), strikesAtEnd: 1);
            }
        }
        else if (local == 118)
        {
            FireAxiomSparkFan(target, count: _orbProfile.SparkFanCount, spreadRad: 1.05f);
            if (_orbProfile.UnlocksAxiomPrismNodes && _attackCycleIndex % 2 == 0)
                SpawnAxiomPrismTriangle(target);
            else if (_attackCycleIndex % 2 == 1)
                FireMinaBlackHole(target);
        }

        if (local == cycle - 1)
            _attackCycleIndex++;
    }

    // =========================================================================
    // 3. РџР•Р Р•РҐРћР” Р’Рћ 2-Р® Р¤РђР—РЈ: РџРћР—Рђ РњР•Р”РРўРђР¦РР Р РџРћР›РќР«Р™ РђР” Р’РћРљР РЈР“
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

        if (_stateTimer == 36 && Main.netMode != NetmodeID.MultiplayerClient)
        {
            SpawnMeditationHazardRings();
            PulseCamera(NPC.Center, Vector2.UnitY, 20f, 15f, 26);
        }

        if (_stateTimer == 56 && Main.netMode != NetmodeID.MultiplayerClient)
            SpawnMeditationCrossBeams(beamCount: _orbProfile.OrbCount >= 6 ? 6 : 4);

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

        if (_stateTimer == 150 || _stateTimer == 280)
            SpawnAxiomPrismTriangle(target);

        if (_stateTimer == 210 && _orbProfile.UnlocksOmegaSawblades)
            SpawnOmegaSawPair(target);

        if (_stateTimer >= Balance.MeditationHellDurationTicks)
        {
            NPC.dontTakeDamage = false;
            PulseCamera(NPC.Center, Vector2.UnitY, 16f, 14f, 22);
            EffectDrawing.SpawnParallaxNeedleWave(NPC.Center, 44, 12f, 32f, Visuals.Palette.AmuletRuby, Visuals.Palette.AmuletGold, lengthScale: 1.45f);
            BroadcastLine("Now try keeping your eyes on me!", Visuals.Palette.ArcaneViolet);
            TransitionTo(BossPhaseState.Phase2_UnboundArcana);
        }
    }

    // =========================================================================
    // 4. Р¤РђР—Рђ 2: Р”Р’РЈРҐР’РћР›РќРћР’Р«Р• РћР‘РњРђРќРљР, Р”Р’РћР™РќР«Р• РЎРљР’РћР—РќР«Р• РЈР”РђР Р«, РћР”РРќРћР§РќР«Р• Р Р«Р’РљР РќРђ РљР”
    // =========================================================================
    private void RunPhase2UnboundArcana(Player target)
    {
        if (_miniMeditationActive)
        {
            RunMiniMeditation(target);
            return;
        }

        if (TickSharpDashEngine(target))
            return;

        int cycle = ScaledTicks(190);
        int local = _stateTimer % cycle;
        HoverWithPeriodicReposition(target, 380f, 180f, 0.13f, 21f, allowChain: local != 8);

        if (local == 8)
        {
            int pattern = _attackCycleIndex % 3;
            if (pattern == 0)
            {
                // 2-3 СЂС‹РІРєР° -> 1 СЃРµРє РїР°СѓР·Р° -> 2-3 СЂС‹РІРєР° -> РґРІРѕР№РЅРѕР№ СЃРєРІРѕР·РЅРѕР№ СѓРґР°СЂ!
                StartSplitBaitDashChain(target, Main.rand.Next(2, 4), Main.rand.Next(50, 65), Main.rand.Next(2, 4), strikesAtEnd: 2);
            }
            else if (pattern == 1)
            {
                // Р‘Р»РµС„ РёР· 2 СЂС‹РІРєРѕРІ Р±РµР· СѓРґР°СЂР° -> СЃСЂР°Р·Сѓ С‚СЂРµСѓРіРѕР»СЊРЅРёРє Axiom Рё РїРёР»С‹!
                StartFeintChain(target, feintCount: 2, strikesAtEnd: 0);
            }
            else
            {
                StartFeintChain(target, feintCount: Main.rand.Next(2, 4), strikesAtEnd: 1);
            }
        }
        else if (local == 104)
        {
            SpawnAxiomPrismTriangle(target);
            if (_orbProfile.UnlocksOmegaSawblades)
                SpawnOmegaSawPair(target);
            FireMinaBlackHole(target);
        }
        else if (local == 172 && _attackCycleIndex % 2 == 1)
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
            StartSplitBaitDashChain(target, firstWaveFeints: 2, baitPauseTicks: 48, secondWaveFeints: 2, strikesAtEnd: 1);
        }
    }

    // =========================================================================
    // 5. Р¤РђР—Рђ 2.5 (6+ AXIOM ORBS) & 6. Р¤РРќРђР› (DESPERATE)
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

    private void RunDesperateSampoCollapse(Player target)
    {
        MinaAudio.PlayGated(ref _cueGate, MinaCue.DesperateStart, _stateTimer, 1, NPC.Center);

        if (!TickSharpDashEngine(target))
        {
            int mod = _stateTimer % 120;
            HoverWithPeriodicReposition(target, 360f, 170f, 0.15f, 23f, allowChain: mod != 4);
            if (mod == 4)
                StartSplitBaitDashChain(target, firstWaveFeints: 2, baitPauseTicks: 42, secondWaveFeints: 2, strikesAtEnd: 2);
            else if (mod == 95)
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
    // РЇР”Р Рћ Р Р•Р—РљРћРЎРўР: РџР›РђРќРР РћР’Р©РРљ Р Р«Р’РљРћР’ + РџР•Р Р•РРЎРџРћР›Р¬Р—РЈР•РњР«Р™ VFX-Р­РњРРўРўР•Р  Р”Р›РЇ Р’РЎР•РҐ Р¤РђР—
    // =========================================================================

    /// <summary>
    /// Р—Р°РїСѓСЃРєР°РµС‚ 2-РІРѕР»РЅРѕРІСѓСЋ РѕР±РјР°РЅРєСѓ: 1вЂ“2 СЂС‹РІРєР° -> РїР°СѓР·Р° ~1 СЃРµРє -> 1вЂ“3 СЂС‹РІРєР° -> СѓРґР°СЂ (РёР»Рё Р±Р»РµС„).
    /// </summary>
    public void StartSplitBaitDashChain(Player target, int firstWaveFeints, int baitPauseTicks, int secondWaveFeints, int strikesAtEnd)
    {
        _charge = _sealCount = 0;
        _palmFallbackCharging = false;
        _weaving = strikesAtEnd > 0 && firstWaveFeints + secondWaveFeints >= 3;
        _feintsRemaining = Math.Max(1, firstWaveFeints);
        _baitPauseTicks = Math.Max(20, baitPauseTicks);
        _secondWaveFeints = Math.Max(0, secondWaveFeints);
        _strikeFollowupCount = Math.Max(0, strikesAtEnd);
        _feintPauseTicks = 0;
        _isFeintDashing = false;
        _isSuddenStrikeActive = false;
        LaunchNextFeintDash(target);
    }

    /// <summary>
    /// Р—Р°РїСѓСЃРєР°РµС‚ РїСЂРѕСЃС‚СѓСЋ С†РµРїРѕС‡РєСѓ РёР· N РѕР±РјР°РЅРЅС‹С… СЂС‹РІРєРѕРІ СЃ РѕРїС†РёРѕРЅР°Р»СЊРЅС‹Рј СѓРґР°СЂРѕРј РІ РєРѕРЅС†Рµ (strikesAtEnd = 0 -> С‡РёСЃС‚С‹Р№ Р±Р»РµС„).
    /// </summary>
    public void StartFeintChain(Player target, int feintCount, int strikesAtEnd)
    {
        _charge = _sealCount = 0;
        _palmFallbackCharging = false;
        _weaving = false;
        _feintsRemaining = Math.Max(1, feintCount);
        _secondWaveFeints = 0;
        _baitPauseTicks = 0;
        _strikeFollowupCount = Math.Max(0, strikesAtEnd);
        _feintPauseTicks = 0;
        _isFeintDashing = false;
        _isSuddenStrikeActive = false;
        LaunchNextFeintDash(target);
    }

    /// <summary>
    /// РћРґРёРЅРѕС‡РЅС‹Р№ СЂРµР·РєРёР№ СЂС‹РІРѕРє (РёСЃРїРѕР»СЊР·СѓРµС‚СЃСЏ РІРјРµСЃС‚Рѕ РѕР±С‹С‡РЅРѕРіРѕ РїР°СЂРµРЅРёСЏ РЅР° РљР” Рё РґР»СЏ С‚РµСЃС‚РѕРІ).
    /// </summary>
    public void StartSingleRepositionSnap(Player target)
    {
        StartFeintChain(target, feintCount: 1, strikesAtEnd: 0);
    }

    /// <summary>
    /// Р•РґРёРЅР°СЏ С‚РѕС‡РєР° Р·Р°РїСѓСЃРєР° РІРёР·СѓР°Р»Р° С„РёСЂРјРµРЅРЅРѕРіРѕ СЂС‹РІРєР° РњРёРЅС‹ (РїРµСЂРµРёСЃРїРѕР»СЊР·СѓРµС‚СЃСЏ РІ Phase1, Phase2 Рё Desperate!).
    /// 2.5D РїРµРЅС‚Р°РіСЂР°РјРјР° + 3D РіРёСЂРѕСЃРєРѕРї + РіРёРіР°РЅС‚СЃРєРёР№ РіР»Р°Р· Mestari + 3-4 2.5D shockwave РЅР°Р·Р°Рґ +
    /// Р»Р°РІРёРЅР° ParallaxNeedle Рё Dust РЅР°Р·Р°Рґ + PixelSort РІ СЃС‚РѕСЂРѕРЅСѓ РћРў СЂС‹РІРєР°!
    /// </summary>
    internal void EmitSignatureDashLaunchVfx(Vector2 originWorld, float dashAngle, bool isSuddenStrike)
    {
        if (!Main.dedServ) CaptureEcho(originWorld);
        if (_weaving) RecordSeal(originWorld, isSuddenStrike);
        Vector2 backward = -dashAngle.ToRotationVector2();
        float backAngle = dashAngle + MathHelper.Pi;

        MinaAudio.PlayOneShot(isSuddenStrike ? MinaCue.SuddenStrikeLaunch : MinaCue.FeintSnap, originWorld);
        PulseCamera(originWorld, backward, strength: isSuddenStrike ? 17.5f : 9.5f, vibrationCps: 16f, frames: isSuddenStrike ? 15 : 9);

        // 1-СЏ РІРѕР»РЅР°: РіСѓСЃС‚С‹Рµ РґР»РёРЅРЅС‹Рµ С„РёРѕР»РµС‚РѕРІРѕ-СЂСѓР±РёРЅРѕРІС‹Рµ РёРіР»С‹ СЃС‚СЂРѕРіРѕ РќРђР—РђР”
        EffectDrawing.SpawnParallaxNeedleWave(
            epicenterWorld: originWorld,
            count: isSuddenStrike ? 48 : 34,
            minSpeed: isSuddenStrike ? 14f : 11f,
            maxSpeed: isSuddenStrike ? 42f : 32f,
            glowColor: isSuddenStrike ? Visuals.Palette.AmuletRuby : Visuals.Palette.ArcaneViolet,
            coreColor: isSuddenStrike ? Visuals.Palette.AmuletGold : Visuals.Palette.HotCore,
            drag: 0.89f,
            minLife: 18,
            maxLife: 34,
            lengthScale: isSuddenStrike ? 1.48f : 1.20f,
            coneAngle: backAngle,
            coneSpread: isSuddenStrike ? 1.15f : 0.95f
        );

        // 2-СЏ РІРѕР»РЅР°: РєРѕСЂРѕС‚РєРёРµ СЃРІРµСЂС…Р±С‹СЃС‚СЂС‹Рµ Р·РѕР»РѕС‚РёСЃС‚Рѕ-СЂСѓР±РёРЅРѕРІС‹Рµ РѕСЃРєРѕР»РєРё С€РёСЂРµ РїРѕ РєРѕРЅСѓСЃСѓ
        EffectDrawing.SpawnParallaxNeedleWave(
            epicenterWorld: originWorld,
            count: isSuddenStrike ? 26 : 18,
            minSpeed: 8f,
            maxSpeed: isSuddenStrike ? 28f : 22f,
            glowColor: isSuddenStrike ? Visuals.Palette.AmuletGold : Visuals.Palette.AmuletRuby,
            coreColor: Visuals.Palette.HotCore,
            drag: 0.86f,
            minLife: 14,
            maxLife: 24,
            lengthScale: isSuddenStrike ? 1.05f : 0.85f,
            coneAngle: backAngle,
            coneSpread: 1.55f
        );

        if (!Main.dedServ)
        {
            // PixelSort СЃС‚СЂРѕРіРѕ Р’ РЎРўРћР РћРќРЈ РћРў Р Р«Р’РљРђ (dashAngle + Pi)
            ScreenPostProcessSystem.TriggerPixelSort(
                worldCenter: originWorld,
                strength: isSuddenStrike ? 0.88f : 0.69f,
                angle: backAngle,
                threshold: isSuddenStrike ? 0.12f : 0.16f,
                streakLength: isSuddenStrike ? 0.27f : 0.18f,
                decay: isSuddenStrike ? 0.16f : 0.22f
            );
            ScreenPostProcessSystem.TriggerFisheye(originWorld, strength: isSuddenStrike ? -0.38f : -0.22f, radius: isSuddenStrike ? 1.08f : 0.88f, decay: 0.16f);
            ScreenPostProcessSystem.TriggerEdgeDepth(originWorld, strength: isSuddenStrike ? 0.56f : 0.30f, radius: 1.25f, decay: 0.16f);

            if (isSuddenStrike)
                ScreenPostProcessSystem.TriggerNuclearBw(originWorld, strength: 0.62f, contrast: 5.4f, flashBoost: 0.24f, decay: 0.28f);

            // Р“СѓСЃС‚РѕР№ РїРѕС‚РѕРє СЃРІРµС‚СЏС‰РёС…СЃСЏ С‡Р°СЃС‚РёС†, РІС‹СЃС‚СЂРµР»РёРІР°СЋС‰РёС… РёР· 2.5D-РїРѕСЂС‚Р°Р»Р° РЅР°Р·Р°Рґ
            int dustCount = isSuddenStrike ? 38 : 24;
            for (int i = 0; i < dustCount; i++)
            {
                Vector2 sprayDir = backward.RotatedByRandom(isSuddenStrike ? 0.72f : 0.58f);
                int dustId = (i % 3) switch
                {
                    0 => isSuddenStrike ? DustID.CrimsonTorch : DustID.PurpleTorch,
                    1 => DustID.GoldFlame,
                    _ => isSuddenStrike ? DustID.PurpleTorch : DustID.CrimsonTorch
                };
                Dust d = Dust.NewDustPerfect(
                    originWorld + Main.rand.NextVector2Circular(18f, 18f),
                    dustId,
                    sprayDir * Main.rand.NextFloat(7f, isSuddenStrike ? 26f : 18f),
                    Alpha: 20,
                    Scale: Main.rand.NextFloat(1.4f, isSuddenStrike ? 2.5f : 2.1f)
                );
                d.noGravity = true;
            }
        }

        if (Main.netMode != NetmodeID.MultiplayerClient)
            MinaTransientVfxProjectile.SpawnDashLaunchPortal(NPC.GetSource_FromAI(), originWorld, dashAngle, isSuddenStrike);
    }

    private void LaunchNextFeintDash(Player target)
    {
        _feintsRemaining--;

        int slot = Main.rand.Next(TacticalRingDirections.Length);
        if (slot == _lastFeintSlot)
            slot = (slot + 2 + Main.rand.Next(TacticalRingDirections.Length - 3)) % TacticalRingDirections.Length;
        _lastFeintSlot = slot;

        Vector2 slotDir = TacticalRingDirections[slot].RotatedBy(Main.rand.NextFloat(-0.16f, 0.16f));
        float ringDist = Main.rand.NextFloat(Balance.FeintRingMinDistancePx, Balance.FeintRingMaxDistancePx);
        Vector2 dest = target.Center + slotDir * ringDist;

        _feintStartPos = NPC.Center;
        _feintEndPos = dest;
        Vector2 delta = _feintEndPos - _feintStartPos;
        _feintAngle = delta.LengthSquared() > 4f ? delta.ToRotation() : (target.Center - NPC.Center).ToRotation();

        _isFeintDashing = true;
        _feintDashTicks = 0;
        _feintDashTotal = Math.Max(8, Balance.FeintDashDurationTicks - (_state == BossPhaseState.Desperate_SampoCollapse ? 2 : 0));

        NPC.spriteDirection = delta.X >= 0f ? 1 : -1;
        NPC.damage = Balance.BaseContactDamage;
        SetAnimFrameDirect(MinaAnimState.SnapDash, 1);

        EmitSignatureDashLaunchVfx(_feintStartPos, _feintAngle, isSuddenStrike: false);
        NPC.netUpdate = true;
    }

    public void LaunchSuddenPalmStrike(Player target) => BeginPalmCharge(PalmStarLeadTicks);

    private void BeginPalmCharge(int ticks, bool fallback = false)
    {
        _charge = ticks;
        _palmFallbackCharging = fallback;
        NPC.damage = 0;
        NPC.velocity = Vector2.Zero;
        SetAnimFrameDirect(MinaAnimState.PalmStrike, 0);
        NPC.netUpdate = true;
    }

    private void ReleasePalm(Player target)
    {
        Vector2 origin = NPC.Center;
        _palmAge = 0;
        _palmFallbackCharging = false;
        _palmOrigin = origin;
        _strikeTarget = target.whoAmI;
        _strikeVictim = target;
        Vector2 toTarget = target.Center - origin;
        _strikeDir = toTarget.SafeNormalize(Vector2.UnitX);
        _strikeAngle = _strikeDir.ToRotation();

        _isSuddenStrikeActive = true;
        _strikeTicks = 0;

        NPC.velocity = toTarget / PalmPursuitTicks;
        NPC.spriteDirection = _strikeDir.X >= 0f ? 1 : -1;
        NPC.damage = 0;
        SetAnimFrameDirect(MinaAnimState.PalmStrike, 2);

        EmitSignatureDashLaunchVfx(origin, _strikeAngle, isSuddenStrike: true);
        if (Main.netMode != NetmodeID.MultiplayerClient)
            _strikeSequence = MinaCommittedPalmPlayer.Begin(this, target);
        NPC.netUpdate = true;
    }

    private bool TickSharpDashEngine(Player target)
    {
        if (_counterTarget >= 0) return TickCounter();
        if (_palmFallbackCharging && StarsOpen)
        {
            // The refuge can open after commitment but before the actual launch.
            // Withdraw that tell without paying off the watchdog.
            ResetAttackTransientState();
            NPC.netUpdate = true;
            return true;
        }
        // Start on the first legal tick, reserving the full warning even if Ruby or
        // a cinematic held Mina past the deadline. Don't spend the onset tick.
        if (_palmAge >= MaxPalmGap - PalmStarLeadTicks && !StarsOpen &&
            !_isSuddenStrikeActive && _charge == 0 && !PalmFollowupPause)
        {
            if (_isFeintDashing) ResonantNeedlePath(_feintStartPos, NPC.Center, false);
            _isFeintDashing = false;
            _feintsRemaining = _secondWaveFeints = _feintPauseTicks = _strikeFollowupCount = 0;
            BeginPalmCharge(PalmStarLeadTicks, fallback: true);
            return true;
        }
        if (_charge > 0)
        {
            NPC.velocity = Vector2.Zero;
            NPC.spriteDirection = target.Center.X >= NPC.Center.X ? 1 : -1;
            // The added tell is a harmless hold; the existing local snap and lens
            // stay on the final six ticks before the real rush.
            if (_charge <= ChargeTicks)
            {
                SetAnimFrameDirect(MinaAnimState.PalmStrike, 1);
                if (!Main.dedServ)
                    ScreenPostProcessSystem.RequestFocusWarp(NPC.Center, 0.9f, powerScale: 0.21f, maxRadius: 0.16f);
            }
            if (--_charge == 0) ReleasePalm(target);
            return true;
        }
        // 1. РђРєС‚РёРІРЅС‹Р№ РѕР±РјР°РЅРЅС‹Р№ / РѕРґРёРЅРѕС‡РЅС‹Р№ СЂС‹РІРѕРє
        if (_isFeintDashing)
        {
            _feintDashTicks++;
            float t = Math.Clamp(_feintDashTicks / (float)Math.Max(1, _feintDashTotal), 0f, 1f);
            float prevT = Math.Clamp((_feintDashTicks - 1) / (float)Math.Max(1, _feintDashTotal), 0f, 1f);

            float ease = 1f - MathF.Pow(1f - t, 4f);
            float prevEase = 1f - MathF.Pow(1f - prevT, 4f);

            Vector2 prevPos = Vector2.Lerp(_feintStartPos, _feintEndPos, prevEase);
            Vector2 nextPos = Vector2.Lerp(_feintStartPos, _feintEndPos, ease);
            MovingNeedles(prevPos, nextPos, false);
            NPC.velocity = nextPos - prevPos;
            // Engine integrates velocity once after AI. Snap only on the last step.
            NPC.Center = t >= 1f ? nextPos : prevPos;
            if (!Main.dedServ && t < 0.6f) MinaRupture.Trace(_feintStartPos, nextPos, false);

            if (t < 0.25f)
                SetAnimFrameDirect(MinaAnimState.SnapDash, 1);
            else if (t < 0.78f)
                SetAnimFrameDirect(MinaAnimState.SnapDash, 2);
            else
                SetAnimFrameDirect(MinaAnimState.SnapDash, 3);

            float tilt = NPC.spriteDirection == 1 ? _feintAngle : MathHelper.WrapAngle(_feintAngle - MathHelper.Pi);
            NPC.rotation = MathHelper.Clamp(tilt * 0.28f, -0.32f, 0.32f) * (1f - t * 0.6f);

            if (_feintDashTicks >= _feintDashTotal)
            {
                ResonantNeedlePath(_feintStartPos, _feintEndPos, false);
                _isFeintDashing = false;
                NPC.velocity = Vector2.Zero;
                NPC.rotation = 0f;

                bool instantChain = Main.rand.NextFloat() < (_state == BossPhaseState.Phase1_HexWaltz ? 0.42f : 0.58f);

                // Р•СЃР»Рё РѕСЃС‚Р°Р»РёСЃСЊ СЂС‹РІРєРё РІ С‚РµРєСѓС‰РµР№ РІРѕР»РЅРµ -> Р»РёР±Рѕ 0 С‚РёРєРѕРІ, Р»РёР±Рѕ РјРёРєСЂРѕ-РїР°СѓР·Р° 5..13 С‚РёРєРѕРІ
                if (_feintsRemaining > 0)
                {
                    if (instantChain)
                        LaunchNextFeintDash(target);
                    else
                    {
                        _feintPauseTicks = Main.rand.Next(5, 14);
                        SetAnimState(MinaAnimState.Hover);
                    }
                }
                // Р•СЃР»Рё Р·Р°РїР»Р°РЅРёСЂРѕРІР°РЅР° 2-СЏ РІРѕР»РЅР° РїРѕСЃР»Рµ ~1-СЃРµРєСѓРЅРґРЅРѕР№ РїР°СѓР·С‹-РїСЂРёРјР°РЅРєРё
                else if (_secondWaveFeints > 0)
                {
                    _feintPauseTicks = Math.Max(30, _baitPauseTicks);
                    _feintsRemaining = _secondWaveFeints;
                    _secondWaveFeints = 0;
                    _baitPauseTicks = 0;
                    SetAnimState(MinaAnimState.Hover);
                }
                // Р•СЃР»Рё РІ С„РёРЅР°Р»Рµ С†РµРїРѕС‡РєРё Р·Р°РїР»Р°РЅРёСЂРѕРІР°РЅ СѓРґР°СЂ РІ РёРіСЂРѕРєР° (~230ms)
                else if (_strikeFollowupCount > 0)
                {
                    if (instantChain)
                    {
                        _strikeFollowupCount--;
                        LaunchSuddenPalmStrike(target);
                    }
                    else
                    {
                        // The follow-up is now committed; use the existing pause for its red star tell.
                        _feintPauseTicks = FinalPalmPauseTicks;
                        SetAnimFrameDirect(MinaAnimState.PalmStrike, 0);
                        NPC.netUpdate = true;
                    }
                }
                else
                {
                    // Р—Р°РІРµСЂС€РёР»СЃСЏ Р±Р»РµС„ РёР»Рё РѕРґРёРЅРѕС‡РЅС‹Р№ СЂС‹РІРѕРє вЂ” РІРѕР·РІСЂР°С‰Р°РµРјСЃСЏ РІ РїР°СЂРµРЅРёРµ СЃ РѕР±РЅРѕРІР»С‘РЅРЅС‹Рј С‚Р°Р№РјРµСЂРѕРј РѕРґРёРЅРѕС‡РЅРѕРіРѕ СЂС‹РІРєР°
                    _idleSnapCooldown = Main.rand.Next(Balance.IdleSnapCooldownMinTicks, Balance.IdleSnapCooldownMaxTicks);
                    SetAnimState(MinaAnimState.Hover);
                }
            }
            return true;
        }

        // 2. РџР°СѓР·Р° РјРµР¶РґСѓ СЂС‹РІРєР°РјРё (Р»РёР±Рѕ 5..13 С‚РёРєРѕРІ, Р»РёР±Рѕ ~1 СЃРµРє РїР°СѓР·Р°-РїСЂРёРјР°РЅРєР° РјРµР¶РґСѓ 1-Р№ Рё 2-Р№ РІРѕР»РЅРѕР№)
        if (_feintPauseTicks > 0)
        {
            _feintPauseTicks--;
            // Р’Рѕ РІСЂРµРјСЏ РґР»РёРЅРЅРѕР№ 1-СЃРµРєСѓРЅРґРЅРѕР№ РїР°СѓР·С‹ РѕРЅР° РјСЏРіРєРѕ РїРѕРєР°С‡РёРІР°РµС‚СЃСЏ РІ РІРѕР·РґСѓС…Рµ, СЃР±РёРІР°СЏ РёРіСЂРѕРєР° СЃ С‚РѕР»РєСѓ
            NPC.velocity = new Vector2(NPC.velocity.X * 0.78f, MathF.Sin(_stateTimer * 0.12f) * 1.4f);
            NPC.spriteDirection = target.Center.X >= NPC.Center.X ? 1 : -1;

            if (_feintPauseTicks == 0)
            {
                if (_feintsRemaining > 0)
                    LaunchNextFeintDash(target);
                else if (_strikeFollowupCount > 0)
                {
                    _strikeFollowupCount--;
                    BeginPalmCharge(PalmStarLeadTicks - FinalPalmPauseTicks);
                }
            }
            return true;
        }

        // 3. Committed Palm pursuit; NPC contact never resolves this strike.
        if (_isSuddenStrikeActive)
        {
            NPC.damage = 0;
            _strikeTicks++;
            if (!Main.dedServ && _strikeTicks <= PalmPursuitTicks + 1)
                MinaRupture.Trace(_palmOrigin, NPC.Center, true);

            if (_strikeTicks <= PalmPursuitTicks)
            {
                if ((uint)_strikeTarget < Main.maxPlayers)
                {
                    Player victim = Main.player[_strikeTarget];
                    if (victim.active && !victim.dead &&
                        (Main.netMode == NetmodeID.MultiplayerClient || ReferenceEquals(victim, _strikeVictim)))
                    {
                        Vector2 delta = victim.Center - NPC.Center;
                        _strikeDir = delta.SafeNormalize(_strikeDir);
                        _strikeAngle = _strikeDir.ToRotation();
                        if (_strikeTicks == PalmPursuitTicks)
                        {
                            MovingNeedles(NPC.Center, victim.Center, true);
                            NPC.Center = victim.Center;
                            NPC.velocity = _strikeDir * 48f;
                            if (Main.netMode != NetmodeID.MultiplayerClient)
                            {
                                MinaCommittedPalmPlayer.Resolve(this, victim, _strikeSequence, _strikeAngle);
                                NPC.netUpdate = true;
                            }
                        }
                        else
                            NPC.velocity = delta / (PalmPursuitTicks - _strikeTicks);
                    }
                    else
                        _strikeTarget = -1; // Drop a dead/disconnected victim without ever retargeting.
                }
                NPC.spriteDirection = _strikeDir.X >= 0f ? 1 : -1;
                MovingNeedles(NPC.Center, NPC.Center + NPC.velocity, true);
                SetAnimFrameDirect(MinaAnimState.PalmStrike, 2);

                float tilt = NPC.spriteDirection == 1 ? _strikeAngle : MathHelper.WrapAngle(_strikeAngle - MathHelper.Pi);
                NPC.rotation = MathHelper.Clamp(tilt * 0.42f, -0.52f, 0.52f);

                if (!Main.dedServ)
                {
                    // Р›С‘РіРєРёР№ РЅР°РїСЂР°РІР»РµРЅРЅС‹Р№ MotionBlur СЌРєСЂР°РЅР° РЅР° РїРѕР»С‘С‚Рµ РІРµРґСЊРјС‹ Рє РёРіСЂРѕРєСѓ
                    Vector2 velUv = Vector2.Clamp(-_strikeDir * 0.016f, new Vector2(-0.022f), new Vector2(0.022f));
                    ScreenPostProcessSystem.RequestNineLivesPostProcess(new NineLivesPostProcessParams
                    {
                        Active = true,
                        PlayerWorldCenter = NPC.Center,
                        VelocityUv = velUv,
                        MotionBlurStrength = 0.22f
                    });

                    if (_strikeTicks == 2)
                    {
                        ScreenPostProcessSystem.TriggerPixelSort(
                            worldCenter: NPC.Center,
                            strength: 0.46f,
                            angle: _strikeAngle + MathHelper.Pi,
                            threshold: 0.20f,
                            streakLength: 0.16f,
                            decay: 0.26f
                        );
                    }
                }
            }
            else
            {
                SetAnimFrameDirect(MinaAnimState.PalmStrike, 3);
                NPC.velocity *= 0.68f;
                NPC.rotation = MathHelper.Lerp(NPC.rotation, 0f, 0.35f);
            }

            if (_strikeTicks >= PalmPursuitTicks + PalmRecoveryTicks)
            {
                ResonantNeedlePath(_palmOrigin, NPC.Center, true);
                _isSuddenStrikeActive = false;
                _strikeTarget = -1;
                _strikeVictim = null;
                NPC.velocity = Vector2.Zero;
                NPC.rotation = 0f;
                NPC.damage = Balance.BaseContactDamage;

                if (_strikeFollowupCount > 0)
                {
                    _feintsRemaining = 1;
                    LaunchNextFeintDash(target);
                }
                else
                {
                    _idleSnapCooldown = Main.rand.Next(Balance.IdleSnapCooldownMinTicks, Balance.IdleSnapCooldownMaxTicks);
                    SetAnimState(MinaAnimState.Hover);
                }
            }
            return true;
        }

        return false;
    }

    /// <summary>
    /// Cooldown repositioning stays a bluff; Phase 1 favors short series instead of lone snaps.
    /// </summary>
    private void HoverWithPeriodicReposition(Player target, float horizontalOffset, float verticalOffset, float lerpFactor, float maxSpeed, bool allowChain)
    {
        if (allowChain && --_idleSnapCooldown <= 0)
        {
            _idleSnapCooldown = Main.rand.Next(Balance.IdleSnapCooldownMinTicks, Balance.IdleSnapCooldownMaxTicks);
            int count = _state == BossPhaseState.Phase1_HexWaltz ? Main.rand.Next(2, 4) : Main.rand.Next(1, 3);
            StartFeintChain(target, count, strikesAtEnd: 0);
            return;
        }

        SetAnimState(MinaAnimState.Hover);
        float side = MathF.Sin(_stateTimer * 0.03f) >= 0f ? 1f : -1f;
        Vector2 desired = target.Center + new Vector2(horizontalOffset * side, -verticalOffset + MathF.Cos(_stateTimer * 0.06f) * 34f);
        Vector2 delta = desired - NPC.Center;
        if (delta.Length() > maxSpeed)
            delta = Vector2.Normalize(delta) * maxSpeed;

        NPC.velocity = Vector2.Lerp(NPC.velocity, delta, lerpFactor);
    }

    // =========================================================================
    // РЎРџРђР’РќР•Р Р« РЎРќРђР РЇР”РћР’
    // =========================================================================
    private void SpawnAmuletWardOrbs(int warmup = 240)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        _wardProtection = WardDuration;
        _wardRebuildTimer = 0;
        NPC.netUpdate = true;
        int type = ModContent.ProjectileType<MinaAmuletWardOrbProjectile>();
        for (int i = 0; i < _orbProfile.AmuletWardCount; i++)
            Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, Vector2.Zero, type,
                i == 0 ? GetScaledProjectileDamage(0.75f) : 0, 0f, Main.myPlayer, NPC.whoAmI, i, i == 0 ? -warmup : 0);
    }

    private void FireAxiomSparkFan(Player target, int count, float spreadRad)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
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
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        int safeStart = Main.rand.Next(0, count);
        float baseAngle = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX).ToRotation();
        int dmg = GetScaledProjectileDamage(0.95f);
        int type = ModContent.ProjectileType<MinaArcaneSparkProjectile>();

        for (int i = 0; i < count; i++)
        {
            int dist = (i - safeStart + count) % count;
            if (dist < gapCount) continue;
            float ang = baseAngle + i * (MathHelper.TwoPi / count);
            Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, ang.ToRotationVector2() * speed, type, dmg, 0f, Main.myPlayer, ai0: i % 2);
        }
    }

    private void FireMinaBlackHole(Player target)
    {
        MinaAudio.PlayOneShot(MinaCue.BlackHoleCast, NPC.Center);
        if (Main.netMode == NetmodeID.MultiplayerClient) return;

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
        if (Main.netMode == NetmodeID.MultiplayerClient) return;

        int type = ModContent.ProjectileType<MinaAxiomPrismNodeProjectile>();
        int dmg = GetScaledProjectileDamage(1.25f);
        float baseRot = Main.rand.NextFloat(MathHelper.TwoPi);
        float r = 340f;

        Vector2 p0 = target.Center + baseRot.ToRotationVector2() * r;
        Vector2 p1 = target.Center + (baseRot + MathHelper.TwoPi / 3f).ToRotationVector2() * r;
        Vector2 p2 = target.Center + (baseRot + MathHelper.TwoPi * 2f / 3f).ToRotationVector2() * r;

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
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        int type = ModContent.ProjectileType<MinaOmegaSawProjectile>();
        int dmg = GetScaledProjectileDamage(1.30f);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 dir = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX).RotatedBy(side * 0.55f);
            Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, dir * 13f, type, dmg, 0f, Main.myPlayer, NPC.whoAmI, target.whoAmI);
        }
    }
}
