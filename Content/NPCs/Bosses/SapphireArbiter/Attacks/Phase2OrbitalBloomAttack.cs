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
/// ФАЗА 2 — АТАКА 4 — Orbital Bloom, Twin-Layer Spiral Waterfall & Multi-Ring Barrage (-25% плотности, без звёздочек):
///  • Только чистые высококонтрастные сферы (DrawPhase2BulletOrb) и 3D bokeh-эффекты — без звёздочек и кристаллов!
///  • Акт 1 (0:00 – 0:04.0): Дышащая 3D-мандала из сфер + встречные спирали (каждые 4 тика) и 24-сферные взрывы на битах.
///  • Акт 2 (0:04.13 – 0:08.6): Двухслойный 7-рукавный водопад сфер (4+3) + прицельные 3-сферные вееры + 3D bokeh-удары.
///  • Акт 3 (0:08.6 – 0:10.2): 6 быстро расширяющихся концентрических колец (по 32 сферы) + 3-рукавный вихрь -> PixelSort.
/// </summary>
public sealed class Phase2OrbitalBloomAttack : IAxiomAttack
{
    private const int Act1EndTick           = 240; // 4.0с
    private const int Act2StartTick         = 248; // 4.13с
    private const int Act2EndTick           = 516; // 8.6с
    private const int FinalBokehTick        = 582; // 9.7с
    private const int WipeTick              = 590; // 9.83с -> PixelSort
    private const int TotalTicks            = 612;

    private const int MandalaCycleTicks     = 84;
    private const int MandalaFirstBurstTick = 22;

    private struct PlayOrb
    {
        public bool Active;
        public Vector2 Position;
        public Vector2 Velocity;
        public float AngularCurve;
        public float GravityY;
        public float Drag;
        public float MinSpeed;
        public float RadiusPx;
        public byte ColorMode; // 0 = Sapphire, 1 = Emerald, 2 = Gold (Parryable), 3 = Heal Green (+8% HP)
        public bool Parried;
        public int ParriedAge;
    }

    private struct ExpandingRing
    {
        public bool Active;
        public float RadiusPx;
        public float ExpandSpeed;
        public float Rotation;
        public float AngularVel;
        public int OrbCount;
        public byte BaseColor;
        public ulong ParriedMask;
    }

    private struct BokehEcho3D
    {
        public bool Active;
        public Vector2 AnchorWorld;
        public float DepthZ;
        public float ApproachSpd;
        public float BaseRadiusPx;
        public byte ColorMode;
        public int Age;
        public int MaxAge;
    }

    private struct MicroSpark
    {
        public bool Active;
        public Vector2 Position;
        public Vector2 Velocity;
        public float Alpha;
    }

    private const int MaxOrbs   = 840;
    private const int MaxRings  = 10;
    private const int MaxBokeh  = 160;
    private const int MaxSparks = 96;

    private readonly PlayOrb[] _orbs = new PlayOrb[MaxOrbs];
    private readonly ExpandingRing[] _rings = new ExpandingRing[MaxRings];
    private readonly BokehEcho3D[] _bokeh = new BokehEcho3D[MaxBokeh];
    private readonly MicroSpark[] _sparks = new MicroSpark[MaxSparks];

    private Rectangle _arena;
    private StarBossOrbProfile _orbProfile;
    private AxiomPhaseTuning _phase;
    private int _damage;
    private int _bossNpcIndex;

    private int _currentTick;
    private Vector2 _playerParallaxNorm;
    private float _act1EmitAngleA;
    private float _act1EmitAngleB;
    private float _waterfallPhase;
    private float _act3SwirlAngle;
    private int _parryRollCounter;
    private int _parryIssuedCounter;
    private int _healsSpawnedThisAttack;

    private float _mandalaVisAlpha;
    private float _mandalaSpin;
    private int _mandalaBurstTimer;
    private float _mandalaContractProgress;

    private bool _dissolving;
    private int _dissolveAge;
    private float _castRingProgress = 1f;
    private Vector2 _castRingOrigin;

    public bool IsFinished { get; private set; }

    public void Begin(Rectangle arena, StarBossOrbProfile orbs, AxiomPhaseTuning phase, int baseDamage, int bossNpcIndex)
    {
        Clear();
        _arena = arena;
        _orbProfile = orbs;
        _phase = phase;
        _damage = baseDamage;
        _bossNpcIndex = bossNpcIndex;

        // Стартовое поле: 33 сферы (-25% от 44)
        Vector2 c = arena.Center.ToVector2();
        for (int i = 0; i < 33; i++)
        {
            float ang = i * (MathHelper.TwoPi / 33f) + Main.rand.NextFloat(-0.14f, 0.14f);
            float dist = Main.rand.NextFloat(165f, MathF.Min(arena.Width, arena.Height) * 0.49f);
            float spd = Main.rand.NextFloat(4.6f, 7.2f) * orbs.ProjectileSpeedMult;
            Vector2 dir = (ang + Main.rand.NextFloat(-0.20f, 0.20f)).ToRotationVector2();
            SpawnOrb(c + ang.ToRotationVector2() * dist, dir * spd, Main.rand.NextFloat(-0.004f, 0.004f), 0f, 1f, 0f, 11.2f, (byte)(i % 2));
        }

        IsFinished = false;
    }

