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
/// ФАЗА 2 — АТАКА 3 — 3D Parallax Cubes (+белые глубокие кубы, широкий разброс размеров, быстрее и больше!) ->
/// Absorption Vortex -> Pixel-Precision Persistent 3D Lasers:
///  • Этап 1 (0–6с): Боевых сапфировых/изумрудных/золотых 3D-кубов больше, они чутка быстрее и гораздо разнообразнее
///    по размеру (от мелких 16px до гигантских 64px!), а в глубине (Z = 1.6..4.8) парят десятки декоративных БЕЛЫХ 3D-кубов!
///  • Этап 2 (6–7.2с): Axiom спиральным вихрем втягивает в себя ВСЕ кубы (включая глубокие белые!) с энергетическими нитями.
///  • Этап 3 (7.2–16с): ~30 постоянных объёмных 3D-лазеров с параллакс-шторой на всю длину арены -> финальный PixelSort!
/// </summary>
public sealed class Phase2CubeLatticeAttack : IAxiomAttack
{
    private const int CubesEndTick       = 360; // 6.0с
    private const int AbsorptionEndTick  = 432; // +1.2с вихрь втягивания
    private const int LastLaserSpawnTick = 872;
    private const int HoldCageEndTick    = 932;
    private const int DissolveEndTick    = 962;

    private struct CubeEntity
    {
        public bool Active;
        public bool IsDecorativeDeepWhite; // Белые кубы в глубине (не дамажат, но дают мощный 3D-объём и втягиваются в босса!)
        public Vector2 AnchorWorld;
        public Vector2 DriftVel;
        public float DepthZ;
        public float TargetZ;
        public float HalfSizePx;
        public float Yaw, Pitch, Roll;
        public float YawVel, PitchVel, RollVel;
        public byte ColorMode; // 0 = Sapphire, 1 = Emerald, 2 = Imperial Gold (Parryable), 3 = Pristine White
        public bool Parried;
        public int ParriedAge;
        public float Alpha;
    }

    private struct PersistentLaser3D
    {
        public bool Active;
        public Vector2 StartWorld;
        public Vector2 EndWorld;
        public int Age;
        public int TelegraphTicks;
        public float HalfWidthPx;
        public bool IsEmerald;
        public bool FiredSound;
        public float Seed;

        public bool IsDamaging => Active && Age >= TelegraphTicks;
    }

    private const int MaxCubes  = 156; // 96 боевых + 60 глубоких белых 3D-кубов!
    private const int MaxLasers = 220;

    private readonly CubeEntity[] _cubes = new CubeEntity[MaxCubes];
    private readonly EffectDrawing.ParallaxCubeDrawItem[] _cubeDrawBuf = new EffectDrawing.ParallaxCubeDrawItem[MaxCubes];
    private readonly PersistentLaser3D[] _lasers = new PersistentLaser3D[MaxLasers];

    private Rectangle _arena;
    private StarBossOrbProfile _orbs;
    private AxiomPhaseTuning _phase;
    private int _damage;
    private int _bossNpcIndex;

    private Vector2 _playerParallaxNorm;
    private float _cubeSpawnAccum;
    private int _cubeCounter;
    private int _laserCooldown;
    private int _laserCountSpawned;
    private bool _dissolving;
    private int _dissolveAge;
    private float _absorbPulse;
    private float _castRingProgress = 1f;
    private bool _lockPlayerBelowBoss;
    private Vector2 _castRingOrigin;

    public bool IsFinished { get; private set; }

    public void Begin(Rectangle arena, StarBossOrbProfile orbs, AxiomPhaseTuning phase, int baseDamage, int bossNpcIndex)
    {
        Clear();
        _arena = arena;
        _orbs = orbs;
        _phase = phase;
        _damage = baseDamage;
        _bossNpcIndex = bossNpcIndex;

        // 1. Много БЕЛЫХ 3D-кубов разного размера в глубоком 3D-космосе (Z = 1.65..4.8)!
        for (int i = 0; i < 52; i++)
            SpawnDeepWhiteCube();

        // 2. Стартовая волна боевых 3D-кубов (чутка больше: 22 вместо 16)
        for (int i = 0; i < 22; i++)
            SpawnDepthCube(initialZ: Main.rand.NextFloat(1.9f, 3.8f));

        IsFinished = false;
    }

