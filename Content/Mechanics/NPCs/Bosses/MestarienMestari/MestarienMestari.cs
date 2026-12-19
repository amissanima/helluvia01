#nullable enable
using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameContent.Bestiary;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Orbs;
using helluvia01.Content.Particles;
using helluvia01.Content.Graphics;
using static helluvia01.Content.NPCs.Bosses.MestarienMestari.GrandMasterTransientVfx;
using helluvia01.Content.Mechanics.TinkerWands.Systems;
using helluvia01.Content.Mechanics.TinkerWands.Items.Grimoires;
using Terraria.GameContent.ItemDropRules;
using helluvia01.Content.Mechanics.TinkerWands.Items.Wands;

namespace helluvia01.Content.NPCs.Bosses.MestarienMestari;

[AutoloadBossHead]
public sealed partial class MestarienMestari : ModNPC
{

    

    public override string Texture => "helluvia01/Content/Assets/NPCs/Bosses/MestarienMestari";
    public override string BossHeadTexture => "helluvia01/Content/Assets/NPCs/Bosses/MestarienMestari_Head_Boss";
    private int _polymorphCooldown = 1140; // В Фазе 1: первый через 6 сек, затем каждые 25 сек (1500 тиков)
    private int _phase1EyeBeamCooldown = 360; // Новый следящий луч из глаза: первый через 5 сек, затем каждые 11 сек (660 тиков)
    private int _cornerFlameLaserCooldown = 600; // КД 25 сек (1500 тиков); первый раз через 10 сек фазы
    private enum BossTeleportMode : byte
    {
        None = 0,
        Phase2Standard = 1,     // Стандартный телепорт Фазы 2 (+ HexCircle + дуга игл)
        Phase1EdgeLaser = 2,    // Фаза 1: телепорт к левому/правому краю по центру -> босс сам ведёт лазер
        Phase1SanctumNova = 3,  // Фаза 1: круг на игрока -> телепорт со взрывом + 6 лазеров с вращением влево
        Phase1Reposition = 4    // Фаза 1: отскок в другую часть экрана после завершения лазера
    }

    private BossTeleportMode _teleportMode;
    private int _phase1ActionLockTicks;
    private bool _phase1RepositionAfterLock;
    private bool _phase1EdgeSideFlip;
    private int _phase1SanctumNovaCooldown = 180;
    private bool _cornerLaserFlip;
    private float _eyesCorridorCenterX;
    private Vector2 _eyesPivotPos;
    private float _lastLatticeMoveAngle;
    private int _lastCorridorPocketPattern = -1;
    private int _phase2PixelSortTimer = 720;
    public bool IsUltimate2CorridorActive =>
    _state == BossPhaseState.Ultimate2_ThousandEyes && _stateTimer >= 340;
    public bool IsWhiteBackdropActive =>
        IsUltimate2CorridorActive || _state == BossPhaseState.Phase3_SovereignConclave;
    public bool IsPhase3StarCorridorActive =>
        _state == BossPhaseState.Phase3_SovereignConclave && _starStageActive;

    private int _phase3SweepTimer;
    private float _phase3SweepSide = -1f;
    private int _phase3ColossalFireballCooldown = 780; // Первый через ~7 сек, затем каждые ~20 сек (1200 тиков)
    private int _phase3PatternIndex;
    private int _phase3PatternTimer;
    private int _arbiterCirclesRemaining;
    private int _arbiterNextCircleTimer;
    private int _cornerVolleyTimer;
    private Vector2 _lastArbiterCirclePos;
    private int _ultimate2InvertTimer = 125;
    private int _invertBurstTick = -1; // -1 = неактивен; 0..Total = идёт двойной импульс
    

    public const float CorridorVerticalHalfHeight = 340f;
    private float _invertSortAngle;
        
    public enum BossPhaseState : byte
    {
        IntroRitual = 0,
        Phase1_MeasuredConclave = 1,
        Phase2_UnboundWandcraft = 2,
        Phase25_SunkenConclave = 3,      // 6+ Orbs на 35% HP
        Ultimate1_SauvanYdin = 4,
        Ultimate2_ThousandEyes = 5,
        Desperate_AstrolabeCollapse = 6,
        Desperate_SaltApotheosis = 7,    // 11+ Orbs после основной Desperate-фазы
        DeathSupernova = 8,               // 56 тиков финальной детонации перед StrikeInstantKill
        Phase2Transition_AlchemicalRings = 9,
        Phase3_SovereignConclave = 10
        
    }

    private enum AnimationStance : byte
    {
        AncientLevitation = 0, // Кадры 0..3
        RaisedHandCast = 1,    // Кадры 4..7
        HexConclavePose = 2,   // Кадры 8..11
        WardFracture = 3       // Кадры 12..13
    }
    public enum BossAnimState : byte
    {
        Idle,
        HandCast,
        SealChannel,
        OrbBreak
    }

    public readonly record struct BossAnimClip(
        int[] Frames,
        int TicksPerFrame,
        bool Loop = false,
        bool HoldLast = false
    );

    private static readonly BossAnimClip IdleClip        = new([0, 1, 2, 3],      TicksPerFrame: 8, Loop: true);
    private static readonly BossAnimClip HandCastClip    = new([4, 5, 6, 4],      TicksPerFrame: 5);
    private static readonly BossAnimClip SealChannelClip = new([9, 7, 8],         TicksPerFrame: 6, HoldLast: true);
    private static readonly BossAnimClip OrbBreakClip    = new([10, 11, 11, 11],  TicksPerFrame: 7);

    private BossAnimState _animState = BossAnimState.Idle;
    private int _animStep;
    private int _animCounter;

    private static BossAnimClip GetClip(BossAnimState state) => state switch
    {
        BossAnimState.HandCast    => HandCastClip,
        BossAnimState.SealChannel => SealChannelClip,
        BossAnimState.OrbBreak    => OrbBreakClip,
        _                         => IdleClip
    };

    private const int DeathSupernovaDuration = 56;
    public const float OuterTransitionRingRadius = 770f;

    public bool IsCrimsonStarSkyActive =>
    _state is not BossPhaseState.IntroRitual
        and not BossPhaseState.Phase1_MeasuredConclave
        and not BossPhaseState.Phase2Transition_AlchemicalRings;
    
    private bool IsInvulnerablePhase =>
        _state is BossPhaseState.IntroRitual
            or BossPhaseState.Phase2Transition_AlchemicalRings
            or BossPhaseState.Phase25_SunkenConclave
            or BossPhaseState.Ultimate2_ThousandEyes
            or BossPhaseState.Desperate_AstrolabeCollapse
            or BossPhaseState.Desperate_SaltApotheosis
            or BossPhaseState.DeathSupernova;

    private int GetPhase2FloorLife() => Math.Max(2, (int)MathF.Ceiling(NPC.lifeMax * Balance.Phase2HealthRatio));
    private int GetPhase2EndFloorLife() => Math.Max(2, (int)MathF.Ceiling(NPC.lifeMax * Balance.Phase2EndHealthRatio));
    private int GetDesperateFloorLife() => Math.Max(2, (int)MathF.Ceiling(NPC.lifeMax * Balance.DesperateHealthRatio));

    private int GetMinimumAllowedLife()
    {
        if (!_phase2Announced)
            return GetPhase2FloorLife();

        if (!_ultimate2Triggered || _state == BossPhaseState.Ultimate2_ThousandEyes)
            return GetPhase2EndFloorLife();

        if (!_phase3AllAttacksCompleted)
            return GetDesperateFloorLife();

        if (!_readyToDie)
            return 1;

        return 0;
    }

    public bool TryGetPhase3CorridorZoom(out float zoom, out float lerpRate, out bool snap)
    {
        zoom = 1f;
        lerpRate = 0.16f;
        snap = false;

        if (_state != BossPhaseState.Phase3_SovereignConclave || !_starStageActive)
            return false;

        // 1. Вступление: телепорт камеры в упор (150%) на игрока-звезду -> быстрый откат в 100%
        if (_starStageTimer <= ConclaveHorizontalLaserWallProjectile.StarsStartElapsed)
        {
            if (_starStageTimer <= 10)
            {
                zoom = 1.50f;
                snap = _starStageTimer <= 2;
                lerpRate = 0.45f;
                return true;
            }

            zoom = 1.0f;
            lerpRate = 0.26f;
            return true;
        }

        // 2. Финальный Orbiter в центре: зум до 170% -> заметный отлёт на взрыве
        int arbE = _starStageTimer - ConclaveHorizontalLaserWallProjectile.ArbiterStartElapsed;
        if (arbE < 0)
            return false;

        if (arbE < ArbiterSafeZoneCircleProjectile.TelegraphTicks)
        {
            float t = arbE / (float)ArbiterSafeZoneCircleProjectile.TelegraphTicks;
            float smooth = t * t * (3f - 2f * t);
            zoom = MathHelper.Lerp(1.0f, 1.70f, smooth);
            lerpRate = 0.24f;
            return true;
        }

        int post = arbE - ArbiterSafeZoneCircleProjectile.TelegraphTicks;
        if (post < 16)
        {
            zoom = 0.88f;
            lerpRate = 0.30f;
            return true;
        }

        zoom = 1.0f;
        lerpRate = 0.14f;
        return true;
    }

    private static readonly GrandMasterBalanceProfile Balance = GrandMasterBalanceProfile.Default;
    private static readonly GrandMasterVisualProfile Visuals = GrandMasterVisualProfile.Default;

    private readonly EffectDrawing.AfterimageBuffer _afterimages = new(capacity: 8);

    private GrandMasterOrbScaleProfile _orbProfile = GrandMasterOrbScaleProfile.FromOrbCount(0);
    private GrandMasterCovenantState _covenantState = new();

    private BossPhaseState _state = BossPhaseState.IntroRitual;
    private AnimationStance _stance = AnimationStance.AncientLevitation;
    private SpriteEffects CurrentSpriteEffects =>
      NPC.spriteDirection == 1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;


    private int _stateTimer;
    private int _hexTrailCooldown = 420; // Первый прок через 7 сек, затем каждые 10 сек (600 тиков)
    private int _hexTrailRemaining;
    private int _hexTrailTickTimer;
    private bool _fireballCircleUnlocked;
    private int _fireballCircleCooldown;
    private int _orbitBlackHoleCooldown = 360; // КД ~12 сек (720 тиков)
    private int _tentacleArenaCooldown = 1800; // КД 35 сек (2100 тиков); первый раз через 5 сек
    private int _acidCirclesCooldown = 360;    // КД 10 сек (600 тиков); первый раз через 4 сек
    private int _flamePillarsCooldown = 210; // Периодические диагональные столпы пламени во время любых атак (каждые ~6.5 сек)
    private int _tentacleArenaTimer;
    private int _fireballCircleRemaining;
    private int _fireballCircleTickTimer;
    private float _fireballCircleBaseAngle;
    private int FireballCircleCount => 6 + _orbProfile.OrbCount / 3; // 6 -> 10 по Axiom
    private int _attackCycleIndex;
    private int _ultimateCooldown;
    private int _wardRebuildTimer;
    private int _fractureStanceTimer;
    private int _fireballCircleEdgeDepthTimer;
    private bool _starStageActive;
    private int _starStageTimer;
    private Vector2 _starStageCenter;
    private int _sawDropTimer;
    private float _sawDropAnchorX;
    private bool _phase3AllAttacksCompleted;
    private int _phase3FinaleFireballTimer;
    private bool _phase3HpFloorAnnounced;

    private int Phase1HexTrailCount => Math.Clamp(5 + (int)MathF.Round((Math.Min(_orbProfile.OrbCount, 12) / 12f) * 7f), 5, 12);
    private int Phase1HexTrailInterval => Math.Max(6, 10 - _orbProfile.OrbCount / 4);
    private int Phase1BlackHoleCount => _orbProfile.OrbCount >= 9 ? 4 : (_orbProfile.OrbCount >= 4 ? 3 : 2);
    private int Phase1FireballCount => _orbProfile.OrbCount >= 8 ? 3 : 2;
    private float _orbitalAngle;
    private float _orbitalDirection = 1f;
    private float _sanctumRotation;

    private bool _initialized;
    private bool _phase2Announced;
    private bool _phase25Triggered;
    private bool _ultimate2Triggered;
    private bool _desperateTriggered;
    private bool _readyToDie;

    private Asset<Texture2D>? _glowTexture;
    private bool _glowChecked;
    private const int TeleportWindupDuration = 60; // 1 секунда подготовки
    private int _teleportWindupTicks;
    private Vector2 _teleportDestPos;

    public GrandMasterOrbScaleProfile OrbProfile => _orbProfile;
    public GrandMasterCovenantState CovenantState => _covenantState;
    public float OrbitalAngle => _orbitalAngle;

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = Visuals.TotalFrames;
        NPCID.Sets.MustAlwaysDraw[Type] = true;
        NPCID.Sets.MPAllowedEnemies[Type] = true;
        NPCID.Sets.BossBestiaryPriority.Add(Type);

        NPCID.Sets.SpecificDebuffImmunity[Type][BuffID.Confused] = true;
        NPCID.Sets.SpecificDebuffImmunity[Type][BuffID.Poisoned] = true;
        NPCID.Sets.SpecificDebuffImmunity[Type][BuffID.OnFire] = true;
        NPCID.Sets.SpecificDebuffImmunity[Type][BuffID.Frostburn] = true;
    }

    public override void SetDefaults()
    {
        NPC.width = 96;
        NPC.height = 160;
        NPC.damage = Balance.BaseContactDamage;
        NPC.defense = Balance.BaseDefense;
        NPC.lifeMax = Balance.BaseMaxLife;
        NPC.HitSound = SoundID.NPCHit54;
        NPC.DeathSound = SoundID.NPCDeath52;
        NPC.knockBackResist = 0f;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.lavaImmune = true;
        NPC.boss = true;
        NPC.aiStyle = -1;
        NPC.value = Item.buyPrice(gold: 35);
        Music = MusicID.Boss5;
    }

    /// <summary>
/// Запускает разовую анимацию (HandCast или OrbBreak), которая сама вернётся в Idle.
/// </summary>
public void PlayOneShotAnimation(BossAnimState state)
{
    _animState = state;
    _animStep = 0;
    _animCounter = 0;
}