    public void Clear()
    {
        for (int i = 0; i < MaxOrbs; i++) _orbs[i].Active = false;
        for (int i = 0; i < MaxRings; i++) _rings[i].Active = false;
        for (int i = 0; i < MaxBokeh; i++) _bokeh[i].Active = false;
        for (int i = 0; i < MaxSparks; i++) _sparks[i].Active = false;

        _currentTick = 0;
        _act1EmitAngleA = 0f;
        _act1EmitAngleB = 1.1f;
        _waterfallPhase = 0f;
        _act3SwirlAngle = 0f;
        _parryRollCounter = 0;
        _parryIssuedCounter = 0;
        _healsSpawnedThisAttack = 0;
        _mandalaVisAlpha = 0f;
        _mandalaSpin = 0f;
        _mandalaBurstTimer = 0;
        _mandalaContractProgress = 0.72f;
        _dissolving = false;
        _dissolveAge = 0;
        _castRingProgress = 1f;
        IsFinished = false;
    }

    public Vector2 ResolveBossTargetPosition(int tick, Rectangle liveArena)
    {
        if (tick < Act1EndTick)
            return liveArena.Center.ToVector2();
        if (tick < Act2EndTick)
            return new Vector2(liveArena.Center.X, liveArena.Top + 36f);
        return liveArena.Center.ToVector2();
    }

