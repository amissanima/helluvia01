#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using helluvia01.Content.Graphics;
using helluvia01.Content.Mechanics.StarVessel;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.SapphireArbiter.Attacks;

/// <summary>
/// ПЕРЕХОДНАЯ АТАКА В ФАЗУ 2 (4 акта):
///  • АКТ 1 (8с / 480 тиков): Axiom встаёт в центр арены; Act1RayCount (28) лазеров уложены В УПОР друг к другу,
///    образуя единый небольшой коридор (~46°), кружащийся по оси вокруг Axiom + веера игл каждую 1с по коридору!
///  • АКТ 2 (7.5с / 450 тиков): Белые и красные иглы летят круговыми дугами по ВСЕЙ арене симметрично (-10% кол-ва).
///  • АКТ 3 (8.5с / 510 тиков): Вращающийся квадрат-клетка (+15% размер, +10% скорость, дамажащие края,
///    плавное инерционное изменение направления!) + баллистические иглы сверху (падают чутка медленнее!).
///  • АКТ 4 (10с / 600 тиков): Сверхбыстрые диагональные слалом-лазеры (+50% скорости) + 3D-параллакс по бокам.
/// </summary>
public sealed class Phase2TransitionAttack : IAxiomAttack
{
    public enum TransitionAct : byte
    {
        Act1_NineStaggeredLasers  = 1,
        Act2_OrbitalDualNeedles   = 2,
        Act3_MovingCageBallistics = 3,
        Act4_FastSlalom3DParallax = 4
    }

    private const int Act1DurationTicks = 480; // 8.0с
    private const int Act2DurationTicks = 450; // 7.5с
    private const int Act3DurationTicks = 510; // 8.5с
    private const int Act4DurationTicks = 600; // 10.0с

    // --- АКТ 1: Плотно уложенные в упор лазеры -> единый небольшой вращающийся коридор вокруг оси Axiom ---
    private const int Act1RayCount = 28;
    private const int Act1TelegraphTicks = 38;
    private const float Act1HubExclusionRadiusPx = 104f; // Не даёт сидеть прямо в центре на оси босса
    private const float Act1CorridorHalfAngleRad = 0.4014f; // ~23° в каждую сторону -> чёткий коридор 46°!
    private const float Act1LaserMaxReachPx = 2150f;

    private float _corridorAngle;
    private float _corridorAngularVel;
    private float _fanOffsetAngle;

    // --- ИГЛЫ (Акты 1, 2 и 3) ---
    private struct TransNeedle
    {
        public bool Active;
        public Vector2 Position;
        public Vector2 Velocity;
        public float Rotation;
        public float CurveAngularVel;
        public float GravityY;
        public float MaxFallSpeed;
        public float LengthPx;
        public float WidthPx;
        public byte ColorMode; // 0 = Crimson, 1 = White, 2 = Imperial Gold (Parryable)
        public bool Parried;
        public int ParriedAge;
        public float Seed01;
        public float Heat01;
    }

    private const int MaxNeedles = 560;
    private readonly TransNeedle[] _needles = new TransNeedle[MaxNeedles];

    // --- АКТ 3: ВРАЩАЮЩИЙСЯ КВАДРАТ-КЛЕТКА С ПЛАВНОЙ ИНЕРЦИЕЙ СМЕНЫ НАПРАВЛЕНИЯ ---
    private const float CageTargetHalfSizePx = 156f; // 312×312 px
    private Vector2 _cageCenterWorld;
    private Vector2 _cageVelocity;
    private Vector2 _cageStartAnchorWorld;
    private float _cageHalfSizePx = 380f;
    private float _cageRotation;
    private bool _cageLocked;

    // --- АКТ 4: СВЕРХБЫСТРЫЕ СЛАЛОМ-ЛАЗЕРЫ + 3D-ПАРАЛЛАКС ПО БОКАМ ---
    private struct SlalomBeam
    {
        public bool Active;
        public bool FromLeftSide;
        public float TipY;
        public float SlopeDy;
        public float TipGapX;
        public float FallSpeed;
        public float HalfWidthPx;
    }

    private const int MaxSlalomBeams = 28;
    private readonly SlalomBeam[] _slalomBeams = new SlalomBeam[MaxSlalomBeams];
    private float _slalomSpawnAccumPx;
    private int _slalomPairIdx;
    private Vector2 _playerParallaxNorm;

    private Rectangle _arena;
    private StarBossOrbProfile _orbs;
    private AxiomPhaseTuning _phase;
    private int _damage;
    private int _bossNpcIndex;

    private TransitionAct _act = TransitionAct.Act1_NineStaggeredLasers;
    private int _actTimer;
    private Vector2 _bossOriginWorld;
    private float _spawnAccum;
    private int _act2ShotCounter;
    private int _parryRollCounter;
    private int _parryIssuedCounter;
    private int _healsSpawnedThisAttack;
    private float _castRingProgress = 1f;
    private Vector2 _castRingOrigin;
    private float _actFlashPulse;

    public bool IsFinished { get; private set; }
    public TransitionAct CurrentAct => _act;

    internal static int PendingStartAct = 1;

    public void Begin(Rectangle arena, StarBossOrbProfile orbs, AxiomPhaseTuning phase, int baseDamage, int bossNpcIndex)
    {
        Clear();
        _arena = arena;
        _orbs = orbs;
        _phase = phase;
        _damage = baseDamage;
        _bossNpcIndex = bossNpcIndex;
        _bossOriginWorld = arena.Center.ToVector2();

        TransitionAct startAct = PendingStartAct is >= 1 and <= 4
            ? (TransitionAct)PendingStartAct
            : TransitionAct.Act1_NineStaggeredLasers;
        PendingStartAct = 1;

        EnterAct(startAct, Main.LocalPlayer, _bossOriginWorld, _ => { });
        IsFinished = false;
    }