private void StepAnimation(BossAnimState baseState, int frameHeight)
{
    // Даём разовой анимации доиграть до конца, если не началась более важная фаза (например, SealChannel)
    bool keepOneShot = _animState is BossAnimState.HandCast or BossAnimState.OrbBreak
        && baseState == BossAnimState.Idle;

    if (!keepOneShot && _animState != baseState)
    {
        _animState = baseState;
        _animStep = 0;
        _animCounter = 0;
    }

    BossAnimClip clip = GetClip(_animState);
    if (++_animCounter >= clip.TicksPerFrame)
    {
        _animCounter = 0;

        if (_animStep + 1 < clip.Frames.Length)
            _animStep++;
        else if (clip.Loop)
            _animStep = 0;
        else if (!clip.HoldLast)
        {
            _animState = BossAnimState.Idle;
            _animStep = 0;
        }
    }

    int frameIndex = clip.Frames[Math.Clamp(_animStep, 0, clip.Frames.Length - 1)];
    NPC.frame.Y = frameIndex * frameHeight;
}

    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry)
    {
        bestiaryEntry.Info.AddRange(new IBestiaryInfoElement[]
        {
            BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Times.NightTime,
            new FlavorTextBestiaryInfoElement(
                "Ages after those above turned their gaze away and the subterranean sanctums collapsed into salt, he alone kept vigil over the Throne of Ash. What you bind in blood today are merely the feral echoes of an older, colder geometry."
            )
        });
    }

   public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write((byte)_orbProfile.OrbCount);
        writer.Write((byte)_state);
        writer.Write(_stateTimer);
        writer.Write(_attackCycleIndex);
        writer.Write(_orbitalAngle);
        writer.Write(_orbitalDirection);
        writer.Write(_desperateTriggered);
        writer.Write(_readyToDie);

        BitsByte flags = new(
            _covenantState.HasXaephsMirror,
            _covenantState.HasLucifashCarnage,
            _covenantState.HasHereticOrFourfold,
            _covenantState.HasAngelicPerk,
            _covenantState.HasDiabolicalPerk,
            _covenantState.HasGlassCannon,
            _phase3AllAttacksCompleted
        );
        writer.Write(flags);
        writer.Write(_eyesCorridorCenterX);
        writer.WriteVector2(_eyesPivotPos);
        _desperate.Write(writer);
        
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        int orbCount = reader.ReadByte();
        if (_orbProfile.OrbCount != orbCount)
            _orbProfile = GrandMasterOrbScaleProfile.FromOrbCount(orbCount);

        _state = (BossPhaseState)reader.ReadByte();
        _stateTimer = reader.ReadInt32();
        // Encounter initialization resets the local timer, including for late joiners.
        _canHearSyncedIntro = _state == BossPhaseState.IntroRitual && _stateTimer <= 6;
        _attackCycleIndex = reader.ReadInt32();
        _orbitalAngle = reader.ReadSingle();
        _orbitalDirection = reader.ReadSingle();
        _desperateTriggered = reader.ReadBoolean();
        _readyToDie = reader.ReadBoolean();

        BitsByte flags = reader.ReadByte();
        _covenantState = new GrandMasterCovenantState
        {
            HasXaephsMirror = flags[0],
            HasLucifashCarnage = flags[1],
            HasHereticOrFourfold = flags[2],
            HasAngelicPerk = flags[3],
            HasDiabolicalPerk = flags[4],
            HasGlassCannon = flags[5]
        };
        _phase3AllAttacksCompleted = flags[6];
        _eyesCorridorCenterX = reader.ReadSingle();
        _eyesPivotPos = reader.ReadVector2();
        _desperate.Read(reader);
    }

    public override void AI()
    {
        NPC.TargetClosest(faceTarget: false);
        Player target = Main.player[NPC.target];

        if (!_initialized)
        {
            InitializeEncounter(target);
            _initialized = true;
        }

        if (_state != BossPhaseState.DeathSupernova && (!target.active || target.dead))
        {
            NPC.TargetClosest(faceTarget: false);
            target = Main.player[NPC.target];
            if (!target.active || target.dead)
            {
                NPC.velocity.Y -= 0.45f;
                NPC.EncourageDespawn(20);
                return;
            }
        }
        NPC.spriteDirection = target.Center.X >= NPC.Center.X ? 1 : -1;
        _sanctumRotation += 0.014f;

        if (_fractureStanceTimer > 0)
            _fractureStanceTimer--;

        // Запись фантомов во встроенный буфер EffectDrawing.AfterimageBuffer
        if (!Main.dedServ && _state != BossPhaseState.IntroRitual && _state != BossPhaseState.DeathSupernova)
        {
            _afterimages.Record(NPC.Center, NPC.rotation, new Vector2(Visuals.DrawScale), CurrentSpriteEffects, NPC.frame, minIntervalSeconds: 0.045f);
        }

        float orbitalSpeed = 0.026f * _orbProfile.ProjectileSpeedMultiplier * _covenantState.OrbitalSpeedBonus;
        _orbitalAngle += orbitalSpeed * _orbitalDirection;

        bool isStandardCombat = _state is BossPhaseState.Phase1_MeasuredConclave
            or BossPhaseState.Phase2_UnboundWandcraft
            or BossPhaseState.Phase25_SunkenConclave
            or BossPhaseState.Ultimate1_SauvanYdin
            or BossPhaseState.Ultimate2_ThousandEyes
            or BossPhaseState.Phase3_SovereignConclave;
            

        if (isStandardCombat)
        {
            if (CountOwnedProjectiles(ModContent.ProjectileType<GrandMasterDeathOrb>()) == 0)
            {
                if (++_wardRebuildTimer >= _orbProfile.WardRebuildTicks)
                {
                    _wardRebuildTimer = 0;
                    SpawnTwinOrbitals(spawnDeathOnly: true);
                }
            }
            else
            {
                _wardRebuildTimer = 0;
            }

            if (_covenantState.HasAngelicPerk && DidTriggerSavingGrace(target))
                SpawnClosingHexCircle(target.Center);
        }

        if (_covenantState.PlayerMobilityBonus > 0f && target.DistanceSQ(NPC.Center) < 2200f * 2200f)
        {
            target.moveSpeed += _covenantState.PlayerMobilityBonus;
            target.runAcceleration *= 1f + _covenantState.PlayerMobilityBonus;
        }

        if (IsInvulnerablePhase)
            NPC.dontTakeDamage = true;

        int minAllowedLife = GetMinimumAllowedLife();
        if (!_readyToDie && NPC.life < minAllowedLife)
            NPC.life = minAllowedLife;

        EvaluateHealthTransitions(target);

        _stateTimer++;

        switch (_state)
        {
            case BossPhaseState.IntroRitual:
                RunIntroRitual(target);
                break;
            case BossPhaseState.Phase1_MeasuredConclave:
                RunPhase1(target);
                break;
            case BossPhaseState.Phase2_UnboundWandcraft:
                RunPhase2(target);
                break;
            case BossPhaseState.Phase25_SunkenConclave:
                RunPhase25SunkenConclave(target);
                break;
            case BossPhaseState.Ultimate1_SauvanYdin:
                RunUltimate1SauvanYdin(target);
                break;
            case BossPhaseState.Ultimate2_ThousandEyes:
                RunUltimate2ThousandEyes(target);
                break;
            case BossPhaseState.Desperate_AstrolabeCollapse:
                RunDesperateAstrolabe(target);
                break;
            case BossPhaseState.Desperate_SaltApotheosis:
                RunDesperateSaltApotheosis(target);
                break;
            case BossPhaseState.DeathSupernova:
                RunDeathSupernova();
                break;
            case BossPhaseState.Phase2Transition_AlchemicalRings:
                RunPhase2TransitionRings(target);
                break;
            case BossPhaseState.Phase3_SovereignConclave:
                RunPhase3(target);
                break;
        }

        Lighting.AddLight(NPC.Center, new Vector3(0.95f, 0.14f, 0.28f));
    }

    internal static bool TryGetActiveTransitionArena(out Vector2 center, out float outerRadius, out bool armed)
    {
        int bossType = ModContent.NPCType<MestarienMestari>();
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (npc.active && npc.type == bossType && npc.ModNPC is MestarienMestari boss
                && boss._state == BossPhaseState.Phase2Transition_AlchemicalRings)
            {
                center = npc.Center;
                outerRadius = OuterTransitionRingRadius;
                armed = boss._stateTimer >= 60 && boss._stateTimer < 880;
                return true;
            }
        }

        center = Vector2.Zero;
        outerRadius = 0f;
        armed = false;
        return false;
    }

    private void InitializeEncounter(Player target)
    {
        int maxOrbs = 0;
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (p.active && !p.dead)
            {
                int count = p.GetModPlayer<AxiomOrbPlayer>().OrbCount;
                if (count > maxOrbs)
                    maxOrbs = count;
            }
        }

        _orbProfile = GrandMasterOrbScaleProfile.FromOrbCount(maxOrbs);
        _covenantState = EvaluatePlayerCovenants(target);

        NPC.lifeMax = (int)(Balance.BaseMaxLife * _orbProfile.HealthMultiplier);
        NPC.life = NPC.lifeMax;
        NPC.dontTakeDamage = true;

        _afterimages.Clear();
        _state = BossPhaseState.IntroRitual;
        _stateTimer = 0;
        _phase3AllAttacksCompleted = false;
        _phase3FinaleFireballTimer = 0;
        _phase3HpFloorAnnounced = false;
        NPC.netUpdate = true;
    }

    private void EvaluateHealthTransitions(Player target)
    {
        if (_state == BossPhaseState.IntroRitual || _desperateTriggered)
            return;

        // Во время неуязвимых переходных и ультовых сцен переходы по HP заблокированы
        if (_state is BossPhaseState.Phase2Transition_AlchemicalRings
            or BossPhaseState.Ultimate2_ThousandEyes
            or BossPhaseState.DeathSupernova)
            return;

        float hpRatio = (float)NPC.life / NPC.lifeMax;

        if (hpRatio <= 0.80f && !_fireballCircleUnlocked)
        {
            _fireballCircleUnlocked = true;
            StartFireballCircle(target);
        }

        // 1. Вход во 2-ю фазу (70% HP) через переходные кольца
        if (!_phase2Announced && NPC.life <= GetPhase2FloorLife())
        {
            _phase2Announced = true;
            NPC.life = GetPhase2FloorLife();
            TransitionTo(BossPhaseState.Phase2Transition_AlchemicalRings);
            SpawnAlchemicalHazardRings();
            BroadcastLine("The outer lattice bends. Step carefully between the rings of salt.", Visuals.ScarletEmission);
            return;
        }

        // 2. Завершение 2-й фазы (40% HP) -> неуязвимая Ultimate2_ThousandEyes
        if (_phase2Announced && !_ultimate2Triggered && NPC.life <= GetPhase2EndFloorLife())
        {
            _ultimate2Triggered = true;
            _tentacleArenaTimer = 0;
            NPC.life = GetPhase2EndFloorLife();
            TransitionTo(BossPhaseState.Ultimate2_ThousandEyes);
            return;
        }

        // 3. Переход в Desperate ТОЛЬКО после того, как игрок прошёл все атаки Фазы 3
        if (_phase2Announced && _ultimate2Triggered
            && _state == BossPhaseState.Phase3_SovereignConclave
            && NPC.life <= GetDesperateFloorLife())
        {
            if (_phase3AllAttacksCompleted)
            {
                EnterDesperatePhase();
            }
            else
            {
                NPC.life = GetDesperateFloorLife();
                if (!_phase3HpFloorAnnounced)
                {
                    _phase3HpFloorAnnounced = true;
                    BroadcastLine("The Conclave has not finished its decree. Endure the remaining trials.", Visuals.MoltenGold);
                }
            }
        }
    }

    private void EnterDesperatePhase()
    {
        _desperateTriggered = true;
        NPC.life = Math.Max(1, (int)(NPC.lifeMax * Balance.DesperateHealthRatio));
        NPC.dontTakeDamage = true;
        TransitionTo(BossPhaseState.Desperate_AstrolabeCollapse);

        BroadcastLine("Enough. Step into the center of the Astrolabe—let the final equation close.", Visuals.MoltenGold);
        PulseCamera(NPC.Center, Vector2.UnitY, 12f, 10f, 24);
    }

    private void TransitionTo(BossPhaseState nextState)
    {
        bool isPhaseTransition = nextState is BossPhaseState.Phase2Transition_AlchemicalRings
            or BossPhaseState.Phase25_SunkenConclave
            or BossPhaseState.Ultimate2_ThousandEyes
            or BossPhaseState.Phase3_SovereignConclave
            or BossPhaseState.Desperate_AstrolabeCollapse
            or BossPhaseState.Desperate_SaltApotheosis
            or BossPhaseState.DeathSupernova
            || (_state is BossPhaseState.Phase2Transition_AlchemicalRings or BossPhaseState.Phase25_SunkenConclave
                && nextState == BossPhaseState.Phase2_UnboundWandcraft);

        if (isPhaseTransition)
        {
            bool clearOrbitals = nextState is BossPhaseState.Desperate_AstrolabeCollapse
                or BossPhaseState.Desperate_SaltApotheosis
                or BossPhaseState.DeathSupernova;
            ClearBossAttackProjectiles(includeOrbitals: clearOrbitals);
        }

        _state = nextState;
        _stateTimer = 0;
        _attackCycleIndex = 0;
        NPC.dontTakeDamage = IsInvulnerablePhase;
        _phase3FinaleFireballTimer = 0;
        NPC.netUpdate = true;

        _hexTrailRemaining = 0;
        _hexTrailTickTimer = 0;
        _fireballCircleRemaining = 0;
        _fireballCircleTickTimer = 0;
        _teleportWindupTicks = 0;
        _teleportMode = BossTeleportMode.None;
        _phase1ActionLockTicks = 0;
        _phase1RepositionAfterLock = false;
        _tentacleArenaTimer = 0;
        _phase3SweepTimer = 0;
        _phase3PatternTimer = 0;
        _arbiterCirclesRemaining = 0;
        _cornerVolleyTimer = 0;
        _arbiterNextCircleTimer = 0;
        _starStageActive = false;
        _starStageTimer = 0;
        _sawDropTimer = 0;
        _desperate.Reset(preserveArenaCenter: nextState == BossPhaseState.Desperate_SaltApotheosis);
    }

    private void ClearBossAttackProjectiles(bool includeOrbitals)
    {
        string? bossNamespace = typeof(MestarienMestari).Namespace;
        int deathOrbType = ModContent.ProjectileType<GrandMasterDeathOrb>();
        int bloodOrbType = ModContent.ProjectileType<GrandMasterBloodOrb>();

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || p.ModProjectile is null)
                continue;

            if (p.ModProjectile.GetType().Namespace != bossNamespace)
                continue;

            if (!includeOrbitals && (p.type == deathOrbType || p.type == bloodOrbType))
                continue;

            p.Kill();
        }
    }

    #region Фазы и состояния


    private void RunPhase3(Player target)
    {
        if (_starStageActive)
        {
            NPC.Center = Vector2.Lerp(NPC.Center, _starStageCenter + new Vector2(0f, -430f), 0.12f);
            NPC.velocity *= 0.85f;
        }
        else
        {
            HoverAroundTarget(target, horizontalOffset: 430f, verticalOffset: 270f, lerpFactor: 0.10f, maxSpeed: 17f, minDistance: 360f);
        }

        RequestScreenPostProcess(
            focusWorldPos: _starStageActive ? _starStageCenter : target.Center,
            focusWarp: _starStageActive ? 0f : 0.10f,
            fisheye: 0f,
            edgeDepth: 0.42f,
            desaturate: _starStageActive ? 1.0f : 0f,
            volumetricFog: _starStageActive ? 0f : 0.22f,
            blindspot: 0f
        );

        // 1. Боковые вертикальные лазеры: отключаются на Arbiter и пилы, НО остаются работать в звёздном коридоре
        bool stageBusy = _arbiterCirclesRemaining > 0
            || (_starStageActive && _starStageTimer < ConclaveHorizontalLaserWallProjectile.StarsStartElapsed)
            || CountActiveProjectiles(ModContent.ProjectileType<ArbiterSafeZoneCircleProjectile>()) > 0
            || CountActiveProjectiles(ModContent.ProjectileType<ConclaveSawbladeWallProjectile>()) > 0
            || CountActiveProjectiles(ModContent.ProjectileType<ConclaveCenterDropSawProjectile>()) > 0;

        if (!stageBusy && --_phase3SweepTimer <= 0)
        {
            int laserLife = ConclaveSweepingLaserProjectile.ComputeTotalLife(_orbProfile.SweepingLaserSpeedMultiplier);
            _phase3SweepTimer = laserLife + 16;
            SpawnSweepingVerticalLaser(target, _phase3SweepSide);
            _phase3SweepSide *= -1f;
        }

        // 2. Огромный фаербол (пауза во время закрытых сцен)
        if (!stageBusy && !_starStageActive && ++_phase3ColossalFireballCooldown >= 1200)
        {
            _phase3ColossalFireballCooldown = 0;
            FireColossalFireball(target);
        }

        // 3. Цепочка из 5 безопасных кругов Arbiter
        if (_arbiterCirclesRemaining > 0)
        {
            if (--_arbiterNextCircleTimer <= 0)
            {
                int seqIndex = 5 - _arbiterCirclesRemaining;
                _arbiterCirclesRemaining--;
                _arbiterNextCircleTimer = ArbiterSafeZoneCircleProjectile.ChainStepTicks;
                SpawnArbiterSafeCircle(target, seqIndex);
            }
        }

        // 3b. Чередующиеся ограничители для угловых чёрных дыр: горизонтальные -> вертикальные -> горизонтальные
        if (_cornerVolleyTimer > 0)
        {
            _cornerVolleyTimer--;
            int elapsed = PhasingDuplicatingSphere.CornerVolleyTotalLife - _cornerVolleyTimer;
            if (elapsed >= 20 && _cornerVolleyTimer > 30 && (elapsed - 20) % 30 == 0
                && Main.netMode != NetmodeID.MultiplayerClient)
            {
                SpawnCornerVolleyVerticalLimiters(target, (elapsed - 20) / 30);
            }
        }

        // 3c. Финальная центральная пила в конце фазы боковых пил
        if (_sawDropTimer > 0 && --_sawDropTimer == 0)
            SpawnCenterDropSaw(target);

        // 4. Сцена горизонтального звёздного коридора -> 3 Решётки -> Arbiter в центре -> гарантированный ColossalFireball
        if (_starStageActive)
        {
            _starStageTimer++;
            const int latticeStart = ConclaveHorizontalLaserWallProjectile.LatticeStartElapsed;
            const int latticeStep = 56;
            int latLocal = _starStageTimer - latticeStart;

            if (latLocal == 0)
                BroadcastLine("THE LATTICE DESCENDS!", Visuals.ScarletEmission);

            if (latLocal >= 0 && latLocal < 3 * latticeStep && latLocal % latticeStep == 0 && Main.netMode != NetmodeID.MultiplayerClient)
            {
                int beatIdx = latLocal / latticeStep;
                SpawnLatticeVerdictWave(
                    target,
                    beatIdx,
                    clampCenter: _starStageCenter,
                    clampHalfW: 520f,
                    clampHalfH: ConclaveHorizontalLaserWallProjectile.SafeHalfHeight - 95f
                );
            }

            // Сразу после 3-й Решётки — Arbiter-круг строго в центральной пентаграмме
            if (_starStageTimer == ConclaveHorizontalLaserWallProjectile.ArbiterStartElapsed)
            {
                ConclaveSweepingLaserProjectile.DismissAllActive();
                BroadcastLine("RETURN TO THE CENTER SIGIL!", Visuals.MoltenGold);

                if (Main.netMode != NetmodeID.MultiplayerClient)
                {
                    Projectile.NewProjectile(
                        NPC.GetSource_FromAI(),
                        _starStageCenter,
                        Vector2.Zero,
                        ModContent.ProjectileType<ArbiterSafeZoneCircleProjectile>(),
                        GetScaledProjectileDamage(2.25f),
                        0f,
                        Main.myPlayer,
                        ai0: target.whoAmI,
                        ai1: _orbProfile.ArbiterSafeCircleRadius,
                        ai2: 14f // >= 10 включает режим втягивания экрана в пентаграмм
                    );
                }
            }

            // Сразу после взрыва центрального Arbiter — гарантированный ColossalFireball
            if (_starStageTimer >= ConclaveHorizontalLaserWallProjectile.TotalLife)
            {
                _starStageActive = false;
                _phase3ColossalFireballCooldown = 0;
                FireColossalFireball(target);

                if (!_phase3AllAttacksCompleted && _phase3PatternIndex >= 4)
                {
                    _phase3FinaleFireballTimer = 295;
                    if (NPC.life <= GetDesperateFloorLife())
                        _phase3PatternTimer = Math.Max(_phase3PatternTimer, 310);
                }
            }
        }

        // 4b. После детонации финального ColossalFireball снимаем замок на вход в Desperate
        if (_phase3FinaleFireballTimer > 0 && --_phase3FinaleFireballTimer == 0)
        {
            _phase3AllAttacksCompleted = true;
            NPC.netUpdate = true;
        }

        // 5. Ротация 4 крупных паттернов Фазы 3
        if (_phase3PatternTimer == 0)
        {
            switch (_phase3PatternIndex % 4)
            {
                case 0:
                    SpawnCornerVolleyBlackHoles(target);
                    _phase3PatternTimer = PhasingDuplicatingSphere.CornerVolleyTotalLife + 85;
                    break;
                case 1:
                    ConclaveSweepingLaserProjectile.DismissAllActive();
                    _phase3SweepTimer = 28;
                    _arbiterCirclesRemaining = 5;
                    _arbiterNextCircleTimer = 1;
                    _lastArbiterCirclePos = target.Center;
                    BroadcastLine("Stand inside the sigil—or burn with the firmament.", Visuals.MoltenGold);
                    _phase3PatternTimer = 5 * ArbiterSafeZoneCircleProjectile.ChainStepTicks + 95;
                    break;
                case 2:
                    ConclaveSweepingLaserProjectile.DismissAllActive();
                    _phase3SweepTimer = 28;
                    SpawnBottomBallisticPortalsAndSaws(target);
                    BroadcastLine("Let the heavens fall back as needles.", Visuals.ScarletEmission);
                    // Сразу после исчезновения центральной падающей пилы без паузы стартует case 3 (звёздный коридор)
                    _phase3PatternTimer = ConclaveSawbladeWallProjectile.TotalLife + ConclaveCenterDropSawProjectile.PostTelegraphTicks + 4;
                    break;
                case 3:
                    // Боковые лазеры НЕ выключаются — продолжают гонять игрока влево/вправо
                    StartStarCorridorStage(target);
                    _phase3PatternTimer = ConclaveHorizontalLaserWallProjectile.TotalLife + 75;
                    break;
            }
            _phase3PatternIndex++;
        }
        else
        {
            _phase3PatternTimer--;
        }
    }

    private void SpawnCornerVolleyBlackHoles(Player target)
    {
        _cornerVolleyTimer = PhasingDuplicatingSphere.CornerVolleyTotalLife;
        PlayOneShotAnimation(BossAnimState.HandCast);
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        int damage = GetScaledProjectileDamage(1.02f);
        for (int corner = 0; corner < 4; corner++)
        {
            Vector2 pos = target.Center + PhasingDuplicatingSphere.GetCornerOffset(corner);
            GrandMasterTransientVfx.SpawnBlackHoleSpawn(NPC.GetSource_FromAI(), pos, scale: 0.95f);
            PhasingDuplicatingSphere.SpawnCornerVolley(NPC.GetSource_FromAI(), pos, target.whoAmI, corner, _orbProfile.OrbCount, damage);
        }
    }

    private static int CountActiveProjectiles(int projType)
    {
        int count = 0;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            if (Main.projectile[i].active && Main.projectile[i].type == projType)
                count++;
        }
        return count;
    }

    private void SpawnBottomBallisticPortalsAndSaws(Player target)
    {
        PlayOneShotAnimation(BossAnimState.HandCast);
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        int needleDamage = GetScaledProjectileDamage(1.02f);
        int sawDamage = GetScaledProjectileDamage(1.40f);
        int portalType = ModContent.ProjectileType<AlchemicalBallisticPortalProjectile>();
        int sawType = ModContent.ProjectileType<ConclaveSawbladeWallProjectile>();

        // 3 нижних алхимических портала, стреляющих баллистическими иглами вверх
        for (int slot = 0; slot < 3; slot++)
        {
            Vector2 pos = target.Center + AlchemicalBallisticPortalProjectile.GetTopOffset(slot);
            GrandMasterTransientVfx.SpawnRunicCastHalo(NPC.GetSource_FromAI(), pos, GrandMasterCastWord.Pierce, radiusPx: 115f);
            Projectile.NewProjectile(
                NPC.GetSource_FromAI(),
                pos,
                Vector2.Zero,
                portalType,
                needleDamage,
                0f,
                Main.myPlayer,
                ai0: target.whoAmI,
                ai1: slot,
                ai2: _orbProfile.OrbCount
            );
        }

        // Боковые стены из циркулярных пил Noita слева и справа от игрока
        float anchorX = target.Center.X;
        _sawDropAnchorX = anchorX;
        _sawDropTimer = ConclaveSawbladeWallProjectile.TotalLife - ConclaveCenterDropSawProjectile.TelegraphTicks;
        for (int side = -1; side <= 1; side += 2)
        {
            Projectile.NewProjectile(
                NPC.GetSource_FromAI(),
                new Vector2(anchorX + side * ConclaveSawbladeWallProjectile.OffscreenOffsetX, target.Center.Y),
                new Vector2(_orbProfile.OrbCount, 0f),
                sawType,
                sawDamage,
                0f,
                Main.myPlayer,
                ai0: target.whoAmI,
                ai1: side,
                ai2: anchorX
            );
        }
    }
    private void SpawnCenterDropSaw(Player target)
    {
        PlayOneShotAnimation(BossAnimState.HandCast);
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        Vector2 portalPos = new(_sawDropAnchorX, target.Center.Y - 430f);
        GrandMasterTransientVfx.SpawnRunicCastHalo(NPC.GetSource_FromAI(), portalPos, GrandMasterCastWord.Cleave, radiusPx: 195f);

        Projectile.NewProjectile(
            NPC.GetSource_FromAI(),
            portalPos,
            Vector2.Zero,
            ModContent.ProjectileType<ConclaveCenterDropSawProjectile>(),
            GetScaledProjectileDamage(1.85f),
            0f,
            Main.myPlayer,
            ai0: target.whoAmI,
            ai1: _sawDropAnchorX,
            ai2: _orbProfile.OrbCount
        );
    }

    private void SpawnSweepingVerticalLaser(Player target, float side)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        float anchorX = _starStageActive ? _starStageCenter.X : target.Center.X;
        Vector2 spawnPos = new(anchorX + side * ConclaveSweepingLaserProjectile.OffscreenOffsetX, target.Center.Y);
        Projectile.NewProjectile(
            NPC.GetSource_FromAI(),
            spawnPos,
            new Vector2(_orbProfile.SweepingLaserSpeedMultiplier, 0f),
            ModContent.ProjectileType<ConclaveSweepingLaserProjectile>(),
            GetScaledProjectileDamage(1.45f),
            0f,
            Main.myPlayer,
            ai0: target.whoAmI,
            ai1: side,
            ai2: anchorX
        );
    }

    private void FireColossalFireball(Player target)
    {
        PlayOneShotAnimation(BossAnimState.HandCast);
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        Vector2 dir = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitY);
        GrandMasterTransientVfx.SpawnRunicCastHalo(NPC.GetSource_FromAI(), NPC.Center, GrandMasterCastWord.Corona, radiusPx: 230f, rotation: dir.ToRotation());

        Projectile.NewProjectile(
            NPC.GetSource_FromAI(),
            NPC.Center + dir * 48f,
            dir * 7.2f,
            ModContent.ProjectileType<GrandMasterAlchemicalFireball>(),
            GetScaledProjectileDamage(1.90f),
            0f,
            Main.myPlayer,
            ai0: target.whoAmI,
            ai1: 295f,                         // Долгий полёт + длинный телеграф под огромный взрыв
            ai2: _orbProfile.OrbCount + 100f   // +100 включает Colossal-режим
        );

        if (!Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item73 with { Pitch = -0.45f, Volume = 1.15f }, NPC.Center);
    }

    private void SpawnArbiterSafeCircle(Player target, int sequenceIndex)
    {
        PlayOneShotAnimation(BossAnimState.HandCast);
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        float? activeLaserX = null;
        int sweepType = ModContent.ProjectileType<ConclaveSweepingLaserProjectile>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.type == sweepType)
            {
                activeLaserX = p.Center.X;
                break;
            }
        }

        Vector2 anchor = sequenceIndex == 0 ? target.Center : _lastArbiterCirclePos;
        const float minAnchorDist = 550f;
        const float maxAnchorDist = 710f;
        const float minPlayerDist = 490f;

        Vector2 chosen = anchor + new Vector2(sequenceIndex % 2 == 0 ? 610f : -610f, 0f);
        float bestScore = float.NegativeInfinity;

        for (int attempt = 0; attempt < 32; attempt++)
        {
            // Предпочитаем чередовать полусферы, чтобы перелёты были длинными и на волосок
            float baseSide = (sequenceIndex % 2 == 0) ? 0f : MathHelper.Pi;
            float ang = attempt < 20
                ? baseSide + Main.rand.NextFloat(-0.95f, 0.95f)
                : Main.rand.NextFloat(MathHelper.TwoPi);
            float dist = Main.rand.NextFloat(minAnchorDist, maxAnchorDist);

            Vector2 candidate = anchor + ang.ToRotationVector2() * dist;
            candidate.Y = Math.Clamp(candidate.Y, target.Center.Y - 330f, target.Center.Y + 330f);

            float dAnchor = Vector2.Distance(candidate, anchor);
            float dPlayer = Vector2.Distance(candidate, target.Center);
            bool clearOfLaser = activeLaserX is null || MathF.Abs(candidate.X - activeLaserX.Value) > 235f;

            if (dAnchor >= minAnchorDist && dPlayer >= minPlayerDist && dPlayer <= 740f && clearOfLaser)
            {
                chosen = candidate;
                break;
            }

            float score = Math.Min(dAnchor, dPlayer) - (clearOfLaser ? 0f : 400f) - Math.Max(0f, dPlayer - 740f) * 2f;
            if (score > bestScore)
            {
                bestScore = score;
                chosen = candidate;
            }
        }

        _lastArbiterCirclePos = chosen;

        Projectile.NewProjectile(
            NPC.GetSource_FromAI(),
            chosen,
            Vector2.Zero,
            ModContent.ProjectileType<ArbiterSafeZoneCircleProjectile>(),
            GetScaledProjectileDamage(2.20f),
            0f,
            Main.myPlayer,
            ai0: target.whoAmI,
            ai1: _orbProfile.ArbiterSafeCircleRadius,
            ai2: sequenceIndex
        );
    }

    private void RunPhase2TransitionRings(Player target)
    {
        MestariAudio.Play(ref _cinematicAudio, MestariCue.Rings, _stateTimer, 1, NPC.Center);
        EnforceOuterTransitionBoundary();
        _stance = AnimationStance.HexConclavePose;
        NPC.dontTakeDamage = true;
        NPC.velocity *= 0.85f;
        if (NPC.velocity.LengthSquared() < 0.04f)
            NPC.velocity = Vector2.Zero;

        RequestScreenPostProcess(
            focusWorldPos: NPC.Center,
            focusWarp: 0.30f,
            fisheye: 0f,
            edgeDepth: 0.55f,
            desaturate: 1.0f,
            volumetricFog: 0.38f,
            blindspot: 0f
        );

        if (!Main.dedServ)
        {
            if (!Main.dedServ && _stateTimer == 1)
            {
                ScreenPostProcessSystem.TriggerNuclearBw(
                    worldCenter: NPC.Center,
                    strength: 1.0f,
                    contrast: 3.8f,
                    flashBoost: 0.35f,
                    decay: 0.18f
                );
            }
        }

        // Первые 60 тиков — телеграф появления 4 колец, затем спираль из ArcaneNeedle
        int spiralInterval = Math.Max(9, 14 - _orbProfile.OrbCount / 4);
        if (_stateTimer >= 60 && _stateTimer < 860 && _stateTimer % spiralInterval == 0 && Main.netMode != NetmodeID.MultiplayerClient)
        {
            int arms = _orbProfile.OrbCount >= 6 ? 4 : 3;
            float baseAngle = (_stateTimer - 60) * 0.048f;
            float speed = 9.2f * _orbProfile.ProjectileSpeedMultiplier;

            for (int i = 0; i < arms; i++)
            {
                float angle = baseAngle + i * (MathHelper.TwoPi / arms);
                Vector2 dir = angle.ToRotationVector2();
                GrandMasterTransientVfx.SpawnArcaneCastBurst(NPC.GetSource_FromAI(), NPC.Center + dir * 42f, angle, scale: 0.52f);  
                Projectile.NewProjectile(
                    NPC.GetSource_FromAI(),
                    NPC.Center + dir * 42f,
                    dir * speed,
                    ModContent.ProjectileType<GrandMasterArcaneNeedle>(),
                    GetScaledProjectileDamage(0.92f),
                    0f,
                    Main.myPlayer
                );
            }
        }

        // По 2 AlchemicalFireball в игрока каждые 5 секунд (300 тиков) из сфер
        if (_stateTimer == 90 || _stateTimer == 390 || _stateTimer == 690)
            FireAlchemicalFireballs(target, forcedCount: 2);

        if (_stateTimer >= 900)
        {
            NPC.dontTakeDamage = false;
            BroadcastLine("The rings shatter. Witness the unbound geometry beneath the salt.", Visuals.MoltenGold);
            TransitionTo(BossPhaseState.Phase2_UnboundWandcraft);
        }
    }


    private void EnforceOuterTransitionBoundary()
    {
        float safeLimit = OuterTransitionRingRadius - 29f; // 15 px обод + ~14 px радиус игрока
        bool armed = _stateTimer >= 60 && _stateTimer < 880;

        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (!p.active || p.dead)
                continue;

            Vector2 toPlayer = p.Center - NPC.Center;
            float dist = toPlayer.Length();
            if (dist > 3400f)
                continue;

            Vector2 dir = dist > 1f ? toPlayer / dist : Vector2.UnitY;

            // Во время телеграфа (первые 60 тиков) мягко затягиваем внутрь, чтобы не наказать за дальнюю позицию
            if (_stateTimer < 60)
            {
                if (dist > safeLimit - 45f)
                {
                    Vector2 targetPos = NPC.Center + dir * (safeLimit - 55f);
                    p.Center = Vector2.Lerp(p.Center, targetPos, 0.18f);
                    p.velocity *= 0.88f;
                }
                continue;
            }

            if (!armed)
                continue;

            // Обход стены телепортом / Rod of Discord — мгновенная казнь
            if (dist > OuterTransitionRingRadius + 48f)
            {
                if (p.whoAmI == Main.myPlayer)
                {
                    ScreenPostProcessSystem.TriggerPureInvert(15);
                    p.KillMe(
                        Terraria.DataStructures.PlayerDeathReason.ByCustomReason(
                            Terraria.Localization.NetworkText.FromLiteral($"{p.name} stepped beyond the Sunken Astrolabe.")
                        ),
                        9999.0,
                        0
                    );
                }
                continue;
            }

            // Попытка пройти или продэшить на i-frames — жёсткий отбой внутрь и срыв крюка
            if (dist > safeLimit)
            {
                p.Center = NPC.Center + dir * safeLimit;
                p.RemoveAllGrapplingHooks();

                float outwardSpeed = Vector2.Dot(p.velocity, dir);
                if (outwardSpeed > 0f)
                    p.velocity -= dir * outwardSpeed;
                p.velocity -= dir * 9f;

                if (p.whoAmI == Main.myPlayer)
                {
                    p.Hurt(
                        Terraria.DataStructures.PlayerDeathReason.ByCustomReason(
                            Terraria.Localization.NetworkText.FromLiteral($"{p.name} was crushed by the outer seal.")
                        ),
                        GetScaledProjectileDamage(1.35f) * 2,
                        -Math.Sign(dir.X)
                    );
                }
            }
        }
    }

    private void RunIntroRitual(Player target)
    {
        _stance = AnimationStance.HexConclavePose;
        NPC.Center = Vector2.Lerp(NPC.Center, target.Center + new Vector2(0f, -310f), 0.12f);
        NPC.velocity = Vector2.Zero;

        if (Main.netMode != NetmodeID.MultiplayerClient || _canHearSyncedIntro)
            MestariAudio.Play(ref _cinematicAudio, MestariCue.Intro, _stateTimer, 1, NPC.Center);

        float progress = _stateTimer / (float)Balance.IntroDurationTicks;

        RequestScreenPostProcess(
            focusWorldPos: NPC.Center,
            focusWarp: MathF.Sin(progress * MathF.PI) * 0.65f,
            fisheye: progress * 0.25f,
            edgeDepth: 0.45f,
            desaturate: 0.30f,
            volumetricFog: 0.55f,
            blindspot: 0f,
            nuclearBwTicks: _stateTimer == 150 ? 6 : 0,
            pixelSortTicks: _stateTimer == 70 ? 8 : 0
        );

        if (_stateTimer == 75 && _orbProfile.OrbCount > 0 && !Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item119, NPC.Center);

        if (_stateTimer == 145)
        {
            SpawnTwinOrbitals(spawnDeathOnly: false);
            PulseCamera(NPC.Center, Vector2.UnitY, 14f, 12f, 22);
            EffectDrawing.SpawnParallaxNeedleWave(NPC.Center, 24, 9f, 18f, Visuals.ScarletEmission, Visuals.BlindingCore);
        }

        if (_stateTimer >= Balance.IntroDurationTicks)
        {
            NPC.dontTakeDamage = false;
            BroadcastLine(GetMysteriousSpawnLine(_covenantState, _orbProfile.OrbCount), Visuals.MoltenGold);
            TransitionTo(BossPhaseState.Phase1_MeasuredConclave);
        }
    }

    private void RunPhase1(Player target)
    {
        // 1. Активный телепорт (к краю под луч или в алхимический круг на игроке)
        if (_teleportWindupTicks > 0)
        {
            UpdateCinematicTeleport(target);
            return;
        }

        // 2. Удержание позиции, пока босс сам ведёт луч или крутит лазеры Sanctum Nova
        if (_phase1ActionLockTicks > 0)
        {
            _phase1ActionLockTicks--;
            NPC.velocity *= 0.82f;
            if (NPC.velocity.LengthSquared() < 0.04f)
                NPC.velocity = Vector2.Zero;

            if (_phase1ActionLockTicks == 0 && _phase1RepositionAfterLock)
            {
                _phase1RepositionAfterLock = false;
                StartCinematicTeleport(target, BossTeleportMode.Phase1Reposition);
            }
            return;
        }

        HoverAroundTarget(target, horizontalOffset: 490f, verticalOffset: 310f, lerpFactor: 0.09f, maxSpeed: 16f, minDistance: 420f);

        // FireballCircle: после 80% HP повторяется каждые 12 секунд (720 тиков)
        if (_fireballCircleUnlocked)
            UpdateFireballCircle(target);

        // Полиморф (щадящий снаряд)
        if (++_polymorphCooldown >= 1500)
        {
            _polymorphCooldown = 0;
            FirePolymorphOrb(target);
        }

        // Атака 1 (реворк): телепорт к левому/правому краю по центру -> босс сам ведёт лазер
        if (++_phase1EyeBeamCooldown >= 660)
        {
            _phase1EyeBeamCooldown = 0;
            _phase1SanctumNovaCooldown = Math.Min(_phase1SanctumNovaCooldown, 660); // Не накладываем сразу вторую телепорт-атаку
            StartCinematicTeleport(target, BossTeleportMode.Phase1EdgeLaser);
            return;
        }

        // Атака 2 (новая): ставит свой алхимический круг на игрока -> телепорт туда со взрывом + 6 вращающихся влево лазеров
        if (++_phase1SanctumNovaCooldown >= 840)
        {
            _phase1SanctumNovaCooldown = 0;
            _phase1EyeBeamCooldown = Math.Min(_phase1EyeBeamCooldown, 480);
            StartCinematicTeleport(target, BossTeleportMode.Phase1SanctumNova);
            return;
        }

        // Серия быстрых кругов под игроком раз в 10 секунд (5 -> 12 по Axiom)
        if (_hexTrailRemaining > 0)
        {
            if (++_hexTrailTickTimer >= Phase1HexTrailInterval)
            {
                _hexTrailTickTimer = 0;
                _hexTrailRemaining--;
                SpawnClosingHexCircle(target.Center, isTrail: true);
            }
        }
        else if (++_hexTrailCooldown >= 600)
        {
            _hexTrailCooldown = 0;
            _hexTrailRemaining = Phase1HexTrailCount;
            _hexTrailTickTimer = Phase1HexTrailInterval - 1;
        }

        int cycleDuration = ScaledTicks(240);
        int localTick = _stateTimer % cycleDuration;
        _stance = localTick < 45 ? AnimationStance.RaisedHandCast : AnimationStance.AncientLevitation;

        if (localTick == 15)
        {
            if (_orbProfile.ReversesOrbDirection && _attackCycleIndex % 2 == 1)
                _orbitalDirection *= -1f;

            if (_orbProfile.UnlocksPrismNodes && _attackCycleIndex % 2 == 0)
                SpawnRefractedPrismNodes(target);
        }

        if (localTick == 35)
            FirePhasingDuplicatingVolley(target, count: Phase1BlackHoleCount);

        // Плотность уменьшена на 1 (5 и 6 базово, +1 за каждые 6 Axiom)
        int bonusNeedles = _orbProfile.OrbCount / 6;
        if (localTick == 95)
            FireArcaneNeedleFan(target, count: 5 + bonusNeedles, spreadRadians: 0.96f);

        if (localTick == 130)
            FireScissorNeedleFan(target, countPerOrb: 3 + bonusNeedles, spreadRadians: 0.78f);

        if (localTick == 155)
            FireAlchemicalFireballs(target);

        if (localTick == 175 && _attackCycleIndex % 2 == 1)
            FireBlindingOrb(target);

        if (localTick == 195)
        {
            _stance = AnimationStance.HexConclavePose;
            SpawnClosingHexCircle(target.Center, isTrail: false);
        }

        if (localTick == cycleDuration - 1)
            _attackCycleIndex++;
    }

    private void RunPhase2(Player target)
    {

    if (--_phase2PixelSortTimer <= 0)
    {
        _phase2PixelSortTimer = Main.rand.Next(600, 1201); // 10..20 секунд
        RequestScreenPostProcess(
            focusWorldPos: target.Center,
            focusWarp: 0.25f,
            fisheye: 0f,
            edgeDepth: 0.42f,
            desaturate: 0f,
            volumetricFog: 0f,
            blindspot: 0f,
            pixelSortTicks: 7
        );
    }
    // Диагональные столпы алхимического пламени — работают поверх всех атак фазы
    if (++_flamePillarsCooldown >= ScaledTicks(390))
    {
        _flamePillarsCooldown = 0;
        SpawnAlchemicalFlamePillars(target);
    }
        
    // Пока идёт атака «щупальца вытягивают и крутят HazardCircle» — босс стоит на месте
    if (_tentacleArenaTimer > 0)
    {
        _tentacleArenaTimer--;
        NPC.velocity *= 0.82f;
        if (NPC.velocity.LengthSquared() < 0.04f)
            NPC.velocity = Vector2.Zero;
        return;
    }
    UpdateCinematicTeleport(target);
    // Разброс AlchemicalFireball по дальним краям экрана (как в Фазе 1, но шире на ~48%)
    UpdateFireballCircle(target, radiusScale: 1.68f);
    // Массивные огненные 2.5D-лазеры по углам экрана: КД 25 секунд (1500 тиков)
    if (++_cornerFlameLaserCooldown >= 1500)
    {
        _cornerFlameLaserCooldown = 0;
        SpawnCornerFlameLasers(target);
    }

    HoverAroundTarget(target, 390f, 240f, 0.11f, 18f, minDistance: 340f);

    if (++_ultimateCooldown >= ScaledTicks(900))
    {
        _ultimateCooldown = 0;
        TransitionTo(BossPhaseState.Ultimate1_SauvanYdin);
        return;
    }

    // Переработанная атака localTick == 95: 5 кружащих вокруг игрока чёрных дыр (6 сек, КД 12 сек)
    if (++_orbitBlackHoleCooldown >= 720)
        ForceTriggerOrbitingBlackHoles(target);

    int cycleDuration = ScaledTicks(220);
    int localTick = _stateTimer % cycleDuration;

    if (localTick == 10 && (_orbProfile.UnlocksCrimsonDeluge || _covenantState.HasLucifashCarnage))
        SpawnCrimsonDelugePillars(target);

    // Переработанная атака localTick == 30: раз в 2 цикла вытягивание HazardCircle щупальцами,
    // в остальные циклы — кинематографичный разлом со щупальцами рядом с игроком
    if (localTick == 30)
    {
        SpawnDimensionalRiftTentacles(target);
    }
    // Щупальца + HazardCircle с BlackFog: КД 35 секунд (2100 тиков)
    if (++_tentacleArenaCooldown >= 2100)
    {
        _tentacleArenaCooldown = 0;
        StartTentacleDragArena();
        return;
    }

    // Алхимическая кислота снизу экрана: КД 10 секунд (600 тиков)
    if (++_acidCirclesCooldown >= 600)
    {
        _acidCirclesCooldown = 0;
        SpawnAlchemicalAcidCircles(target);
    }

    // За 60 тиков (1 сек) до рывка запускаем всасывание и телеграф точки появления
    if (localTick == 105 && _teleportWindupTicks == 0)
        StartCinematicTeleport(target);

    if (localTick == cycleDuration - 1)
        _attackCycleIndex++;
}