    public void Clear()
    {
        for (int i = 0; i < MaxCubes; i++) _cubes[i].Active = false;
        for (int i = 0; i < MaxLasers; i++) _lasers[i].Active = false;
        _cubeSpawnAccum = 0f;
        _cubeCounter = 0;
        _laserCooldown = 0;
        _laserCountSpawned = 0;
        _dissolving = false;
        _dissolveAge = 0;
        _absorbPulse = 0f;
        _castRingProgress = 1f;
        _lockPlayerBelowBoss = false;
        IsFinished = false;
    }

    public bool TryGetCustomArenaObb(out Vector2 centerWorld, out Vector2 halfExtentsPx, out float rotationRad)
    {
        if (_lockPlayerBelowBoss && !_arena.IsEmpty)
        {
            // Во время фазы лазеров опускаем верхнюю границу арены чуть ниже кристалла Axiom (Top + 78px),
            // чтобы игрок физически не мог залезть выше босса и спрятаться от лучей!
            const float topExcludePx = 78f;
            float playableH = Math.Max(220f, _arena.Height - topExcludePx);
            centerWorld = new Vector2(_arena.Center.X, _arena.Top + topExcludePx + playableH * 0.5f);
            halfExtentsPx = new Vector2(_arena.Width * 0.5f - 4f, playableH * 0.5f - 4f);
            rotationRad = 0f;
            return true;
        }
        centerWorld = Vector2.Zero;
        halfExtentsPx = Vector2.Zero;
        rotationRad = 0f;
        return false;
    }

    public Vector2 ResolveBossTargetPosition(int tick, Rectangle liveArena)
    {
        if (tick < CubesEndTick)
            return new Vector2(liveArena.Center.X + MathF.Sin(tick * 0.025f) * 200f, liveArena.Top + 115f);
        // Ставим Axiom высоко к самому верхнему краю арены — прямо над линией потолка!
        return new Vector2(liveArena.Center.X, liveArena.Top + 26f);
    }