    public void Update(int tick, Rectangle liveArena, Player target, Vector2 bossCenter, Action<float> pulseBossCast)
    {
        _arena = liveArena;
        _currentTick = tick;

        if (tick >= TotalTicks)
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
            _castRingProgress = Math.Min(1f, _castRingProgress + 0.052f);

        // =====================================================================
        // АКТ 1 (0:00 – 0:04.0): 3D-МАНДАЛА ИЗ СФЕР + ВСТРЕЧНЫЕ СПИРАЛИ (-25% СНАРЯДОВ)
        // =====================================================================
        if (tick < Act1EndTick)
        {
            _mandalaVisAlpha = Math.Min(1f, _mandalaVisAlpha + 0.14f);
            _mandalaSpin += 0.009f;

            int sinceFirst = tick - MandalaFirstBurstTick;
            bool isBurstFrame = (tick == MandalaFirstBurstTick) || (sinceFirst > 0 && sinceFirst % MandalaCycleTicks == 0);

            if (isBurstFrame)
            {
                _mandalaBurstTimer = 22;
                _mandalaContractProgress = 0f;
                _castRingProgress = 0f;
                _castRingOrigin = bossCenter;
                pulseBossCast(1.0f);

                int beatNum = Math.Max(0, tick / MandalaCycleTicks);

                // 24 сферы за взрыв (-25% от 32)
                float burstSpd = 10.6f * _orbProfile.ProjectileSpeedMult * _phase.SpeedMult;
                for (int k = 0; k < 24; k++)
                {
                    float ang = _mandalaSpin + k * (MathHelper.TwoPi / 24f) + Main.rand.NextFloat(-0.03f, 0.03f);
                    bool parry = (k % 8 == 0) && ShouldRollParry(3);
                    byte mode = parry
                        ? AxiomNeedleParryHelper.RollParryMode(ref _parryIssuedCounter, ref _healsSpawnedThisAttack, maxHealsPerAttack: 2, healEvery: 4)
                        : (byte)((beatNum + k) % 2);
                    bool isHeal = mode == AxiomNeedleParryHelper.ColorModeParryHeal;
                    float tier = (k % 2 == 0) ? 1.12f : 0.80f;
                    float spd = burstSpd * tier * (isHeal ? AxiomNeedleParryHelper.HealSpeedMult : 1f);
                    SpawnOrb(bossCenter + ang.ToRotationVector2() * 18f, ang.ToRotationVector2() * spd,
                        ((k % 2 == 0) ? 0.0045f : -0.0045f) * (isHeal ? AxiomNeedleParryHelper.HealSpeedMult : 1f),
                        0f, drag: 0.988f, minSpeed: spd * 0.62f,
                        parry ? 13.0f : 11.2f, mode);
                }

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.20f + beatNum * 0.12f, Volume = 0.65f }, bossCenter);
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                        bossCenter, Main.rand.NextVector2Unit(), 4.2f, 15f, 8, 2200f, "Phase2MandalaBeat"));
                }
            }

            if (_mandalaBurstTimer > 0)
            {
                _mandalaBurstTimer--;
            }
            else
            {
                int ticksUntilNext = sinceFirst < 0
                    ? (MandalaFirstBurstTick - tick)
                    : (MandalaCycleTicks - (sinceFirst % MandalaCycleTicks));
                _mandalaContractProgress = 1f - Math.Clamp(ticksUntilNext / (float)(MandalaCycleTicks - 22), 0f, 1f);
            }

            // Каждые 4 тика вместо 3 (-25% плотности потока)
            if (tick % 4 == 0)
            {
                _act1EmitAngleA += 0.26f;
                _act1EmitAngleB -= 0.32f;
                float baseSpd = 7.4f * _orbProfile.ProjectileSpeedMult * _phase.SpeedMult;

                for (int k = 0; k < 3; k++)
                {
                    float ang = _act1EmitAngleA + k * (MathHelper.TwoPi / 3f);
                    bool parry = ShouldRollParry(22);
                    byte mode = parry
                        ? AxiomNeedleParryHelper.RollParryMode(ref _parryIssuedCounter, ref _healsSpawnedThisAttack, maxHealsPerAttack: 2, healEvery: 5)
                        : (byte)0;
                    bool isHeal = mode == AxiomNeedleParryHelper.ColorModeParryHeal;
                    float spd = baseSpd * (isHeal ? AxiomNeedleParryHelper.HealSpeedMult : 1f) * Main.rand.NextFloat(0.90f, 1.15f);
                    SpawnOrb(bossCenter + ang.ToRotationVector2() * 16f, ang.ToRotationVector2() * spd,
                        0.0052f * (isHeal ? AxiomNeedleParryHelper.HealSpeedMult : 1f), 0f, 1f, 0f, parry ? 13.0f : 11.0f, mode);
                }

                for (int k = 0; k < 2; k++)
                {
                    float ang = _act1EmitAngleB + k * MathHelper.Pi;
                    float spd = baseSpd * 0.86f * Main.rand.NextFloat(0.92f, 1.12f);
                    SpawnOrb(bossCenter + ang.ToRotationVector2() * 16f, ang.ToRotationVector2() * spd,
                        -0.0058f, 0f, 1f, 0f, 11.0f, (byte)1);
                }
            }
        }
        else if (tick == Act1EndTick)
        {
            _mandalaVisAlpha = 0f;
            _mandalaBurstTimer = 0;
            for (int i = 0; i < MaxOrbs; i++) _orbs[i].Active = false;
            SpawnGlitchMicroSparks();
            pulseBossCast(1.0f);

            if (!Main.dedServ)
            {
                StarVesselArenaSystem.TriggerChoreographyPixelSort(
                    _arena.Center.ToVector2(), 1.0f, 0.0f, 0.10f, 0.30f, 0.16f, 20);
                ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(42, 118, 255), 0.24f, 3, 18, _arena.Center.ToVector2());
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.15f, Volume = 0.78f }, _arena.Center.ToVector2());
            }
        }
        // =====================================================================
        // АКТ 2 (0:04.13 – 0:08.6): ДВУХСЛОЙНЫЙ 7-РУКАВНЫЙ ВОДОПАД (-25% СНАРЯДОВ)
        // =====================================================================
        else if (tick >= Act2StartTick && tick < Act2EndTick)
        {
            int st2 = tick - Act2StartTick;

            if (st2 == 0)
            {
                // Стартовый веер: 12 + 9 = 21 сфера (-25% от 28)
                float spdA = 12.2f * _orbProfile.ProjectileSpeedMult;
                float spdB = 9.4f * _orbProfile.ProjectileSpeedMult;
                for (int s = 0; s < 12; s++)
                {
                    float ang = MathHelper.ToRadians(8f + s * (164f / 11f));
                    SpawnOrb(bossCenter + ang.ToRotationVector2() * 20f, ang.ToRotationVector2() * spdA, 0f, 0.06f, 1f, 0f, 11.2f, 0);
                }
                for (int s = 0; s < 9; s++)
                {
                    float ang = MathHelper.ToRadians(15f + s * (150f / 8f));
                    SpawnOrb(bossCenter + ang.ToRotationVector2() * 20f, ang.ToRotationVector2() * spdB, 0f, 0.05f, 1f, 0f, 11.2f, 1);
                }
            }

            // 7 рукавов (4 сапфировых + 3 изумрудных) каждые 3 тика (-22% к 9 рукавам!)
            if (st2 % 3 == 0 && st2 <= 254)
            {
                _waterfallPhase += 0.24f;
                float baseSpd = 11.8f * _orbProfile.ProjectileSpeedMult * _phase.SpeedMult;
                float sweepA = MathF.Sin(_waterfallPhase * 0.85f) * 0.44f;
                float sweepB = MathF.Cos(_waterfallPhase * 0.72f) * 0.40f;

                const int streamsA = 4;
                for (int s = 0; s < streamsA; s++)
                {
                    float frac = (s / (float)(streamsA - 1)) - 0.5f;
                    float ang = MathHelper.PiOver2 + frac * MathHelper.ToRadians(144f) + sweepA;
                    bool parry = ShouldRollParry(28);
                    byte mode = parry
                        ? AxiomNeedleParryHelper.RollParryMode(ref _parryIssuedCounter, ref _healsSpawnedThisAttack, maxHealsPerAttack: 2, healEvery: 5)
                        : (byte)0;
                    bool isHeal = mode == AxiomNeedleParryHelper.ColorModeParryHeal;
                    float spd = baseSpd * (isHeal ? AxiomNeedleParryHelper.HealSpeedMult : 1.06f);
                    float curve = (-frac * 0.0082f + 0.0022f) * (isHeal ? AxiomNeedleParryHelper.HealSpeedMult : 1f);

                    SpawnOrb(bossCenter + ang.ToRotationVector2() * 16f, ang.ToRotationVector2() * spd,
                        curve, gravityY: 0.062f * (isHeal ? 0.36f : 1f), drag: 1f, minSpeed: 0f,
                        parry ? 13.0f : 11.0f, mode);
                }

                const int streamsB = 3;
                for (int s = 0; s < streamsB; s++)
                {
                    float frac = (s / (float)(streamsB - 1)) - 0.5f;
                    float ang = MathHelper.PiOver2 + frac * MathHelper.ToRadians(128f) - sweepB;
                    float spd = baseSpd * 0.90f;
                    float curve = (frac * 0.0075f - 0.0022f);

                    SpawnOrb(bossCenter + ang.ToRotationVector2() * 16f, ang.ToRotationVector2() * spd,
                        curve, gravityY: 0.052f, drag: 1f, minSpeed: 0f, 10.8f, (byte)1);
                }

                if (st2 % 18 == 0 && !Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item12 with { Pitch = 0.34f, Volume = 0.28f }, bossCenter);
            }

            // Прицельный 3-сферный веер каждые 26 тиков (-23% от прежних 20)
            if (st2 >= 26 && st2 % 26 == 0 && st2 <= 244)
            {
                float aimAng = (target.Center - bossCenter).SafeNormalize(Vector2.UnitY).ToRotation();
                float sniperSpd = 13.8f * _orbProfile.ProjectileSpeedMult;
                for (int k = -1; k <= 1; k++)
                {
                    float a = aimAng + k * 0.14f;
                    bool gold = (k == 0 && (st2 / 26) % 3 == 0);
                    SpawnOrb(bossCenter + a.ToRotationVector2() * 22f, a.ToRotationVector2() * sniperSpd,
                        0f, 0f, 1f, 0f, gold ? 13.0f : 11.0f, gold ? (byte)2 : (byte)1);
                }
            }

            if (st2 is 92 or 176 or 224)
            {
                Trigger3DBokehEchoFromActiveOrbs();
                pulseBossCast(0.95f);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.38f, Volume = 0.56f }, bossCenter);
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                        _arena.Center.ToVector2(), Main.rand.NextVector2Unit(), 4.5f, 16f, 8, 2200f, "Phase2BokehPunch"));
                }
            }
        }
        // =====================================================================
        // АКТ 3 (0:08.6 – 0:10.2): 6 РАСШИРЯЮЩИХСЯ КОЛЕЦ (ПО 32 СФЕРЫ) + 3-РУКАВНЫЙ ВИХРЬ (-26%)
        // =====================================================================
        else if (tick >= Act2EndTick)
        {
            if (tick == Act2EndTick)
            {
                for (int i = 0; i < MaxOrbs; i++) _orbs[i].Active = false;
                SpawnGlitchMicroSparks();
            }

            int st3 = tick - Act2EndTick;

            if (st3 >= 4 && st3 <= 64 && (st3 - 4) % 12 == 0)
            {
                int idx = (st3 - 4) / 12;
                SpawnExpandingRing(idx, orbCount: 32, expandSpd: 14.6f + idx * 0.35f,
                    baseColor: (byte)(idx % 2), angularVel: (idx % 2 == 0 ? 1f : -1f) * 0.0115f);
                _castRingProgress = 0f;
                _castRingOrigin = _arena.Center.ToVector2();
                pulseBossCast(1.0f);
                if (!Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.24f + idx * 0.06f, Volume = 0.62f }, _arena.Center.ToVector2());
            }

            if (st3 >= 6 && st3 <= 68 && st3 % 4 == 0)
            {
                _act3SwirlAngle += 0.34f;
                float swirlSpd = 10.2f * _orbProfile.ProjectileSpeedMult;
                for (int a = 0; a < 3; a++)
                {
                    float ang = _act3SwirlAngle + a * (MathHelper.TwoPi / 3f);
                    SpawnOrb(bossCenter + ang.ToRotationVector2() * 20f, ang.ToRotationVector2() * swirlSpd,
                        -0.0085f, 0f, 1f, 0f, 10.6f, (byte)((a + st3 / 4) % 2));
                }
            }

            if (tick == FinalBokehTick)
            {
                Trigger3DBokehEchoFromActiveRings();
                pulseBossCast(1.0f);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item119 with { Pitch = 0.25f, Volume = 0.78f }, _arena.Center.ToVector2());
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                        _arena.Center.ToVector2(), Vector2.UnitY, 9.0f, 18f, 12, 2400f, "Phase2RingZoom"));
                }
            }

            if (tick == WipeTick)
            {
                _dissolving = true;
                _dissolveAge = 0;
                if (!Main.dedServ)
                {
                    StarVesselArenaSystem.TriggerChoreographyPixelSort(
                        _arena.Center.ToVector2(), 1.0f, 0f, 0.12f, 0.24f, 0.15f, 22);
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.25f, Volume = 0.70f }, _arena.Center.ToVector2());
                }
            }
        }

        if (_dissolving)
            _dissolveAge++;

        UpdateAllEntities(bossCenter);
    }

    private void SpawnGlitchMicroSparks()
    {
        Vector2 c = _arena.Center.ToVector2();
        for (int i = 0; i < MaxSparks; i++)
        {
            float ang = Main.rand.NextFloat(0f, MathHelper.TwoPi);
            float dist = Main.rand.NextFloat(24f, _arena.Width * 0.48f);
            _sparks[i] = new MicroSpark
            {
                Active = true,
                Position = c + new Vector2(MathF.Cos(ang) * dist, MathF.Sin(ang) * dist * 0.65f),
                Velocity = ang.ToRotationVector2() * Main.rand.NextFloat(1.2f, 3.8f),
                Alpha = Main.rand.NextFloat(0.45f, 0.85f)
            };
        }
    }

    private void Trigger3DBokehEchoFromActiveOrbs()
    {
        int slot = 0;
        for (int i = 0; i < MaxOrbs && slot < MaxBokeh; i += 2)
        {
            if (!_orbs[i].Active || _orbs[i].Parried) continue;
            _bokeh[slot++] = new BokehEcho3D
            {
                Active = true,
                AnchorWorld = _orbs[i].Position,
                DepthZ = 0.82f,
                ApproachSpd = 0.026f,
                BaseRadiusPx = 22f,
                ColorMode = _orbs[i].ColorMode == 1 ? (byte)1 : (byte)0,
                Age = 0,
                MaxAge = 24
            };
        }
        for (int i = slot; i < MaxBokeh; i++)
            _bokeh[i].Active = false;
    }

    private void Trigger3DBokehEchoFromActiveRings()
    {
        Vector2 center = _arena.Center.ToVector2();
        int slot = 0;
        for (int rIdx = 0; rIdx < MaxRings && slot < MaxBokeh; rIdx++)
        {
            if (!_rings[rIdx].Active) continue;
            ExpandingRing ring = _rings[rIdx];
            float step = MathHelper.TwoPi / ring.OrbCount;
            for (int k = 0; k < ring.OrbCount && slot < MaxBokeh; k += 2)
            {
                Vector2 orbPos = center + (ring.Rotation + k * step).ToRotationVector2() * ring.RadiusPx;
                _bokeh[slot++] = new BokehEcho3D
                {
                    Active = true,
                    AnchorWorld = orbPos,
                    DepthZ = 0.78f,
                    ApproachSpd = 0.028f,
                    BaseRadiusPx = 24f,
                    ColorMode = ring.BaseColor,
                    Age = 0,
                    MaxAge = 24
                };
            }
        }
        for (int i = slot; i < MaxBokeh; i++)
            _bokeh[i].Active = false;
    }

    private void SpawnExpandingRing(int slot, int orbCount, float expandSpd, byte baseColor, float angularVel)
    {
        if (slot < 0 || slot >= MaxRings)
            return;

        _rings[slot] = new ExpandingRing
        {
            Active = true,
            RadiusPx = 28f,
            ExpandSpeed = expandSpd * _orbProfile.ProjectileSpeedMult,
            Rotation = slot * 0.09f,
            AngularVel = angularVel,
            OrbCount = Math.Min(60, orbCount),
            BaseColor = baseColor,
            ParriedMask = 0UL
        };
    }

    private void UpdateAllEntities(Vector2 bossCenter)
    {
        float damp = _dissolving ? 0.25f : 1.0f;
        float maxDiag = MathF.Sqrt(_arena.Width * _arena.Width + _arena.Height * _arena.Height) * 0.62f;

        for (int i = 0; i < MaxOrbs; i++)
        {
            if (!_orbs[i].Active) continue;
            ref PlayOrb o = ref _orbs[i];

            if (o.Parried)
            {
                o.ParriedAge++;
                Vector2 toBoss = bossCenter - o.Position;
                if (toBoss.LengthSquared() <= 44f * 44f || o.ParriedAge >= 26) { o.Active = false; continue; }
                o.Position += toBoss.SafeNormalize(-Vector2.UnitY) * 44f;
                continue;
            }

            if (o.Drag < 0.999f)
            {
                float spdSq = o.Velocity.LengthSquared();
                if (spdSq > o.MinSpeed * o.MinSpeed)
                    o.Velocity *= o.Drag;
            }
            if (MathF.Abs(o.AngularCurve) > 0.00001f)
                o.Velocity = o.Velocity.RotatedBy(o.AngularCurve * damp);
            if (o.GravityY > 0.0001f)
                o.Velocity.Y += o.GravityY * damp;

            o.Position += o.Velocity * damp;

            if (o.Position.X < _arena.Left - 85f || o.Position.X > _arena.Right + 85f
                || o.Position.Y < _arena.Top - 85f || o.Position.Y > _arena.Bottom + 85f)
                o.Active = false;
        }

        for (int i = 0; i < MaxRings; i++)
        {
            if (!_rings[i].Active) continue;
            _rings[i].RadiusPx += _rings[i].ExpandSpeed * damp;
            _rings[i].Rotation += _rings[i].AngularVel * damp;
            if (_rings[i].RadiusPx >= maxDiag)
                _rings[i].Active = false;
        }

        for (int i = 0; i < MaxBokeh; i++)
        {
            if (!_bokeh[i].Active) continue;
            ref BokehEcho3D b = ref _bokeh[i];
            b.Age++;
            b.DepthZ = Math.Max(0.20f, b.DepthZ - b.ApproachSpd);
            if (b.Age >= b.MaxAge)
                b.Active = false;
        }

        for (int i = 0; i < MaxSparks; i++)
        {
            if (!_sparks[i].Active) continue;
            _sparks[i].Position += _sparks[i].Velocity;
            _sparks[i].Alpha -= 0.018f;
            if (_sparks[i].Alpha <= 0.01f)
                _sparks[i].Active = false;
        }
    }

    private bool ShouldRollParry(int every)
    {
        _parryRollCounter++;
        if (_parryRollCounter >= every) { _parryRollCounter = 0; return true; }
        return false;
    }

    private void SpawnOrb(Vector2 pos, Vector2 vel, float curve, float gravityY, float drag, float minSpeed, float radius, byte mode)
    {
        for (int i = 0; i < MaxOrbs; i++)
        {
            if (_orbs[i].Active) continue;
            _orbs[i] = new PlayOrb
            {
                Active = true, Position = pos, Velocity = vel, AngularCurve = curve,
                GravityY = gravityY, Drag = drag, MinSpeed = minSpeed, RadiusPx = radius, ColorMode = mode
            };
            return;
        }
    }

    public bool TryParry(Player player, Vector2 prevCenter, Vector2 curCenter, float parryRadius, out StarParryResult result)
    {
        if (_dissolving) { result = default; return false; }

        for (int i = 0; i < MaxOrbs; i++)
        {
            if (!_orbs[i].Active || !AxiomNeedleParryHelper.IsParryableMode(_orbs[i].ColorMode) || _orbs[i].Parried) continue;
            float r = parryRadius + _orbs[i].RadiusPx + 18f;
            if (StarVesselPlayer.DistancePointToSegmentSq(_orbs[i].Position, prevCenter, curCenter) <= r * r)
            {
                _orbs[i].Parried = true;
                _orbs[i].ParriedAge = 0;
                result = AxiomNeedleParryHelper.CreateParryResult(_orbs[i].ColorMode, _orbs[i].Position, 1.0f);
                return true;
            }
        }

        Vector2 center = _arena.Center.ToVector2();
        for (int rIdx = 0; rIdx < MaxRings; rIdx++)
        {
            if (!_rings[rIdx].Active) continue;
            ref ExpandingRing ring = ref _rings[rIdx];
            float step = MathHelper.TwoPi / ring.OrbCount;
            for (int k = 0; k < ring.OrbCount; k += 8)
            {
                ulong bit = 1UL << k;
                if ((ring.ParriedMask & bit) != 0) continue;
                Vector2 orbPos = center + (ring.Rotation + k * step).ToRotationVector2() * ring.RadiusPx;
                float catchR = parryRadius + 28f;
                if (StarVesselPlayer.DistancePointToSegmentSq(orbPos, prevCenter, curCenter) <= catchR * catchR)
                {
                    ring.ParriedMask |= bit;
                    result = new StarParryResult(true, orbPos, GaugeGain: 1, DamageScale: 1.0f);
                    return true;
                }
            }
        }

        result = default;
        return false;
    }

    public void CheckCollisions(Player player, Vector2 prevCenter, float greenHitboxRadius)
    {
        if (_dissolving || player.immune || player.creativeGodMode || player.dead)
            return;

        for (int i = 0; i < MaxOrbs; i++)
        {
            if (!_orbs[i].Active || _orbs[i].Parried) continue;
            float hitR = _orbs[i].RadiusPx * 0.78f + greenHitboxRadius;
            if (StarVesselPlayer.DistancePointToSegmentSq(_orbs[i].Position, prevCenter, player.Center) <= hitR * hitR)
            { HurtPlayer(player, _damage); return; }
        }

        Vector2 center = _arena.Center.ToVector2();
        for (int rIdx = 0; rIdx < MaxRings; rIdx++)
        {
            if (!_rings[rIdx].Active) continue;
            ExpandingRing ring = _rings[rIdx];
            float step = MathHelper.TwoPi / ring.OrbCount;
            float hitR = 9.5f + greenHitboxRadius;
            float hitRSq = hitR * hitR;

            for (int k = 0; k < ring.OrbCount; k++)
            {
                if (k < 64 && (ring.ParriedMask & (1UL << k)) != 0) continue;
                Vector2 orbPos = center + (ring.Rotation + k * step).ToRotationVector2() * ring.RadiusPx;
                if (StarVesselPlayer.DistancePointToSegmentSq(orbPos, prevCenter, player.Center) <= hitRSq)
                { HurtPlayer(player, _damage); return; }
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
        EffectDrawing.Draw3DDepthWarpParticles(sb, _arena, _arena.Center.ToVector2(), _playerParallaxNorm, 0.56f, speedScale: 1.35f);
        EffectDrawing.DrawArenaEdgePulseGlow(sb, _arena, Color.Lerp(sapphire, emerald, 0.5f + 0.5f * MathF.Sin(Main.GlobalTimeWrappedHourly * 4.0f)), 0.32f);

        if (_castRingProgress < 1f)
            EffectDrawing.DrawBossCastShockRing(sb, _castRingOrigin, _castRingProgress, sapphire, 380f);

        if (_mandalaVisAlpha > 0.01f)
            DrawImplodingExplodingMandala3D(sb);

        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Vector2 dOrig = diamond.Size() * 0.5f;
        for (int i = 0; i < MaxSparks; i++)
        {
            if (!_sparks[i].Active) continue;
            Vector2 p = _sparks[i].Position - Main.screenPosition;
            sb.Draw(diamond, p, null, EffectDrawing.Emission(new Color(188, 240, 255), _sparks[i].Alpha),
                _sparks[i].Velocity.ToRotation(), dOrig, new Vector2(8f / diamond.Width, 3.5f / diamond.Height), SpriteEffects.None, 0f);
        }
    }

    /// <summary>
    /// Фоновая 3D-мандала на чистых сферах (без звёздочек).
    /// </summary>
    private void DrawImplodingExplodingMandala3D(SpriteBatch sb)
    {
        Vector2 van = _arena.Center.ToVector2();
        const int spokes = 22;
        float stepAng = MathHelper.TwoPi / spokes;

        if (_mandalaBurstTimer > 0)
        {
            float t = 1f - (_mandalaBurstTimer / 22f);
            float ease = 1f - MathF.Pow(1f - t, 2.2f);
            float fade = MathF.Pow(1f - t, 1.35f) * _mandalaVisAlpha;
            float maxR = MathHelper.Lerp(180f, 1060f, ease);
            float depthZ = MathHelper.Lerp(0.95f, 1.25f, t);

            Vector2 cProj = EffectDrawing.Project3DParallaxWorld(van, depthZ, van, _playerParallaxNorm, 90f) - Main.screenPosition;
            Texture2D bloom = EffectDrawing.SoftBloomCircle;
            sb.Draw(bloom, cProj, null, EffectDrawing.Emission(new Color(188, 246, 255), 0.76f * fade),
                0f, bloom.Size() * 0.5f, MathHelper.Lerp(250f, 88f, t) / bloom.Width, SpriteEffects.None, 0f);

            const int burstRings = 9;
            for (int r = 0; r < burstRings; r++)
            {
                float frac = (r + 0.5f) / burstRings;
                float radius = frac * maxR;
                float twist = _mandalaSpin + (r % 2 == 1 ? stepAng * 0.5f : 0f);
                float orbR = MathHelper.Lerp(4.8f, 9.2f, frac);
                byte col = (byte)(r % 2);

                for (int s = 0; s < spokes; s++)
                {
                    float ang = twist + s * stepAng;
                    Vector2 wPos = van + ang.ToRotationVector2() * radius;
                    Vector2 proj = EffectDrawing.Project3DParallaxWorld(wPos, depthZ, van, _playerParallaxNorm, 90f);
                    EffectDrawing.DrawPhase2BulletOrb(sb, proj, orbR, col, fade * MathHelper.Lerp(0.85f, 0.45f, frac));
                }
            }
            return;
        }

        float p = _mandalaContractProgress;
        float outerR = MathHelper.Lerp(320f, 115f, p * p);
        float innerR = MathHelper.Lerp(185f, 12f, p * p);
        float bright = MathHelper.Lerp(0.18f, 0.85f, p * p) * _mandalaVisAlpha;
        float z = MathHelper.Lerp(1.52f, 1.04f, p);

        const int cRings = 5;
        for (int r = 0; r < cRings; r++)
        {
            float frac = r / (float)(cRings - 1);
            float radius = MathHelper.Lerp(innerR, outerR, frac);
            float twist = _mandalaSpin * (r % 2 == 0 ? 1f : -0.6f) + r * (stepAng * 0.5f);
            float orbR = MathHelper.Lerp(4.8f, 7.6f, frac) / z;
            byte col = (byte)(r % 2);
            float rAlpha = bright * MathHelper.Lerp(0.88f, 0.36f, frac);

            for (int s = 0; s < spokes; s++)
            {
                float ang = twist + s * stepAng;
                Vector2 wPos = van + ang.ToRotationVector2() * radius;
                Vector2 proj = EffectDrawing.Project3DParallaxWorld(wPos, z, van, _playerParallaxNorm, 90f);
                EffectDrawing.DrawPhase2BulletOrb(sb, proj, orbR, col, rAlpha);
            }
        }
    }

    public void DrawHazards(SpriteBatch sb)
    {
        float dissolveFade = _dissolving ? Math.Clamp(1f - _dissolveAge / 20f, 0f, 1f) : 1f;
        if (dissolveFade <= 0.01f)
            return;

        for (int i = 0; i < MaxOrbs; i++)
        {
            if (!_orbs[i].Active) continue;
            PlayOrb o = _orbs[i];
            float a = (o.Parried ? Math.Clamp(1f - o.ParriedAge / 26f, 0f, 1f) : 1f) * dissolveFade;
            EffectDrawing.DrawPhase2BulletOrb(sb, o.Position, o.RadiusPx, o.ColorMode, a);
            if (!_dissolving && !o.Parried && AxiomNeedleParryHelper.IsParryableMode(o.ColorMode))
                AxiomNeedleParryHelper.DrawParryMarker(sb, o.ColorMode, o.Position, a);
        }

        Vector2 center = _arena.Center.ToVector2();
        for (int rIdx = 0; rIdx < MaxRings; rIdx++)
        {
            if (!_rings[rIdx].Active) continue;
            ExpandingRing ring = _rings[rIdx];
            float step = MathHelper.TwoPi / ring.OrbCount;
            float ringAlpha = Math.Clamp((ring.RadiusPx - 24f) / 36f, 0f, 1f) * dissolveFade;

            for (int k = 0; k < ring.OrbCount; k++)
            {
                if (k < 64 && (ring.ParriedMask & (1UL << k)) != 0) continue;
                bool gold = (k % 8 == 0);
                Vector2 orbPos = center + (ring.Rotation + k * step).ToRotationVector2() * ring.RadiusPx;
                byte mode = gold ? (byte)2 : ring.BaseColor;
                EffectDrawing.DrawPhase2BulletOrb(sb, orbPos, gold ? 13.0f : 11.2f, mode, ringAlpha);
                if (gold && !_dissolving)
                    AxiomNeedleParryHelper.DrawParryMarker(sb, 2, orbPos, ringAlpha);
            }
        }

        Vector2 van = _arena.Center.ToVector2();
        for (int i = 0; i < MaxBokeh; i++)
        {
            if (!_bokeh[i].Active) continue;
            ref readonly BokehEcho3D b = ref _bokeh[i];
            float t = b.Age / (float)Math.Max(1, b.MaxAge);
            float fade = MathF.Pow(1f - t, 1.45f) * 0.72f * dissolveFade;
            float safeZ = Math.Max(0.20f, b.DepthZ);
            float scale = Math.Min(3.4f, 1f / safeZ);
            Vector2 proj = EffectDrawing.Project3DParallaxWorld(b.AnchorWorld, safeZ, van, _playerParallaxNorm, 175f);
            EffectDrawing.DrawPhase2BokehOrb3D(sb, proj, b.BaseRadiusPx * scale, b.ColorMode, fade);
        }
    }
}
