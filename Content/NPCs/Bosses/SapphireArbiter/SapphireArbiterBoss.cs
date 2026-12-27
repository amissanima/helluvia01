#nullable enable
using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.DepthProjection;
using helluvia01.Content.Mechanics.StarVessel;
using helluvia01.Content.NPCs.Bosses.SapphireArbiter.Attacks;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.SapphireArbiter;

public sealed partial class SapphireArbiterBoss : ModNPC, IStarVesselEncounter
{
    public enum BossState : byte
    {
        Intro = 0,
        AttackWave = 1,       // Непрерывный поток обычных атак в форме сапфировой звезды
        Intermission = 2,     // Совместимость
        VulnerableBreak = 3,  // После 30 парирований: босс открыт для урона, игрок в обычной форме
        Phase2Transition = 4  // 4-актовая переходная атака в Фазу 2 (на <=65% HP или /zeroaxiom t)
    }

    private const int IntroDurationTicks = 30;
    private const int VulnerableDurationTicks = 300;
    private const float BossVisualScale = 0.60f;

    public override string Texture => "Terraria/Images/NPC_" + NPCID.CultistBoss;

    public override LocalizedText DisplayName =>
        Language.GetOrRegister("Mods.helluvia01.NPCs.SapphireArbiterBoss.DisplayName", () => "The Zero Axiom");

    private StarVesselProfile _vesselProfile = StarVesselProfile.Default;
    private StarBossOrbProfile _orbProfile = StarBossOrbProfile.FromOrbCount(0);
    private AxiomBossPhase _currentPhase = AxiomBossPhase.Phase1;

    private BossState _state = BossState.Intro;
    private int _stateTimer;
    private int _attackIndex;
    private int _parryCount;
    private Vector2 _arenaCenter;
    private bool _initialized;
    private bool _phase2TransitionPlayed;

    private Vector2 _trackedPointWorld;
    private float _recoilFlash;
    private float _castPulse;
    private float _breakOpenBlend;

    // 8 регулярных атак Фазы 1 (алый плазменный арсенал)
    private readonly IAxiomAttack[] _attacks =
    [
        new NeedleStormAttack(),           // 1: Поднимающиеся иглы -> гравитация -> 2x белый центр
        new PlasmaCorridorAttack(),        // 2: Склеенные S + чистый ступенчатый коридор (+10% скорость)
        new BallisticTiltLaserAttack(),    // 3: Баллистический обстрел (минимум в центре, плотно у краёв)
        new AcceleratingNovaAttack(),      // 4: 20% карман, быстрое виляние, только быстрые парируемые иглы внутри
        new FallingWallsAttack(),          // 5: Быстрые падающие горизонтальные стены с малыми золотыми барьерами
        new ClockworkLaserDriftAttack(),   // 6: Эффектные белые лазеры + иглы -10% (1.5x у краёв -> 1.0x к центру)
        new DepthParabolaBarrageAttack(),  // 7: Axiom в середине экрана на глубине Z -> 3D-параболы (+15% игл)
        new LaserChaseBarrageAttack()      // 8: Умеренные иглы + куча быстрых прицельных лазеров
    ];

    // Выделенный 3D Bullet-Hell арсенал Фазы 2 (сапфир + изумруд, игрок — красный!)
    private readonly IAxiomAttack[] _phase2Attacks =
    [
        new Phase2PrismDimensionAttack(),  // P2-1: Быстрая 3D-решётка + баллистика -> 90° стоячий + 3D-параболы -> 16с 3D Z-туннель
        new Phase2DepthLayersAttack(),     // P2-2: Плотные слои хаотичных силуэтов с глубины Z -> разворот в экран -> гравитация
        new Phase2CubeLatticeAttack(),     // P2-3: 3D-параллакс кубы + белые кубы -> втягивание -> ~125 постоянных 3D-лазеров
        new Phase2OrbitalBloomAttack(),    // P2-4: Концентрическое цветение игл + вихри сфер + 3D-зум + спиральный фонтан + двойное кольцо
        new Phase2CrosswaveArchAttack()    // P2-5: Встречные шеврон-волны сфер слева/справа + дождь игл -> купольные дуги и нижний купол!
    ];

    private readonly AxiomInterludeBurst _interludeBurst = new();
    private readonly Phase2TransitionAttack _phase2Transition = new();
    private int _interludeSequence;
    private bool _waveInitialized;

    internal static int PendingDebugAttackIndex = -1;
    internal static int PendingDebugPhase = -1;
    internal static bool PendingDebugStartPhase2Transition = false;