    public void Update(int tick, Rectangle liveArena, Player target, Vector2 bossCenter, Action<float> pulseBossCast)
    {
        _arena = liveArena;

        if (tick >= DissolveEndTick)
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
            _castRingProgress = Math.Min(1f, _castRingProgress + 0.045f);
        if (_absorbPulse > 0f)
            _absorbPulse = Math.Max(0f, _absorbPulse - 0.04f);

        // ЭТАП 1 (0–6с): Больше боевых кубов разного размера + глубокие белые 3D-кубы!
        if (tick < CubesEndTick)
        {
            _cubeSpawnAccum += 0.34f * _phase.DensityMult; // Чутка больше (0.34 вместо 0.24)
            while (_cubeSpawnAccum >= 1f)
            {
                _cubeSpawnAccum -= 1f;
                SpawnDepthCube(initialZ: Main.rand.NextFloat(2.8f, 4.1f));
            }

            UpdateCubes_Drift(bossCenter);
            return;
        }

        // ЭТАП 2 (6–7.2с): Спиральное втягивание ВСЕХ кубов (боевых и белых глубоких!) в Axiom!
        if (tick == CubesEndTick)
        {
            _absorbPulse = 1.0f;
            _castRingProgress = 0f;
            _castRingOrigin = bossCenter;
            pulseBossCast(1.0f);

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item119 with { Pitch = -0.25f, Volume = 0.85f }, bossCenter);
                ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(44, 198, 255), 0.14f, 2, 16, bossCenter);
            }
        }

        if (tick < AbsorptionEndTick)
        {
            float absorbT = (tick - CubesEndTick) / (float)(AbsorptionEndTick - CubesEndTick);
            _absorbPulse = Math.Max(_absorbPulse, absorbT);
            UpdateCubes_AbsorbIntoBoss(bossCenter, absorbT);
            return;
        }

        if (tick == AbsorptionEndTick)
        {
            _lockPlayerBelowBoss = true;
            for (int i = 0; i < MaxCubes; i++) _cubes[i].Active = false;
            _laserCooldown = 14;
            _castRingProgress = 0f;
            _castRingOrigin = bossCenter;
            pulseBossCast(1.0f);

            if (!Main.dedServ)
            {
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                    bossCenter, Vector2.UnitY, 9.0f, 16f, 12, 2400f, "Phase2LaserCageStart"));
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.30f, Volume = 0.82f }, bossCenter);
            }
        }

        // ЭТАП 3 (7.2–16с): Постоянные объёмные 3D-лазеры (микро-степ карман!)
        if (tick == HoldCageEndTick)
        {
            _lockPlayerBelowBoss = false;
            _dissolving = true;
            _dissolveAge = 0;
            pulseBossCast(1.0f);

            if (!Main.dedServ)
            {
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                    _arena.Center.ToVector2(), Vector2.UnitY, 12.5f, 18f, 16, 2600f, "Phase2LaserCageShatter"));
                StarVesselArenaSystem.TriggerChoreographyPixelSort(
                    _arena.Center.ToVector2(), 1.0f, 0f, 0.12f, 0.24f, 0.14f, 26);
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.15f, Volume = 0.82f }, _arena.Center.ToVector2());
            }
        }

        if (_dissolving)
        {
            _dissolveAge++;
            return;
        }

        if (tick <= LastLaserSpawnTick)
        {
            _laserCooldown--;
            if (_laserCooldown <= 0)
            {
                _laserCooldown = Math.Max(2, (int)MathF.Round(3.5f * _orbs.AttackCadenceMult)); // Ещё в 2 раза больше лучей (~125 лазеров)!
                SpawnPersistent3DLaserAtPlayer(target.Center, bossCenter);
                pulseBossCast(0.40f);
            }
        }

        for (int i = 0; i < MaxLasers; i++)
        {
            if (!_lasers[i].Active) continue;
            ref PersistentLaser3D l = ref _lasers[i];
            l.Age++;

            if (l.Age == l.TelegraphTicks && !l.FiredSound)
            {
                l.FiredSound = true;
                if (!Main.dedServ && (i % 2 == 0))
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = l.IsEmerald ? 0.50f : 0.28f, Volume = 0.34f }, l.StartWorld);
            }
        }
    }

    private void SpawnDeepWhiteCube()
    {
        for (int i = 0; i < MaxCubes; i++)
        {
            if (_cubes[i].Active) continue;

            float z = Main.rand.NextFloat(1.65f, 4.80f);
            // Разбрасываем широко по всему глубокому 3D-пространству, чтобы с учётом 1/Z заполняли весь экран!
            float spreadScale = Math.Min(2.4f, z * 0.72f);
            Vector2 pos = _arena.Center.ToVector2() + new Vector2(
                Main.rand.NextFloat(-_arena.Width * 0.52f, _arena.Width * 0.52f) * spreadScale,
                Main.rand.NextFloat(-_arena.Height * 0.52f, _arena.Height * 0.52f) * spreadScale
            );
            float ang = Main.rand.NextFloat(0f, MathHelper.TwoPi);
            float spd = Main.rand.NextFloat(0.8f, 2.4f);

            // Очень разный размер белых кубов в глубине (от 22px до огромных 92px монолитов!)
            float roll = Main.rand.NextFloat();
            float halfSz = roll < 0.45f ? Main.rand.NextFloat(22f, 38f)
                         : (roll < 0.82f ? Main.rand.NextFloat(42f, 66f) : Main.rand.NextFloat(70f, 96f));

            _cubes[i] = new CubeEntity
            {
                Active = true,
                IsDecorativeDeepWhite = true,
                AnchorWorld = pos,
                DriftVel = ang.ToRotationVector2() * spd,
                DepthZ = z,
                TargetZ = z,
                HalfSizePx = halfSz,
                Yaw = Main.rand.NextFloat(0f, MathHelper.TwoPi),
                Pitch = Main.rand.NextFloat(0f, MathHelper.TwoPi),
                Roll = Main.rand.NextFloat(0f, MathHelper.TwoPi),
                YawVel = Main.rand.NextFloat(-0.022f, 0.022f),
                PitchVel = Main.rand.NextFloat(-0.018f, 0.018f),
                RollVel = Main.rand.NextFloat(-0.016f, 0.016f),
                ColorMode = 3, // Pristine White!
                Alpha = 0f
            };
            return;
        }
    }

    private void SpawnDepthCube(float initialZ)
    {
        for (int i = 0; i < MaxCubes; i++)
        {
            if (_cubes[i].Active) continue;
            _cubeCounter++;

            bool isHealCube = (_cubeCounter == 18 || _cubeCounter == 46);
            bool golden = !isHealCube && (_cubeCounter % 11 == 6);
            byte mode = isHealCube ? (byte)4 : (golden ? (byte)2 : (byte)(_cubeCounter % 2));

            Vector2 pos = new(
                Main.rand.NextFloat(_arena.Left + 60f, _arena.Right - 60f),
                Main.rand.NextFloat(_arena.Top + 60f, _arena.Bottom - 60f)
            );
            float ang = Main.rand.NextFloat(0f, MathHelper.TwoPi);

            // Чутка быстрее (1.4..3.2 вместо 0.9..2.2 px/tick) и БОЛЕЕ РАЗНОГО РАЗМЕРА (16px .. 62px)!
            float sizeTier = Main.rand.NextFloat();
            float halfSz;
            float speedBias;
            if (golden || isHealCube)
            {
                halfSz = Main.rand.NextFloat(28f, 40f);
                speedBias = 1.0f;
            }
            else if (sizeTier < 0.36f)
            {
                halfSz = Main.rand.NextFloat(16f, 24f); // Мелкие шустрые кубы
                speedBias = 1.22f;
            }
            else if (sizeTier < 0.76f)
            {
                halfSz = Main.rand.NextFloat(28f, 42f); // Средние кубы
                speedBias = 1.00f;
            }
            else
            {
                halfSz = Main.rand.NextFloat(48f, 64f); // Крупные массивные 3D-кубы!
                speedBias = 0.80f;
            }

            float spd = Main.rand.NextFloat(1.4f, 3.1f) * speedBias * (isHealCube ? AxiomNeedleParryHelper.HealSpeedMult : 1.0f) * _orbs.ProjectileSpeedMult;

            _cubes[i] = new CubeEntity
            {
                Active = true,
                IsDecorativeDeepWhite = false,
                AnchorWorld = pos,
                DriftVel = ang.ToRotationVector2() * spd,
                DepthZ = initialZ,
                TargetZ = Main.rand.NextFloat(0.92f, 1.06f),
                HalfSizePx = halfSz,
                Yaw = Main.rand.NextFloat(0f, MathHelper.TwoPi),
                Pitch = Main.rand.NextFloat(0f, MathHelper.TwoPi),
                Roll = Main.rand.NextFloat(0f, MathHelper.TwoPi),
                YawVel = Main.rand.NextFloat(-0.032f, 0.032f),
                PitchVel = Main.rand.NextFloat(-0.026f, 0.026f),
                RollVel = Main.rand.NextFloat(-0.022f, 0.022f),
                ColorMode = mode,
                Alpha = 0f
            };
            return;
        }
    }

    private void UpdateCubes_Drift(Vector2 bossCenter)
    {
        for (int i = 0; i < MaxCubes; i++)
        {
            if (!_cubes[i].Active) continue;
            ref CubeEntity c = ref _cubes[i];

            if (c.Parried)
            {
                c.ParriedAge++;
                Vector2 toBoss = bossCenter - c.AnchorWorld;
                if (toBoss.LengthSquared() <= 48f * 48f || c.ParriedAge >= 24) { c.Active = false; continue; }
                c.AnchorWorld += toBoss.SafeNormalize(-Vector2.UnitY) * 44f;
                c.Yaw += 0.25f;
                c.Alpha = Math.Clamp(1f - c.ParriedAge / 24f, 0f, 1f);
                continue;
            }

            float maxAlpha = c.IsDecorativeDeepWhite
                ? MathHelper.Lerp(0.24f, 0.62f, 1f - Math.Clamp((c.DepthZ - 1.6f) / 3.2f, 0f, 1f))
                : 1.0f;
            c.Alpha = Math.Min(maxAlpha, c.Alpha + 0.032f);

            if (!c.IsDecorativeDeepWhite)
            {
                c.DepthZ = MathHelper.Lerp(c.DepthZ, c.TargetZ, 0.028f);
                c.AnchorWorld += c.DriftVel;

                if (c.AnchorWorld.X < _arena.Left + 44f && c.DriftVel.X < 0f) c.DriftVel.X = -c.DriftVel.X;
                if (c.AnchorWorld.X > _arena.Right - 44f && c.DriftVel.X > 0f) c.DriftVel.X = -c.DriftVel.X;
                if (c.AnchorWorld.Y < _arena.Top + 44f && c.DriftVel.Y < 0f) c.DriftVel.Y = -c.DriftVel.Y;
                if (c.AnchorWorld.Y > _arena.Bottom - 44f && c.DriftVel.Y > 0f) c.DriftVel.Y = -c.DriftVel.Y;
            }
            else
            {
                // Декоративные белые кубы медленно дрейфуют в глубоком Z-космосе
                c.AnchorWorld += c.DriftVel;
                float boundW = _arena.Width * 1.15f;
                float boundH = _arena.Height * 1.15f;
                Vector2 rel = c.AnchorWorld - _arena.Center.ToVector2();
                if (MathF.Abs(rel.X) > boundW) c.DriftVel.X = -c.DriftVel.X;
                if (MathF.Abs(rel.Y) > boundH) c.DriftVel.Y = -c.DriftVel.Y;
            }

            c.Yaw += c.YawVel;
            c.Pitch += c.PitchVel;
            c.Roll += c.RollVel;
        }
    }

    private void UpdateCubes_AbsorbIntoBoss(Vector2 bossCenter, float absorbT)
    {
        float pullStrength = MathHelper.Lerp(0.06f, 0.28f, absorbT * absorbT);
        for (int i = 0; i < MaxCubes; i++)
        {
            if (!_cubes[i].Active) continue;
            ref CubeEntity c = ref _cubes[i];

            Vector2 toBoss = bossCenter - c.AnchorWorld;
            float dist = toBoss.Length();
            if (dist <= 32f) { c.Active = false; continue; }

            Vector2 dir = toBoss / dist;
            Vector2 swirl = new(-dir.Y, dir.X);
            c.AnchorWorld += (dir * (dist * pullStrength + 8f) + swirl * (11f * (1f - absorbT)));
            c.DepthZ = MathHelper.Lerp(c.DepthZ, 1.0f, 0.14f);
            c.HalfSizePx = Math.Max(5f, c.HalfSizePx * (1f - 0.025f * absorbT));
            c.Yaw += c.YawVel * 4.5f;
            c.Pitch += c.PitchVel * 4.5f;
            c.Alpha = Math.Clamp(dist / 120f, 0.15f, c.IsDecorativeDeepWhite ? 0.65f : 1f);
        }
    }

    private void SpawnPersistent3DLaserAtPlayer(Vector2 playerCenter, Vector2 bossCenter)
    {
        for (int i = 0; i < MaxLasers; i++)
        {
            if (_lasers[i].Active) continue;

            _laserCountSpawned++;
            // Никакого клампа угла — луч ВСЕГДА бьёт ровно через текущую точку игрока!
            Vector2 dir = (playerCenter - bossCenter).SafeNormalize(Vector2.UnitY);

            // Луч начинается строго из кристалла The Zero Axiom (без торчащего хвоста за боссом!)
            // и тянется на ВСЮ длину арены до противоположной границы!
            Vector2 startEdge = bossCenter;
            Vector2 endEdge   = IntersectArenaEdge(bossCenter, dir);

            _lasers[i] = new PersistentLaser3D
            {
                Active = true,
                StartWorld = startEdge,
                EndWorld = endEdge,
                Age = 0,
                TelegraphTicks = 13, // Залп ровно в 2 раза быстрее (13 тиков вместо 26)!
                HalfWidthPx = 6.0f,  // Ультра-чёткая ширина под 120+ одновременных лучей без каши!
                IsEmerald = (_laserCountSpawned % 2 == 0),
                FiredSound = false,
                Seed = _laserCountSpawned * 1.93f
            };

            if (!Main.dedServ && _laserCountSpawned % 2 == 0)
                SoundEngine.PlaySound(SoundID.Item15 with { Pitch = 0.42f + (_laserCountSpawned % 5) * 0.05f, Volume = 0.28f }, playerCenter);
            return;
        }
    }

    private Vector2 IntersectArenaEdge(Vector2 origin, Vector2 dir)
    {
        float tMin = 2600f;
        if (dir.X > 0.0001f) tMin = Math.Min(tMin, (_arena.Right - origin.X) / dir.X);
        else if (dir.X < -0.0001f) tMin = Math.Min(tMin, (_arena.Left - origin.X) / dir.X);
        if (dir.Y > 0.0001f) tMin = Math.Min(tMin, (_arena.Bottom - origin.Y) / dir.Y);
        else if (dir.Y < -0.0001f) tMin = Math.Min(tMin, (_arena.Top - origin.Y) / dir.Y);
        return origin + dir * Math.Max(0f, tMin);
    }

    public bool TryParry(Player player, Vector2 prevCenter, Vector2 curCenter, float parryRadius, out StarParryResult result)
    {
        Vector2 van = _arena.Center.ToVector2();
        for (int i = 0; i < MaxCubes; i++)
        {
            if (!_cubes[i].Active || _cubes[i].IsDecorativeDeepWhite || (_cubes[i].ColorMode != 2 && _cubes[i].ColorMode != 4) || _cubes[i].Parried) continue;
            if (_cubes[i].DepthZ < 0.78f || _cubes[i].DepthZ > 1.32f) continue;

            Vector2 pos = EffectDrawing.Project3DParallaxWorld(_cubes[i].AnchorWorld, _cubes[i].DepthZ, van, _playerParallaxNorm, 145f);
            float r = parryRadius + _cubes[i].HalfSizePx * 1.20f;
            if (StarVesselPlayer.DistancePointToSegmentSq(pos, prevCenter, curCenter) <= r * r)
            {
                bool isHeal = _cubes[i].ColorMode == 4;
                _cubes[i].Parried = true;
                _cubes[i].ParriedAge = 0;
                result = new StarParryResult(true, pos, GaugeGain: 1, DamageScale: isHeal ? 0.8f : 1.2f, HealMaxHpRatio: isHeal ? AxiomNeedleParryHelper.HealMaxHpRatio : 0f);
                return true;
            }
        }

        result = default;
        return false;
    }

    public void CheckCollisions(Player player, Vector2 prevCenter, float greenHitboxRadius)
    {
        if (_dissolving || player.immune || player.creativeGodMode || player.dead)
            return;

        Vector2 van = _arena.Center.ToVector2();
        for (int i = 0; i < MaxCubes; i++)
        {
            if (!_cubes[i].Active || _cubes[i].IsDecorativeDeepWhite || _cubes[i].Parried) continue;
            CubeEntity c = _cubes[i];
            if (c.DepthZ < 0.82f || c.DepthZ > 1.22f) continue;

            Vector2 pos = EffectDrawing.Project3DParallaxWorld(c.AnchorWorld, c.DepthZ, van, _playerParallaxNorm, 145f);
            float hitR = (c.HalfSizePx / Math.Max(0.5f, c.DepthZ)) * 0.84f + greenHitboxRadius;
            if (StarVesselPlayer.DistancePointToSegmentSq(pos, prevCenter, player.Center) <= hitR * hitR)
            {
                HurtPlayer(player, _damage);
                return;
            }
        }

        for (int i = 0; i < MaxLasers; i++)
        {
            PersistentLaser3D l = _lasers[i];
            if (!l.IsDamaging) continue;

            if (StarVesselPlayer.SweptCircleIntersectsBeam(prevCenter, player.Center, greenHitboxRadius, l.StartWorld, l.EndWorld, l.HalfWidthPx * 0.86f))
            {
                HurtPlayer(player, (int)(_damage * 1.15f));
                return;
            }
        }
    }

    private void HurtPlayer(Player player, int dmg)
    {
        PlayerDeathReason reason = (uint)_bossNpcIndex < Main.maxNPCs
            ? PlayerDeathReason.ByNPC(_bossNpcIndex)
            : PlayerDeathReason.ByOther(0);
        player.Hurt(reason, dmg, hitDirection: 0, dodgeable: false);
    }

    public void DrawUnderlay(SpriteBatch sb)
    {
        Color sapphire = new(34, 152, 255);
        Color emerald  = new(32, 238, 146);
        EffectDrawing.Draw3DDepthWarpParticles(sb, _arena, _arena.Center.ToVector2(), _playerParallaxNorm, 0.55f + 0.35f * _absorbPulse, speedScale: 1.0f + _absorbPulse * 1.4f);
        EffectDrawing.DrawArenaEdgePulseGlow(sb, _arena, Color.Lerp(sapphire, emerald, 0.5f + 0.5f * MathF.Sin(Main.GlobalTimeWrappedHourly * 3.2f)), 0.24f + 0.48f * _absorbPulse);

        if (_castRingProgress < 1f)
            EffectDrawing.DrawBossCastShockRing(sb, _castRingOrigin, _castRingProgress, sapphire, 380f);

        // Все глубокие белые 3D-кубы и приближающиеся боевые кубы (Z > 1.15) рисуются ПОД боссом!
        DrawCubeSubset(sb, foregroundPass: false);
    }

    public void DrawHazards(SpriteBatch sb)
    {
        DrawCubeSubset(sb, foregroundPass: true);

        float dissolveFade = _dissolving ? Math.Clamp(1f - _dissolveAge / 24f, 0f, 1f) : 1f;
        if (dissolveFade <= 0.01f)
            return;

        Vector2 van = _arena.Center.ToVector2();
        for (int i = 0; i < MaxLasers; i++)
        {
            PersistentLaser3D l = _lasers[i];
            if (!l.Active) continue;

            float tele01 = l.Age < l.TelegraphTicks ? Math.Clamp(l.Age / (float)l.TelegraphTicks, 0f, 1f) : 0f;
            float fireAlpha = l.Age >= l.TelegraphTicks ? dissolveFade : 0f;

            EffectDrawing.Draw3DPersistentParallaxLaser(
                sb, l.StartWorld, l.EndWorld,
                tele01, fireAlpha, l.HalfWidthPx, l.IsEmerald,
                van, _playerParallaxNorm, l.Seed
            );
        }
    }

    private void DrawCubeSubset(SpriteBatch sb, bool foregroundPass)
    {
        int count = 0;
        for (int i = 0; i < MaxCubes; i++)
        {
            if (!_cubes[i].Active) continue;
            bool isFront = !_cubes[i].IsDecorativeDeepWhite && _cubes[i].DepthZ <= 1.15f;
            if (isFront != foregroundPass) continue;

            ref readonly CubeEntity c = ref _cubes[i];
            float glow = c.IsDecorativeDeepWhite
                ? 0.22f
                : ((c.DepthZ >= 0.85f && c.DepthZ <= 1.18f) ? 0.88f : 0.30f);
            _cubeDrawBuf[count++] = new EffectDrawing.ParallaxCubeDrawItem(
                c.AnchorWorld, c.DepthZ, c.HalfSizePx,
                c.Yaw, c.Pitch, c.Roll,
                c.ColorMode, c.Alpha, Math.Max(glow, _absorbPulse)
            );
        }

        if (count > 0)
            EffectDrawing.Draw3DParallaxCubeField(sb, _cubeDrawBuf.AsSpan(0, count), _arena.Center.ToVector2(), _playerParallaxNorm);

        if (foregroundPass)
        {
            Vector2 van = _arena.Center.ToVector2();
            for (int i = 0; i < MaxCubes; i++)
            {
                if (!_cubes[i].Active || _cubes[i].ColorMode != 4 || _cubes[i].Parried || _cubes[i].DepthZ > 1.22f) continue;
                Vector2 pos = EffectDrawing.Project3DParallaxWorld(_cubes[i].AnchorWorld, _cubes[i].DepthZ, van, _playerParallaxNorm, 145f);
                EffectDrawing.DrawHealParryNeedleMarker(sb, pos, _cubes[i].Alpha);
            }
        }
    }
}