    public void Clear()
    {
        for (int i = 0; i < MaxNeedles; i++) _needles[i].Active = false;
        for (int i = 0; i < MaxSlalomBeams; i++) _slalomBeams[i].Active = false;
        _actTimer = 0;
        _spawnAccum = 0f;
        _act2ShotCounter = 0;
        _parryRollCounter = 0;
        _parryIssuedCounter = 0;
        _healsSpawnedThisAttack = 0;
        _corridorAngle = MathHelper.PiOver2;
        _corridorAngularVel = 0f;
        _cageLocked = false;
        _cageHalfSizePx = 380f;
        _cageRotation = 0f;
        _cageVelocity = Vector2.Zero;
        _slalomSpawnAccumPx = 0f;
        _slalomPairIdx = 0;
        _castRingProgress = 1f;
        _actFlashPulse = 0f;
        IsFinished = false;
    }

    public bool TryGetCustomArenaObb(out Vector2 centerWorld, out Vector2 halfExtentsPx, out float rotationRad)
    {
        if (_act == TransitionAct.Act3_MovingCageBallistics && _cageLocked)
        {
            centerWorld = _cageCenterWorld;
            halfExtentsPx = new Vector2(_cageHalfSizePx, _cageHalfSizePx);
            rotationRad = _cageRotation;
            return true;
        }

        centerWorld = Vector2.Zero;
        halfExtentsPx = Vector2.Zero;
        rotationRad = 0f;
        return false;
    }

    public Vector2 ResolveBossTargetPosition(int tick, Rectangle liveArena) =>
        _act switch
        {
            // В Акте 1 Axiom стоит строго в центре, чтобы коридор полноценно кружился на 360° вокруг его оси!
            TransitionAct.Act1_NineStaggeredLasers => liveArena.Center.ToVector2(),
            TransitionAct.Act3_MovingCageBallistics => new Vector2(liveArena.Center.X + MathF.Sin(_actTimer * 0.025f) * 180f, liveArena.Top + 92f),
            _ => new Vector2(liveArena.Center.X, liveArena.Top + 74f)
        };