    public int BossNpcIndex => NPC.whoAmI;
    public bool IsEncounterActive => NPC.active && NPC.life > 0;
    public bool IsArenaLocked => _initialized && NPC.active;
    public bool IsStarFormRequested => _state is BossState.AttackWave or BossState.Phase2Transition;
    public bool IsBossVulnerable => _state == BossState.VulnerableBreak;
    public bool IsPhase2ColorSwap => _currentPhase >= AxiomBossPhase.Phase2 && _state != BossState.Phase2Transition;
    public Vector2 ArenaCenterWorld => _arenaCenter;
    public StarVesselProfile Profile => _vesselProfile;
    public int ParryProgress => _parryCount;
    public int ParryTarget => _orbProfile.ParryTargetCount;
    public float VulnerableRemainingRatio => _state == BossState.VulnerableBreak
        ? Math.Clamp(1f - _stateTimer / (float)VulnerableDurationTicks, 0f, 1f)
        : 0f;

    public StarBossOrbProfile OrbProfile => _orbProfile;
    public AxiomBossPhase CurrentPhase => _currentPhase;

    private IAxiomAttack ActiveAttack
    {
        get
        {
            if (_state == BossState.Phase2Transition)
                return _phase2Transition;
            IAxiomAttack[] pool = _currentPhase >= AxiomBossPhase.Phase2 ? _phase2Attacks : _attacks;
            return pool[Math.Abs(_attackIndex) % pool.Length];
        }
    }

    public override void SetDefaults()
    {
        NPC.width = 88;
        NPC.height = 88;
        NPC.damage = 0; // Босс НЕ наносит контактный урон
        NPC.defense = 30;
        NPC.lifeMax = 180000;
        NPC.HitSound = SoundID.NPCHit4;
        NPC.DeathSound = SoundID.NPCDeath14;
        NPC.knockBackResist = 0f;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.boss = true;
        NPC.npcSlots = 15f;
        NPC.aiStyle = -1;
        NPC.netAlways = true;
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot) => false;

    public override void AI()
    {
        if (!_initialized)
            InitializeEncounter();

        StarVesselArenaSystem.RegisterEncounter(this);

        if (!EnsureValidTarget(out Player target))
        {
            CleanupEncounter();
            NPC.active = false;
            return;
        }

        NPC.timeLeft = 60;
        NPC.damage = 0;
        NPC.dontTakeDamage = _state != BossState.VulnerableBreak;

        UpdatePhaseFromHealth();
        UpdateTrackingAndVisuals(target);

        Rectangle arena = _vesselProfile.BuildArenaRect(_arenaCenter);
        if (_state == BossState.AttackWave)
            _interludeBurst.Update(arena, NPC.Center);

        switch (_state)
        {
            case BossState.Intro:
                RunIntroState();
                break;

            case BossState.AttackWave:
                RunAttackWaveState(target);
                break;

            case BossState.Phase2Transition:
                RunPhase2TransitionState(target);
                break;

            case BossState.VulnerableBreak:
                RunVulnerableBreakState();
                break;

            default:
                TransitionTo(BossState.AttackWave);
                break;
        }

        _stateTimer++;
    }

    private void UpdatePhaseFromHealth()
    {
        float hpRatio = NPC.lifeMax > 0 ? NPC.life / (float)NPC.lifeMax : 1f;
        AxiomBossPhase hpPhase = AxiomPhaseTuning.ResolvePhase(hpRatio);

        // Первый вход в <=65% HP автоматически запускает 4-актовую переходную атаку в Фазу 2!
        if (!_phase2TransitionPlayed && hpPhase >= AxiomBossPhase.Phase2 && _state != BossState.Phase2Transition)
        {
            _phase2TransitionPlayed = true;
            ClearActiveAttackHazards();
            TransitionTo(BossState.Phase2Transition);
            PulseCastVisual(1.0f);
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item119 with { Pitch = -0.20f, Volume = 0.90f }, NPC.Center);
            return;
        }

