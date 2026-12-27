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
/// ФАЗА 2 — АТАКА 1 — Prism Dimension (+6с длительности, гигантский 3D-куб, читаемые параболы и сверхплотный 3D-туннель!):
///  • Этап 1 (0–8с / 0..480 тиков):
///      Всё пространство — гигантский глубокий 3D-куб (DrawGiantDeepCubeSpace). Каждые 1.5с издалека (Z=5.4)
///      на весь экран летит полноразмерная 3D-параллакс решётка лазеров + баллистический дождь сапфирово-изумрудных игл.
///  • Этап 2 (8–16с / 480..960 тиков):
///      Стоячий вертикальный прямоугольник (90°); 3D-параболические иглы замедлены более чем в 2 раза для честной реакции
///      (выныривают на Z=1.0 в центре и уходят обратно в глубину) + 1 прицельный 3D-лазер каждые 1.5с.
///  • Этап 3 (16–32с / 960..1920 тиков — 16 СЕКУНД, +6с!):
///      Резкий PixelSort стирает иглы -> плотнейший 3D Z-туннель с 8 классическими последовательностями:
///      туннель из полых рамок (пролёт сквозь фигуры!), быстрый слалом ЛЕВАЯ/ПРАВАЯ плита подряд,
///      центральный пресс -> крайний зажим, шахматные диагонали, чередование +/× крестов, верх/низ гильотины,
///      двойные спирали и золотые парируемые Z-кольца!
/// </summary>
public sealed class Phase2PrismDimensionAttack : IAxiomAttack
{
    private const int Stage1EndTick = 480;  // 8.0с
    private const int Stage2EndTick = 960;  // +8.0с (16.0с)
    private const int Stage3EndTick = 1920; // +16.0с (+6с к прежним 10с! Итого 32с)
    private const int UnwindEndTick = 1968; // +0.8с плавный возврат арены

    private struct GridWave3D
    {
        public bool Active;
        public float DepthZ;
        public float SpawnZ;
        public float ApproachSpeed;
        public float RotationRad; // Чередуется: 0° (обычная) <-> ±38° (наклонная!)
        public bool IsEmerald;
        public float Flash01;
        public bool FiredSound;
        public float LX0, LX1, LX2, LX3; // Локальные смещения вертикальных линий от центра
        public float LY0, LY1, LY2;      // Локальные смещения горизонтальных линий от центра
    }

    private struct BallisticNeedle
    {
        public bool Active;
        public Vector2 Position;
        public Vector2 Velocity;
        public float Rotation;
        public float GravityY;
        public float LengthPx;
        public float WidthPx;
        public byte ColorMode;
        public bool Parried;
        public int ParriedAge;
        public float Seed01;
    }

    private struct EdgeDepthArcNeedle
    {
        public bool Active;
        public float Progress01;
        public float ProgressSpd;
        public int FromSide;
        public float StartY;
        public float EndY;
        public float ArcHeightY;
        public byte ColorMode;
        public float LengthPx;
        public float WidthPx;
        public bool Parried;
        public int ParriedAge;
        public float Seed01;
        public Vector2 LastProjectedWorld;
        public Vector2 PrevProjectedWorld;
        public float LastZ;
        public bool HasProj;
    }

    private struct TargetedLaser
    {
        public bool Active;
        public Vector2 StartWorld;
        public Vector2 EndWorld;
        public Vector2 LockPointWorld;
        public int Age;
        public int TelegraphTicks;
        public int FireTicks;
        public bool IsEmerald;
        public bool PlayedSound;
    }

    private struct TunnelObstacle3D
    {
        public bool Active;
        public EffectDrawing.TunnelObstacleKind Kind;
        public Vector2 LocalOffsetFromCenter;
        public Vector2 HalfExtentsPx;
        public float Rotation;
        public float AngularSpeed;
        public float DepthZ;
        public float SpawnZ;
        public float ApproachSpeed;
        public byte ColorMode;
        public bool WasParried;
        public int ParriedAge;
    }

    private const int MaxGrids = 14;
    private const int MaxBallistic = 420;
    private const int MaxArcNeedles = 260;
    private const int MaxTunnelObs = 96; // Увеличенный пул под сверхплотный трафик 3D-фигур!

    private readonly GridWave3D[] _grids = new GridWave3D[MaxGrids];
    private readonly BallisticNeedle[] _ballistic = new BallisticNeedle[MaxBallistic];
    private readonly EdgeDepthArcNeedle[] _arcs = new EdgeDepthArcNeedle[MaxArcNeedles];
    private readonly TunnelObstacle3D[] _tunnelObs = new TunnelObstacle3D[MaxTunnelObs];
    private readonly int[] _sortScratch = new int[MaxArcNeedles];
    private readonly int[] _tunnelSortScratch = new int[MaxTunnelObs];
    private TargetedLaser _singleLaser;

    private Rectangle _baseArena;
    private Vector2 _obbCenter;
    private Vector2 _obbHalfExtents;
    private float _obbRotation;
    private bool _useCustomObb;

    private StarBossOrbProfile _orbs;
    private AxiomPhaseTuning _phase;
    private int _damage;
    private int _bossNpcIndex;

    private int _currentTick;
    private float _tunnelBlend;
    private float _bossDepthScale = 1f;
    private float _cubeRoomFlash;
    private Vector2 _playerParallaxNorm;

    private float _spawnAccum;
    private int _gridCounter;
    private int _parryRollCounter;
    private int _parryIssuedCounter;
    private int _healsSpawnedThisAttack;

    // Секвенсор плотных классических 3D-паттернов Этапа 3
    private int _seqIndex;
    private int _seqStep;
    private int _tunnelSpawnTimer;

    private float _localNeedleSort;
    private bool _stage2Dissolving;
    private int _stage2DissolveAge;
    private float _castRingProgress = 1f;
    private Vector2 _castRingOrigin;

    public bool IsFinished { get; private set; }
    public float BossDepthScale => _bossDepthScale;

    public void Begin(Rectangle arena, StarBossOrbProfile orbs, AxiomPhaseTuning phase, int baseDamage, int bossNpcIndex)
    {
        Clear();
        _baseArena = arena;
        _obbCenter = arena.Center.ToVector2();
        _obbHalfExtents = new Vector2(arena.Width * 0.5f, arena.Height * 0.5f);
        _orbs = orbs;
        _phase = phase;
        _damage = baseDamage;
        _bossNpcIndex = bossNpcIndex;
        IsFinished = false;
    }

    public void Clear()
    {
        for (int i = 0; i < MaxGrids; i++) _grids[i].Active = false;
        for (int i = 0; i < MaxBallistic; i++) _ballistic[i].Active = false;
        for (int i = 0; i < MaxArcNeedles; i++) _arcs[i].Active = false;
        for (int i = 0; i < MaxTunnelObs; i++) _tunnelObs[i].Active = false;
        _singleLaser.Active = false;

        _currentTick = 0;
        _useCustomObb = false;
        _obbRotation = 0f;
        _tunnelBlend = 0f;
        _bossDepthScale = 1f;
        _cubeRoomFlash = 0f;
        _spawnAccum = 0f;
        _gridCounter = 0;
        _parryRollCounter = 0;
        _parryIssuedCounter = 0;
        _healsSpawnedThisAttack = 0;
        _seqIndex = 0;
        _seqStep = 0;
        _tunnelSpawnTimer = 0;
        _localNeedleSort = 0f;
        _stage2Dissolving = false;
        _stage2DissolveAge = 0;
        _castRingProgress = 1f;
        IsFinished = false;
    }

    public bool TryGetCustomArenaObb(out Vector2 centerWorld, out Vector2 halfExtentsPx, out float rotationRad)
    {
        if (_useCustomObb)
        {
            centerWorld = _obbCenter;
            halfExtentsPx = _obbHalfExtents;
            rotationRad = _obbRotation;
            return true;
        }
        centerWorld = Vector2.Zero;
        halfExtentsPx = Vector2.Zero;
        rotationRad = 0f;
        return false;
    }

    public Vector2 ResolveBossTargetPosition(int tick, Rectangle liveArena)
    {
        if (tick < Stage1EndTick)
            return new Vector2(liveArena.Right - 115f, liveArena.Center.Y + MathF.Sin(tick * 0.045f) * 85f);
        if (tick < Stage2EndTick)
            return new Vector2(liveArena.Center.X, liveArena.Top + 104f);
        return liveArena.Center.ToVector2();
    }