public void ForceTriggerOrbitingBlackHoles(Player target)
{
    _orbitBlackHoleCooldown = 0; // Сбрасываем КД, чтобы не наслоились две серии
    PlayOneShotAnimation(BossAnimState.HandCast);
    if (Main.netMode == NetmodeID.MultiplayerClient)
        return;

    int type = ModContent.ProjectileType<PhasingDuplicatingSphere>();
    int damage = GetScaledProjectileDamage(1.0f);

    for (int i = 0; i < 5; i++)
    {
        float ang = i * (MathHelper.TwoPi / 5f);
        Vector2 spawnPos = target.Center + ang.ToRotationVector2() * 540f;
        GrandMasterTransientVfx.SpawnBlackHoleSpawn(NPC.GetSource_FromAI(), spawnPos, scale: 0.85f);
        Projectile.NewProjectile(
            NPC.GetSource_FromAI(),
            spawnPos,
            Vector2.Zero,
            type,
            damage,
            0f,
            Main.myPlayer,
            ai0: _orbProfile.OrbCount,
            ai1: target.whoAmI + 1, // > 0 включает режим орбиты вокруг игрока
            ai2: i
        );
    }
}

private void StartTentacleDragArena()
{
    _tentacleArenaTimer = GrandMasterTentacleRingProjectile.TotalDuration;
    if (Main.netMode == NetmodeID.MultiplayerClient)
        return;

    GrandMasterTransientVfx.SpawnRunicCastHalo(NPC.GetSource_FromAI(), NPC.Center, GrandMasterCastWord.Seal, radiusPx: 185f);
    Projectile.NewProjectile(
        NPC.GetSource_FromAI(),
        NPC.Center,
        Vector2.Zero,
        ModContent.ProjectileType<GrandMasterTentacleRingProjectile>(),
        GetScaledProjectileDamage(1.25f),
        0f,
        Main.myPlayer,
        ai0: NPC.whoAmI,
        ai1: _orbProfile.OrbCount,
        ai2: Main.rand.NextBool() ? 1f : -1f
    );
}