        if (_phase2TransitionPlayed && hpPhase > _currentPhase && _state != BossState.Phase2Transition)
        {
            _currentPhase = hpPhase;
            PulseCastVisual(1.0f);
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item119 with { Pitch = -0.10f, Volume = 0.85f }, NPC.Center);
        }
    }

    private void UpdateTrackingAndVisuals(Player target)
    {
        Vector2 desiredTrack = target.Center;
        if (!Main.dedServ && target.whoAmI == Main.myPlayer && IsStarFormRequested)
            desiredTrack = Vector2.Lerp(target.Center, Main.MouseWorld, 0.35f);

        _trackedPointWorld = _trackedPointWorld == Vector2.Zero
            ? desiredTrack
            : Vector2.Lerp(_trackedPointWorld, desiredTrack, 0.24f);

        if (_recoilFlash > 0f)
            _recoilFlash = Math.Max(0f, _recoilFlash - 0.055f);

        if (_castPulse > 0f)
            _castPulse = Math.Max(0f, _castPulse - 0.075f);

        float targetOpen = _state == BossState.VulnerableBreak ? 1f : 0f;
        _breakOpenBlend = MathHelper.Lerp(_breakOpenBlend, targetOpen, _state == BossState.VulnerableBreak ? 0.14f : 0.10f);
    }

    internal void PulseCastVisual(float strength = 1f)
    {
        _castPulse = Math.Max(_castPulse, Math.Clamp(strength, 0f, 1f));
    }

    private void InitializeEncounter()
    {
        _initialized = true;
        NPC.TargetClosest(faceTarget: false);

        Player anchorPlayer = NPC.HasValidTarget ? Main.player[NPC.target] : Main.LocalPlayer;
        _orbProfile = StarBossOrbProfile.FromPlayer(anchorPlayer);
        _vesselProfile = StarVesselProfile.Default with
        {
            RequiredParriesToBreak = _orbProfile.ParryTargetCount
        };

        _arenaCenter = anchorPlayer.Center;
        _trackedPointWorld = anchorPlayer.Center;
        NPC.Center = _arenaCenter + new Vector2(0f, -240f);

        _currentPhase = PendingDebugPhase is >= 1 and <= 3
            ? (AxiomBossPhase)PendingDebugPhase
            : AxiomBossPhase.Phase1;
        PendingDebugPhase = -1;

        _attackIndex = PendingDebugAttackIndex >= 0 ? PendingDebugAttackIndex : 0;
        PendingDebugAttackIndex = -1;

        _parryCount = 0;
        _waveInitialized = false;
        _interludeSequence = 0;

        if (PendingDebugStartPhase2Transition)
        {
            PendingDebugStartPhase2Transition = false;
            _phase2TransitionPlayed = true;
            _state = BossState.Phase2Transition;
            _stateTimer = 0;
        }
        else
        {
            _phase2TransitionPlayed = _currentPhase >= AxiomBossPhase.Phase2;
            _state = BossState.Intro;
            _stateTimer = 0;
        }

        NPC.netUpdate = true;
    }

    private void RunIntroState()
    {
        HoverNear(_arenaCenter + new Vector2(0f, -240f), 0.14f);

        if (_stateTimer >= IntroDurationTicks)
            TransitionTo(BossState.AttackWave);
    }

    private void RunVulnerableBreakState()
    {
        HoverNear(_arenaCenter + new Vector2(0f, -35f), 0.12f);

        if (_stateTimer >= VulnerableDurationTicks)
        {
            _parryCount = 0;
            _attackIndex++;
            TransitionTo(BossState.AttackWave);
        }
    }

    public void NotifySuccessfulParry(Player player, StarParryResult result)
    {
        if (!NPC.active || _state == BossState.VulnerableBreak)
            return;

        _recoilFlash = 1f;

        // Во время переходной атаки в Фазу 2 парирование копит шкалу, но не прерывает переход досрочно
        if (_state != BossState.Phase2Transition)
        {
            int counterDamage = Math.Max(1, (int)(NPC.lifeMax * _vesselProfile.ParryCounterDamageRatio * result.DamageScale));
            bool wasImmune = NPC.dontTakeDamage;
            NPC.dontTakeDamage = false;
            NPC.SimpleStrikeNPC(counterDamage, hitDirection: 0, crit: false, knockBack: 0f,
                damageType: DamageClass.Default, damageVariation: false, luck: 0f, noPlayerInteraction: false);
            NPC.dontTakeDamage = wasImmune;
        }

        _parryCount = Math.Min(ParryTarget, _parryCount + Math.Max(1, result.GaugeGain));

        if (_state != BossState.Phase2Transition && _parryCount >= ParryTarget && NPC.active && NPC.life > 0)
        {
            ClearActiveAttackHazards();
            TransitionTo(BossState.VulnerableBreak);

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item119 with { Pitch = 0.2f, Volume = 0.9f }, NPC.Center);
        }

        NPC.netUpdate = true;
    }

    private void TransitionTo(BossState next)
    {
        if (next != BossState.AttackWave)
        {
            for (int i = 0; i < _attacks.Length; i++)
                _attacks[i].Clear();
            for (int i = 0; i < _phase2Attacks.Length; i++)
                _phase2Attacks[i].Clear();
            _interludeBurst.Clear();
        }
        if (next != BossState.Phase2Transition)
            _phase2Transition.Clear();

        _state = next;
        _stateTimer = -1;
        _waveInitialized = false;
        NPC.netUpdate = true;
    }

    private void HoverNear(Vector2 targetPos, float lerp)
    {
        Vector2 next = Vector2.Lerp(NPC.Center, targetPos, lerp);
        NPC.velocity = next - NPC.Center;
    }

    private bool EnsureValidTarget(out Player target)
    {
        if (!NPC.HasValidTarget || !Main.player[NPC.target].active || Main.player[NPC.target].dead)
            NPC.TargetClosest(faceTarget: false);

        if (NPC.HasValidTarget)
        {
            target = Main.player[NPC.target];
            if (target.active && !target.dead)
                return true;
        }

        target = Main.LocalPlayer;
        return false;
    }

    private void ClearActiveAttackHazards()
    {
        for (int i = 0; i < _attacks.Length; i++)
            _attacks[i].Clear();
        for (int i = 0; i < _phase2Attacks.Length; i++)
            _phase2Attacks[i].Clear();
        _interludeBurst.Clear();
        _phase2Transition.Clear();

        DepthObstacleSystem.ClearAll();

        int shardType = ModContent.ProjectileType<AxiomShardProjectile>();
        int parryType = ModContent.ProjectileType<AxiomParryOrbProjectile>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && (p.type == shardType || (p.type == parryType && p.hostile)))
                p.Kill();
        }
    }

    public override void OnKill() => CleanupEncounter();

    private void CleanupEncounter()
    {
        ClearActiveAttackHazards();
        StarVesselArenaSystem.UnregisterEncounter(this);
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(_initialized);
        writer.Write((byte)_state);
        writer.Write((byte)_currentPhase);
        writer.Write(_phase2TransitionPlayed);
        writer.Write(_stateTimer);
        writer.Write(_attackIndex);
        writer.Write(_parryCount);
        writer.WriteVector2(_arenaCenter);
        writer.Write((byte)_orbProfile.OrbCount);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        _initialized = reader.ReadBoolean();
        _state = (BossState)reader.ReadByte();
        _currentPhase = (AxiomBossPhase)reader.ReadByte();
        _phase2TransitionPlayed = reader.ReadBoolean();
        _stateTimer = reader.ReadInt32();
        _attackIndex = reader.ReadInt32();
        _parryCount = reader.ReadInt32();
        _arenaCenter = reader.ReadVector2();
        _orbProfile = StarBossOrbProfile.FromOrbCount(reader.ReadByte());
        _vesselProfile = StarVesselProfile.Default with
        {
            RequiredParriesToBreak = _orbProfile.ParryTargetCount
        };
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (StarVesselArenaSystem.IsArenaLocked && ReferenceEquals(StarVesselArenaSystem.ActiveEncounter, this))
            return false;

        DrawBossLayer(spriteBatch);
        return false;
    }

    public void DrawBossLayer(SpriteBatch sb)
    {
        float depthMult = (_state is BossState.AttackWave or BossState.Phase2Transition && _waveInitialized)
            ? ActiveAttack.BossDepthScale
            : 1f;

        var snap = new EffectDrawing.ZeroAxiomRenderSnapshot(
            WorldCenter: NPC.Center,
            TrackedTargetWorld: _trackedPointWorld == Vector2.Zero ? NPC.Center + Vector2.UnitY * 140f : _trackedPointWorld,
            BossState: (byte)_state,
            StateTimeSec: Math.Max(0, _stateTimer) / 60f,
            ParryRatio01: ParryTarget > 0 ? Math.Clamp(_parryCount / (float)ParryTarget, 0f, 1f) : 0f,
            VulnerableRatio01: VulnerableRemainingRatio,
            RecoilFlash01: _recoilFlash,
            CastPulse01: _castPulse,
            BreakOpen01: _breakOpenBlend,
            VisualScale: BossVisualScale * depthMult,
            IsPhase2Palette: IsPhase2ColorSwap
        );

        EffectDrawing.DrawZeroAxiomBoss(sb, in snap);
    }
}