    public void Update(int tick, Rectangle liveArena, Player target, Vector2 bossCenter, Action<float> pulseBossCast)
    {
        _baseArena = liveArena;
        _currentTick = tick;
        _obbCenter = liveArena.Center.ToVector2();

        if (tick >= UnwindEndTick)
        {
            Clear();
            IsFinished = true;
            return;
        }

        if (target.active)
        {
            Vector2 rawNorm = new(
                Math.Clamp((target.Center.X - liveArena.Center.X) / Math.Max(1f, liveArena.Width * 0.5f), -1f, 1f),
                Math.Clamp((target.Center.Y - liveArena.Center.Y) / Math.Max(1f, liveArena.Height * 0.5f), -1f, 1f)
            );
            _playerParallaxNorm = Vector2.Lerp(_playerParallaxNorm, rawNorm, 0.16f);
        }

        if (_castRingProgress < 1f)
            _castRingProgress = Math.Min(1f, _castRingProgress + 0.042f);
        if (_cubeRoomFlash > 0f)
            _cubeRoomFlash = Math.Max(0f, _cubeRoomFlash - 0.05f);

        if (tick == Stage1EndTick)
        {
            for (int i = 0; i < MaxGrids; i++) _grids[i].Active = false;
            for (int i = 0; i < MaxBallistic; i++) _ballistic[i].Active = false;
            _spawnAccum = 0f;
            _castRingProgress = 0f;
            _castRingOrigin = _obbCenter;
            pulseBossCast(1.0f);

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.22f, Volume = 0.78f }, _obbCenter);
                ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(48, 198, 255), 0.15f, 2, 16, _obbCenter);
            }
        }
        else if (tick == Stage2EndTick)
        {
            _stage2Dissolving = true;
            _stage2DissolveAge = 0;
            _localNeedleSort = 1.0f;
            _singleLaser.Active = false;
            _seqIndex = 0;
            _seqStep = 0;
            _tunnelSpawnTimer = 18;
            _castRingProgress = 0f;
            _castRingOrigin = _obbCenter;
            pulseBossCast(1.0f);

            if (!Main.dedServ)
            {
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                    _obbCenter, Vector2.UnitY, 12.0f, 18f, 15, 2600f, "Phase2TunnelOpen"));
                StarVesselArenaSystem.TriggerChoreographyPixelSort(
                    _obbCenter, 1.0f, MathHelper.PiOver2, 0.12f, 0.24f, 0.15f, 26);
                SoundEngine.PlaySound(SoundID.Item119 with { Pitch = 0.15f, Volume = 0.85f }, _obbCenter);
            }
        }

        UpdateStandingArenaTransform(tick, liveArena);

        if (tick < Stage1EndTick)
        {
            _bossDepthScale = MathHelper.Lerp(_bossDepthScale, 1f, 0.14f);
            _tunnelBlend = MathHelper.Lerp(_tunnelBlend, 0f, 0.14f);
            UpdateStage1_GiantCubeGridAndBallistics(tick, bossCenter, pulseBossCast);
        }
        else if (tick < Stage2EndTick)
        {
            _bossDepthScale = MathHelper.Lerp(_bossDepthScale, 0.90f, 0.12f);
            _tunnelBlend = MathHelper.Lerp(_tunnelBlend, 0.22f, 0.08f);
            UpdateStage2_ReadableParabolasAndLaser(tick, target, bossCenter, pulseBossCast);
        }
        else
        {
            bool unwinding = tick >= Stage3EndTick;
            _bossDepthScale = MathHelper.Lerp(_bossDepthScale, unwinding ? 1.0f : 0.44f, 0.12f);
            _tunnelBlend = MathHelper.Lerp(_tunnelBlend, unwinding ? 0f : 1f, 0.12f);

            if (_stage2Dissolving)
            {
                _stage2DissolveAge++;
                if (_stage2DissolveAge >= 22)
                {
                    _stage2Dissolving = false;
                    for (int i = 0; i < MaxArcNeedles; i++) _arcs[i].Active = false;
                }
            }

            UpdateStage3_DenseClassic3DTunnel(tick, bossCenter, pulseBossCast);
        }
    }

    private void UpdateStandingArenaTransform(int tick, Rectangle liveArena)
    {
        float fullHalfW = liveArena.Width * 0.5f;
        float fullHalfH = liveArena.Height * 0.5f;

        if (tick < Stage1EndTick)
        {
            _useCustomObb = false;
            _obbRotation = 0f;
            _obbHalfExtents = new Vector2(fullHalfW, fullHalfH);
            return;
        }

        _useCustomObb = true;

        float targetRot;
        if (tick < Stage1EndTick + 36)
        {
            float t = (tick - Stage1EndTick) / 36f;
            targetRot = (t * t * (3f - 2f * t)) * MathHelper.PiOver2;
        }
        else if (tick < Stage3EndTick)
        {
            targetRot = MathHelper.PiOver2;
        }
        else
        {
            float t = Math.Clamp((tick - Stage3EndTick) / (float)(UnwindEndTick - Stage3EndTick), 0f, 1f);
            targetRot = MathHelper.Lerp(MathHelper.PiOver2, 0f, t * t * (3f - 2f * t));
        }

        _obbRotation = targetRot;

        float absC = MathF.Abs(MathF.Cos(_obbRotation));
        float absS = MathF.Abs(MathF.Sin(_obbRotation));
        float rotBoundW = fullHalfW * absC + fullHalfH * absS;
        float rotBoundH = fullHalfW * absS + fullHalfH * absC;
        float fit = Math.Min(
            (fullHalfW - 18f) / Math.Max(1f, rotBoundW),
            (fullHalfH - 18f) / Math.Max(1f, rotBoundH)
        );
        fit = Math.Min(1f, fit);

        // При повороте на 90° стоячий прямоугольник становится на 10% шире (_obbHalfExtents.Y -> горизонталь)!
        float widthBoost = MathHelper.Lerp(1.0f, 1.10f, absS);
        _obbHalfExtents = new Vector2(fullHalfW * fit, Math.Min(fullHalfW - 18f, fullHalfH * fit * widthBoost));
    }

    // =========================================================================
    // ЭТАП 1 (0–8с): ГИГАНТСКИЙ ГЛУБОКИЙ КУБ + ПОЛНОЭКРАННАЯ РЕШЁТКА ИЗДАЛЕКА (Z=5.4 -> 1.0)
    // =========================================================================

    private void UpdateStage1_GiantCubeGridAndBallistics(int tick, Vector2 bossCenter, Action<float> pulseBossCast)
    {
        // Сетка в 2 раза чаще: каждые 0.75с (45 тиков), чередуя обычную (0°) и наклонную (±38°)!
        if (tick % 32 == 6 && tick <= Stage1EndTick - 28)
        {
            Spawn3DLaserGrid(_gridCounter++);
            pulseBossCast(0.85f);
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item15 with { Pitch = 0.25f, Volume = 0.44f }, _obbCenter);
        }

        for (int i = 0; i < MaxGrids; i++)
        {
            if (!_grids[i].Active)
                continue;

            ref GridWave3D g = ref _grids[i];
            float prevZ = g.DepthZ;
            // Экспоненциально-плавное приближение из Z = 5.4 -> отлично видно издалека и эффектно нарастает к Z = 1.0!
            float zStep = g.ApproachSpeed * MathHelper.Lerp(1.65f, 0.85f, Math.Clamp((g.SpawnZ - g.DepthZ) / (g.SpawnZ - 1.0f), 0f, 1f));
            g.DepthZ -= zStep;

            if (prevZ > 1.04f && g.DepthZ <= 1.04f && !g.FiredSound)
            {
                g.FiredSound = true;
                g.Flash01 = 1.0f;
                _cubeRoomFlash = 0.85f;
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = g.IsEmerald ? 0.45f : 0.22f, Volume = 0.58f }, _obbCenter);
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                        _obbCenter, Main.rand.NextVector2Unit(), 4.2f, 14f, 8, 2200f, "Phase2GridSnap"));
                }
            }

            if (g.Flash01 > 0f)
                g.Flash01 = Math.Max(0f, g.Flash01 - 0.08f);

            if (g.DepthZ <= 0.22f)
                g.Active = false;
        }

        // Баллистический дождь сапфировых и изумрудных игл
        if (tick <= Stage1EndTick - 36)
        {
            _spawnAccum += 0.495f * _phase.DensityMult * (1f + _orbs.BonusProjectileCount * 0.10f);
            // Иглы падают ровно на 40% медленнее (0.60x скорость, 0.36x гравитация -> та же дуга по всей арене, но в 1.67x плавнее!)
            float grav = 0.09f * _phase.SpeedMult;
            float spdScale = _orbs.ProjectileSpeedMult;

            while (_spawnAccum >= 1f)
            {
                _spawnAccum -= 1f;
                bool parryable = ShouldRollParry(12);
                byte mode = parryable
                    ? AxiomNeedleParryHelper.RollParryMode(ref _parryIssuedCounter, ref _healsSpawnedThisAttack, maxHealsPerAttack: 2, healEvery: 4)
                    : (Main.rand.NextBool() ? (byte)0 : (byte)1);
                bool isHeal = mode == AxiomNeedleParryHelper.ColorModeParryHeal;

                float targetX = Main.rand.NextFloat(_baseArena.Left + 24f, _baseArena.Right - 24f);
                float targetY = Main.rand.NextFloat(_baseArena.Center.Y, _baseArena.Bottom - 40f);
                float vUp = Main.rand.NextFloat(9.0f, 12.6f) * MathF.Sqrt(spdScale);
                float dy = targetY - (bossCenter.Y - 14f);
                float disc = Math.Max(4f, vUp * vUp + 2f * grav * dy);
                float flightTicks = (vUp + MathF.Sqrt(disc)) / Math.Max(0.05f, grav);
                float vx = (targetX - bossCenter.X) / Math.Max(28f, flightTicks);

                Vector2 launchVel = new(vx, -vUp);
                float useGrav = grav;
                if (isHeal)
                {
                    launchVel *= AxiomNeedleParryHelper.HealSpeedMult;
                    useGrav *= AxiomNeedleParryHelper.HealGravityMult;
                }

                SpawnBallistic(bossCenter + Main.rand.NextVector2Circular(16f, 16f), launchVel, useGrav, mode,
                    parryable ? 52f : 42f, parryable ? 12.6f : 10.0f);
            }
        }

        for (int i = 0; i < MaxBallistic; i++)
        {
            if (!_ballistic[i].Active) continue;
            ref BallisticNeedle n = ref _ballistic[i];
            if (n.Parried)
            {
                n.ParriedAge++;
                Vector2 toBoss = bossCenter - n.Position;
                if (toBoss.LengthSquared() <= 42f * 42f || n.ParriedAge >= 28) { n.Active = false; continue; }
                Vector2 dir = toBoss.SafeNormalize(-Vector2.UnitY);
                n.Position += dir * 42f;
                n.Rotation = dir.ToRotation();
                continue;
            }

            n.Velocity.Y += n.GravityY;
            if (n.Velocity.Y > 13.2f) n.Velocity.Y = 13.2f;
            n.Position += n.Velocity;
            if (n.Velocity.LengthSquared() > 0.2f) n.Rotation = n.Velocity.ToRotation();

            if (n.Position.Y > _baseArena.Bottom + 95f || n.Position.Y < _baseArena.Top - 1100f
                || n.Position.X < _baseArena.Left - 140f || n.Position.X > _baseArena.Right + 140f)
                n.Active = false;
        }
    }

    private void Spawn3DLaserGrid(int idx)
    {
        for (int i = 0; i < MaxGrids; i++)
        {
            if (_grids[i].Active) continue;

            float w = _baseArena.Width;
            float h = _baseArena.Height;

            // Чётные сетки — обычные (0°), нечётные — наклонные (±38°)!
            bool isTilted = (idx % 2 == 1);
            float rotRad = isTilted ? (((idx / 2) % 2 == 0 ? 1f : -1f) * MathHelper.ToRadians(38f)) : 0f;
            float offX = ((idx / 2) % 2 == 0) ? -0.05f : 0.05f;
            float offY = ((idx / 2) % 2 == 0) ? -0.06f : 0.06f;

            _grids[i] = new GridWave3D
            {
                Active = true,
                DepthZ = 5.4f,
                SpawnZ = 5.4f,
                ApproachSpeed = 0.064f * _orbs.DepthApproachSpeedMult,
                RotationRad = rotRad,
                IsEmerald = isTilted,
                Flash01 = 0f,
                FiredSound = false,
                LX0 = w * (-0.36f + offX),
                LX1 = w * (-0.12f + offX),
                LX2 = w * ( 0.12f + offX),
                LX3 = w * ( 0.36f + offX),
                LY0 = h * (-0.32f + offY),
                LY1 = h * ( 0.00f + offY),
                LY2 = h * ( 0.32f + offY)
            };
            return;
        }
    }

    // =========================================================================
    // ЭТАП 2 (8–16с): ЧИТАЕМЫЕ МЕДЛЕННЫЕ 3D-ПАРАБОЛЫ (В 2.3x МЕДЛЕННЕЕ!) + ЛАЗЕР КАЖДЫЕ 1.5с
    // =========================================================================

    private void UpdateStage2_ReadableParabolasAndLaser(int tick, Player target, Vector2 bossCenter, Action<float> pulseBossCast)
    {
        int stageTick = tick - Stage1EndTick;

        if (stageTick >= 16 && stageTick <= 455)
        {
            _spawnAccum += 0.828f * _phase.DensityMult * (1f + _orbs.BonusProjectileCount * 0.08f); // Игл на 10% меньше!
            while (_spawnAccum >= 1f)
            {
                _spawnAccum -= 1f;
                bool parryable = ShouldRollParry(14);
                byte mode = parryable
                    ? AxiomNeedleParryHelper.RollParryMode(ref _parryIssuedCounter, ref _healsSpawnedThisAttack, maxHealsPerAttack: 2, healEvery: 4)
                    : (Main.rand.NextBool() ? (byte)0 : (byte)1);
                bool isHeal = mode == AxiomNeedleParryHelper.ColorModeParryHeal;
                int side = Main.rand.NextBool() ? -1 : 1;

                float y0 = Main.rand.NextFloat(_baseArena.Top + 65f, _baseArena.Bottom - 65f);
                float y1 = Math.Clamp(y0 + Main.rand.NextFloat(-210f, 210f), _baseArena.Top + 65f, _baseArena.Bottom - 65f);
                float arcY = Main.rand.NextFloat(-130f, 130f);

                // В центральной полосе игл меньше на 10%+ (разгружаем самую середину прямоугольной арены!)
                float centerCrossY = (y0 + y1) * 0.5f + arcY;
                if (!parryable && MathF.Abs(centerCrossY - _obbCenter.Y) < _baseArena.Height * 0.24f && Main.rand.NextFloat() < 0.16f)
                    continue;

                // Скорость игл на 15% ниже (0.00425..0.00578), а хилящий зелёный снаряд ещё на 40% медленнее!
                float baseSpd = Main.rand.NextFloat(0.00425f, 0.00578f) * MathHelper.Lerp(1f, _orbs.ProjectileSpeedMult, 0.55f);
                if (isHeal)
                    baseSpd *= AxiomNeedleParryHelper.HealSpeedMult;

                SpawnEdgeDepthArc(
                    fromSide: side,
                    startY: y0,
                    endY: y1,
                    arcHeightY: arcY,
                    speed: baseSpd,
                    mode: mode,
                    len: parryable ? 52f : 44f,
                    wid: parryable ? 12.6f : 10.2f
                );
            }
        }

        float standingHalfW = _obbHalfExtents.Y;
        for (int i = 0; i < MaxArcNeedles; i++)
        {
            if (!_arcs[i].Active) continue;
            ref EdgeDepthArcNeedle a = ref _arcs[i];
            if (a.Parried)
            {
                a.ParriedAge++;
                Vector2 toBoss = bossCenter - a.LastProjectedWorld;
                if (toBoss.LengthSquared() <= 44f * 44f || a.ParriedAge >= 26) { a.Active = false; continue; }
                a.PrevProjectedWorld = a.LastProjectedWorld;
                a.LastProjectedWorld += toBoss.SafeNormalize(-Vector2.UnitY) * 44f;
                continue;
            }

            a.Progress01 += a.ProgressSpd;
            if (a.Progress01 >= 1f) { a.Active = false; continue; }

            float u = (a.Progress01 - 0.5f) * 2f;
            float z = 1.0f + 1.75f * (u * u);

            // Компенсируем перспективу по X, чтобы игла ВЫЛЕТАЛА РЕАЛЬНО ИЗ-ЗА КРАЁВ прямоугольной арены (снаружи синих линий!)
            // а на центре достигала Z = 1.0 и снова уходила ЗА противоположный край в глубину!
            float outerScreenOffset = standingHalfW + 135f;
            float screenXFromCenter = MathHelper.Lerp(a.FromSide * outerScreenOffset, -a.FromSide * outerScreenOffset, a.Progress01);
            float worldX = _obbCenter.X + screenXFromCenter * z;
            float worldY = MathHelper.Lerp(a.StartY, a.EndY, a.Progress01) + MathF.Sin(a.Progress01 * MathHelper.Pi) * a.ArcHeightY;

            Vector2 proj = EffectDrawing.Project3DParallaxWorld(new Vector2(worldX, worldY), z, _obbCenter, _playerParallaxNorm, 135f);
            a.PrevProjectedWorld = a.HasProj ? a.LastProjectedWorld : proj;
            a.LastProjectedWorld = proj;
            a.LastZ = z;
            a.HasProj = true;
        }

        if (stageTick >= 35 && (stageTick - 35) % 90 == 0 && stageTick <= 440)
        {
            float ang = Main.rand.NextFloat(0f, MathHelper.Pi);
            Vector2 dir = ang.ToRotationVector2();
            _singleLaser = new TargetedLaser
            {
                Active = true,
                StartWorld = target.Center - dir * 1300f,
                EndWorld = target.Center + dir * 1300f,
                LockPointWorld = target.Center,
                Age = 0,
                TelegraphTicks = 30,
                FireTicks = 16,
                IsEmerald = ((stageTick / 90) % 2 == 1),
                PlayedSound = false
            };
            pulseBossCast(0.75f);
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item15 with { Pitch = 0.45f, Volume = 0.45f }, target.Center);
        }

        if (_singleLaser.Active)
        {
            _singleLaser.Age++;
            if (_singleLaser.Age == _singleLaser.TelegraphTicks && !_singleLaser.PlayedSound)
            {
                _singleLaser.PlayedSound = true;
                if (!Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.35f, Volume = 0.62f }, _singleLaser.LockPointWorld);
            }
            if (_singleLaser.Age >= _singleLaser.TelegraphTicks + _singleLaser.FireTicks)
                _singleLaser.Active = false;
        }
    }

    // =========================================================================
    // ЭТАП 3 (16–32с / 16 СЕК!): СВЕРХПЛОТНЫЙ ТРАФИК 3D-ФИГУР И КЛАССИЧЕСКИЕ ПАТТЕРНЫ!
    // =========================================================================

    private void UpdateStage3_DenseClassic3DTunnel(int tick, Vector2 bossCenter, Action<float> pulseBossCast)
    {
        if (tick < Stage3EndTick - 55)
        {
            _tunnelSpawnTimer--;
            if (_tunnelSpawnTimer <= 0)
            {
                _tunnelSpawnTimer = SpawnNextSequencedTunnelBeat(pulseBossCast);
            }
        }

        for (int i = 0; i < MaxTunnelObs; i++)
        {
            if (!_tunnelObs[i].Active) continue;
            ref TunnelObstacle3D o = ref _tunnelObs[i];
            if (o.WasParried)
            {
                o.ParriedAge++;
                if (o.ParriedAge >= 16) o.Active = false;
                continue;
            }

            o.DepthZ -= o.ApproachSpeed;
            o.Rotation += o.AngularSpeed;
            if (o.DepthZ <= 0.22f)
                o.Active = false;
        }
    }

    /// <summary>
    /// Генерирует 8 плотных классических 3D-последовательностей (туннели из фигур, L-R слалом, пресс, шахматы, спирали, кресты).
    /// Возвращает задержку в тиках до следующего элемента последовательности!
    /// </summary>
    private int SpawnNextSequencedTunnelBeat(Action<float> pulseBossCast)
    {
        float halfW = _obbHalfExtents.Y; // ~324px (+10% шире!)
        float halfH = _obbHalfExtents.X; // ~522px на 1080p
        float speedZ = 0.0528f * _orbs.DepthApproachSpeedMult * _phase.SpeedMult; // Всё быстрее на +10%!
        int seq = _seqIndex % 8;
        int step = _seqStep;
        byte col = (byte)((_seqIndex + step) % 2);

        int delay;
        int seqLength;

        switch (seq)
        {
            case 0:
            {
                // ПАТТЕРН 1: КЛАССИЧЕСКИЙ L -> R -> L -> R СЛАЛОМ (левая часть -> сразу правая часть!)
                seqLength = 6;
                bool blockLeft = (step % 2 == 0);
                float slabHalfW = halfW * 0.56f; // Закрывает 56% ширины слева/справа -> нужно быстро вилять вокруг центра!
                float offsetX = (blockLeft ? -1f : 1f) * (halfW - slabHalfW);

                InsertTunnelObstacle(new TunnelObstacle3D
                {
                    Active = true,
                    Kind = EffectDrawing.TunnelObstacleKind.TiltedMonolithSlab,
                    LocalOffsetFromCenter = new Vector2(offsetX, 0f),
                    HalfExtentsPx = new Vector2(slabHalfW, halfH * 0.94f),
                    Rotation = 0f,
                    AngularSpeed = 0f,
                    DepthZ = 3.8f,
                    SpawnZ = 3.8f,
                    ApproachSpeed = speedZ * 1.08f,
                    ColorMode = col
                });

                if (step is 1 or 3 or 5)
                {
                    float openCenterX = (blockLeft ? 1f : -1f) * (halfW * 0.44f);
                    SpawnParryRingAt(new Vector2(openCenterX, Main.rand.NextFloat(-140f, 140f)), speedZ * 1.08f);
                }

                delay = 16; // Плотнейший быстрый ритм влево-вправо!
                break;
            }

            case 1:
            {
                // ПАТТЕРН 2: ЦЕЛЫЙ 3D-ТУННЕЛЬ ИЗ ПОЛЫХ ФИГУР (ПРОЛЁТ СКВОЗЬ 7 ИЗВИВАЮЩИХСЯ РАМОК ПОДРЯД!)
                seqLength = 7;
                float t = step / 6f;
                float snakeX = MathF.Sin(t * MathHelper.TwoPi) * (halfW * 0.34f);
                float snakeY = MathF.Cos(t * MathHelper.Pi * 1.5f) * (halfH * 0.32f);
                float rot = MathF.Sin(t * MathHelper.TwoPi) * 0.42f;

                InsertTunnelObstacle(new TunnelObstacle3D
                {
                    Active = true,
                    Kind = EffectDrawing.TunnelObstacleKind.InvertedRectFrame,
                    LocalOffsetFromCenter = new Vector2(snakeX, snakeY),
                    HalfExtentsPx = new Vector2(halfW * 0.58f, halfH * 0.25f),
                    Rotation = rot,
                    AngularSpeed = (step % 2 == 0 ? 1f : -1f) * 0.008f,
                    DepthZ = 3.8f,
                    SpawnZ = 3.8f,
                    ApproachSpeed = speedZ,
                    ColorMode = col
                });

                if (step is 1 or 3 or 5)
                    SpawnParryRingAt(new Vector2(snakeX, snakeY), speedZ);
                delay = 11; // Сплошной 3D-червоточный туннель из фигур!
                break;
            }

            case 2:
            {
                // ПАТТЕРН 3: ЦЕНТРАЛЬНЫЙ ПРЕСС -> ДВОЙНОЙ КРАЕВОЙ ЗАЖИМ (ЦЕНТР -> КРАЯ -> ЦЕНТР -> КРАЯ)
                seqLength = 4;
                if (step % 2 == 0)
                {
                    // Закрывает центр (игрок уходит влево или вправо)
                    InsertTunnelObstacle(new TunnelObstacle3D
                    {
                        Active = true,
                        Kind = EffectDrawing.TunnelObstacleKind.TiltedMonolithSlab,
                        LocalOffsetFromCenter = Vector2.Zero,
                        HalfExtentsPx = new Vector2(halfW * 0.46f, halfH * 0.92f),
                        Rotation = 0f,
                        AngularSpeed = 0f,
                        DepthZ = 3.8f,
                        SpawnZ = 3.8f,
                        ApproachSpeed = speedZ * 1.04f,
                        ColorMode = 0
                    });
                }
                else
                {
                    // Закрывает ОБА края одновременно (игрок ныряет обратно в центральный просвет!)
                    float sideHalfW = halfW * 0.32f;
                    InsertTunnelObstacle(new TunnelObstacle3D
                    {
                        Active = true,
                        Kind = EffectDrawing.TunnelObstacleKind.TiltedMonolithSlab,
                        LocalOffsetFromCenter = new Vector2(-(halfW - sideHalfW), 0f),
                        HalfExtentsPx = new Vector2(sideHalfW, halfH * 0.92f),
                        DepthZ = 3.8f, SpawnZ = 3.8f, ApproachSpeed = speedZ * 1.04f, ColorMode = 1
                    });
                    InsertTunnelObstacle(new TunnelObstacle3D
                    {
                        Active = true,
                        Kind = EffectDrawing.TunnelObstacleKind.TiltedMonolithSlab,
                        LocalOffsetFromCenter = new Vector2(halfW - sideHalfW, 0f),
                        HalfExtentsPx = new Vector2(sideHalfW, halfH * 0.92f),
                        DepthZ = 3.8f, SpawnZ = 3.8f, ApproachSpeed = speedZ * 1.04f, ColorMode = 1
                    });
                    if (step is 1 or 3)
                        SpawnParryRingAt(new Vector2(0f, Main.rand.NextFloat(-100f, 100f)), speedZ * 1.04f);
                }
                delay = 20;
                break;
            }

            case 3:
            {
                // ПАТТЕРН 4: ВЕРХ-НИЗ ГИЛЬОТИНЫ + ДИАГОНАЛЬНЫЕ НАКЛОННЫЕ РАМКИ
                seqLength = 5;
                bool blockTop = (step % 2 == 0);
                float slabHalfH = halfH * 0.54f;
                InsertTunnelObstacle(new TunnelObstacle3D
                {
                    Active = true,
                    Kind = EffectDrawing.TunnelObstacleKind.TiltedMonolithSlab,
                    LocalOffsetFromCenter = new Vector2(0f, (blockTop ? -1f : 1f) * (halfH - slabHalfH)),
                    HalfExtentsPx = new Vector2(halfW * 0.94f, slabHalfH),
                    DepthZ = 3.8f, SpawnZ = 3.8f, ApproachSpeed = speedZ * 1.06f, ColorMode = col
                });
                if (step is 1 or 3)
                    SpawnParryRingAt(new Vector2(Main.rand.NextFloat(-halfW * 0.32f, halfW * 0.32f), (blockTop ? 1f : -1f) * (halfH * 0.44f)), speedZ * 1.06f);
                delay = 18;
                break;
            }

            case 4:
            {
                // ПАТТЕРН 5: ЧЕРЕДУЮЩИЕСЯ + / × 3D-КРЕСТЫ + СПИРАЛЬ В ФИНАЛЕ
                seqLength = 4;
                if (step < 3)
                {
                    InsertTunnelObstacle(new TunnelObstacle3D
                    {
                        Active = true,
                        Kind = EffectDrawing.TunnelObstacleKind.RotatingCross,
                        LocalOffsetFromCenter = new Vector2(0f, Main.rand.NextFloat(-halfH * 0.14f, halfH * 0.14f)),
                        HalfExtentsPx = new Vector2(Math.Max(halfW, halfH) * 0.92f, 11f),
                        Rotation = (step % 2 == 0) ? 0f : MathHelper.PiOver4,
                        AngularSpeed = (step % 2 == 0 ? 1f : -1f) * 0.018f,
                        DepthZ = 3.8f, SpawnZ = 3.8f, ApproachSpeed = speedZ, ColorMode = col
                    });
                    delay = 20;
                }
                else
                {
                    InsertTunnelObstacle(new TunnelObstacle3D
                    {
                        Active = true,
                        Kind = EffectDrawing.TunnelObstacleKind.SpiralTurbine,
                        LocalOffsetFromCenter = Vector2.Zero,
                        HalfExtentsPx = new Vector2(halfW * 1.18f, 10f),
                        Rotation = 0f,
                        AngularSpeed = 0.040f,
                        DepthZ = 3.8f, SpawnZ = 3.8f, ApproachSpeed = speedZ, ColorMode = 1
                    });
                    SpawnParryRingAt(new Vector2(0f, 140f), speedZ);
                    delay = 26;
                }
                break;
            }

            case 5:
            {
                // ПАТТЕРН 6: КЛАССИЧЕСКАЯ ШАХМАТНАЯ ДОСКА (ВЕРХ-ЛЕВО + НИЗ-ПРАВО <-> ВЕРХ-ПРАВО + НИЗ-ЛЕВО!)
                seqLength = 4;
                float qW = halfW * 0.50f;
                float qH = halfH * 0.48f;
                float sgn = (step % 2 == 0) ? -1f : 1f;
                InsertTunnelObstacle(new TunnelObstacle3D
                {
                    Active = true,
                    Kind = EffectDrawing.TunnelObstacleKind.TiltedMonolithSlab,
                    LocalOffsetFromCenter = new Vector2(sgn * qW, -qH),
                    HalfExtentsPx = new Vector2(qW * 0.96f, qH * 0.94f),
                    DepthZ = 3.8f, SpawnZ = 3.8f, ApproachSpeed = speedZ * 1.05f, ColorMode = 0
                });
                InsertTunnelObstacle(new TunnelObstacle3D
                {
                    Active = true,
                    Kind = EffectDrawing.TunnelObstacleKind.TiltedMonolithSlab,
                    LocalOffsetFromCenter = new Vector2(-sgn * qW, qH),
                    HalfExtentsPx = new Vector2(qW * 0.96f, qH * 0.94f),
                    DepthZ = 3.8f, SpawnZ = 3.8f, ApproachSpeed = speedZ * 1.05f, ColorMode = 1
                });
                if (step is 1 or 3)
                    SpawnParryRingAt(new Vector2(-sgn * qW, -qH * 0.65f), speedZ * 1.05f);
                delay = 20;
                break;
            }

            case 6:
            {
                // ПАТТЕРН 7: ДВОЙНОЙ ПРОТИВОХОДЯЩИЙ 3D-ТУННЕЛЬ РОМБОВ-РАМОК + СПИРАЛЬ!
                seqLength = 6;
                float rot = MathHelper.PiOver4 + step * 0.16f;
                float shiftX = MathF.Cos(step * 1.05f) * (halfW * 0.28f);
                float shiftY = MathF.Sin(step * 1.05f) * (halfH * 0.28f);
                InsertTunnelObstacle(new TunnelObstacle3D
                {
                    Active = true,
                    Kind = EffectDrawing.TunnelObstacleKind.InvertedRectFrame,
                    LocalOffsetFromCenter = new Vector2(shiftX, shiftY),
                    HalfExtentsPx = new Vector2(halfW * 0.54f, halfW * 0.54f), // Квадрат-ромб для пролёта!
                    Rotation = rot,
                    AngularSpeed = (step % 2 == 0 ? 1f : -1f) * 0.015f,
                    DepthZ = 3.8f, SpawnZ = 3.8f, ApproachSpeed = speedZ * 1.04f, ColorMode = col
                });
                if (step is 1 or 3 or 5)
                    SpawnParryRingAt(new Vector2(shiftX, shiftY), speedZ * 1.04f);
                delay = 12;
                break;
            }

            default:
            {
                // ПАТТЕРН 8: УСКОРЕННЫЙ ФИНАЛЬНЫЙ L-R-L-R СЛАЛОМ + ДВЕ СПИРАЛИ В ПРОТИВОФАЗЕ!
                seqLength = 6;
                if (step < 4)
                {
                    bool blockLeft = (step % 2 == 0);
                    float slabHalfW = halfW * 0.58f;
                    InsertTunnelObstacle(new TunnelObstacle3D
                    {
                        Active = true,
                        Kind = EffectDrawing.TunnelObstacleKind.TiltedMonolithSlab,
                        LocalOffsetFromCenter = new Vector2((blockLeft ? -1f : 1f) * (halfW - slabHalfW), 0f),
                        HalfExtentsPx = new Vector2(slabHalfW, halfH * 0.94f),
                        DepthZ = 3.8f, SpawnZ = 3.8f, ApproachSpeed = speedZ * 1.14f, ColorMode = col
                    });
                    delay = 14;
                }
                else
                {
                    InsertTunnelObstacle(new TunnelObstacle3D
                    {
                        Active = true,
                        Kind = EffectDrawing.TunnelObstacleKind.SpiralTurbine,
                        LocalOffsetFromCenter = Vector2.Zero,
                        HalfExtentsPx = new Vector2(halfW * 1.18f, 10f),
                        Rotation = step * 0.8f,
                        AngularSpeed = (step % 2 == 0 ? 1f : -1f) * 0.044f,
                        DepthZ = 3.8f, SpawnZ = 3.8f, ApproachSpeed = speedZ * 1.06f, ColorMode = col
                    });
                    delay = 22;
                }
                break;
            }
        }

        _seqStep++;
        if (_seqStep >= seqLength)
        {
            _seqStep = 0;
            _seqIndex++;
            delay += 12; // Короткий вдох между классическими секвенциями
        }

        pulseBossCast(0.45f);
        if (!Main.dedServ && _seqStep % 2 == 0)
            SoundEngine.PlaySound(SoundID.Item15 with { Pitch = 0.28f + seq * 0.06f, Volume = 0.30f }, _obbCenter);

        return Math.Max(8, (int)MathF.Round(delay * 0.90f)); // +10% быстрее темп спавна!
    }

    private void SpawnParryRingAt(Vector2 localOffset, float approachSpd)
    {
        InsertTunnelObstacle(new TunnelObstacle3D
        {
            Active = true,
            Kind = EffectDrawing.TunnelObstacleKind.GoldenParryRing,
            LocalOffsetFromCenter = localOffset,
            HalfExtentsPx = new Vector2(68f, 68f),
            Rotation = 0f,
            AngularSpeed = 0.045f,
            DepthZ = 3.8f,
            SpawnZ = 3.8f,
            ApproachSpeed = approachSpd,
            ColorMode = 2
        });
    }

    private void InsertTunnelObstacle(TunnelObstacle3D obs)
    {
        for (int i = 0; i < MaxTunnelObs; i++)
        {
            if (!_tunnelObs[i].Active) { _tunnelObs[i] = obs; return; }
        }
    }

    private bool ShouldRollParry(int every)
    {
        _parryRollCounter++;
        if (_parryRollCounter >= every) { _parryRollCounter = 0; return true; }
        return false;
    }

    private void SpawnBallistic(Vector2 pos, Vector2 vel, float grav, byte mode, float len, float wid)
    {
        for (int i = 0; i < MaxBallistic; i++)
        {
            if (_ballistic[i].Active) continue;
            _ballistic[i] = new BallisticNeedle
            {
                Active = true, Position = pos, Velocity = vel, Rotation = vel.ToRotation(),
                GravityY = grav, LengthPx = len, WidthPx = wid, ColorMode = mode, Seed01 = Main.rand.NextFloat()
            };
            return;
        }
    }

    private void SpawnEdgeDepthArc(int fromSide, float startY, float endY, float arcHeightY, float speed, byte mode, float len, float wid)
    {
        for (int i = 0; i < MaxArcNeedles; i++)
        {
            if (_arcs[i].Active) continue;
            _arcs[i] = new EdgeDepthArcNeedle
            {
                Active = true, Progress01 = 0f, ProgressSpd = speed, FromSide = fromSide,
                StartY = startY, EndY = endY, ArcHeightY = arcHeightY,
                ColorMode = mode, LengthPx = len, WidthPx = wid, Seed01 = Main.rand.NextFloat(), LastZ = 2.75f
            };
            return;
        }
    }

    // =========================================================================
    // ПАРИРОВАНИЕ И КОЛЛИЗИИ
    // =========================================================================

    public bool TryParry(Player player, Vector2 prevCenter, Vector2 curCenter, float parryRadius, out StarParryResult result)
    {
        for (int i = 0; i < MaxBallistic; i++)
        {
            if (!_ballistic[i].Active || !AxiomNeedleParryHelper.IsParryableMode(_ballistic[i].ColorMode) || _ballistic[i].Parried) continue;
            float r = parryRadius + 26f;
            if (StarVesselPlayer.DistancePointToSegmentSq(_ballistic[i].Position, prevCenter, curCenter) <= r * r)
            {
                _ballistic[i].Parried = true;
                _ballistic[i].ParriedAge = 0;
                result = AxiomNeedleParryHelper.CreateParryResult(_ballistic[i].ColorMode, _ballistic[i].Position, 1.0f);
                return true;
            }
        }

        if (!_stage2Dissolving)
        {
            for (int i = 0; i < MaxArcNeedles; i++)
            {
                if (!_arcs[i].Active || !_arcs[i].HasProj || !AxiomNeedleParryHelper.IsParryableMode(_arcs[i].ColorMode) || _arcs[i].Parried) continue;
                if (_arcs[i].LastZ < 0.78f || _arcs[i].LastZ > 1.26f) continue;

                float r = parryRadius + 28f;
                if (StarVesselPlayer.DistancePointToSegmentSq(_arcs[i].LastProjectedWorld, prevCenter, curCenter) <= r * r)
                {
                    _arcs[i].Parried = true;
                    _arcs[i].ParriedAge = 0;
                    result = AxiomNeedleParryHelper.CreateParryResult(_arcs[i].ColorMode, _arcs[i].LastProjectedWorld, 1.0f);
                    return true;
                }
            }
        }

        for (int i = 0; i < MaxTunnelObs; i++)
        {
            if (!_tunnelObs[i].Active || _tunnelObs[i].ColorMode != 2 || _tunnelObs[i].WasParried) continue;
            if (_tunnelObs[i].DepthZ < 0.72f || _tunnelObs[i].DepthZ > 1.30f) continue;

            Vector2 center = _obbCenter + _tunnelObs[i].LocalOffsetFromCenter;
            float r = parryRadius + _tunnelObs[i].HalfExtentsPx.X;
            if (StarVesselPlayer.DistancePointToSegmentSq(center, prevCenter, curCenter) <= r * r)
            {
                _tunnelObs[i].WasParried = true;
                _tunnelObs[i].ParriedAge = 0;
                result = new StarParryResult(true, center, 1, 1.25f);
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

        // 1. 3D-решётки лазеров на Z = 1.0
        for (int i = 0; i < MaxGrids; i++)
        {
            if (!_grids[i].Active || _grids[i].DepthZ < 0.90f || _grids[i].DepthZ > 1.08f)
                continue;

            ref readonly GridWave3D g = ref _grids[i];
            const float halfW = 10f;
            Vector2 van = _baseArena.Center.ToVector2();
            Vector2 ax = g.RotationRad.ToRotationVector2();
            Vector2 ay = (g.RotationRad + MathHelper.PiOver2).ToRotationVector2();
            float span = MathF.Sqrt(_baseArena.Width * _baseArena.Width + _baseArena.Height * _baseArena.Height) * 0.56f;

            Span<float> lx = [g.LX0, g.LX1, g.LX2, g.LX3];
            for (int k = 0; k < lx.Length; k++)
            {
                Vector2 a = van + ax * lx[k] - ay * span;
                Vector2 b = van + ax * lx[k] + ay * span;
                if (StarVesselPlayer.SweptCircleIntersectsBeam(prevCenter, player.Center, greenHitboxRadius, a, b, halfW))
                { HurtPlayer(player, (int)(_damage * 1.12f)); return; }
            }
            Span<float> ly = [g.LY0, g.LY1, g.LY2];
            for (int k = 0; k < ly.Length; k++)
            {
                Vector2 a = van - ax * span + ay * ly[k];
                Vector2 b = van + ax * span + ay * ly[k];
                if (StarVesselPlayer.SweptCircleIntersectsBeam(prevCenter, player.Center, greenHitboxRadius, a, b, halfW))
                { HurtPlayer(player, (int)(_damage * 1.12f)); return; }
            }
        }

        // 2. Баллистические иглы
        for (int i = 0; i < MaxBallistic; i++)
        {
            if (!_ballistic[i].Active || _ballistic[i].Parried) continue;
            BallisticNeedle n = _ballistic[i];
            if (SweptHitsOrientedBox(prevCenter, player.Center, greenHitboxRadius, n.Position, n.Rotation, n.LengthPx * 0.40f, n.WidthPx * 0.34f))
            { HurtPlayer(player, _damage); return; }
        }

        // 3. 3D-параболические иглы Этапа 2 (дамажат строго на Z ∈ [0.85, 1.18]!)
        if (!_stage2Dissolving)
        {
            for (int i = 0; i < MaxArcNeedles; i++)
            {
                if (!_arcs[i].Active || !_arcs[i].HasProj || _arcs[i].Parried) continue;
                if (_arcs[i].LastZ < 0.85f || _arcs[i].LastZ > 1.18f) continue;

                EdgeDepthArcNeedle a = _arcs[i];
                float rot = (a.LastProjectedWorld - a.PrevProjectedWorld).ToRotation();
                if (SweptHitsOrientedBox(prevCenter, player.Center, greenHitboxRadius, a.LastProjectedWorld, rot, a.LengthPx * 0.38f, a.WidthPx * 0.32f))
                { HurtPlayer(player, _damage); return; }
            }
        }

        // 4. Прицельный лазер Этапа 2
        if (_singleLaser.Active && _singleLaser.Age >= _singleLaser.TelegraphTicks && _singleLaser.Age < _singleLaser.TelegraphTicks + _singleLaser.FireTicks)
        {
            if (StarVesselPlayer.SweptCircleIntersectsBeam(prevCenter, player.Center, greenHitboxRadius, _singleLaser.StartWorld, _singleLaser.EndWorld, 11f))
            { HurtPlayer(player, (int)(_damage * 1.15f)); return; }
        }

        // 5. Плотный 3D Z-туннель (Этап 3)
        for (int i = 0; i < MaxTunnelObs; i++)
        {
            if (!_tunnelObs[i].Active || _tunnelObs[i].WasParried) continue;
            TunnelObstacle3D o = _tunnelObs[i];
            if (o.DepthZ < 0.90f || o.DepthZ > 1.10f) continue;

            Vector2 c = _obbCenter + o.LocalOffsetFromCenter;
            if (o.Kind == EffectDrawing.TunnelObstacleKind.TiltedMonolithSlab)
            {
                if (SweptHitsOrientedBox(prevCenter, player.Center, greenHitboxRadius, c, o.Rotation, o.HalfExtentsPx.X, o.HalfExtentsPx.Y))
                { HurtPlayer(player, _damage); return; }
            }
            else if (o.Kind == EffectDrawing.TunnelObstacleKind.InvertedRectFrame)
            {
                Vector2 rel = (player.Center - c).RotatedBy(-o.Rotation);
                bool insideOuter = MathF.Abs(rel.X) <= o.HalfExtentsPx.X + greenHitboxRadius && MathF.Abs(rel.Y) <= o.HalfExtentsPx.Y + greenHitboxRadius;
                bool strictlyInsideHole = MathF.Abs(rel.X) <= o.HalfExtentsPx.X * 0.62f - greenHitboxRadius && MathF.Abs(rel.Y) <= o.HalfExtentsPx.Y * 0.62f - greenHitboxRadius;
                if (insideOuter && !strictlyInsideHole)
                { HurtPlayer(player, _damage); return; }
            }
            else if (o.Kind == EffectDrawing.TunnelObstacleKind.RotatingCross)
            {
                for (int arm = 0; arm < 2; arm++)
                {
                    Vector2 dir = (o.Rotation + arm * MathHelper.PiOver2).ToRotationVector2();
                    if (StarVesselPlayer.SweptCircleIntersectsBeam(prevCenter, player.Center, greenHitboxRadius,
                        c - dir * o.HalfExtentsPx.X, c + dir * o.HalfExtentsPx.X, 9.5f))
                    { HurtPlayer(player, _damage); return; }
                }
            }
            else if (o.Kind == EffectDrawing.TunnelObstacleKind.SpiralTurbine)
            {
                const int arms = 3;
                const int segs = 6;
                for (int arm = 0; arm < arms; arm++)
                {
                    float baseAng = o.Rotation + arm * (MathHelper.TwoPi / arms);
                    Vector2 prevPt = c;
                    for (int s = 1; s <= segs; s++)
                    {
                        float frac = s / (float)segs;
                        Vector2 curPt = c + (baseAng + frac * 1.18f).ToRotationVector2() * (frac * o.HalfExtentsPx.X);
                        if (StarVesselPlayer.SweptCircleIntersectsBeam(prevCenter, player.Center, greenHitboxRadius, prevPt, curPt, 9.0f))
                        { HurtPlayer(player, _damage); return; }
                        prevPt = curPt;
                    }
                }
            }
            else if (o.Kind == EffectDrawing.TunnelObstacleKind.GoldenParryRing)
            {
                if (SweptHitsOrientedBox(prevCenter, player.Center, greenHitboxRadius, c, o.Rotation, o.HalfExtentsPx.X, o.HalfExtentsPx.X))
                { HurtPlayer(player, _damage); return; }
            }
        }
    }

    private static bool SweptHitsOrientedBox(Vector2 segA, Vector2 segB, float radius, Vector2 boxCenter, float boxRot, float halfW, float halfH)
    {
        float reach = MathF.Max(halfW, halfH) + radius + 54f;
        if (MathF.Abs(segB.X - boxCenter.X) > reach && MathF.Abs(segA.X - boxCenter.X) > reach) return false;
        if (MathF.Abs(segB.Y - boxCenter.Y) > reach && MathF.Abs(segA.Y - boxCenter.Y) > reach) return false;

        float rSq = radius * radius;
        float dist = Vector2.Distance(segA, segB);
        int steps = Math.Max(1, (int)MathF.Ceiling(dist / Math.Max(3f, radius)));
        float cos = MathF.Cos(-boxRot);
        float sin = MathF.Sin(-boxRot);

        for (int k = 0; k <= steps; k++)
        {
            Vector2 p = Vector2.Lerp(segA, segB, k / (float)steps) - boxCenter;
            float lx = p.X * cos - p.Y * sin;
            float ly = p.X * sin + p.Y * cos;
            float cx = Math.Clamp(lx, -halfW, halfW);
            float cy = Math.Clamp(ly, -halfH, halfH);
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
    // ОТРИСОВКА
    // =========================================================================

    public void DrawUnderlay(SpriteBatch sb)
    {
        Color sapphire = new(34, 152, 255);
        Color emerald  = new(32, 238, 146);

        if (_currentTick < Stage1EndTick)
        {
            // ГИГАНТСКИЙ ГЛУБОКИЙ 3D-КУБ ПРОСТРАНСТВА + 3D WARP-ЧАСТИЦЫ!
            EffectDrawing.DrawGiantDeepCubeSpace(sb, _baseArena, _playerParallaxNorm, intensity01: 1.0f, pulseFlash01: _cubeRoomFlash);
            EffectDrawing.Draw3DDepthWarpParticles(sb, _baseArena, _obbCenter, _playerParallaxNorm, 0.72f, speedScale: 1.15f);
        }
        else if (_tunnelBlend > 0.02f)
        {
            EffectDrawing.Draw3DDepthTunnelBackdrop(sb, _obbCenter, _obbHalfExtents, _obbRotation, _tunnelBlend, _playerParallaxNorm);
            EffectDrawing.Draw3DDepthWarpParticles(sb, _baseArena, _obbCenter, _playerParallaxNorm, 0.85f * _tunnelBlend, speedScale: 1.75f);
        }

        EffectDrawing.DrawArenaEdgePulseGlow(sb, _baseArena, Color.Lerp(sapphire, emerald, 0.5f + 0.5f * MathF.Sin(Main.GlobalTimeWrappedHourly * 3f)), 0.34f + 0.30f * _cubeRoomFlash);

        if (_castRingProgress < 1f)
            EffectDrawing.DrawBossCastShockRing(sb, _castRingOrigin, _castRingProgress, emerald, 380f);

        for (int i = 0; i < MaxGrids; i++)
        {
            if (_grids[i].Active && _grids[i].DepthZ > 1.05f)
                DrawSingleGridWave(sb, in _grids[i]);
        }

        DrawTunnelObstaclesPass(sb, foregroundPass: false);
    }

    public void DrawHazards(SpriteBatch sb)
    {
        for (int i = 0; i < MaxGrids; i++)
        {
            if (_grids[i].Active && _grids[i].DepthZ <= 1.05f)
                DrawSingleGridWave(sb, in _grids[i]);
        }

        bool hasBallistic = false;
        for (int i = 0; i < MaxBallistic; i++) { if (_ballistic[i].Active) { hasBallistic = true; break; } }
        if (hasBallistic)
        {
            bool batch = EffectDrawing.BeginAxiomNeedleBatch(sb, 0f, phase2Palette: true);
            for (int i = 0; i < MaxBallistic; i++)
            {
                if (!_ballistic[i].Active) continue;
                BallisticNeedle n = _ballistic[i];
                float alpha = n.Parried ? Math.Clamp(1f - n.ParriedAge / 28f, 0f, 1f) : 1f;
                EffectDrawing.DrawAxiomSculptedNeedle(sb, n.Position, n.Rotation, n.LengthPx, n.WidthPx, n.ColorMode, 0.65f, n.Seed01, alpha, batch, phase2Palette: true);
            }
            EffectDrawing.EndAxiomNeedleBatch(sb, batch);

            for (int i = 0; i < MaxBallistic; i++)
                if (_ballistic[i].Active && AxiomNeedleParryHelper.IsParryableMode(_ballistic[i].ColorMode) && !_ballistic[i].Parried)
                    AxiomNeedleParryHelper.DrawParryMarker(sb, _ballistic[i].ColorMode, _ballistic[i].Position, 1f);
        }

        DrawStage2ArcNeedles(sb);

        if (_singleLaser.Active)
        {
            float tele01 = _singleLaser.Age < _singleLaser.TelegraphTicks
                ? Math.Clamp(_singleLaser.Age / (float)_singleLaser.TelegraphTicks, 0f, 1f) : 0f;
            float fire01 = _singleLaser.Age >= _singleLaser.TelegraphTicks
                ? Math.Clamp(1f - MathF.Pow((_singleLaser.Age - _singleLaser.TelegraphTicks) / (float)_singleLaser.FireTicks, 1.8f), 0f, 1f) : 0f;

            EffectDrawing.Draw3DPersistentParallaxLaser(
                sb, _singleLaser.StartWorld, _singleLaser.EndWorld,
                tele01, fire01, halfWidthPx: 12f, isEmeraldVariant: _singleLaser.IsEmerald,
                _obbCenter, _playerParallaxNorm, seed: 4.2f
            );
        }

        DrawTunnelObstaclesPass(sb, foregroundPass: true);
    }

    private void DrawSingleGridWave(SpriteBatch sb, in GridWave3D g)
    {
        Span<float> lx = [g.LX0, g.LX1, g.LX2, g.LX3];
        Span<float> ly = [g.LY0, g.LY1, g.LY2];
        EffectDrawing.Draw3DParallaxLaserGrid(sb, _baseArena, lx, ly, g.RotationRad, g.DepthZ, g.SpawnZ, g.Flash01, g.IsEmerald, _playerParallaxNorm);
    }

    private void DrawStage2ArcNeedles(SpriteBatch sb)
    {
        int count = 0;
        for (int i = 0; i < MaxArcNeedles; i++)
            if (_arcs[i].Active && _arcs[i].HasProj)
                _sortScratch[count++] = i;
        if (count == 0)
            return;

        for (int i = 1; i < count; i++)
        {
            int idx = _sortScratch[i];
            float keyZ = _arcs[idx].LastZ;
            int j = i - 1;
            while (j >= 0 && _arcs[_sortScratch[j]].LastZ < keyZ)
            {
                _sortScratch[j + 1] = _sortScratch[j];
                j--;
            }
            _sortScratch[j + 1] = idx;
        }

        float dissolveFade = _stage2Dissolving ? Math.Clamp(1f - _stage2DissolveAge / 22f, 0f, 1f) : 1f;
        bool batch = EffectDrawing.BeginAxiomNeedleBatch(sb, _stage2Dissolving ? _localNeedleSort : 0f, phase2Palette: true);

        for (int k = 0; k < count; k++)
        {
            ref readonly EdgeDepthArcNeedle a = ref _arcs[_sortScratch[k]];
            float safeZ = Math.Max(0.25f, a.LastZ);
            float scale = 1f / safeZ;
            float inPlaneFocus = Math.Clamp(1f - MathF.Abs(safeZ - 1.0f) * 0.65f, 0.14f, 1.0f);
            float edgeFade = MathF.Sin(a.Progress01 * MathHelper.Pi);
            float alpha = a.Parried ? Math.Clamp(1f - a.ParriedAge / 26f, 0f, 1f) : (edgeFade * MathHelper.Lerp(0.32f, 1.0f, inPlaneFocus) * dissolveFade);

            float rot = (a.LastProjectedWorld - a.PrevProjectedWorld).LengthSquared() > 0.5f
                ? (a.LastProjectedWorld - a.PrevProjectedWorld).ToRotation()
                : (a.FromSide < 0 ? 0f : MathHelper.Pi);

            EffectDrawing.DrawAxiomSculptedNeedle(
                sb, a.LastProjectedWorld, rot,
                a.LengthPx * scale, a.WidthPx * scale,
                a.ColorMode, heat01: inPlaneFocus, a.Seed01, alpha, batch, phase2Palette: true
            );
        }

        EffectDrawing.EndAxiomNeedleBatch(sb, batch);

        if (!_stage2Dissolving)
        {
            for (int k = 0; k < count; k++)
            {
                ref readonly EdgeDepthArcNeedle a = ref _arcs[_sortScratch[k]];
                if (AxiomNeedleParryHelper.IsParryableMode(a.ColorMode) && !a.Parried && a.LastZ >= 0.80f && a.LastZ <= 1.24f)
                    AxiomNeedleParryHelper.DrawParryMarker(sb, a.ColorMode, a.LastProjectedWorld, 1f);
            }
        }
    }

    private void DrawTunnelObstaclesPass(SpriteBatch sb, bool foregroundPass)
    {
        int count = 0;
        for (int i = 0; i < MaxTunnelObs; i++)
        {
            if (!_tunnelObs[i].Active) continue;
            bool isFront = _tunnelObs[i].DepthZ <= 1.08f;
            if (isFront != foregroundPass) continue;
            _tunnelSortScratch[count++] = i;
        }
        if (count == 0)
            return;

        // Строгая сортировка по глубине Z (дальние фигуры первыми -> ближние поверх — туннель из фигур выглядит безупречно!)
        for (int i = 1; i < count; i++)
        {
            int idx = _tunnelSortScratch[i];
            float keyZ = _tunnelObs[idx].DepthZ;
            int j = i - 1;
            while (j >= 0 && _tunnelObs[_tunnelSortScratch[j]].DepthZ < keyZ)
            {
                _tunnelSortScratch[j + 1] = _tunnelSortScratch[j];
                j--;
            }
            _tunnelSortScratch[j + 1] = idx;
        }

        for (int k = 0; k < count; k++)
        {
            ref readonly TunnelObstacle3D o = ref _tunnelObs[_tunnelSortScratch[k]];
            float parryFade = o.WasParried ? Math.Clamp(1f - o.ParriedAge / 16f, 0f, 1f) : 1f;
            EffectDrawing.Draw3DExtrudedTunnelObstacle(
                sb, o.Kind, _obbCenter + o.LocalOffsetFromCenter,
                o.HalfExtentsPx, o.Rotation, o.DepthZ, o.SpawnZ, o.ColorMode,
                _obbCenter, _playerParallaxNorm, parryFade
            );
        }
    }
}