public void FireChaoticArenaFireballs(Player target)
{
    if (Main.netMode == NetmodeID.MultiplayerClient)
        return;

    int count = 1 + Math.Clamp(_orbProfile.OrbCount, 0, 12) / 4;
    int damage = GetScaledProjectileDamage(1.15f);
    int type = ModContent.ProjectileType<GrandMasterAlchemicalFireball>();

    for (int i = 0; i < count; i++)
    {
        float randAngle = Main.rand.NextFloat(MathHelper.TwoPi);
        Vector2 vel = randAngle.ToRotationVector2() * Main.rand.NextFloat(7.5f, 11.5f);
        Projectile.NewProjectile(
            NPC.GetSource_FromAI(),
            NPC.Center + randAngle.ToRotationVector2() * 48f,
            vel,
            type,
            damage,
            0f,
            Main.myPlayer,
            ai0: target.whoAmI,
            ai1: Main.rand.Next(130, 175),
            ai2: _orbProfile.OrbCount
        );
    }

    if (!Main.dedServ)
        SoundEngine.PlaySound(SoundID.Item73 with { Pitch = 0.1f, Volume = 0.75f }, NPC.Center);
}

private void SpawnDimensionalRiftTentacles(Player target)
{
    PlayOneShotAnimation(BossAnimState.HandCast);
    if (Main.netMode == NetmodeID.MultiplayerClient)
        return;

    int type = ModContent.ProjectileType<GrandMasterRiftTentacleAttack>();
    int damage = GetScaledProjectileDamage(1.20f);
    float baseAngle = Main.rand.NextFloat(MathHelper.TwoPi);

    // 0 = близко (320px — широкий безопасный карман), 1 и 2 = далеко (640px) с задержкой
    ReadOnlySpan<(float angleOff, float dist, float delay)> placements =
    [
        (0f, 320f, 0f),
        (2.15f, 640f, 14f),
        (-2.15f, 640f, 28f)
    ];

    for (int i = 0; i < placements.Length; i++)
    {
        float ang = baseAngle + placements[i].angleOff;
        Vector2 riftPos = target.Center + ang.ToRotationVector2() * placements[i].dist;
        int idx = Projectile.NewProjectile(
            NPC.GetSource_FromAI(),
            riftPos,
            Vector2.Zero,
            type,
            damage,
            0f,
            Main.myPlayer,
            ai0: target.whoAmI,
            ai1: placements[i].delay
        );
        if (idx >= 0 && idx < Main.maxProjectiles)
            Main.projectile[idx].rotation = (target.Center - riftPos).ToRotation();
    }
}

private void FireLevitatingNeedleArc(Player target, int count = 8)
{
    PlayOneShotAnimation(BossAnimState.HandCast);
    if (Main.netMode == NetmodeID.MultiplayerClient)
        return;

    Vector2 toTarget = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitY);
    float behindBase = toTarget.ToRotation() + MathHelper.Pi;
    float speed = 11.4f * _orbProfile.ProjectileSpeedMultiplier;
    int damage = GetScaledProjectileDamage(0.95f);
    int needleType = ModContent.ProjectileType<GrandMasterArcaneNeedle>();

    GrandMasterTransientVfx.SpawnRunicCastHalo(NPC.GetSource_FromAI(), NPC.Center, GrandMasterCastWord.Pierce, radiusPx: 145f, rotation: toTarget.ToRotation());

    for (int i = 0; i < count; i++)
    {
        float normSlot = count == 1 ? 0f : MathHelper.Lerp(-1f, 1f, i / (float)(count - 1));
        float spawnAngle = behindBase + normSlot * 1.15f;
        Vector2 spawnPos = NPC.Center + spawnAngle.ToRotationVector2() * 155f;

        Projectile.NewProjectile(
            NPC.GetSource_FromAI(),
            spawnPos,
            toTarget * speed,
            needleType,
            damage,
            0f,
            Main.myPlayer,
            ai0: 0f,
            ai1: NPC.whoAmI + 1, // > 0 включает режим левитации дугой позади босса
            ai2: normSlot
        );
    }
}

private void SpawnAlchemicalFlamePillars(Player target)
{
    if (Main.netMode == NetmodeID.MultiplayerClient)
        return;

    // Диагональный угол (снизу-слева вверх-вправо или зеркально)
    float diagAngle = Main.rand.NextBool() ? -0.68f : (-MathHelper.Pi + 0.68f);
    Vector2 dir = diagAngle.ToRotationVector2();
    Vector2 perp = new(-dir.Y, dir.X);

    const float spacing = 250f;
    const int halfCount = 4; // 9 параллельных диагональных столпов на весь экран
    float phaseShift = Main.rand.NextFloat(-spacing * 0.5f, spacing * 0.5f);
    int type = ModContent.ProjectileType<GrandMasterAlchemicalFlamePillar>();
    int damage = GetScaledProjectileDamage(1.45f);

    for (int i = -halfCount; i <= halfCount; i++)
    {
        // Старт луча вынесен на 1300px назад вдоль диагонали, чтобы 2600px прошили весь экран насквозь
        Vector2 lineCenter = target.Center + perp * (i * spacing + phaseShift);
        Vector2 startPos = lineCenter - dir * 1300f;

        Projectile.NewProjectile(
            NPC.GetSource_FromAI(),
            startPos,
            Vector2.Zero,
            type,
            damage,
            0f,
            Main.myPlayer,
            ai0: diagAngle,
            ai1: i == 0 ? 0f : 1f
        );
    }
}

private void SpawnAlchemicalAcidCircles(Player target)
{
    PlayOneShotAnimation(BossAnimState.HandCast);
    if (Main.netMode == NetmodeID.MultiplayerClient)
        return;

    const float step = 200f;
    const int halfCount = 6; // 13 кругов * 200px = 2600px (перекрывает экран с запасом)
    int type = ModContent.ProjectileType<GrandMasterAcidCircleProjectile>();
    int damage = GetScaledProjectileDamage(1.85f);
    float phaseShift = Main.rand.NextFloat(-step * 0.5f, step * 0.5f);
    float spawnY = target.Center.Y + 500f;

    for (int i = -halfCount; i <= halfCount; i++)
    {
        Vector2 pos = new(target.Center.X + i * step + phaseShift, spawnY);
        Projectile.NewProjectile(
            NPC.GetSource_FromAI(),
            pos,
            Vector2.Zero,
            type,
            damage,
            0f,
            Main.myPlayer,
            ai0: target.whoAmI,
            ai1: i == 0 ? 0f : 1f
        );
    }
}