    private void EnterAct(TransitionAct nextAct, Player target, Vector2 bossCenter, Action<float> pulseBossCast)
    {
        for (int i = 0; i < MaxNeedles; i++) _needles[i].Active = false;
        for (int i = 0; i < MaxSlalomBeams; i++) _slalomBeams[i].Active = false;

        _act = nextAct;
        _actTimer = 0;
        _spawnAccum = 0f;
        _act2ShotCounter = 0;
        _cageLocked = false;
        _cageVelocity = Vector2.Zero;
        _castRingProgress = 0f;
        _castRingOrigin = bossCenter;
        _actFlashPulse = 1f;
        pulseBossCast(1.0f);

        if (nextAct == TransitionAct.Act1_NineStaggeredLasers)
        {
            _fanOffsetAngle = 0f;
            // Наводим стартовый угол коридора прямо на игрока относительно центра арены — никаких дешёвых попаданий на старте!
            Vector2 center = _arena.Center.ToVector2();
            Vector2 toPlayer = (target.active && !target.dead) ? (target.Center - center) : Vector2.UnitY;
            _corridorAngle = toPlayer.LengthSquared() > 256f ? toPlayer.ToRotation() : MathHelper.PiOver2;
            _corridorAngularVel = 0.0205f * (1f + (_orbs.ProjectileSpeedMult - 1f) * 0.25f) * _phase.SpeedMult;
        }
        else if (nextAct == TransitionAct.Act3_MovingCageBallistics)
        {
            float pad = CageTargetHalfSizePx * 1.42f + 24f;
            Vector2 initial = target.active && !target.dead ? target.Center : _arena.Center.ToVector2();
            initial.X = Math.Clamp(initial.X, _arena.Left + pad, _arena.Right - pad);
            initial.Y = Math.Clamp(initial.Y, _arena.Top + pad + 40f, _arena.Bottom - pad);

            _cageCenterWorld = initial;
            _cageStartAnchorWorld = initial;
            _cageVelocity = Vector2.Zero;
            _cageHalfSizePx = 330f;
            _cageRotation = 0f;
            _cageLocked = true;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.18f, Volume = 0.72f }, initial);
                ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(245, 36, 82), 0.14f, 2, 16, initial);
            }
        }
        else if (nextAct == TransitionAct.Act4_FastSlalom3DParallax)
        {
            _slalomSpawnAccumPx = 0f;
            _slalomPairIdx = 0;
            SpawnNextSlalomBeam(_arena.Top + 110f);
        }

        if (!Main.dedServ && nextAct != TransitionAct.Act1_NineStaggeredLasers)
        {
            StarVesselArenaSystem.TriggerChoreographyPixelSort(
                _arena.Center.ToVector2(),
                strength: 0.85f,
                angle: 0f,
                threshold: 0.14f,
                streakLength: 0.16f,
                decay: 0.18f,
                bridgeDurationTicks: 18
            );
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.25f, Volume = 0.72f }, _arena.Center.ToVector2());
        }
    }

    public void Update(int tick, Rectangle liveArena, Player target, Vector2 bossCenter, Action<float> pulseBossCast)
    {
        _arena = liveArena;
        _bossOriginWorld = bossCenter;
        _actTimer++;

        if (target.active)
        {
            Vector2 rawNorm = new(
                Math.Clamp((target.Center.X - liveArena.Center.X) / Math.Max(1f, liveArena.Width * 0.5f), -1f, 1f),
                Math.Clamp((target.Center.Y - liveArena.Center.Y) / Math.Max(1f, liveArena.Height * 0.5f), -1f, 1f)
            );
            _playerParallaxNorm = Vector2.Lerp(_playerParallaxNorm, rawNorm, 0.16f);
        }

        if (_castRingProgress < 1f)
            _castRingProgress = Math.Min(1f, _castRingProgress + 0.045f);
        if (_actFlashPulse > 0f)
            _actFlashPulse = Math.Max(0f, _actFlashPulse - 0.045f);

        switch (_act)
        {
            case TransitionAct.Act1_NineStaggeredLasers:
                UpdateAct1_RotatingLaserCorridor(bossCenter, pulseBossCast);
                if (_actTimer >= Act1DurationTicks)
                    EnterAct(TransitionAct.Act2_OrbitalDualNeedles, target, bossCenter, pulseBossCast);
                break;

            case TransitionAct.Act2_OrbitalDualNeedles:
                UpdateAct2_OrbitalDualNeedles(bossCenter, pulseBossCast);
                if (_actTimer >= Act2DurationTicks)
                    EnterAct(TransitionAct.Act3_MovingCageBallistics, target, bossCenter, pulseBossCast);
                break;

            case TransitionAct.Act3_MovingCageBallistics:
                UpdateAct3_MovingCageBallistics(target, bossCenter, pulseBossCast);
                if (_actTimer >= Act3DurationTicks)
                    EnterAct(TransitionAct.Act4_FastSlalom3DParallax, target, bossCenter, pulseBossCast);
                break;

            case TransitionAct.Act4_FastSlalom3DParallax:
                UpdateAct4_FastSlalom3DParallax(bossCenter, pulseBossCast);
                if (_actTimer >= Act4DurationTicks)
                {
                    if (!Main.dedServ)
                    {
                        StarVesselArenaSystem.TriggerChoreographyPixelSort(
                            _arena.Center.ToVector2(), 1.0f, -0.35f, 0.12f, 0.22f, 0.15f, 22);
                        SoundEngine.PlaySound(SoundID.Item119 with { Pitch = 0.28f, Volume = 0.90f }, bossCenter);
                    }
                    Clear();
                    IsFinished = true;
                }
                break;
        }
    }

    // =========================================================================
    // АКТ 1 (8с): ПЛОТНО УЛОЖЕННЫЕ В УПОР ЛАЗЕРЫ -> ЕДИНЫЙ КРУЖАЩИЙСЯ КОРИДОР ВОКРУГ AXIOM
    // =========================================================================

    private void UpdateAct1_RotatingLaserCorridor(Vector2 bossCenter, Action<float> pulseBossCast)
    {
        if (_actTimer == Act1TelegraphTicks && !Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.22f, Volume = 0.72f }, bossCenter);

        if (_actTimer >= Act1TelegraphTicks)
        {
            // Плавный разгон в первые 0.5с после зажигания коридора, затем уверенное кружение вокруг оси Axiom
            float ramp = Math.Clamp((_actTimer - Act1TelegraphTicks) / 30f, 0f, 1f);
            float easeRamp = ramp * ramp * (3f - 2f * ramp);
            _corridorAngle += _corridorAngularVel * easeRamp;
        }

        // Каждую 1 секунду (60 тиков) — ровный веер игл, нацеленный вдоль вращающегося коридора (с золотыми для парирования!)
        if (_actTimer >= Act1TelegraphTicks + 14 && (_actTimer - (Act1TelegraphTicks + 14)) % 60 == 0)
        {
            _fanOffsetAngle += 1f;
            int count = 7 + (_orbs.BonusProjectileCount >= 2 ? 2 : 0);
            float fanSpread = Act1CorridorHalfAngleRad * 1.95f;
            float bias = (_fanOffsetAngle % 2 == 0 ? 1f : -1f) * 0.08f;
            // Чуть упреждаем угол коридора по ходу вращения, чтобы иглы летели точно внутри коридора!
            float centerAng = _corridorAngle + _corridorAngularVel * 14f + bias;
            float spd = 10.6f * _orbs.ProjectileSpeedMult;
            int mid = count / 2;

            for (int i = 0; i < count; i++)
            {
                float frac = (i / (float)(count - 1)) - 0.5f;
                float ang = centerAng + frac * fanSpread;
                Vector2 dir = ang.ToRotationVector2();
                bool gold = (i == mid || i == mid - 2 || i == mid + 2);
                byte fMode = gold ? AxiomNeedleParryHelper.RollParryMode(ref _parryIssuedCounter, ref _healsSpawnedThisAttack, maxHealsPerAttack: 2, healEvery: 6) : (byte)1;
                float fSpd = spd * (fMode == 3 ? AxiomNeedleParryHelper.HealSpeedMult : 1f);
                SpawnNeedle(bossCenter + dir * (Act1HubExclusionRadiusPx * 0.65f), dir * fSpd, 0f, 0f, 22f,
                    fMode, gold ? 52f : 42f, gold ? 12.6f : 9.8f, 0.60f);
            }

            _castRingProgress = 0f;
            _castRingOrigin = bossCenter;
            pulseBossCast(0.85f);
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item12 with { Pitch = 0.34f, Volume = 0.46f }, bossCenter);
        }

        UpdateNeedles(bossCenter);
    }

    // =========================================================================
    // АКТ 2 (7.5с): БЕЛЫЕ И КРАСНЫЕ КРУГОВЫЕ ДУГИ ПО ВСЕЙ АРЕНЕ (-10% КОЛ-ВА!)
    // =========================================================================

    private void UpdateAct2_OrbitalDualNeedles(Vector2 bossCenter, Action<float> pulseBossCast)
    {
        if (_actTimer <= Act2DurationTicks - 55)
        {
            _spawnAccum += 0.414f * (1f + _orbs.BonusProjectileCount * 0.08f);
            float baseSpd = 7.4f * _orbs.ProjectileSpeedMult;

            while (_spawnAccum >= 1f)
            {
                _spawnAccum -= 1f;
                _act2ShotCounter++;

                bool goldA = ShouldRollParryNeedle(14);
                byte modeFromRight = goldA ? AxiomNeedleParryHelper.RollParryMode(ref _parryIssuedCounter, ref _healsSpawnedThisAttack, maxHealsPerAttack: 2, healEvery: 4) : ((_act2ShotCounter % 2 == 0) ? (byte)0 : (byte)1);
                byte modeFromLeft  = (!goldA && _act2ShotCounter % 2 == 0) ? (byte)1 : (byte)0;

                float curveSignR = (_act2ShotCounter % 4 < 2) ? +1f : -1f;
                float curveSignL = -curveSignR;

                float yR = Main.rand.NextFloat(_arena.Top + 42f, _arena.Bottom - 42f);
                float tiltR = curveSignR > 0f ? -24f : +24f;
                float angR = MathHelper.Pi + MathHelper.ToRadians(tiltR + Main.rand.NextFloat(-6f, 6f));
                bool healR = modeFromRight == AxiomNeedleParryHelper.ColorModeParryHeal;
                float hMulR = healR ? AxiomNeedleParryHelper.HealSpeedMult : 1f;
                float spdR = baseSpd * hMulR * Main.rand.NextFloat(0.90f, 1.14f);
                SpawnNeedle(
                    new Vector2(_arena.Right - 8f, yR),
                    angR.ToRotationVector2() * spdR,
                    curveAngularVel: curveSignR * 0.0068f * hMulR,
                    gravityY: 0f,
                    maxFallSpeed: 21f,
                    colorMode: modeFromRight,
                    lengthPx: goldA ? 52f : 44f,
                    widthPx: goldA ? 12.6f : 10.2f,
                    heat: 0.50f
                );

                float yL = Main.rand.NextFloat(_arena.Top + 42f, _arena.Bottom - 42f);
                float tiltL = curveSignL > 0f ? -24f : +24f;
                float angL = MathHelper.ToRadians(tiltL + Main.rand.NextFloat(-6f, 6f));
                float spdL = baseSpd * Main.rand.NextFloat(0.90f, 1.14f);
                SpawnNeedle(
                    new Vector2(_arena.Left + 8f, yL),
                    angL.ToRotationVector2() * spdL,
                    curveAngularVel: curveSignL * 0.0068f,
                    gravityY: 0f,
                    maxFallSpeed: 21f,
                    colorMode: modeFromLeft,
                    lengthPx: 44f,
                    widthPx: 10.2f,
                    heat: 0.50f
                );
            }

            if (_actTimer % 42 == 0)
                pulseBossCast(0.42f);
        }

        UpdateNeedles(bossCenter);
    }

    // =========================================================================
    // АКТ 3 (8.5с): ВРАЩАЮЩИЙСЯ КВАДРАТ-КЛЕТКА (ПЛАВНАЯ СМЕНА НАПРАВЛЕНИЯ + МЕДЛЕННЕЕ ИГЛЫ!)
    // =========================================================================

    private void UpdateAct3_MovingCageBallistics(Player target, Vector2 bossCenter, Action<float> pulseBossCast)
    {
        if (_actTimer <= 22)
        {
            float t = _actTimer / 22f;
            float ease = 1f - MathF.Pow(1f - t, 2.4f);
            _cageHalfSizePx = MathHelper.Lerp(330f, CageTargetHalfSizePx, ease);
            _cageRotation += 0.006f * t;
            _cageVelocity = Vector2.Zero;
        }
        else
        {
            _cageHalfSizePx = CageTargetHalfSizePx;
            _cageRotation += 0.015f * _phase.SpeedMult;

            // Плавная инерционная траектория клетки: мягко замедляется на разворотах и плавно уходит в дугу без рывков!
            float moveTime = (_actTimer - 22) / 60f;
            float blendIn = Math.Clamp(moveTime / 1.25f, 0f, 1f);
            float diagHalf = CageTargetHalfSizePx * 1.42f;
            float padX = diagHalf + 26f;
            float padYTop = diagHalf + 88f;
            float padYBot = diagHalf + 26f;

            float spanX = Math.Max(80f, (_arena.Width * 0.5f) - padX);
            float centerY = (_arena.Top + padYTop + _arena.Bottom - padYBot) * 0.5f;
            float spanY = Math.Max(48f, ((_arena.Bottom - padYBot) - (_arena.Top + padYTop)) * 0.5f);

            // Более широкие, мягкие частоты Лиссажу (0.76 / 1.10) -> никаких резких перегибов
            Vector2 orbitTarget = new(
                _arena.Center.X + MathF.Sin(moveTime * 0.76f) * spanX,
                centerY + MathF.Sin(moveTime * 1.10f) * spanY
            );

            Vector2 desiredCenter = Vector2.Lerp(_cageStartAnchorWorld, orbitTarget, blendIn * blendIn * (3f - 2f * blendIn));
            Vector2 toTarget = desiredCenter - _cageCenterWorld;

            // Инерционное руление скоростью (steering): _cageVelocity плавно поворачивает к желаемому вектору!
            float maxSpeed = 4.35f;
            Vector2 desiredVel = toTarget * 0.085f;
            if (desiredVel.LengthSquared() > maxSpeed * maxSpeed)
                desiredVel = Vector2.Normalize(desiredVel) * maxSpeed;

            _cageVelocity = Vector2.Lerp(_cageVelocity, desiredVel, 0.052f);
            _cageCenterWorld += _cageVelocity;

            // Мягкая страховка границ видимой арены
            _cageCenterWorld.X = Math.Clamp(_cageCenterWorld.X, _arena.Left + padX, _arena.Right - padX);
            _cageCenterWorld.Y = Math.Clamp(_cageCenterWorld.Y, _arena.Top + padYTop, _arena.Bottom - padYBot);
        }

        // Баллистические иглы сверху: падают чутка медленнее (гравитация 0.165f, начальная скорость 1.5..3.7, кап 15.2 px/tick)!
        if (_actTimer >= 24 && _actTimer <= Act3DurationTicks - 48)
        {
            float perTick = 0.612f * _phase.DensityMult * (1f + _orbs.BonusProjectileCount * 0.08f);
            _spawnAccum += perTick;

            float grav = 0.165f * _phase.SpeedMult;
            float spdScale = _orbs.ProjectileSpeedMult;

            while (_spawnAccum >= 1f)
            {
                _spawnAccum -= 1f;
                bool golden = ShouldRollParryNeedle(14);
                byte mode = golden ? AxiomNeedleParryHelper.RollParryMode(ref _parryIssuedCounter, ref _healsSpawnedThisAttack, maxHealsPerAttack: 2, healEvery: 4) : (Main.rand.NextBool(4) ? (byte)1 : (byte)0);

                bool aimNearCage = Main.rand.NextFloat() < 0.62f;
                float targetX = aimNearCage
                    ? _cageCenterWorld.X + Main.rand.NextFloat(-_cageHalfSizePx * 1.18f, _cageHalfSizePx * 1.18f)
                    : Main.rand.NextFloat(_arena.Left + 36f, _arena.Right - 36f);
                float targetY = aimNearCage ? _cageCenterWorld.Y : _arena.Center.Y;

                float spawnX = Math.Clamp(targetX + Main.rand.NextFloat(-260f, 260f), _arena.Left + 24f, _arena.Right - 24f);
                Vector2 spawnPos = new(spawnX, _arena.Top + 6f);

                float vyInit = Main.rand.NextFloat(1.5f, 3.7f) * spdScale;
                float dy = Math.Max(80f, targetY - spawnPos.Y);
                float flightTicks = (-vyInit + MathF.Sqrt(vyInit * vyInit + 2f * grav * dy)) / Math.Max(0.05f, grav);
                float vx = (targetX - spawnPos.X) / Math.Max(22f, flightTicks);

                bool healC = mode == AxiomNeedleParryHelper.ColorModeParryHeal;
                float hMulC = healC ? AxiomNeedleParryHelper.HealSpeedMult : 1f;
                SpawnNeedle(
                    spawnPos,
                    new Vector2(vx, vyInit) * hMulC,
                    curveAngularVel: 0f,
                    gravityY: grav * (healC ? AxiomNeedleParryHelper.HealGravityMult : 1f),
                    maxFallSpeed: 15.2f * hMulC * spdScale,
                    colorMode: mode,
                    lengthPx: golden ? 52f : 42f,
                    widthPx: golden ? 12.6f : 9.8f,
                    heat: 0.58f
                );
            }

            if (_actTimer % 36 == 0)
                pulseBossCast(0.45f);
        }

        UpdateNeedles(bossCenter);
    }

    // =========================================================================
    // АКТ 4 (10с): СВЕРХБЫСТРЫЕ СЛАЛОМ-ЛАЗЕРЫ (+50% СКОРОСТИ) + 3D-ПАРАЛЛАКС
    // =========================================================================

    private void UpdateAct4_FastSlalom3DParallax(Vector2 bossCenter, Action<float> pulseBossCast)
    {
        float fallSpeed = 19.8f * _orbs.ProjectileSpeedMult;
        const float spacingPx = 216f;

        for (int i = 0; i < MaxSlalomBeams; i++)
        {
            if (!_slalomBeams[i].Active)
                continue;

            _slalomBeams[i].TipY += _slalomBeams[i].FallSpeed;
            if (_slalomBeams[i].TipY > _arena.Bottom + 380f)
                _slalomBeams[i].Active = false;
        }

        if (_actTimer <= Act4DurationTicks - 28)
        {
            _slalomSpawnAccumPx += fallSpeed;
            while (_slalomSpawnAccumPx >= spacingPx)
            {
                _slalomSpawnAccumPx -= spacingPx;
                SpawnNextSlalomBeam(_arena.Top + 105f + _slalomSpawnAccumPx);
                pulseBossCast(0.55f);
            }
        }
    }

    private void SpawnNextSlalomBeam(float startTipY)
    {
        _slalomPairIdx++;
        bool fromLeft = (_slalomPairIdx % 2 == 1);
        float fallSpeed = 19.8f * _orbs.ProjectileSpeedMult;

        for (int i = 0; i < MaxSlalomBeams; i++)
        {
            if (_slalomBeams[i].Active)
                continue;

            _slalomBeams[i] = new SlalomBeam
            {
                Active = true,
                FromLeftSide = fromLeft,
                TipY = startTipY,
                SlopeDy = -235f,
                TipGapX = 18f,
                FallSpeed = fallSpeed,
                HalfWidthPx = 9.0f
            };
            return;
        }
    }

    private (Vector2 Outer, Vector2 Tip) GetSlalomBeamEndpoints(in SlalomBeam b)
    {
        float cx = _arena.Center.X;
        if (b.FromLeftSide)
            return (new Vector2(_arena.Left, b.TipY + b.SlopeDy), new Vector2(cx - b.TipGapX, b.TipY));
        return (new Vector2(_arena.Right, b.TipY + b.SlopeDy), new Vector2(cx + b.TipGapX, b.TipY));
    }

    // =========================================================================
    // ИГЛЫ, ПАРИРОВАНИЕ И КОЛЛИЗИИ
    // =========================================================================

    private void UpdateNeedles(Vector2 bossCenter)
    {
        for (int i = 0; i < MaxNeedles; i++)
        {
            if (!_needles[i].Active)
                continue;

            ref TransNeedle n = ref _needles[i];

            if (n.Parried)
            {
                n.ParriedAge++;
                Vector2 toBoss = bossCenter - n.Position;
                if (toBoss.LengthSquared() <= 42f * 42f || n.ParriedAge >= 28)
                {
                    n.Active = false;
                    continue;
                }
                Vector2 dir = toBoss.SafeNormalize(-Vector2.UnitY);
                n.Position += dir * 42f;
                n.Rotation = dir.ToRotation();
                continue;
            }

            if (MathF.Abs(n.CurveAngularVel) > 0.00001f)
            {
                n.Velocity = n.Velocity.RotatedBy(n.CurveAngularVel);
                n.Rotation = n.Velocity.ToRotation();
            }

            if (n.GravityY > 0.001f)
            {
                n.Velocity.Y = Math.Min(n.MaxFallSpeed, n.Velocity.Y + n.GravityY);
                if (n.Velocity.LengthSquared() > 0.2f)
                    n.Rotation = n.Velocity.ToRotation();
            }

            n.Position += n.Velocity;

            if (n.Position.X < _arena.Left - 110f
                || n.Position.X > _arena.Right + 110f
                || n.Position.Y < _arena.Top - 110f
                || n.Position.Y > _arena.Bottom + 110f)
            {
                n.Active = false;
            }
        }
    }

    private bool ShouldRollParryNeedle(int guaranteedEvery)
    {
        _parryRollCounter++;
        if (_parryRollCounter >= guaranteedEvery)
        {
            _parryRollCounter = 0;
            return true;
        }
        return false;
    }

    private void SpawnNeedle(Vector2 pos, Vector2 velocity, float curveAngularVel, float gravityY, float maxFallSpeed, byte colorMode, float lengthPx, float widthPx, float heat)
    {
        for (int i = 0; i < MaxNeedles; i++)
        {
            if (_needles[i].Active)
                continue;

            _needles[i] = new TransNeedle
            {
                Active = true,
                Position = pos,
                Velocity = velocity,
                Rotation = velocity.ToRotation(),
                CurveAngularVel = curveAngularVel,
                GravityY = gravityY,
                MaxFallSpeed = maxFallSpeed,
                LengthPx = lengthPx,
                WidthPx = widthPx,
                ColorMode = colorMode,
                Parried = false,
                ParriedAge = 0,
                Seed01 = Main.rand.NextFloat(),
                Heat01 = heat
            };
            return;
        }
    }

    public bool TryParry(Player player, Vector2 prevCenter, Vector2 curCenter, float parryRadius, out StarParryResult result)
    {
        for (int i = 0; i < MaxNeedles; i++)
        {
            if (!_needles[i].Active || !AxiomNeedleParryHelper.IsParryableMode(_needles[i].ColorMode) || _needles[i].Parried)
                continue;

            float catchR = parryRadius + 26f;
            if (StarVesselPlayer.DistancePointToSegmentSq(_needles[i].Position, prevCenter, curCenter) <= catchR * catchR)
            {
                _needles[i].Parried = true;
                _needles[i].ParriedAge = 0;
                _needles[i].GravityY = 0f;
                _needles[i].CurveAngularVel = 0f;
                result = AxiomNeedleParryHelper.CreateParryResult(_needles[i].ColorMode, _needles[i].Position, 1.0f);
                return true;
            }
        }

        result = default;
        return false;
    }

    public void CheckCollisions(Player player, Vector2 prevCenter, float greenHitboxRadius)
    {
        if (player.immune || player.creativeGodMode || player.dead)
            return;

        // АКТ 3: КРАЯ ВРАЩАЮЩЕГОСЯ КВАДРАТА-КЛЕТКИ ДАМАЖАТ ПРИ КАСАНИИ!
        if (_act == TransitionAct.Act3_MovingCageBallistics && _cageLocked && _actTimer > 28)
        {
            float dangerLimit = _cageHalfSizePx - (6.0f + greenHitboxRadius);
            float dist = Vector2.Distance(prevCenter, player.Center);
            int steps = Math.Max(1, (int)MathF.Ceiling(dist / Math.Max(3f, greenHitboxRadius)));

            for (int k = 0; k <= steps; k++)
            {
                Vector2 sample = Vector2.Lerp(prevCenter, player.Center, k / (float)steps);
                Vector2 rel = (sample - _cageCenterWorld).RotatedBy(-_cageRotation);
                if (MathF.Abs(rel.X) >= dangerLimit || MathF.Abs(rel.Y) >= dangerLimit)
                {
                    HurtPlayer(player, _damage);
                    return;
                }
            }
        }

        // АКТ 1: Плотно уложенные лазеры вокруг оси Axiom -> безопасно только ВНУТРИ кружащегося коридора и вне ядра босса!
        if (_act == TransitionAct.Act1_NineStaggeredLasers && _actTimer >= Act1TelegraphTicks + 2)
        {
            const float borderBeamHalfW = 9.0f;
            float dist = Vector2.Distance(prevCenter, player.Center);
            int steps = Math.Max(1, (int)MathF.Ceiling(dist / Math.Max(3f, greenHitboxRadius)));

            for (int k = 0; k <= steps; k++)
            {
                Vector2 sample = Vector2.Lerp(prevCenter, player.Center, k / (float)steps);
                Vector2 rel = sample - _bossOriginWorld;
                float r = rel.Length();

                // 1) Касание центрального защитного кольца вокруг оси Axiom
                if (r <= Act1HubExclusionRadiusPx + greenHitboxRadius)
                {
                    HurtPlayer(player, (int)(_damage * 1.12f));
                    return;
                }

                // 2) Выход из вращающегося коридора в массив плотно уложенных лазеров
                float ang = MathF.Atan2(rel.Y, rel.X);
                float angularDiff = MathF.Abs(MathHelper.WrapAngle(ang - _corridorAngle));
                float borderAngularTol = (borderBeamHalfW + greenHitboxRadius) / Math.Max(40f, r);
                if (angularDiff >= Act1CorridorHalfAngleRad - borderAngularTol)
                {
                    HurtPlayer(player, (int)(_damage * 1.12f));
                    return;
                }
            }
        }

        // АКТ 4: Быстрые спускающиеся слалом-лазеры + внутренние фланговые рельсы
        if (_act == TransitionAct.Act4_FastSlalom3DParallax)
        {
            for (int i = 0; i < MaxSlalomBeams; i++)
            {
                if (!_slalomBeams[i].Active)
                    continue;

                var (outer, tip) = GetSlalomBeamEndpoints(in _slalomBeams[i]);
                if (StarVesselPlayer.SweptCircleIntersectsBeam(prevCenter, player.Center, greenHitboxRadius, outer, tip, _slalomBeams[i].HalfWidthPx))
                {
                    HurtPlayer(player, (int)(_damage * 1.10f));
                    return;
                }
            }

            if (_actTimer >= 22)
            {
                Vector2 flA1 = new(_arena.Left + _arena.Width * 0.25f, _arena.Top);
                Vector2 flB1 = new(_arena.Left + _arena.Width * 0.04f, _arena.Bottom);
                Vector2 flA2 = new(_arena.Right - _arena.Width * 0.25f, _arena.Top);
                Vector2 flB2 = new(_arena.Right - _arena.Width * 0.04f, _arena.Bottom);

                if (StarVesselPlayer.SweptCircleIntersectsBeam(prevCenter, player.Center, greenHitboxRadius, flA1, flB1, 9f)
                    || StarVesselPlayer.SweptCircleIntersectsBeam(prevCenter, player.Center, greenHitboxRadius, flA2, flB2, 9f))
                {
                    HurtPlayer(player, (int)(_damage * 1.10f));
                    return;
                }
            }
        }

        // ИГЛЫ (Акты 1, 2 и 3)
        for (int i = 0; i < MaxNeedles; i++)
        {
            if (!_needles[i].Active || _needles[i].Parried)
                continue;

            TransNeedle n = _needles[i];
            float reach = n.LengthPx * 0.55f + greenHitboxRadius + 50f;
            if (MathF.Abs(player.Center.X - n.Position.X) > reach && MathF.Abs(prevCenter.X - n.Position.X) > reach)
                continue;
            if (MathF.Abs(player.Center.Y - n.Position.Y) > reach && MathF.Abs(prevCenter.Y - n.Position.Y) > reach)
                continue;

            if (SweptCircleHitsNeedle(prevCenter, player.Center, greenHitboxRadius, in n))
            {
                HurtPlayer(player, _damage);
                return;
            }
        }
    }

    private static bool SweptCircleHitsNeedle(Vector2 segA, Vector2 segB, float radius, in TransNeedle n)
    {
        float halfLen = n.LengthPx * 0.38f;
        float halfWid = n.WidthPx * 0.32f;
        float rSq = radius * radius;
        float dist = Vector2.Distance(segA, segB);
        int steps = Math.Max(1, (int)MathF.Ceiling(dist / Math.Max(3f, radius)));
        float cos = MathF.Cos(-n.Rotation);
        float sin = MathF.Sin(-n.Rotation);

        for (int k = 0; k <= steps; k++)
        {
            Vector2 p = Vector2.Lerp(segA, segB, k / (float)steps) - n.Position;
            float lx = p.X * cos - p.Y * sin;
            float ly = p.X * sin + p.Y * cos;
            float cx = Math.Clamp(lx, -halfLen, halfLen);
            float cy = Math.Clamp(ly, -halfWid, halfWid);
            float dx = lx - cx, dy = ly - cy;
            if (dx * dx + dy * dy <= rSq)
                return true;
        }
        return false;
    }

    private void HurtPlayer(Player player, int dmg)
    {
        PlayerDeathReason reason = (uint)_bossNpcIndex < Main.maxNPCs
            ? PlayerDeathReason.ByNPC(_bossNpcIndex)
            : PlayerDeathReason.ByOther(0);
        player.Hurt(reason, dmg, hitDirection: 0, dodgeable: false);
    }

    // =========================================================================
    // ОТРИСОВКА ВСЕХ 4 АКТОВ ПЕРЕХОДА
    // =========================================================================

    public void DrawUnderlay(SpriteBatch sb)
    {
        float pulse = Math.Max(0.28f, _actFlashPulse);
        EffectDrawing.DrawArenaEdgePulseGlow(sb, _arena, new Color(248, 32, 76), pulse);

        if (_act == TransitionAct.Act1_NineStaggeredLasers)
        {
            EffectDrawing.DrawArenaRadialDriveLines(sb, _bossOriginWorld, _arena, 0.55f,
                new Color(235, 32, 74), new Color(255, 212, 224));
        }
        else if (_act == TransitionAct.Act3_MovingCageBallistics && _cageLocked)
        {
            Vector2 bScr = _bossOriginWorld - Main.screenPosition;
            Span<Vector2> corners = stackalloc Vector2[4];
            corners[0] = _cageCenterWorld + new Vector2(-_cageHalfSizePx, -_cageHalfSizePx).RotatedBy(_cageRotation);
            corners[1] = _cageCenterWorld + new Vector2( _cageHalfSizePx, -_cageHalfSizePx).RotatedBy(_cageRotation);
            corners[2] = _cageCenterWorld + new Vector2( _cageHalfSizePx,  _cageHalfSizePx).RotatedBy(_cageRotation);
            corners[3] = _cageCenterWorld + new Vector2(-_cageHalfSizePx,  _cageHalfSizePx).RotatedBy(_cageRotation);

            int bestA = 0, bestB = 1;
            float bestDA = float.MaxValue, bestDB = float.MaxValue;
            for (int c = 0; c < 4; c++)
            {
                float d = Vector2.DistanceSquared(corners[c], _bossOriginWorld);
                if (d < bestDA)
                {
                    bestDB = bestDA; bestB = bestA;
                    bestDA = d; bestA = c;
                }
                else if (d < bestDB)
                {
                    bestDB = d; bestB = c;
                }
            }

            Color tetherCol = EffectDrawing.Emission(new Color(245, 42, 86), 0.32f);
            EffectDrawing.DrawCrispLine(sb, bScr, corners[bestA] - Main.screenPosition, 1.5f, tetherCol);
            EffectDrawing.DrawCrispLine(sb, bScr, corners[bestB] - Main.screenPosition, 1.5f, tetherCol);

            EffectDrawing.DrawArenaDirectionalSpeedlines(sb, _arena, MathHelper.PiOver2, 0.56f,
                new Color(235, 32, 74), new Color(255, 206, 220), 1.25f, edgeBiased: true);
        }
        else if (_act == TransitionAct.Act4_FastSlalom3DParallax)
        {
            EffectDrawing.DrawArenaDirectionalSpeedlines(sb, _arena, MathHelper.PiOver2, 0.90f,
                new Color(242, 32, 74), new Color(255, 212, 224), 2.80f, edgeBiased: true);
        }

        if (_castRingProgress < 1f)
            EffectDrawing.DrawBossCastShockRing(sb, _castRingOrigin, _castRingProgress, new Color(255, 92, 132), 340f);
    }

    public void DrawHazards(SpriteBatch sb)
    {
        // --- АКТ 1: Act1RayCount (28) ЛАЗЕРОВ В УПОР ДРУГ К ДРУГУ -> КРУЖАЩИЙСЯ КОРИДОР ВОКРУГ AXIOM ---
        if (_act == TransitionAct.Act1_NineStaggeredLasers)
        {
            bool live = _actTimer >= Act1TelegraphTicks;
            float tele01 = Math.Clamp(_actTimer / (float)Act1TelegraphTicks, 0f, 1f);
            float startAng = _corridorAngle + Act1CorridorHalfAngleRad;
            float dangerSpan = MathHelper.TwoPi - (Act1CorridorHalfAngleRad * 2f);

            // 1. Защитное ядро-кольцо вокруг оси Axiom + бирюзовая дуга входа в коридор
            EffectDrawing.DrawAxiomHubBarrierRing(
                sb, _bossOriginWorld, Act1HubExclusionRadiusPx,
                _corridorAngle, Act1CorridorHalfAngleRad, tele01, live
            );

            // 2. Внутренние плотно уложенные в упор лазеры (r = 1 .. Act1RayCount - 2)
            for (int r = 1; r < Act1RayCount - 1; r++)
            {
                float frac = r / (float)(Act1RayCount - 1);
                float ang = startAng + frac * dangerSpan;
                Vector2 dir = ang.ToRotationVector2();
                Vector2 a = _bossOriginWorld + dir * Act1HubExclusionRadiusPx;
                Vector2 b = _bossOriginWorld + dir * Act1LaserMaxReachPx;

                if (!live)
                {
                    EffectDrawing.DrawCrispLine(sb, a - Main.screenPosition, b - Main.screenPosition, 1.8f,
                        EffectDrawing.Emission(new Color(245, 76, 114), MathHelper.Lerp(0.10f, 0.45f, tele01)));
                }
                else
                {
                    EffectDrawing.DrawPackedCorridorLaserRay(sb, a, b, halfWidthPx: 7.5f, intensity: 0.92f, seed: r * 1.73f);
                }
            }

            // 3. Два главных граничных лазера самого коридора (r = 0 и r = Act1RayCount - 1) — полный орнаментальный визуал!
            for (int side = -1; side <= 1; side += 2)
            {
                float borderAng = _corridorAngle + side * Act1CorridorHalfAngleRad;
                Vector2 dir = borderAng.ToRotationVector2();
                Vector2 a = _bossOriginWorld + dir * Act1HubExclusionRadiusPx;
                Vector2 b = _bossOriginWorld + dir * Act1LaserMaxReachPx;

                if (!live)
                {
                    EffectDrawing.DrawCrispLine(sb, a - Main.screenPosition, b - Main.screenPosition, MathHelper.Lerp(2.0f, 4.4f, tele01),
                        EffectDrawing.Emission(Color.Lerp(new Color(255, 118, 152), Color.White, tele01), MathHelper.Lerp(0.28f, 0.96f, tele01)));
                }
                else
                {
                    EffectDrawing.DrawOrnateClockworkLaserSegment(
                        sb, a, b, halfWidthPx: 9.5f,
                        capStart: true, capEnd: false,
                        reversedMode: side > 0, seed: side > 0 ? 5.1f : 1.3f
                    );
                }
            }
        }

        // --- АКТ 4: СВЕРХБЫСТРЫЕ СЛАЛОМ-ЛАЗЕРЫ + 3D-ПАРАЛЛАКС ---
        if (_act == TransitionAct.Act4_FastSlalom3DParallax)
        {
            float flankReveal = Math.Clamp(_actTimer / 22f, 0f, 1f);
            ReadOnlySpan<float> depthZLayers = [1.38f, 1.12f, 0.86f, 0.62f, 0.44f];
            ReadOnlySpan<float> topFracX     = [0.25f, 0.21f, 0.16f, 0.11f, 0.05f];
            ReadOnlySpan<float> botFracX     = [0.04f, 0.00f, -0.05f, -0.10f, -0.16f];

            for (int layer = 0; layer < 3; layer++)
                DrawFlankPair3D(sb, depthZLayers[layer], topFracX[layer], botFracX[layer], flankReveal, layer);

            for (int i = 0; i < MaxSlalomBeams; i++)
            {
                if (!_slalomBeams[i].Active)
                    continue;

                var (outer, tip) = GetSlalomBeamEndpoints(in _slalomBeams[i]);
                EffectDrawing.DrawOrnateClockworkLaserSegment(
                    sb, outer, tip, _slalomBeams[i].HalfWidthPx,
                    capStart: false, capEnd: true,
                    reversedMode: !_slalomBeams[i].FromLeftSide,
                    seed: i * 2.3f
                );
            }

            for (int layer = 3; layer < depthZLayers.Length; layer++)
                DrawFlankPair3D(sb, depthZLayers[layer], topFracX[layer], botFracX[layer], flankReveal, layer);
            return;
        }

        // --- ИГЛЫ (АКТ 1, АКТ 2 И АКТ 3) ---
        bool shaderBatch = EffectDrawing.BeginAxiomNeedleBatch(sb, localNeedleSort01: 0f);
        for (int i = 0; i < MaxNeedles; i++)
        {
            if (!_needles[i].Active)
                continue;

            TransNeedle n = _needles[i];
            float alpha = n.Parried ? Math.Clamp(1f - n.ParriedAge / 28f, 0f, 1f) : 1f;
            EffectDrawing.DrawAxiomSculptedNeedle(sb, n.Position, n.Rotation, n.LengthPx, n.WidthPx, n.ColorMode, n.Heat01, n.Seed01, alpha, shaderBatch);
        }
        EffectDrawing.EndAxiomNeedleBatch(sb, shaderBatch);

        for (int i = 0; i < MaxNeedles; i++)
        {
            if (!_needles[i].Active || !AxiomNeedleParryHelper.IsParryableMode(_needles[i].ColorMode) || _needles[i].Parried)
                continue;

            AxiomNeedleParryHelper.DrawParryMarker(sb, _needles[i].ColorMode, _needles[i].Position, 1f);
        }
    }

    private void DrawFlankPair3D(SpriteBatch sb, float z, float topFrac, float botFrac, float alpha, int layerIdx)
    {
        float w = _arena.Width;
        float topY = _arena.Top - 80f;
        float botY = _arena.Bottom + 80f;

        Vector2 lTop = new(_arena.Left + w * topFrac, topY);
        Vector2 lBot = new(_arena.Left + w * botFrac, botY);
        EffectDrawing.Draw3DParallaxFlankLaser(sb, lTop, lBot, z, _playerParallaxNorm, reversedTint: false, alpha, seed: 3.1f + layerIdx * 2.7f);

        Vector2 rTop = new(_arena.Right - w * topFrac, topY);
        Vector2 rBot = new(_arena.Right - w * botFrac, botY);
        EffectDrawing.Draw3DParallaxFlankLaser(sb, rTop, rBot, z, _playerParallaxNorm, reversedTint: true, alpha, seed: 9.7f + layerIdx * 2.7f);
    }
}