private void FirePolymorphOrb(Player target)
{
    PlayOneShotAnimation(BossAnimState.HandCast);
    if (Main.netMode == NetmodeID.MultiplayerClient)
        return;

    Vector2 dir = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitY);
    GrandMasterTransientVfx.SpawnRunicCastHalo(NPC.GetSource_FromAI(), NPC.Center + dir * 48f, GrandMasterCastWord.Void, radiusPx: 88f, rotation: dir.ToRotation());
    Projectile.NewProjectile(
        NPC.GetSource_FromAI(),
        NPC.Center + dir * 48f,
        dir * 8.4f,
        ModContent.ProjectileType<GrandMasterPolymorphOrb>(),
        GetScaledProjectileDamage(0.65f),
        0f,
        Main.myPlayer,
        ai0: target.whoAmI,
        ai1: _orbProfile.OrbCount
    );

    if (!Main.dedServ)
        SoundEngine.PlaySound(SoundID.Item28 with { Pitch = 0.35f, Volume = 0.85f }, NPC.Center);
}

    private void RunPhase25SunkenConclave(Player target)
    {
        _stance = AnimationStance.HexConclavePose;
        NPC.dontTakeDamage = true;
        NPC.Center = Vector2.Lerp(NPC.Center, target.Center + new Vector2(0f, -350f), 0.14f);
        NPC.velocity = Vector2.Zero;

        RequestScreenPostProcess(NPC.Center, 0.35f, 0.20f, 0.65f, 0.72f, 0.45f, 0f, nuclearBwTicks: _stateTimer == 1 ? 5 : 0);

        if (_stateTimer % 55 == 20)
            FireArcaneNeedleFan(target, count: 12, spreadRadians: MathHelper.TwoPi);

        if (_stateTimer == 240)
            SpawnClosingHexCircle(target.Center);

        if (_stateTimer >= 840)
        {
            NPC.dontTakeDamage = false;
            TransitionTo(BossPhaseState.Phase2_UnboundWandcraft);
        }
    }

    private void RunUltimate1SauvanYdin(Player target)
    {
        _stance = AnimationStance.HexConclavePose;
        NPC.Center = Vector2.Lerp(NPC.Center, target.Center + new Vector2(0f, -330f), 0.10f);
        NPC.velocity = Vector2.Zero;

        RequestScreenPostProcess(
            NPC.Center, 0.55f, 0.35f, 0.70f, 0.25f, 0.40f, 0f,
            nuclearBwTicks: _stateTimer == 40 ? 4 : 0,
            pixelSortTicks: _stateTimer == 130 ? 6 : 0
        );

        if (_stateTimer == 25 && Main.netMode != NetmodeID.MultiplayerClient)
        {
            Projectile.NewProjectile(
                NPC.GetSource_FromAI(),
                NPC.Center + new Vector2(0f, 60f),
                new Vector2(0f, 3.2f),
                ModContent.ProjectileType<SauvanYdinTriggerNode>(),
                GetScaledProjectileDamage(1.15f),
                0f,
                Main.myPlayer,
                ai0: _orbProfile.UnlocksRecursiveDivide ? 1f : 0f,
                ai1: _covenantState.HasHereticOrFourfold ? 1f : 0f
            );
        }

        if (_stateTimer >= 345)
            TransitionTo(BossPhaseState.Phase2_UnboundWandcraft);
    }

    private void RunUltimate2ThousandEyes(Player target)
    {
        const int Phase1End = 340;
        const int CorridorStart = Phase1End;
        const int CorridorActiveStart = CorridorStart + ConclaveCorridorWallProjectile.SlideTicks;              // 395
        const int CorridorVerticalEnd = CorridorStart + ConclaveCorridorWallProjectile.SpinStartElapsed;        // 995
        const int SpinActiveStart     = CorridorStart + ConclaveCorridorWallProjectile.SpinActiveStartElapsed;  // 1019
        const int SpinEnd             = CorridorStart + ConclaveCorridorWallProjectile.CollapseStartElapsed;    // 1199
        const int GrandEyeStart       = CorridorStart + ConclaveCorridorWallProjectile.TotalLife;               // 1223
        const int LatticeStart        = GrandEyeStart + ConclaveGrandEyeProjectile.TotalLife;                   // 1529
        const int LatticeWaves = 6;
        const int LatticeStep = 50;
        const int TotalUltimateDuration = LatticeStart + 6 + (LatticeWaves - 1) * LatticeStep + 80; // 1865

        _stance = AnimationStance.HexConclavePose;

        bool inPhase2Plus = _stateTimer >= CorridorStart;
        bool inSpinOrEye = _stateTimer >= CorridorVerticalEnd && _stateTimer < LatticeStart;

        Vector2 hoverTarget = inSpinOrEye
            ? _eyesPivotPos + new Vector2(0f, -310f)
            : (inPhase2Plus ? new Vector2(_eyesCorridorCenterX, target.Center.Y - 340f) : target.Center + new Vector2(0f, -340f));
        NPC.Center = Vector2.Lerp(NPC.Center, hoverTarget, 0.09f);
        NPC.velocity *= 0.86f;

        float fogRamp = Math.Clamp(_stateTimer / 35f, 0f, 1f) * Math.Clamp((TotalUltimateDuration - _stateTimer) / 34f, 0f, 1f);
        float vignetteBreath = (0.20f + 0.18f * (0.5f + 0.5f * MathF.Sin(_stateTimer * 0.055f))
            + 0.06f * MathF.Sin(_stateTimer * 0.13f)) * fogRamp;

        if (!inPhase2Plus)
        {
            RequestScreenPostProcess(
                focusWorldPos: target.Center,
                focusWarp: 0.22f * fogRamp,
                fisheye: 0f,
                edgeDepth: 0.72f * fogRamp,
                desaturate: 0.44f * fogRamp,
                volumetricFog: 0.86f * fogRamp,
                blindspot: vignetteBreath,
                nuclearBwTicks: _stateTimer == 1 ? 5 : 0,
                pixelSortTicks: _stateTimer == 8 ? 8 : 0
            );
        }
        else
        {
            bool isCorridorBw = _stateTimer < GrandEyeStart;
            float postWarp = _stateTimer >= GrandEyeStart + ConclaveGrandEyeProjectile.OpenInvertTicks
                ? 0f
                : 0.14f * fogRamp;

            RequestScreenPostProcess(
                focusWorldPos: target.Center,
                focusWarp: postWarp,
                fisheye: 0f,
                edgeDepth: 0.62f * fogRamp,
                desaturate: isCorridorBw ? 1.0f * fogRamp : 0f, // Выключается ровно в тик появления Ока
                volumetricFog: 0f,
                blindspot: vignetteBreath
            );

            if (!Main.dedServ)
            {
                if (_stateTimer < GrandEyeStart && _invertBurstTick < 0)
                {
                    int wallElapsed = _stateTimer - CorridorStart;
                    ScreenPostProcessSystem.RequestMaskedBw(MaskedBwParams.Corridor(
                        pivotWorld: _eyesPivotPos,
                        angle: ConclaveCorridorWallProjectile.ComputeCorridorAngle(wallElapsed),
                        safeHalfWidthPx: ConclaveCorridorWallProjectile.ComputeCorridorSafeHalfWidth(wallElapsed),
                        intensity: fogRamp,
                        contrast: 1.8f,
                        flashBoost: 0.1f,
                        featherPx: 9f
                    ));
                }

                Player local = Main.LocalPlayer;
                Vector2 vel = local.active ? local.velocity : target.velocity;
                float speedFactor = Math.Clamp(vel.Length() / 13f, 0f, 1.45f);
                Vector2 velUv = Vector2.Clamp(vel * 0.0012f, new Vector2(-0.024f), new Vector2(0.024f));
                float fisheyePulse = -0.54f - 0.08f * MathF.Sin(_stateTimer * 0.09f);
                ScreenPostProcessSystem.RequestVolumetricFog(VolumetricFogParams.Create(
                    worldCenter: local.active ? local.Center : target.Center,
                    density: 0.78f * fogRamp,
                    darkColor: new Color(34, 2, 8),
                    scatterColor: new Color(198, 16, 40),
                    turbulence: 1.05f,
                    clearRadius: 0.24f,
                    underMaskedBw: true
                ));

                ScreenPostProcessSystem.RequestNineLivesPostProcess(new NineLivesPostProcessParams
                {
                    Active = true,
                    PlayerWorldCenter = local.active ? local.Center : target.Center,
                    VelocityUv = velUv,
                    ReverseFisheyeStrength = fisheyePulse * fogRamp,
                    MotionBlurStrength = (0.00f + speedFactor * 0.25f) * fogRamp,
                    RadialBlurStrength = (0.00f + speedFactor * 0.05f) * fogRamp,
                    FogDensity = 0,
                    FogTurbulence = 1.05f,
                    FogClearRadius = 0.24f,
                    FogDarkColor = new Color(34, 2, 8),
                    FogScatterColor = new Color(198, 16, 40)
                });

                // Двойной импульс NuclearBW + агрессивный PixelSort (без белого экрана от PureInvert)
                const int BurstPulseTicks = 6;
                const int BurstGapTicks = 4;
                const int DoubleBurstTotal = BurstPulseTicks * 2 + BurstGapTicks;

                if (_invertBurstTick < 0 && _stateTimer >= CorridorActiveStart && _stateTimer <= SpinEnd - DoubleBurstTotal)
                {
                    if (--_ultimate2InvertTimer <= 0)
                    {
                        _ultimate2InvertTimer = Main.rand.Next(95, 155);
                        _invertBurstTick = 0;
                    }
                }

                if (_invertBurstTick >= 0)
                {
                    Vector2 focus = local.active ? local.Center : target.Center;
                    int t = _invertBurstTick;
                    int secondPulseStart = BurstPulseTicks + BurstGapTicks;

                    if (t == 0 || t == secondPulseStart)
                    {
                        _invertSortAngle = t == 0 ? Main.rand.NextFloat(-0.65f, 0.65f) : -_invertSortAngle;
                        PulseCamera(focus, _invertSortAngle.ToRotationVector2(), 9f, 12f, 8);
                    }

                    if (t < BurstPulseTicks || t >= secondPulseStart)
                    {
                        ScreenPostProcessSystem.TriggerNuclearBw(
                            worldCenter: focus,
                            strength: 1.0f,
                            contrast: 6.4f,
                            flashBoost: 0.22f,
                            decay: 1.0f
                        );
                        ScreenPostProcessSystem.TriggerPixelSort(
                            worldCenter: focus,
                            strength: 1.0f,
                            angle: _invertSortAngle,
                            threshold: 0.12f,
                            streakLength: 0.24f,
                            decay: 1.0f
                        );
                    }

                    if (++_invertBurstTick >= DoubleBurstTotal)
                        _invertBurstTick = -1;
                }
            }
        }   

        // =========================================================================
        // ФАЗА 1 (0..339): Кольцо глаз Конклава
        // =========================================================================
        if (_stateTimer == 1)
        {
            BroadcastLine("The Conclave opens a thousand lids. Do not blink.", Visuals.ScarletEmission);
            PulseCamera(NPC.Center, Vector2.UnitY, 12f, 12f, 18);
            if (Main.netMode != NetmodeID.MultiplayerClient)
                GrandMasterTransientVfx.SpawnRunicCastHalo(NPC.GetSource_FromAI(), NPC.Center, GrandMasterCastWord.Seal, radiusPx: 215f);
        }

        int eyeType = ModContent.ProjectileType<ConclaveWatcherEyeProjectile>();

        if (_stateTimer >= 25 && _stateTimer <= 205 && (_stateTimer - 25) % 19 == 0 && Main.netMode != NetmodeID.MultiplayerClient)
        {
            int wave = (_stateTimer - 25) / 19;
            float baseAngle = wave * 0.42f + _orbitalAngle * 0.35f;
            int damage = GetScaledProjectileDamage(1.12f);

            for (int side = 0; side < 3; side++)
            {
                float angle = baseAngle + side * (MathHelper.TwoPi / 3f);
                Vector2 eyePos = target.Center + angle.ToRotationVector2() * 540f;
                Vector2 aimDir = (target.Center - eyePos).SafeNormalize(Vector2.UnitY);
                Projectile.NewProjectile(NPC.GetSource_FromAI(), eyePos, aimDir, eyeType, damage, 0f, Main.myPlayer, target.whoAmI, 0f, side == 0 ? 0f : 1f);
            }
        }

        if ((_stateTimer == 110 || _stateTimer == 215) && Main.netMode != NetmodeID.MultiplayerClient)
        {
            bool isFinale = _stateTimer == 215;
            int ringCount = isFinale ? (_orbProfile.OrbCount >= 6 ? 10 : 8) : 8;
            float radius = isFinale ? 630f : 590f;
            float startAngle = _orbitalAngle + (isFinale ? MathHelper.PiOver4 : 0f);
            int damage = GetScaledProjectileDamage(1.25f);

            for (int i = 0; i < ringCount; i++)
            {
                float angle = startAngle + i * (MathHelper.TwoPi / ringCount);
                Vector2 eyePos = target.Center + angle.ToRotationVector2() * radius;
                Vector2 aimDir = (target.Center - eyePos).SafeNormalize(Vector2.UnitY);
                Projectile.NewProjectile(NPC.GetSource_FromAI(), eyePos, aimDir, eyeType, damage, 0f, Main.myPlayer, target.whoAmI, 1f, i == 0 ? 0f : 1f);
            }
        }

        // =========================================================================
        // ФАЗА 2 (340..994): Вертикальный коридор + плотная сетка глаз (10 сек)
        // =========================================================================
        MestariAudio.Play(ref _cinematicAudio, MestariCue.Corridor, _stateTimer, CorridorStart, target.Center);
        if (_stateTimer == CorridorStart)
        {
            _eyesCorridorCenterX = target.Center.X;
            _eyesPivotPos = target.Center;
            _lastCorridorPocketPattern = -1;
            _ultimate2InvertTimer = 85;
            _invertBurstTick = -1;
            BroadcastLine("Stand between blood and vitriol. Read the lattice.", Visuals.MoltenGold);

            PulseCamera(target.Center, Vector2.UnitY, 24f, 16f, 30);
            if (!Main.dedServ)
            {
                ScreenPostProcessSystem.TriggerNuclearBw(target.Center, strength: 1.0f, contrast: 6.4f, flashBoost: 0.25f, decay: 0.10f);
                ScreenPostProcessSystem.TriggerPixelSort(target.Center, strength: 1.0f, angle: -0.35f, threshold: 0.12f, streakLength: 0.24f, decay: 0.10f);
                ScreenPostProcessSystem.RequestSoftScreenFlash(Color.White, peakAlpha: 0.55f, fadeInTicks: 2, fadeOutTicks: 24, worldCenter: target.Center);
            }

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                int wallType = ModContent.ProjectileType<ConclaveCorridorWallProjectile>();
                int wallDamage = GetScaledProjectileDamage(1.65f);
                Projectile.NewProjectile(NPC.GetSource_FromAI(), new Vector2(_eyesCorridorCenterX - 900f, target.Center.Y), Vector2.Zero, wallType, wallDamage, 0f, Main.myPlayer, target.whoAmI, -1f, _eyesCorridorCenterX);
                Projectile.NewProjectile(NPC.GetSource_FromAI(), new Vector2(_eyesCorridorCenterX + 900f, target.Center.Y), Vector2.Zero, wallType, wallDamage, 0f, Main.myPlayer, target.whoAmI, 1f, _eyesCorridorCenterX);
                GrandMasterTransientVfx.SpawnRunicCastHalo(NPC.GetSource_FromAI(), NPC.Center, GrandMasterCastWord.Astrolabe, radiusPx: 235f);
            }
        }

        if (_stateTimer >= CorridorStart && _stateTimer < CorridorVerticalEnd)
            _eyesPivotPos = new Vector2(_eyesCorridorCenterX, target.Center.Y);

        int gridInterval = _orbProfile.OrbCount >= 6 ? 24 : 28;
        if (_stateTimer >= CorridorActiveStart - 12 && _stateTimer <= CorridorVerticalEnd - 70
            && (_stateTimer - (CorridorActiveStart - 12)) % gridInterval == 0
            && Main.netMode != NetmodeID.MultiplayerClient)
        {
            int waveIdx = (_stateTimer - (CorridorActiveStart - 12)) / gridInterval;
            SpawnCorridorEyeGridWave(target, waveIdx);
        }

        // =========================================================================
        // ФАЗА 3 — АКТ 3.1 (995..1222): Быстрый поворот коридора (3 сек) + слияние в центр
        // =========================================================================
        if (_stateTimer == CorridorVerticalEnd)
        {
            BroadcastLine("The axis breaks. Fly with the turn!", Visuals.ScarletEmission);
        }

        // Частые глаза во время вращения + отсечение по краям, чтобы нельзя было вылететь из центра
        if (_stateTimer >= SpinActiveStart - 6 && _stateTimer <= SpinEnd - 34
            && (_stateTimer - (SpinActiveStart - 6)) % 26 == 0
            && Main.netMode != NetmodeID.MultiplayerClient)
        {
            int spinWaveIdx = (_stateTimer - (SpinActiveStart - 6)) / 26;
            int wallElapsed = _stateTimer - CorridorStart + 34;
            float futureAngle = ConclaveCorridorWallProjectile.ComputeCorridorAngle(wallElapsed);
            SpawnRotatedCorridorEyePair(target, futureAngle, spinWaveIdx);
        }

        // =========================================================================
        // ФАЗА 3 — АКТ 3.2 (1223..1528): Око Конклава (2с влево -> срыв -> 2с вправо)
        // =========================================================================
        if (_stateTimer == GrandEyeStart)
        {
            _invertBurstTick = -1;
            BroadcastLine("BEHOLD THE SINGLE GAZE!", Visuals.MoltenGold);

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                // +45° от вектора к игроку — игрок всегда стартует ровно в центре безопасного сектора
                float safeStartAngle = (target.Center - _eyesPivotPos).SafeNormalize(Vector2.UnitY).ToRotation() + MathHelper.PiOver4;
                Projectile.NewProjectile(
                    NPC.GetSource_FromAI(),
                    _eyesPivotPos,
                    Vector2.Zero,
                    ModContent.ProjectileType<ConclaveGrandEyeProjectile>(),
                    GetScaledProjectileDamage(1.55f),
                    0f,
                    Main.myPlayer,
                    ai0: target.whoAmI,
                    ai1: safeStartAngle,
                    ai2: _orbProfile.OrbCount
                );
            }
        }

        // =========================================================================
        // ФАЗА 3 — АКТ 3.3 (1529..1764): Приговор Решётки (3 быстрые геометрические паутины)
        // =========================================================================
        if (_stateTimer == LatticeStart)
        {
            _lastLatticeMoveAngle = Main.rand.NextFloat(MathHelper.TwoPi);
            BroadcastLine("VERDICT OF THE LATTICE!", Visuals.ScarletEmission);
        }

        int latticeLocal = _stateTimer - (LatticeStart + 6);
        if (latticeLocal >= 0 && latticeLocal < LatticeWaves * LatticeStep
            && latticeLocal % LatticeStep == 0
            && Main.netMode != NetmodeID.MultiplayerClient)
        {
            int beatIdx = latticeLocal / LatticeStep;
            SpawnLatticeVerdictWave(target, beatIdx);
        }

        if (_stateTimer >= TotalUltimateDuration)
        {
            BroadcastLine("The eyes remain open. Now step into the Sovereign Conclave.", Visuals.MoltenGold);
            TransitionTo(BossPhaseState.Phase3_SovereignConclave);
        }
    }

    private void SpawnCorridorEyeGridWave(Player target, int waveIndex)
    {
        int eyeType = ModContent.ProjectileType<ConclaveWatcherEyeProjectile>();
        int damage = GetScaledProjectileDamage(1.18f);

        // 0 = зависнуть на месте, 1 = подпрыгнуть вверх, 2 = упасть вниз
        int pattern = Main.rand.Next(3);
        if (pattern == _lastCorridorPocketPattern)
            pattern = (pattern + 1 + Main.rand.Next(2)) % 3;
        _lastCorridorPocketPattern = pattern;

        float safeY = pattern switch
        {
            1 => target.Center.Y - 125f,
            2 => target.Center.Y + 125f,
            _ => target.Center.Y
        };

        bool flipSides = (waveIndex % 2) == 1;
        float upperSide = flipSides ? 1f : -1f;
        float lowerSide = -upperSide;

        float tiltUpper = Main.rand.NextFloat(0.12f, 0.25f) * (Main.rand.NextBool() ? 1f : -1f);
        float tiltLower = -Math.Sign(tiltUpper) * Main.rand.NextFloat(0.12f, 0.25f);

        // Более плотное окно (~145px чистого кармана -> выше сложность)
        float padUpper = 76f + ConclaveCorridorWallProjectile.CorridorHalfWidth * MathF.Abs(MathF.Tan(tiltUpper));
        float padLower = 76f + ConclaveCorridorWallProjectile.CorridorHalfWidth * MathF.Abs(MathF.Tan(tiltLower));

        void SpawnSideGridEye(float side, float crossCenterY, float tiltRad, bool soundAnchor)
        {
            float distFromCenter = Main.rand.NextFloat(440f, 595f);
            float eyeX = _eyesCorridorCenterX + side * distFromCenter;
            float eyeY = crossCenterY - distFromCenter * MathF.Tan(tiltRad);

            Vector2 eyePos = new(eyeX, eyeY);
            Vector2 aimDir = (new Vector2(_eyesCorridorCenterX, crossCenterY) - eyePos).SafeNormalize(new Vector2(-side, 0f));

            Projectile.NewProjectile(
                NPC.GetSource_FromAI(), eyePos, aimDir, eyeType, damage, 0f, Main.myPlayer,
                ai0: target.whoAmI,
                ai1: side < 0f ? 2f : 3f,
                ai2: soundAnchor ? 0f : 1f
            );
        }

        // 1. Основные 2 глаза, формирующие наклонную сетку вокруг безопасного кармана
        SpawnSideGridEye(upperSide, safeY - padUpper, tiltUpper, soundAnchor: true);
        SpawnSideGridEye(lowerSide, safeY + padLower, tiltLower, soundAnchor: false);

        // 2. Заполнение всей вертикали глазами (сверху и снизу по обеим сторонам — ради плотной эффектной сетки)
        ReadOnlySpan<float> verticalBands = [-460f, -275f, 275f, 460f];
        for (int b = 0; b < verticalBands.Length; b++)
        {
            // На каждой волне берём 3 из 4 полос, чтобы вертикаль была плотно забита глазами
            if ((b + waveIndex) % 4 == 0 && _orbProfile.OrbCount < 6)
                continue;

            float side = ((b + waveIndex) % 2 == 0) ? -1f : 1f;
            float bandY = safeY + verticalBands[b] + Main.rand.NextFloat(-42f, 42f);
            float bandTilt = Main.rand.NextFloat(-0.24f, 0.24f);
            SpawnSideGridEye(side, bandY, bandTilt, soundAnchor: false);
        }
        // 3. Гарантированная пара отрезающих глаз строго выше и ниже игрока (блокирует абуз полётом/падением)
        float clampSide = flipSides ? -1f : 1f;
        SpawnSideGridEye(clampSide, target.Center.Y - 165f, 0f, soundAnchor: false);
        SpawnSideGridEye(-clampSide, target.Center.Y + 165f, 0f, soundAnchor: false);
    }
    private void SpawnRotatedCorridorEyePair(Player target, float corridorAngle, int waveIdx)
    {
        int eyeType = ModContent.ProjectileType<ConclaveWatcherEyeProjectile>();
        int damage = GetScaledProjectileDamage(1.15f);

        Vector2 wallNormal = new(MathF.Cos(corridorAngle), MathF.Sin(corridorAngle));
        Vector2 axisDir = new(MathF.Sin(corridorAngle), -MathF.Cos(corridorAngle));

        float playerAlong = Vector2.Dot(target.Center - _eyesPivotPos, axisDir);
        float clampedCenterAlong = Math.Clamp(playerAlong, -110f, 110f);
        float safeAlong = clampedCenterAlong + ((waveIdx % 2 == 0) ? 75f : -75f);

        void SpawnCrossEye(float side, float alongOffset, float mode, bool soundAnchor)
        {
            Vector2 crossPoint = _eyesPivotPos + axisDir * alongOffset;
            Vector2 eyePos = crossPoint + wallNormal * (side * 540f);
            Vector2 aimDir = -wallNormal * side;

            Projectile.NewProjectile(
                NPC.GetSource_FromAI(), eyePos, aimDir, eyeType, damage, 0f, Main.myPlayer,
                ai0: target.whoAmI,
                ai1: mode,
                ai2: soundAnchor ? 0f : 1f
            );
        }

        // 1. Основная пара, задающая окно в центре коридора
        SpawnCrossEye(-1f, safeAlong - 115f, 2f, soundAnchor: true);
        SpawnCrossEye(1f,  safeAlong + 115f, 3f, soundAnchor: false);

        // 2. Двойное отсечение вдоль оси коридора (запрещает улетать вверх/вниз вдоль лазеров даже на быстрых крыльях)
        SpawnCrossEye(-1f, -240f, 6f, soundAnchor: false);
        SpawnCrossEye(1f,  -410f, 7f, soundAnchor: false);
        SpawnCrossEye(1f,   240f, 6f, soundAnchor: false);
        SpawnCrossEye(-1f,  410f, 7f, soundAnchor: false);

        // 3. Дополнительное отсечение по краям экрана (верх/низ и лево/право от центра _eyesPivotPos)
        bool horizCut = waveIdx % 2 == 0;
        if (horizCut)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                Vector2 eyePos = _eyesPivotPos + new Vector2(s * 680f, s * 320f);
                Projectile.NewProjectile(
                    NPC.GetSource_FromAI(), eyePos, new Vector2(-s, 0f), eyeType, damage, 0f, Main.myPlayer,
                    ai0: target.whoAmI, ai1: s < 0 ? 6f : 7f, ai2: 1f
                );
            }
        }
        else
        {
            for (int s = -1; s <= 1; s += 2)
            {
                Vector2 eyePos = _eyesPivotPos + new Vector2(s * 360f, s * 560f);
                Projectile.NewProjectile(
                    NPC.GetSource_FromAI(), eyePos, new Vector2(0f, -s), eyeType, damage, 0f, Main.myPlayer,
                    ai0: target.whoAmI, ai1: s < 0 ? 6f : 7f, ai2: 1f
                );
            }
        }
    }
private void SpawnLatticeVerdictWave(Player target, int beatIndex, Vector2? clampCenter = null, float clampHalfW = 0f, float clampHalfH = 0f)
{
    int eyeType = ModContent.ProjectileType<ConclaveWatcherEyeProjectile>();
    int damage = GetScaledProjectileDamage(1.30f);

    float moveAngle = _lastLatticeMoveAngle + Main.rand.NextFloat(1.35f, MathHelper.TwoPi - 1.35f);
    _lastLatticeMoveAngle = MathHelper.WrapAngle(moveAngle);
    float moveDist = Main.rand.NextFloat(155f, 225f);
    Vector2 safePocket = target.Center + moveAngle.ToRotationVector2() * moveDist;

    if (clampCenter.HasValue)
    {
        Vector2 c = clampCenter.Value;
        safePocket = new Vector2(
            Math.Clamp(safePocket.X, c.X - clampHalfW, c.X + clampHalfW),
            Math.Clamp(safePocket.Y, c.Y - clampHalfH, c.Y + clampHalfH)
        );
    }

    // 3 оси под 60° (гексагональная паутина) x 4 параллельных луча = 12 глаз на весь экран
    // Внутренняя пара на ±82px от safePocket вырезает чёткий тесный шестиугольник (~150px чистого места)
    float baseRot = Main.rand.NextFloat(MathHelper.TwoPi);
    ReadOnlySpan<float> laneOffsets = [-248f, -82f, 72, 248f];
    bool soundAssigned = false;

    for (int axis = 0; axis < 3; axis++)
    {
        float axisAngle = baseRot + axis * (MathHelper.Pi / 3f);
        Vector2 dir = axisAngle.ToRotationVector2();
        Vector2 perp = new(-dir.Y, dir.X);

        for (int l = 0; l < laneOffsets.Length; l++)
        {
            float off = laneOffsets[l] + Main.rand.NextFloat(-5f, 5f);
            Vector2 linePoint = safePocket + perp * off;

            // Ставим глаз у видимого края экрана вдоль луча
            bool flipDir = ((axis + l + beatIndex) % 2) == 1;
            Vector2 fireDir = flipDir ? -dir : dir;
            Vector2 closestToPlayer = linePoint + fireDir * Vector2.Dot(target.Center - linePoint, fireDir);
            Vector2 eyePos = closestToPlayer - fireDir * 680f;

            // Чередуем багровые (4) и кислотные (5) лучи паутины
            float mode = ((axis + l) % 2 == 0) ? 4f : 5f;
            Projectile.NewProjectile(
                NPC.GetSource_FromAI(),
                eyePos,
                fireDir,
                eyeType,
                damage,
                0f,
                Main.myPlayer,
                ai0: target.whoAmI,
                ai1: mode,
                ai2: soundAssigned ? 1f : 0f
            );
            soundAssigned = true;
        }
    }
}


    private void RunDeathSupernova()
    {
        NPC.dontTakeDamage = true;
        NPC.damage = 0;
        NPC.velocity = Vector2.Zero;

        if (_stateTimer == 1)
        {
            Player? nearest = null;
            float bestDistSq = float.MaxValue;
            for (int i = 0; i < Main.maxPlayers; i++)
            {
                Player p = Main.player[i];
                if (!p.active || p.dead)
                    continue;
                float dSq = Vector2.DistanceSquared(p.Center, NPC.Center);
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    nearest = p;
                }
            }

            if (nearest is not null && bestDistSq > 320f * 320f)
            {
                NPC.Center = nearest.Center + new Vector2(0f, -150f);
                NPC.netUpdate = true;
            }
        }

        RequestScreenPostProcess(
            NPC.Center, 0.95f, 0.65f, 1.0f, 0.85f, 0.4f, 0f,
            nuclearBwTicks: _stateTimer == 16 ? 8 : 0
        );

        MestariAudio.Play(ref _cinematicAudio, MestariCue.Supernova, _stateTimer, 16, NPC.Center);
        if (_stateTimer == 16)
        {
            EffectDrawing.SpawnParallaxNeedleWave(NPC.Center, 42, 12f, 24f, Visuals.MoltenGold, Visuals.BlindingCore, lengthScale: 1.35f);
            EffectDrawing.SpawnHoleCollapseLasers(NPC.Center, 16, 220f, 520f);
            PulseCamera(NPC.Center, Vector2.UnitY, 20f, 14f, 32);
        }

        if (_stateTimer >= DeathSupernovaDuration)
        {
            _readyToDie = true;
            NPC.dontTakeDamage = false;
            if (Main.netMode != NetmodeID.MultiplayerClient)
                NPC.StrikeInstantKill();
        }
    }

    #endregion

    #region Спавнеры атак



    private void SpawnPhase1TrackingEyeBeam(Player target)
    {
        PlayOneShotAnimation(BossAnimState.SealChannel);
        _phase1ActionLockTicks = GrandMasterTrackingEyeBeamProjectile.TotalLife - 6;
        _phase1RepositionAfterLock = true;
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        Vector2 toTarget = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX);
        GrandMasterTransientVfx.SpawnRunicCastHalo(NPC.GetSource_FromAI(), NPC.Center, GrandMasterCastWord.Blind, radiusPx: 145f, rotation: toTarget.ToRotation());

        Projectile.NewProjectile(
            NPC.GetSource_FromAI(),
            NPC.Center,
            toTarget,
            ModContent.ProjectileType<GrandMasterTrackingEyeBeamProjectile>(),
            GetScaledProjectileDamage(1.30f),
            0f,
            Main.myPlayer,
            ai0: target.whoAmI,
            ai1: _orbProfile.OrbCount,
            ai2: NPC.whoAmI // Якорь прямо на боссе
        );
    }

    private void TriggerPhase1SanctumNova(Player target)
    {
        const float blastRadius = 210f;
        PlayOneShotAnimation(BossAnimState.SealChannel);
        _phase1ActionLockTicks = GrandMasterSanctumNovaLasersProjectile.TotalLife - 8;

        // 1. Взрыв в точке телепортации (внутри алхимического круга)
        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.25f, Volume = 1.15f }, NPC.Center);
            ScreenPostProcessSystem.TriggerFisheye(NPC.Center, strength: -0.44f, radius: 1.05f, decay: 0.10f);
            ScreenPostProcessSystem.RequestSoftScreenFlash(Visuals.ScarletEmission, peakAlpha: 0.36f, fadeInTicks: 2, fadeOutTicks: 18, worldCenter: NPC.Center);
        }

        if (Main.netMode != NetmodeID.MultiplayerClient)
            GrandMasterTransientVfx.SpawnHexDetonation(NPC.GetSource_FromAI(), NPC.Center, blastRadius);

        int blastDamage = GetScaledProjectileDamage(1.45f) * 2;
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (!p.active || p.dead || Vector2.Distance(p.Center, NPC.Center) > blastRadius)
                continue;

            if (p.whoAmI == Main.myPlayer)
            {
                p.Hurt(
                    Terraria.DataStructures.PlayerDeathReason.ByNPC(NPC.whoAmI),
                    blastDamage,
                    Math.Sign(p.Center.X - NPC.Center.X)
                );
            }
        }

        // 2. 6 радиальных лазеров вокруг босса (+30° смещение от игрока, чтобы не попасть в момент спавна), медленно крутящихся влево 2 сек
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            float toPlayerAng = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX).ToRotation();
            float safeStartAngle = toPlayerAng + MathHelper.Pi / 6f;

            Projectile.NewProjectile(
                NPC.GetSource_FromAI(),
                NPC.Center,
                Vector2.Zero,
                ModContent.ProjectileType<GrandMasterSanctumNovaLasersProjectile>(),
                GetScaledProjectileDamage(1.30f),
                0f,
                Main.myPlayer,
                ai0: NPC.whoAmI,
                ai1: safeStartAngle,
                ai2: _orbProfile.OrbCount
            );
        }
    }

    private void SpawnCornerVolleyVerticalLimiters(Player target, int waveIndex)
    {
        int eyeType = ModContent.ProjectileType<ConclaveWatcherEyeProjectile>();
        int damage = GetScaledProjectileDamage(1.15f);
        bool soundUsed = false;

        void FireBoxEye(Vector2 pos, Vector2 dir, bool green)
        {
            Projectile.NewProjectile(
                NPC.GetSource_FromAI(), pos, dir, eyeType, damage, 0f, Main.myPlayer,
                ai0: target.whoAmI,
                ai1: green ? 7f : 6f,
                ai2: soundUsed ? 1f : 0f
            );
            soundUsed = true;
        }

        // 1. Жёсткий 4-сторонний периметр вокруг игрока (верх, низ, лево, право)
        float topOff = target.velocity.Y < -2.0f ? 155f : 265f;
        float botOff = target.velocity.Y > 2.0f ? 155f : 265f;
        float leftOff = target.velocity.X < -2.0f ? 210f : 370f;
        float rightOff = target.velocity.X > 2.0f ? 210f : 370f;

        float hSide = (waveIndex % 2 == 0) ? -1f : 1f;
        FireBoxEye(new Vector2(target.Center.X + hSide * 740f, target.Center.Y - topOff), new Vector2(-hSide, 0f), green: false);
        FireBoxEye(new Vector2(target.Center.X - hSide * 740f, target.Center.Y + botOff), new Vector2(hSide, 0f), green: true);

        float vSide = (waveIndex % 2 == 0) ? -1f : 1f;
        FireBoxEye(new Vector2(target.Center.X - leftOff, target.Center.Y + vSide * 560f), new Vector2(0f, -vSide), green: true);
        FireBoxEye(new Vector2(target.Center.X + rightOff, target.Center.Y - vSide * 560f), new Vector2(0f, vSide), green: false);

        // 2. Вторая внешняя отсечка в сторону побега, если игрок рвётся вверх/вниз или вбок
        if (MathF.Abs(target.velocity.Y) > 2.2f)
        {
            float dirY = MathF.Sign(target.velocity.Y);
            FireBoxEye(new Vector2(target.Center.X - hSide * 740f, target.Center.Y + dirY * 340f), new Vector2(hSide, 0f), green: dirY > 0f);
        }
        if (MathF.Abs(target.velocity.X) > 2.2f)
        {
            float dirX = MathF.Sign(target.velocity.X);
            FireBoxEye(new Vector2(target.Center.X + dirX * 485f, target.Center.Y - vSide * 560f), new Vector2(0f, vSide), green: dirX > 0f);
        }
    }

    private void StartStarCorridorStage(Player target)
    {
        PlayOneShotAnimation(BossAnimState.SealChannel);
        _starStageActive = true;
        _starStageTimer = 0;
        _starStageCenter = target.Center;
        _lastLatticeMoveAngle = Main.rand.NextFloat(MathHelper.TwoPi);
        ConclaveSweepingLaserProjectile.DismissAllActive();
        _phase3SweepTimer = ConclaveHorizontalLaserWallProjectile.StarsStartElapsed + 24;

        BroadcastLine("Fixed axis. Fly between the falling stars.", Visuals.ScarletEmission);

        // Телепортируем активных игроков в центр сцены с вспышкой и сбросом импульса
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (!p.active || p.dead || Vector2.Distance(p.Center, _starStageCenter) > 2600f)
                continue;

            GrandMasterAntiCheeseSystem.RelocatePlayerByBoss(p, _starStageCenter);
        }

        EffectDrawing.SpawnParallaxNeedleWave(_starStageCenter, 34, 10f, 26f, Visuals.ScarletEmission, Visuals.BlindingCore, lengthScale: 1.25f);
        PulseCamera(_starStageCenter, Vector2.UnitY, 16f, 14f, 20);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.30f, Volume = 1.10f }, _starStageCenter);
            ScreenPostProcessSystem.TriggerNuclearBw(_starStageCenter, strength: 1.0f, contrast: 6.4f, flashBoost: 0.30f, decay: 0.14f);
            ScreenPostProcessSystem.TriggerPixelSort(_starStageCenter, strength: 0.95f, angle: 0f, threshold: 0.14f, streakLength: 0.22f, decay: 0.14f);
            ScreenPostProcessSystem.RequestSoftScreenFlash(Visuals.ScarletEmission, peakAlpha: 0.36f, fadeInTicks: 2, fadeOutTicks: 18, worldCenter: _starStageCenter);
        }

        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            int wallType = ModContent.ProjectileType<ConclaveHorizontalLaserWallProjectile>();
            int damage = GetScaledProjectileDamage(1.55f);

            // -1 = верхний лазер (ведущий: держит ЧБ-маску, лок камеры, боковой свет и спавн звёзд), +1 = нижний лазер
            Projectile.NewProjectile(NPC.GetSource_FromAI(), _starStageCenter, new Vector2(_orbProfile.OrbCount, 0f),
                wallType, damage, 0f, Main.myPlayer, ai0: -1f, ai1: _starStageCenter.X, ai2: _starStageCenter.Y);
            Projectile.NewProjectile(NPC.GetSource_FromAI(), _starStageCenter, new Vector2(_orbProfile.OrbCount, 0f),
                wallType, damage, 0f, Main.myPlayer, ai0: 1f, ai1: _starStageCenter.X, ai2: _starStageCenter.Y);
        }
    }

    private Vector2 GetOrbSpawnPosition(int slotIndex)
    {
        Span<Vector2> candidates = stackalloc Vector2[16];
        int count = 0;
        int bloodType = ModContent.ProjectileType<GrandMasterBloodOrb>();
        int deathType = ModContent.ProjectileType<GrandMasterDeathOrb>();

        for (int pass = 0; pass < 2 && count == 0; pass++)
        {
            int targetType = pass == 0 ? bloodType : deathType;
            for (int i = 0; i < Main.maxProjectiles && count < candidates.Length; i++)
            {
                Projectile p = Main.projectile[i];
                if (p.active && p.type == targetType && (int)p.ai[0] == NPC.whoAmI)
                    candidates[count++] = p.Center;
            }
        }

        return count > 0 ? candidates[slotIndex % count] : NPC.Center;
    }
    private void SpawnCornerFlameLasers(Player target)
{
    PlayOneShotAnimation(BossAnimState.HandCast);
    if (Main.netMode == NetmodeID.MultiplayerClient)
        return;

    int type = ModContent.ProjectileType<GrandMasterCornerFlameLaser>();
    int damage = GetScaledProjectileDamage(1.75f);

    // Чередуем симметричные пары углов: (Top-Left + Bottom-Right) <-> (Top-Right + Bottom-Left)
    int cornerA = _cornerLaserFlip ? 2 : 0;
    int cornerB = _cornerLaserFlip ? 3 : 1;
    _cornerLaserFlip = !_cornerLaserFlip;

    GrandMasterTransientVfx.SpawnRunicCastHalo(NPC.GetSource_FromAI(), NPC.Center, GrandMasterCastWord.Corona, radiusPx: 195f);

    ReadOnlySpan<int> corners = [cornerA, cornerB];
    for (int c = 0; c < corners.Length; c++)
    {
        for (int lane = 0; lane < 2; lane++)
        {
            Projectile.NewProjectile(
                NPC.GetSource_FromAI(),
                target.Center,
                Vector2.Zero,
                type,
                damage,
                0f,
                Main.myPlayer,
                ai0: target.whoAmI,
                ai1: corners[c],
                ai2: lane
            );
        }
    }
}

    private void FireScissorNeedleFan(Player target, int countPerOrb, float spreadRadians)
    {
        PlayOneShotAnimation(BossAnimState.HandCast);
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        Vector2 leftOrigin = GetOrbSpawnPosition(0);
        Vector2 rightOrigin = GetOrbSpawnPosition(1);

        // Если жива только 1 сфера (или ни одной), разводим точки симметрично по бокам босса
        if (Vector2.DistanceSquared(leftOrigin, rightOrigin) < 64f * 64f)
        {
            Vector2 toTarget = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitY);
            Vector2 perp = new(-toTarget.Y, toTarget.X);
            leftOrigin = NPC.Center - perp * 145f;
            rightOrigin = NPC.Center + perp * 145f;
        }

        float speed = 11.2f * _orbProfile.ProjectileSpeedMultiplier;
        int damage = GetScaledProjectileDamage(0.95f);
        int needleType = ModContent.ProjectileType<GrandMasterArcaneNeedle>();
        ReadOnlySpan<Vector2> origins = [leftOrigin, rightOrigin];

        for (int s = 0; s < origins.Length; s++)
        {
            Vector2 origin = origins[s];
            
            Vector2 baseDir = (target.Center - origin).SafeNormalize(Vector2.UnitY);
            GrandMasterTransientVfx.SpawnArcaneCastBurst(NPC.GetSource_FromAI(), origin, baseDir.ToRotation(), scale: 1.05f, word: GrandMasterCastWord.Cleave);
            for (int i = 0; i < countPerOrb; i++)
            {
                float t = countPerOrb == 1 ? 0.5f : i / (float)(countPerOrb - 1);
                float angle = MathHelper.Lerp(-spreadRadians * 0.5f, spreadRadians * 0.5f, t);
                Projectile.NewProjectile(NPC.GetSource_FromAI(), origin, baseDir.RotatedBy(angle) * speed, needleType, damage, 0f, Main.myPlayer);
            }
        }
    }

    private void FireBlindingOrb(Player target)
    {
        PlayOneShotAnimation(BossAnimState.HandCast);
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        Vector2 dir = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitY);
        GrandMasterTransientVfx.SpawnRunicCastHalo(NPC.GetSource_FromAI(), NPC.Center + dir * 48f, GrandMasterCastWord.Blind, radiusPx: 92f, rotation: dir.ToRotation());
        Projectile.NewProjectile(
            NPC.GetSource_FromAI(),
            NPC.Center + dir * 48f,
            dir * 5.6f,
            ModContent.ProjectileType<GrandMasterBlindingOrb>(),
            GetScaledProjectileDamage(0.85f),
            0f,
            Main.myPlayer,
            ai0: target.whoAmI,
            ai1: _orbProfile.OrbCount
        );

        if (!Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item103 with { Pitch = 0.45f, Volume = 0.8f }, NPC.Center);
    }
    
    private void UpdateFireballCircle(Player target, float radiusScale = 1f)
    {
        if (_fireballCircleRemaining > 0)
        {
            if (++_fireballCircleTickTimer >= 5)
            {
                _fireballCircleTickTimer = 0;
                int total = FireballCircleCount;
                int index = total - _fireballCircleRemaining;
                _fireballCircleRemaining--;
                int fuseTicks = 108 + index * 8;
                if (_fireballCircleRemaining == 0)
                    _fireballCircleEdgeDepthTimer = Math.Max(1, fuseTicks - 1);

                if (Main.netMode != NetmodeID.MultiplayerClient)
                {
                    float angle = _fireballCircleBaseAngle + index * (MathHelper.TwoPi / total);
                    Vector2 spawnPos = GetOrbSpawnPosition(index);
                    Vector2 edgeTarget = target.Center + new Vector2(
                        MathF.Cos(angle) * 760f * radiusScale,
                        MathF.Sin(angle) * 430f * radiusScale
                    );

                    // С учётом drag = 0.93f за ~40 тиков суммарный путь ≈ v0 / (1 - 0.93)
                    Vector2 initialVel = (edgeTarget - spawnPos) * 0.072f;
            

                    Projectile.NewProjectile(
                        NPC.GetSource_FromAI(),
                        spawnPos,
                        initialVel,
                        ModContent.ProjectileType<GrandMasterAlchemicalFireball>(),
                        GetScaledProjectileDamage(1.15f),
                        0f,
                        Main.myPlayer,
                        ai0: target.whoAmI,
                        ai1: -fuseTicks, // Отрицательный ai[1] включает режим FireballCircle
                        ai2: _orbProfile.OrbCount
                    );
                }

                if (!Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item73 with { Pitch = 0.2f, Volume = 0.7f }, NPC.Center);
                    
            }
        }

        else if (++_fireballCircleCooldown >= 720) // 12 секунд
        {
            StartFireballCircle(target);
        }
    }
    private void SpawnAlchemicalHazardRings()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        // 4 концентрических кольца: вплотную к боссу (115 px) и далее с шагом 170 px
        ReadOnlySpan<float> radii = [140f, 350f, 560f, OuterTransitionRingRadius];
        GrandMasterTransientVfx.SpawnRunicCastHalo(NPC.GetSource_FromAI(), NPC.Center, GrandMasterCastWord.Astrolabe, radiusPx: 220f);
        for (int i = 0; i < radii.Length; i++)
        {
            Projectile.NewProjectile(
                NPC.GetSource_FromAI(),
                NPC.Center,
                Vector2.Zero,
                ModContent.ProjectileType<AlchemicalHazardRingProjectile>(),
                GetScaledProjectileDamage(1.20f),
                0f,
                Main.myPlayer,
                ai0: NPC.whoAmI,
                ai1: radii[i],
                ai2: i
            );
        }
    }

    private void StartFireballCircle(Player target)
    {
        _fireballCircleCooldown = 0;
        _fireballCircleRemaining = FireballCircleCount;
        _fireballCircleTickTimer = 4;
        _fireballCircleBaseAngle = Main.rand.NextFloat(MathHelper.TwoPi);
        if (Main.netMode != NetmodeID.MultiplayerClient)
            GrandMasterTransientVfx.SpawnRunicCastHalo(NPC.GetSource_FromAI(), NPC.Center, GrandMasterCastWord.Corona, radiusPx: 175f, rotation: _fireballCircleBaseAngle);
        _ = target;
    }

    private void HoverAroundTarget(Player target, float horizontalOffset, float verticalOffset, float lerpFactor, float maxSpeed, float minDistance = 360f)
    {
        float side = MathF.Sin(_stateTimer * 0.022f) >= 0f ? 1f : -1f;
        Vector2 desiredPos = target.Center + new Vector2(horizontalOffset * side, -verticalOffset + MathF.Cos(_stateTimer * 0.04f) * 45f);

        // Не даём боссу подлетать слишком близко к игроку
        Vector2 awayFromPlayer = NPC.Center - target.Center;
        float dist = awayFromPlayer.Length();
        if (dist < minDistance)
        {
            Vector2 pushDir = dist > 1f ? awayFromPlayer / dist : -Vector2.UnitY;
            desiredPos = target.Center + pushDir * (minDistance + 80f);
        }

        Vector2 toDest = desiredPos - NPC.Center;
        if (toDest.Length() > maxSpeed)
            toDest = Vector2.Normalize(toDest) * maxSpeed;

        NPC.velocity = Vector2.Lerp(NPC.velocity, toDest, lerpFactor);
    }

  private void StartCinematicTeleport(Player target, BossTeleportMode mode = BossTeleportMode.Phase2Standard)
    {
        _teleportMode = mode;
        _teleportWindupTicks = mode switch
        {
            BossTeleportMode.Phase1EdgeLaser   => 48,
            BossTeleportMode.Phase1SanctumNova => 56,
            BossTeleportMode.Phase1Reposition  => 32,
            _                                  => TeleportWindupDuration
        };

        if (mode == BossTeleportMode.Phase1EdgeLaser)
        {
            float side = _phase1EdgeSideFlip ? 1f : -1f;
            _phase1EdgeSideFlip = !_phase1EdgeSideFlip;
            _teleportDestPos = target.Center + new Vector2(side * 650f, 0f);
        }
        else if (mode == BossTeleportMode.Phase1Reposition)
        {
            // Перелёт на противоположную сторону экрана по диагонали от игрока
            float oppositeSide = NPC.Center.X >= target.Center.X ? -1f : 1f;
            _teleportDestPos = target.Center + new Vector2(
                oppositeSide * Main.rand.NextFloat(470f, 620f),
                Main.rand.NextFloat(-290f, -150f)
            );
        }
        else if (mode == BossTeleportMode.Phase1SanctumNova)
        {
            // Ставим алхимический круг ровно на текущую позицию игрока
            _teleportDestPos = target.Center;
            if (Main.netMode != NetmodeID.MultiplayerClient)
                GrandMasterTransientVfx.SpawnRunicCastHalo(NPC.GetSource_FromAI(), _teleportDestPos, GrandMasterCastWord.Seal, radiusPx: 210f);
        }
        else
        {
            Vector2 dashOffset = new(Main.rand.NextBool() ? 380f : -380f, -240f);
            _teleportDestPos = target.Center + dashOffset;
        }

        PlayOneShotAnimation(BossAnimState.HandCast);
        NPC.netUpdate = true;

        if (!Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item105 with { Pitch = mode == BossTeleportMode.Phase1SanctumNova ? -0.25f : -0.45f, Volume = 0.90f }, NPC.Center);
    }

    private void UpdateCinematicTeleport(Player target)
    {
        if (_teleportWindupTicks <= 0)
            return;

        int totalWindup = _teleportMode switch
        {   BossTeleportMode.Phase1Reposition => 32,
            BossTeleportMode.Phase1EdgeLaser   => 48,
            BossTeleportMode.Phase1SanctumNova => 56,
            _                                  => TeleportWindupDuration
        };

        _teleportWindupTicks--;
        float progress = 1f - _teleportWindupTicks / (float)totalWindup;
        NPC.velocity *= 0.84f;

        // Подстройка точки появления (для SanctumNova точка зафиксирована сразу на месте круга!)
        if (_teleportMode == BossTeleportMode.Phase2Standard && _teleportWindupTicks > 25)
        {
            float side = _teleportDestPos.X >= target.Center.X ? 1f : -1f;
            _teleportDestPos = Vector2.Lerp(_teleportDestPos, target.Center + new Vector2(side * 380f, -240f), 0.10f);
        }
        else if (_teleportMode == BossTeleportMode.Phase1EdgeLaser && _teleportWindupTicks > 24)
        {
            float side = _teleportDestPos.X >= target.Center.X ? 1f : -1f;
            _teleportDestPos = Vector2.Lerp(_teleportDestPos, target.Center + new Vector2(side * 650f, 0f), 0.12f);
        }

        if (!Main.dedServ)
        {
            ScreenPostProcessSystem.RequestFocusWarp(
                worldCenter: NPC.Center,
                strength: MathHelper.Lerp(0.28f, 1.35f, progress * progress),
                powerScale: MathHelper.Lerp(0.18f, 0.48f, progress),
                maxRadius: MathHelper.Lerp(0.20f, 0.44f, progress),
                chroma: MathHelper.Lerp(0.003f, 0.010f, progress),
                rise: 0.65f,
                fall: 0.12f
            );

            int suckDust = 2 + (int)(progress * 3f);
            for (int i = 0; i < suckDust; i++)
            {
                Vector2 offset = Main.rand.NextVector2CircularEdge(220f, 220f) * Main.rand.NextFloat(0.55f, 1.05f) * (1.15f - progress * 0.45f);
                Dust d = Dust.NewDustPerfect(
                    NPC.Center + offset,
                    i % 2 == 0 ? DustID.CrimsonTorch : DustID.PurpleTorch,
                    -offset / 12f,
                    Alpha: 35,
                    Scale: Main.rand.NextFloat(1.3f, 2.2f)
                );
                d.noGravity = true;
            }

            if (Main.rand.NextBool(2))
            {
                float destRad = _teleportMode == BossTeleportMode.Phase1SanctumNova ? 210f : 140f;
                Vector2 destOff = Main.rand.NextVector2CircularEdge(destRad, destRad);
                Dust d = Dust.NewDustPerfect(
                    _teleportDestPos + destOff,
                    _teleportMode == BossTeleportMode.Phase1SanctumNova ? DustID.CrimsonTorch : DustID.GoldFlame,
                    -destOff / 14f,
                    Alpha: 40,
                    Scale: Main.rand.NextFloat(1.2f, 2.0f)
                );
                d.noGravity = true;
            }
        }

        if (_teleportWindupTicks == 0)
        {
            BossTeleportMode executedMode = _teleportMode;
            _teleportMode = BossTeleportMode.None;
            Vector2 departurePos = NPC.Center;

            EffectDrawing.SpawnParallaxNeedleWave(departurePos, 24, 9f, 22f, Visuals.HexViolet, Visuals.BlindingCore, lengthScale: 1.05f);
            EffectDrawing.SpawnHoleCollapseLasers(departurePos, 8, 130f, 300f, minLife: 16, maxLife: 26);

            NPC.Center = _teleportDestPos;
            NPC.velocity = executedMode == BossTeleportMode.Phase2Standard
                ? (target.Center - NPC.Center).SafeNormalize(Vector2.UnitY) * 6f
                : Vector2.Zero;
            NPC.netUpdate = true;

            EffectDrawing.SpawnParallaxNeedleWave(NPC.Center, 34, 10f, 26f, Visuals.ScarletEmission, Visuals.BlindingCore, lengthScale: 1.25f);
            EffectDrawing.SpawnParallaxNeedleWave(NPC.Center, 18, 6f, 16f, Visuals.MoltenGold, Visuals.BlindingCore, lengthScale: 0.95f);
            PulseCamera(NPC.Center, Vector2.UnitY, executedMode == BossTeleportMode.Phase1SanctumNova ? 18f : 13f, 13f, 18);

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                GrandMasterTransientVfx.SpawnBlackHoleBurst(NPC.GetSource_FromAI(), departurePos, scale: 0.95f);
                GrandMasterTransientVfx.SpawnDimensionalTear(NPC.GetSource_FromAI(), NPC.Center, MathHelper.PiOver2);
                GrandMasterTransientVfx.SpawnRunicCastHalo(NPC.GetSource_FromAI(), NPC.Center, GrandMasterCastWord.Void, radiusPx: 175f);
            }

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.15f, Volume = 1.0f }, NPC.Center);
                ScreenPostProcessSystem.RequestSoftScreenFlash(Visuals.ScarletEmission, peakAlpha: 0.28f, fadeInTicks: 2, fadeOutTicks: 16, worldCenter: NPC.Center);
                ScreenPostProcessSystem.TriggerFisheye(NPC.Center, strength: -0.34f, radius: 0.78f, decay: 0.12f);

                for (int i = 0; i < 28; i++)
                {
                    Vector2 dir = Main.rand.NextVector2Unit();
                    Dust d = Dust.NewDustPerfect(
                        NPC.Center + dir * Main.rand.NextFloat(8f, 36f),
                        i % 3 == 0 ? DustID.GoldFlame : DustID.CrimsonTorch,
                        dir * Main.rand.NextFloat(6f, 18f),
                        Alpha: 25,
                        Scale: Main.rand.NextFloat(1.4f, 2.4f)
                    );
                    d.noGravity = true;
                }
            }

            switch (executedMode)
            {
                case BossTeleportMode.Phase1EdgeLaser:
                    SpawnPhase1TrackingEyeBeam(target);
                    break;
                case BossTeleportMode.Phase1SanctumNova:
                    TriggerPhase1SanctumNova(target);
                    break;
                case BossTeleportMode.Phase1Reposition:
                    break;
                default:
                    SpawnClosingHexCircle(target.Center);
                    FireLevitatingNeedleArc(target, count: 8);
                    break;
            }
        }
    }
    private void SpawnTwinOrbitals(bool spawnDeathOnly)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        int deathType = ModContent.ProjectileType<GrandMasterDeathOrb>();
        for (int i = 0; i < _orbProfile.DeathOrbCount; i++)
            Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, Vector2.Zero, deathType, 0, 0f, Main.myPlayer, NPC.whoAmI, i);

        if (spawnDeathOnly)
            return;

        int bloodType = ModContent.ProjectileType<GrandMasterBloodOrb>();
        for (int i = 0; i < _orbProfile.BloodOrbCount; i++)
            Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, Vector2.Zero, bloodType, GetScaledProjectileDamage(1.35f), 0f, Main.myPlayer, NPC.whoAmI, i);
    }

    private void SpawnClosingHexCircle(Vector2 center, bool isTrail = false)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        Projectile.NewProjectile(
            NPC.GetSource_FromAI(),
            center,
            Vector2.Zero,
            ModContent.ProjectileType<ClosingHexCircleProjectile>(),
            isTrail ? GetScaledProjectileDamage(0.95f) : GetScaledProjectileDamage(1.15f),
            0f,
            Main.myPlayer,
            ai0: NPC.whoAmI,
            ai1: _orbProfile.HexRadiusMultiplier,
            ai2: isTrail ? 1f : 0f
        );
    }
    private void FireAlchemicalFireballs(Player target, int? forcedCount = null)
    {
        PlayOneShotAnimation(BossAnimState.HandCast);
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        int damage = GetScaledProjectileDamage(1.30f);
        int count = forcedCount ?? Phase1FireballCount;

        for (int i = 0; i < count; i++)
        {
            Vector2 spawnPos = GetOrbSpawnPosition(i);
            Vector2 toTarget = (target.Center - spawnPos).SafeNormalize(Vector2.UnitY);
            float spread = count == 2
                ? (i == 0 ? -0.78f : 0.78f)
                : MathHelper.Lerp(-1.05f, 1.05f, i / (float)(count - 1));

            Vector2 launchVel = toTarget.RotatedBy(spread) * 8.6f;
            int fuseTicks = 234 + i * 120;
            GrandMasterTransientVfx.SpawnRunicCastHalo(NPC.GetSource_FromAI(), spawnPos, GrandMasterCastWord.Ignite, radiusPx: 78f, rotation: toTarget.ToRotation());
            Projectile.NewProjectile(
                NPC.GetSource_FromAI(),
                spawnPos,
                launchVel,
                ModContent.ProjectileType<GrandMasterAlchemicalFireball>(),
                damage,
                0f,
                Main.myPlayer,
                ai0: target.whoAmI,
                ai1: fuseTicks,
                ai2: _orbProfile.OrbCount
            );
        }

        if (!Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item73, NPC.Center);
    }

    private void FirePhasingDuplicatingVolley(Player target, int count)
    {
        PlayOneShotAnimation(BossAnimState.HandCast);
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        Vector2 baseDir = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitY);
        float speed = 8.6f * _orbProfile.ProjectileSpeedMultiplier;

        for (int i = 0; i < count; i++)
        {
            float spread = MathHelper.Lerp(-0.62f, 0.62f, count == 1 ? 0.5f : i / (float)(count - 1));
            GrandMasterTransientVfx.SpawnBlackHoleSpawn(NPC.GetSource_FromAI(), NPC.Center, scale: 1.05f);
            Projectile.NewProjectile(
                NPC.GetSource_FromAI(),
                NPC.Center,
                baseDir.RotatedBy(spread) * speed,
                ModContent.ProjectileType<PhasingDuplicatingSphere>(),
                GetScaledProjectileDamage(1.0f),
                0f,
                Main.myPlayer,
                ai0: _orbProfile.OrbCount
            );
        }
    }

    private void FireArcaneNeedleFan(Player target, int count, float spreadRadians)
    {
        PlayOneShotAnimation(BossAnimState.HandCast);
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        Vector2 baseDir = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitY);
        float speed = 11.2f * _orbProfile.ProjectileSpeedMultiplier;
        GrandMasterTransientVfx.SpawnArcaneCastBurst(NPC.GetSource_FromAI(), NPC.Center, baseDir.ToRotation(), scale: 1.15f);
        for (int i = 0; i < count; i++)
        {
            float t = count == 1 ? 0.5f : i / (float)(count - 1);
            float angle = MathHelper.Lerp(-spreadRadians * 0.5f, spreadRadians * 0.5f, t);
            Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, baseDir.RotatedBy(angle) * speed, ModContent.ProjectileType<GrandMasterArcaneNeedle>(), GetScaledProjectileDamage(0.95f), 0f, Main.myPlayer);
        }
    }

    private void FireRingWithSafeGap(Vector2 origin, int count, int gapCount, float offsetAngle, float speed)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        int safeStart = Main.rand.Next(0, count);
        for (int i = 0; i < count; i++)
        {
            int dist = (i - safeStart + count) % count;
            if (dist < gapCount)
                continue;

            float angle = offsetAngle + i * (MathHelper.TwoPi / count);
            Projectile.NewProjectile(NPC.GetSource_FromAI(), origin, angle.ToRotationVector2() * speed, ModContent.ProjectileType<GrandMasterArcaneNeedle>(), GetScaledProjectileDamage(1.0f), 0f, Main.myPlayer);
        }
    }

    private void SpawnRefractedPrismNodes(Player target)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        for (int i = 0; i < 3; i++)
        {
            float angle = MathHelper.Lerp(-1.1f, 1.1f, i / 2f) + MathHelper.PiOver2;
            Vector2 nodePos = target.Center + angle.ToRotationVector2() * 340f;
            Projectile.NewProjectile(NPC.GetSource_FromAI(), nodePos, Vector2.Zero, ModContent.ProjectileType<RefractedPrismNode>(), GetScaledProjectileDamage(1.05f), 0f, Main.myPlayer, target.whoAmI);
        }
    }

    private void SpawnCrimsonDelugePillars(Player target)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        for (int i = -1; i <= 1; i++)
        {
            // Спавним базу столба ниже игрока, чтобы DrawGodRayPillar тянулся вверх через весь экран
            Vector2 basePos = target.Center + new Vector2(i * 420f, 480f);
            float driftDir = i == 0 ? (Main.rand.NextBool() ? 1f : -1f) : -Math.Sign(i);
            Projectile.NewProjectile(NPC.GetSource_FromAI(), basePos, new Vector2(driftDir * 1.6f, 0f), ModContent.ProjectileType<AlchemicalDelugePillar>(), GetScaledProjectileDamage(1.15f), 0f, Main.myPlayer);
        }
    }

    private void FireBloodTentacleLashes(Player target, int count)
    {
        PlayOneShotAnimation(BossAnimState.HandCast);
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        Vector2 baseDir = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitY);
        for (int i = 0; i < count; i++)
        {
            float spread = MathHelper.Lerp(-0.75f, 0.75f, count == 1 ? 0.5f : i / (float)(count - 1));
            Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, baseDir.RotatedBy(spread), ModContent.ProjectileType<BloodTentacleWhipProjectile>(), GetScaledProjectileDamage(1.10f), 0f, Main.myPlayer, Main.rand.NextFloat(100f));
        }
    }

    private void SpawnTwinClones()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        for (int side = -1; side <= 1; side += 2)
            Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center + new Vector2(side * 460f, 80f), Vector2.Zero, ModContent.ProjectileType<SunkenConclaveCloneProjectile>(), GetScaledProjectileDamage(1.05f), 0f, Main.myPlayer, NPC.whoAmI, side);
    }

    public void NotifyDeathOrbShattered(Vector2 orbPos)
    {
        PlayOneShotAnimation(BossAnimState.OrbBreak);
        _fractureStanceTimer = 24;

        if (!Main.dedServ)
            SoundEngine.PlaySound(SoundID.Shatter, orbPos);

        PulseCamera(orbPos, Vector2.UnitY, 9f, 10f, 15);
        EffectDrawing.SpawnParallaxNeedleWave(orbPos, 14, 7f, 15f, Visuals.HexViolet, Visuals.BlindingCore);

        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            GrandMasterTransientVfx.SpawnDimensionalTear(NPC.GetSource_FromAI(), orbPos, Main.rand.NextFloat(MathHelper.TwoPi));
            GrandMasterTransientVfx.SpawnOrbShatter(NPC.GetSource_FromAI(), orbPos);
        }

        if (CountOwnedProjectiles(ModContent.ProjectileType<GrandMasterDeathOrb>()) <= 1)
            BroadcastLine("You shatter the outer lattice, blind to what the final transmutation cost.", Visuals.HexViolet);
    }

    private int CountOwnedProjectiles(int projType)
    {
        int count = 0;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.type == projType && (int)p.ai[0] == NPC.whoAmI)
                count++;
        }
        return count;
    }

    private int ScaledTicks(int baseTicks) => Math.Max(20, (int)(baseTicks * _orbProfile.CooldownMultiplier));

    private int GetScaledProjectileDamage(float multiplier)
    {
        int raw = (int)(Balance.BaseProjectileDamage * multiplier * (1f + _orbProfile.OrbCount * 0.02f));
        return Math.Max(20, raw / 2);
    }

    #endregion

    #region Урон и рендер

    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
    {
        if (IsInvulnerablePhase)
        {
            modifiers.FinalDamage *= 0f;
            modifiers.DisableCrit();
            return;
        }

        if (CountOwnedProjectiles(ModContent.ProjectileType<GrandMasterDeathOrb>()) > 0)
            modifiers.FinalDamage *= Balance.WardDamageMultiplier;

        // Анти-DPS-скип (Calamity / Infernum / Fargo's):
        // 1) Ни один одиночный удар не снимает больше 4.5% от lifeMax
        // 2) Урон не пробивает минимальный порог HP текущей фазы
        int minLife = GetMinimumAllowedLife();
        int maxSingleHit = Math.Max(1, (int)(NPC.lifeMax * 0.045f));

        modifiers.ModifyHitInfo += (ref NPC.HitInfo hit) =>
        {
            if (hit.Damage > maxSingleHit)
                hit.Damage = maxSingleHit;

            int allowedDamage = Math.Max(0, NPC.life - minLife);
            if (allowedDamage <= 0)
            {
                hit.Damage = 0;
                hit.Crit = false;
            }
            else if (hit.Damage > allowedDamage)
            {
                hit.Damage = allowedDamage;
            }
        };
    }

    public override bool CheckDead()
    {
        // Защита от скипа фаз и прямого обнуления HP модами до полного прохождения Фазы 3
        if (!_phase2Announced || !_ultimate2Triggered || !_phase3AllAttacksCompleted)
        {
            NPC.life = Math.Max(2, GetMinimumAllowedLife());
            NPC.netUpdate = true;
            return false;
        }

        if (!_desperateTriggered)
        {
            EnterDesperatePhase();
            return false;
        }

        if (!_readyToDie)
        {
            NPC.life = 1;
            NPC.dontTakeDamage = true;
            return false;
        }

        return true;
    }

    public override void FindFrame(int frameHeight)
{
    if (Main.npcFrameCount[Type] <= 1)
    {
        NPC.frame.Y = 0;
        return;
    }

    BossAnimState baseState = _tentacleArenaTimer > 0 || _arbiterCirclesRemaining > 0 || _phase1ActionLockTicks > 0
        ? BossAnimState.SealChannel
        : _state switch
    {
        BossPhaseState.IntroRitual
            or BossPhaseState.Phase2Transition_AlchemicalRings
            or BossPhaseState.Phase25_SunkenConclave
            or BossPhaseState.Ultimate1_SauvanYdin
            or BossPhaseState.Ultimate2_ThousandEyes
            or BossPhaseState.Desperate_AstrolabeCollapse
            or BossPhaseState.Desperate_SaltApotheosis => BossAnimState.SealChannel,
        _ => BossAnimState.Idle
    };

    StepAnimation(baseState, frameHeight);
}

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        // Финальная детонация сверхновой
        if (_state == BossPhaseState.DeathSupernova)
        {
            float power = _orbProfile.UnlocksSaltApotheosis ? 1.45f : 1.15f;
            EffectDrawing.DrawSupernovaDetonationVisuals(spriteBatch, NPC.Center, _stateTimer, DeathSupernovaDuration, 360f, power);
            EffectDrawing.DrawSupernovaCrispStar(spriteBatch, NPC.Center, _stateTimer, power);
            return false;
        }
        if (_state == BossPhaseState.Desperate_SaltApotheosis)
            return false;

        Texture2D texture = TextureAssets.Npc[Type].Value;
        if (!_glowChecked)
        {
            _glowChecked = true;
            string glowPath = $"{Texture}_Glow";
            if (ModContent.HasAsset(glowPath))
                _glowTexture = ModContent.Request<Texture2D>(glowPath, AssetRequestMode.ImmediateLoad);
        }

        Vector2 drawCenter = NPC.Center - screenPos;
        Vector2 origin = NPC.frame.Size() * 0.5f;
        Vector2 scale = new(Visuals.DrawScale);
        int activeTpTotal = _teleportMode switch
        {   
            BossTeleportMode.Phase1Reposition => 32,
            BossTeleportMode.Phase1EdgeLaser   => 48,
            BossTeleportMode.Phase1SanctumNova => 56,
            _                                  => TeleportWindupDuration
        };
        float teleportT = _teleportWindupTicks > 0 ? 1f - _teleportWindupTicks / (float)activeTpTotal : 0f;
        float time = Main.GlobalTimeWrappedHourly;

        float introAlpha = _state == BossPhaseState.IntroRitual
            ? MathHelper.Clamp((_stateTimer - 45f) / 70f, 0f, 1f)
            : 1f;

        bool isDesperate = _state is BossPhaseState.Desperate_AstrolabeCollapse or BossPhaseState.Desperate_SaltApotheosis;

        // 1. Разлом пространства в начале появления (0..1.6 сек)
        if (_state == BossPhaseState.IntroRitual && _stateTimer < 110)
        {
            float open = MathF.Sin(Math.Clamp(_stateTimer / 110f, 0f, 1f) * MathHelper.Pi);
            EffectDrawing.DrawDimensionalTear(
                worldCenter: NPC.Center,
                rotation: MathHelper.PiOver2,
                lengthPx: 420f,
                widthPx: 140f,
                openProgress: open,
                seed: 7.3f,
                abyssColor: Visuals.ObsidianShadow,
                nebulaColor: Visuals.ArterialCrimson,
                rimColor: Visuals.ScarletEmission,
                intensity: 1.25f
            );
        }

        // 2. Эволюционирующая фоновая печать
        EffectDrawing.DrawBossBackdropSanctum(spriteBatch, NPC.Center, _sanctumRotation, _orbProfile.OrbCount, introAlpha, isDesperate);

        // 3. Вихрь втягивания Сфер Аксиом в шлем во время появления
        if (_state == BossPhaseState.IntroRitual && _orbProfile.OrbCount > 0 && _stateTimer >= 65 && _stateTimer <= 145)
        {
            float absorbT = (_stateTimer - 65f) / 80f;
            float radius = MathHelper.Lerp(210f, 18f, absorbT * absorbT);
            Vector2 helmScreen = (NPC.Center + new Vector2(0f, -40f)) - screenPos;

            EffectDrawing.DrawVortexSuctionArms(
                sb: spriteBatch,
                centerScreen: helmScreen,
                time: time * 1.8f,
                armCount: Math.Clamp(_orbProfile.OrbCount, 3, 11),
                outerRadiusPx: radius,
                innerRadiusPx: 6f,
                darkColor: Visuals.ObsidianShadow,
                glowColor: Visuals.MoltenGold,
                coreColor: Visuals.BlindingCore,
                opacity: MathF.Sin(absorbT * MathHelper.Pi)
            );
        }
        // 3b. Эффект всасывания за 1 сек до телепортации + разлом в точке появления
        if (_teleportWindupTicks > 0)
        {
            float tpCurve = teleportT * teleportT;
            Texture2D shockTex = EffectDrawing.SoftShockwaveRing;

            // Всасывание вокруг босса
            EffectDrawing.DrawAccretionVortex(
                worldCenter: NPC.Center,
                diameterPx: MathHelper.Lerp(290f, 75f, tpCurve),
                intensity: 1.0f + teleportT * 0.95f,
                suctionSpeed: 5.5f + teleportT * 7.5f,
                darkColor: Visuals.ObsidianShadow,
                primaryColor: Visuals.ScarletEmission,
                coreColor: Visuals.MoltenGold
            );

            EffectDrawing.DrawVortexSuctionArms(
                sb: spriteBatch,
                centerScreen: drawCenter,
                time: time * (4.2f + teleportT * 5.0f),
                armCount: 6,
                outerRadiusPx: MathHelper.Lerp(260f, 32f, tpCurve),
                innerRadiusPx: 8f,
                twistRadians: 3.1f,
                maxThicknessPx: 8.5f,
                darkColor: Visuals.ObsidianShadow,
                glowColor: Visuals.ScarletEmission,
                coreColor: Visuals.BlindingCore,
                opacity: 0.92f * Math.Clamp(teleportT * 2.5f, 0f, 1f)
            );

            spriteBatch.Draw(
                shockTex,
                drawCenter,
                null,
                EffectDrawing.Emission(Visuals.BlindingCore, 0.85f * teleportT),
                -time * 5f,
                shockTex.Size() * 0.5f,
                MathHelper.Lerp(320f, 24f, tpCurve) / shockTex.Width,
                SpriteEffects.None,
                0f
            );

            // Разлом и рунический маркер в точке будущего появления
            Vector2 destScreen = _teleportDestPos - screenPos;
       if (_teleportMode == BossTeleportMode.Phase1SanctumNova)
       {
           // Тот самый алхимический круг босса, перенесённый на позицию игрока + кольцо радиуса взрыва
           EffectDrawing.DrawBossBackdropSanctum(
               spriteBatch,
               _teleportDestPos,
               _sanctumRotation * 1.8f,
               _orbProfile.OrbCount,
               Math.Clamp(teleportT * 1.35f, 0f, 1f),
               isDesperate: false
           );
           EffectDrawing.DrawExactHazardRing(
               sb: spriteBatch,
               worldCenter: _teleportDestPos,
               radiusPx: 210f,
               halfThicknessPx: 5.5f,
               rotation: time * 1.4f,
               alpha: 0.45f + 0.55f * teleportT,
               armed: teleportT > 0.72f,
               darkColor: Visuals.ObsidianShadow,
               primaryColor: Visuals.ScarletEmission,
               accentColor: Visuals.MoltenGold
           );
           EffectDrawing.DrawExactHazardRing(
               sb: spriteBatch,
               worldCenter: _teleportDestPos,
               radiusPx: MathHelper.Lerp(210f, 16f, tpCurve),
               halfThicknessPx: 3.2f,
               rotation: -time * 2.2f,
               alpha: 0.40f + 0.60f * teleportT,
               armed: false,
               darkColor: Visuals.ObsidianShadow,
               primaryColor: Visuals.MoltenGold,
               accentColor: Visuals.BlindingCore
           );
       }
       else
       {
           EffectDrawing.DrawDimensionalTear(
               worldCenter: _teleportDestPos,
               rotation: MathHelper.PiOver2,
               lengthPx: MathHelper.Lerp(90f, 340f, teleportT),
               widthPx: MathHelper.Lerp(28f, 115f, teleportT),
               openProgress: teleportT,
               seed: 13.7f,
               abyssColor: Visuals.ObsidianShadow,
               nebulaColor: Visuals.ArterialCrimson,
               rimColor: Visuals.MoltenGold,
               intensity: 1.15f + teleportT * 0.5f
           );

           EffectDrawing.DrawRunicArc(
               sb: spriteBatch,
               screenCenter: destScreen,
               word: _teleportMode == BossTeleportMode.Phase1EdgeLaser ? "GAZE " : "SHIFT ",
               radiusPx: MathHelper.Lerp(135f, 72f, tpCurve),
               centerAngle: time * 2.4f,
               glyphSizePx: 22f,
               thicknessPx: 3.4f,
               darkColor: Visuals.ObsidianShadow,
               glowColor: Visuals.ScarletEmission,
               coreColor: Visuals.MoltenGold,
               opacity: 0.88f * teleportT
           );
       }
        }

        // 4. Остаточные силуэты (встроенный буфер EffectDrawing.AfterimageBuffer)
        if (introAlpha >= 0.99f)
        {
            _afterimages.Draw(
                sb: spriteBatch,
                texture: texture,
                origin: origin,
                darkColor: Visuals.ObsidianShadow,
                primaryColor: Visuals.ArterialCrimson,
                coreColor: Visuals.ScarletEmission,
                maxAgeSeconds: 0.28f,
                opacity: 0.52f
            );
        }

        // 5. Основной спрайт с растворением (точная сигнатура без SpriteBatch и с Vector2 scale)
        float erosion = _state == BossPhaseState.IntroRitual
            ? 1f - introAlpha
            : MathHelper.Lerp(0.19f, 0.92f, teleportT * teleportT);
        EffectDrawing.DrawErosionDissolve(
            texture: texture,
            screenPos: drawCenter,
            sourceRect: NPC.frame,
            baseTint: drawColor * introAlpha,
            rotation: NPC.rotation,
            origin: origin,
            scale: scale,
            dissolveProgress: erosion,
            edgeColor: Visuals.ScarletEmission,
            coreColor: Visuals.BlindingCore,
            noiseScale: 44f,
            effects: CurrentSpriteEffects
        );

        // 6. Маска свечения (белые глаза на капюшоне/балахоне)
        if (_glowTexture is { IsLoaded: true })
        {
            float pulse = 0.85f + 0.15f * MathF.Sin(time * 7.2f);
            spriteBatch.Draw(
                _glowTexture.Value,
                drawCenter,
                NPC.frame,
                EffectDrawing.Emission(Visuals.BlindingCore, pulse * introAlpha),
                NPC.rotation,
                origin,
                scale,
                CurrentSpriteEffects,
                0f
            );
        }

        return false;
    }

    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        TinkerWandCrossMod.EnsureInitialized();

        // 1–2 Запретных гримуара со 100% шансом
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<MestariForbiddenGrimoire>(), 1, 1, 2));

        // Codex 33-й Сферы: 25% с Calamity (основной фарм дальше на DoG/Yharon), 50% без Calamity
        npcLoot.Add(ItemDropRule.Common(
            ModContent.ItemType<CodexOfThe33rdOrb>(),
            TinkerWandCrossMod.HasCalamity ? 4 : 2
        ));

        // Гарантированно 1 из 4 культовых корпусов палочек
        npcLoot.Add(ItemDropRule.OneFromOptions(1,
            ModContent.ItemType<WandOfSwiftness>(),
            ModContent.ItemType<WandOfMultitudes>(),
            ModContent.ItemType<WandOfDestruction>(),
            ModContent.ItemType<SauvanYdinWand>()
        ));
    }

    public override void BossLoot(ref string name, ref int potionType)
    {
        potionType = ItemID.GreaterHealingPotion;
        
    }
    #endregion
}