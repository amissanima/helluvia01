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
/// ФАЗА 2 — АТАКА 5 — Crosswave Orbs & Contracting Dome Upward Orb Eruption (-25% снарядов, без звёздочек):
///  • Полностью убраны новые звёздочки, прямоугольные полоски и кристаллы — только чистые высококонтрастные сферы!
///  • Общая скорость -15% (0.85x), боковые снаряды -40% (0.60x), количество снарядов снижено примерно на 25%.
///  • Акт 1 (0:00 – 0:05.2): Боковые вееры по 14 сфер + угловые каскады по 10 сфер + дождь сфер сверху (каждые 16 тиков).
///  • Акт 2А (0:05.2 – 0:07.8): 12 узлов на верхней дуге и вторичные вспышки чистых сфер.
///  • Акт 2Б (0:07.8 – 0:10.2): Двойной сужающийся полукруг (26 + 28 сфер) с мощным восходящим выбросом
///    компактных сияющих сфер вверх по всей арене -> PixelSort!
/// </summary>
public sealed class Phase2CrosswaveArchAttack : IAxiomAttack
{
    private const int Act1EndTick   = 312; // 5.2с
    private const int ArchBurstTick = 322; // 5.36с
    private const int InnerRingTick = 468; // 7.8с
    private const int WipeTick      = 590; // 9.83с -> PixelSort
    private const int TotalTicks    = 612;

    private const float GeneralSpeedMult = 0.85f; // Общая скорость -15%
    private const float SideSpeedMult    = 0.60f; // Боковые снаряды -40%

    private struct FreeOrb
    {
        public bool Active;
        public Vector2 Position;
        public Vector2 Velocity;
        public float Drag;
        public float MinSpeed;
        public float GravityY;
        public float RadiusPx;
        public byte ColorMode; // 0 = Sapphire, 1 = Emerald, 2 = Gold (Parryable), 3 = Heal Green (+8% HP)
        public bool Parried;
        public int ParriedAge;
    }

    private struct ArchNode
    {
        public bool Active;
        public Vector2 Position;
        public float AngleFromBottom;
        public byte ColorMode;
    }

    private struct ContractingDomeOrb
    {
        public bool Active;
        public float AngleRad;
        public float RadiusPx;
        public float ShrinkSpeed;
        public float MinRadiusPx;
        public float RadiusSizePx;
        public byte ColorMode;
        public bool IsOuterRing;
        public bool Parried;
        public int ParriedAge;
    }

    private struct SideBokehFlash
    {
        public bool Active;
        public Vector2 Position;
        public float RadiusPx;
        public byte ColorMode;
        public int Age;
        public int MaxAge;
    }

    private const int MaxOrbs  = 1150;
    private const int MaxArch  = 12; // -25% от 16
    private const int MaxDome  = 80;
    private const int MaxBokeh = 64;

    private readonly FreeOrb[] _orbs = new FreeOrb[MaxOrbs];
    private readonly ArchNode[] _archNodes = new ArchNode[MaxArch];
    private readonly ContractingDomeOrb[] _domeOrbs = new ContractingDomeOrb[MaxDome];
    private readonly SideBokehFlash[] _bokeh = new SideBokehFlash[MaxBokeh];

    private Rectangle _arena;
    private StarBossOrbProfile _orbProfile;
    private AxiomPhaseTuning _phase;
    private int _damage;
    private int _bossNpcIndex;

    private Vector2 _playerParallaxNorm;
    private int _parryRollCounter;
    private int _parryIssuedCounter;
    private int _healsSpawnedThisAttack;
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

        SpawnOpeningSideFanBurst(waveIdx: 0);
        IsFinished = false;
    }

    public void Clear()
    {
        for (int i = 0; i < MaxOrbs; i++) _orbs[i].Active = false;
        for (int i = 0; i < MaxArch; i++) _archNodes[i].Active = false;
        for (int i = 0; i < MaxDome; i++) _domeOrbs[i].Active = false;
        for (int i = 0; i < MaxBokeh; i++) _bokeh[i].Active = false;

        _parryRollCounter = 0;
        _parryIssuedCounter = 0;
        _healsSpawnedThisAttack = 0;
        _dissolving = false;
        _dissolveAge = 0;
        _castRingProgress = 1f;
        IsFinished = false;
    }

    private Vector2 GetDomeCenter() =>
        new(_arena.Center.X, _arena.Bottom - 16f);

    public Vector2 ResolveBossTargetPosition(int tick, Rectangle liveArena) =>
        new(liveArena.Center.X, liveArena.Top + 60f);

    public void Update(int tick, Rectangle liveArena, Player target, Vector2 bossCenter, Action<float> pulseBossCast)
    {
        _arena = liveArena;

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
            _castRingProgress = Math.Min(1f, _castRingProgress + 0.048f);

        // =====================================================================
        // АКТ 1 (0:00 – 0:05.2): БОКОВЫЕ ВЕЕРЫ (-40% СКОР., -22% КОЛ-ВО) + ДОЖДЬ СФЕР
        // =====================================================================
        if (tick < Act1EndTick)
        {
            if (tick > 0 && tick % 60 == 0 && tick <= 240)
            {
                SpawnOpeningSideFanBurst(tick / 60);
                pulseBossCast(0.80f);
                if (!Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.24f, Volume = 0.50f }, _arena.Center.ToVector2());
            }

            if (tick is 36 or 92 or 148 or 204 or 260)
            {
                SpawnUpperCornerCascade(tick / 56);
                pulseBossCast(0.75f);
                if (!Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item12 with { Pitch = 0.34f, Volume = 0.44f }, _arena.Center.ToVector2());
            }

            // Вертикальный дождь сфер каждые 16 тиков (-25% к прежним 12)
            if (tick >= 16 && tick % 16 == 0 && tick <= Act1EndTick - 20)
            {
                const int clusterSz = 3;
                float baseX = Main.rand.NextFloat(_arena.Left + _arena.Width * 0.12f, _arena.Right - _arena.Width * 0.12f);
                float fallSpd = 9.0f * GeneralSpeedMult * _orbProfile.ProjectileSpeedMult * _phase.SpeedMult;

                for (int k = 0; k < clusterSz; k++)
                {
                    bool parry = (k == 1) && ShouldRollParry(10);
                    byte mode = parry
                        ? AxiomNeedleParryHelper.RollParryMode(ref _parryIssuedCounter, ref _healsSpawnedThisAttack, maxHealsPerAttack: 2, healEvery: 4)
                        : (byte)((tick / 16 + k) % 2);
                    bool isHeal = mode == AxiomNeedleParryHelper.ColorModeParryHeal;
                    float spd = fallSpd * (isHeal ? AxiomNeedleParryHelper.HealSpeedMult : 1f) * Main.rand.NextFloat(0.88f, 1.14f);
                    float x = Math.Clamp(baseX + (k - 1f) * 44f + Main.rand.NextFloat(-14f, 14f), _arena.Left + 24f, _arena.Right - 24f);
                    SpawnFreeOrb(new Vector2(x, _arena.Top + 6f),
                        new Vector2(Main.rand.NextFloat(-1.1f, 1.1f), spd),
                        drag: 1f, minSpeed: 0f, gravityY: 0.036f * GeneralSpeedMult * (isHeal ? 0.36f : 1f),
                        parry ? 13.0f : 10.6f, mode);
                }
            }
        }
        // =====================================================================
        // АКТ 2А (0:05.2 – 0:07.8): 12 УЗЛОВ ДУГИ -> ЧИСТЫЕ СФЕРЫ (-25% ПЛОТНОСТИ)
        // =====================================================================
        else if (tick < InnerRingTick)
        {
            if (tick == Act1EndTick)
            {
                for (int i = 0; i < MaxOrbs; i++) _orbs[i].Active = false;

                SpawnArchNodes();
                _castRingProgress = 0f;
                _castRingOrigin = GetDomeCenter();
                pulseBossCast(1.0f);
                if (!Main.dedServ)
                {
                    ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(96, 232, 255), 0.16f, 2, 16, _arena.Center.ToVector2());
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.25f, Volume = 0.72f }, _arena.Center.ToVector2());
                }
            }
            else if (tick == ArchBurstTick)
            {
                ExplodeAllArchNodes_OrbsOnly();
                if (!Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item12 with { Pitch = 0.35f, Volume = 0.56f }, _arena.Center.ToVector2());
            }
            else if (tick > ArchBurstTick && tick < InnerRingTick - 10)
            {
                int sinceBurst = tick - ArchBurstTick;
                if (sinceBurst % 8 == 0)
                    SpawnArchSecondaryOrbBurst();

                if (sinceBurst % 22 == 0)
                    SpawnLowCrossOrbSweep(sinceBurst / 22, target.Center);
            }
        }
        // =====================================================================
        // АКТ 2Б (0:07.8 – 0:10.2): СУЖАЮЩИЙСЯ ПОЛУКРУГ + ВОСХОДЯЩИЙ ВЫБРОС СФЕР ВВЕРХ!
        // =====================================================================
        else
        {
            if (tick == InnerRingTick)
            {
                SpawnDoubleContractingDomeRings();
                _castRingProgress = 0f;
                _castRingOrigin = GetDomeCenter();
                pulseBossCast(0.95f);
                if (!Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.40f, Volume = 0.72f }, GetDomeCenter());
            }

            // 6 мощных восходящих выбросов компактных сфер вверх каждые 18 тиков (без звёздочек!)
            if (tick >= 482 && tick <= 572 && (tick - 482) % 18 == 0)
            {
                int volleyIdx = (tick - 482) / 18;
                FireUpwardDomeOrbVolley(volleyIdx);
                pulseBossCast(1.0f);
                if (!Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item12 with { Pitch = 0.34f + volleyIdx * 0.04f, Volume = 0.56f }, GetDomeCenter());
            }

            if (tick == WipeTick)
            {
                _dissolving = true;
                _dissolveAge = 0;
                if (!Main.dedServ)
                {
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                        _arena.Center.ToVector2(), Vector2.UnitY, 9.5f, 16f, 13, 2400f, "Phase2DomeWipe"));
                    StarVesselArenaSystem.TriggerChoreographyPixelSort(
                        _arena.Center.ToVector2(), 1.0f, -0.35f, 0.12f, 0.24f, 0.15f, 24);
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.22f, Volume = 0.72f }, _arena.Center.ToVector2());
                }
            }
        }

        if (_dissolving)
            _dissolveAge++;

        UpdateEntities(bossCenter);
    }

    private void SpawnOpeningSideFanBurst(int waveIdx)
    {
        // 14 сфер с каждой стороны (-22% от 18), скорость -40%
        const int countPerSide = 14;
        float topY = _arena.Top + 64f;
        float botY = _arena.Bottom - 64f;
        float baseSpd = 15.8f * SideSpeedMult * _orbProfile.ProjectileSpeedMult * _phase.SpeedMult;

        for (int i = 0; i < countPerSide; i++)
        {
            float frac = i / (float)(countPerSide - 1);
            float normY = frac * 2f - 1f;
            float y = MathHelper.Lerp(topY, botY, frac);
            float leadPx = (1f - normY * normY) * 145f;
            float fanAng = normY * 0.34f + ((waveIdx % 2 == 1) ? 0.06f : -0.06f);
            float tierMult = (i % 2 == 0) ? 1.08f : 0.78f;

            Vector2 posL = new(_arena.Left + 12f + leadPx, y);
            bool parryL = (i == (waveIdx * 4 + 3) % countPerSide);
            byte modeL = parryL
                ? AxiomNeedleParryHelper.RollParryMode(ref _parryIssuedCounter, ref _healsSpawnedThisAttack, maxHealsPerAttack: 2, healEvery: 4)
                : (byte)0;
            float spdL = baseSpd * tierMult * (modeL == 3 ? AxiomNeedleParryHelper.HealSpeedMult : 1f);
            SpawnFreeOrb(posL, fanAng.ToRotationVector2() * spdL, drag: 0.990f, minSpeed: spdL * 0.65f, gravityY: 0.012f, parryL ? 13.0f : 11.2f, modeL);
            if (i % 2 == 0) SpawnBokehFlash(posL, 26f, 0);

            Vector2 posR = new(_arena.Right - 12f - leadPx, y);
            bool parryR = (i == (countPerSide - 1 - ((waveIdx * 4 + 3) % countPerSide)));
            byte modeR = parryR
                ? AxiomNeedleParryHelper.RollParryMode(ref _parryIssuedCounter, ref _healsSpawnedThisAttack, maxHealsPerAttack: 2, healEvery: 4)
                : (byte)1;
            float spdR = baseSpd * tierMult * (modeR == 3 ? AxiomNeedleParryHelper.HealSpeedMult : 1f);
            float angR = MathHelper.Pi - fanAng;
            SpawnFreeOrb(posR, angR.ToRotationVector2() * spdR, drag: 0.990f, minSpeed: spdR * 0.65f, gravityY: 0.012f, parryR ? 13.0f : 11.2f, modeR);
            if (i % 2 == 0) SpawnBokehFlash(posR, 26f, 1);
        }
    }

    private void SpawnUpperCornerCascade(int waveIdx)
    {
        // 10 сфер с каждого верхнего угла (-28% от 14), скорость -40%
        const int perCorner = 10;
        float baseSpd = 14.8f * SideSpeedMult * _orbProfile.ProjectileSpeedMult * _phase.SpeedMult;
        float baseGrav = 0.068f * (SideSpeedMult * SideSpeedMult);

        for (int i = 0; i < perCorner; i++)
        {
            float frac = i / (float)(perCorner - 1);

            Vector2 posL = new(_arena.Left + 20f + Main.rand.NextFloat(0f, 54f), _arena.Top + 40f + frac * 220f);
            float angL = MathHelper.ToRadians(-8f + frac * 54f + Main.rand.NextFloat(-4f, 4f));
            bool parryL = (i == 5 && waveIdx % 2 == 1);
            byte modeL = parryL
                ? AxiomNeedleParryHelper.RollParryMode(ref _parryIssuedCounter, ref _healsSpawnedThisAttack, maxHealsPerAttack: 2, healEvery: 4)
                : (byte)0;
            float spdL = baseSpd * (modeL == 3 ? AxiomNeedleParryHelper.HealSpeedMult : 1f) * Main.rand.NextFloat(0.84f, 1.16f);
            SpawnFreeOrb(posL, angL.ToRotationVector2() * spdL, drag: 0.992f, minSpeed: spdL * 0.66f,
                gravityY: baseGrav * (modeL == 3 ? 0.36f : 1f), parryL ? 13.0f : 11.2f, modeL);
            if (i % 3 == 0) SpawnBokehFlash(posL, 24f, 0);

            Vector2 posR = new(_arena.Right - 20f - Main.rand.NextFloat(0f, 54f), _arena.Top + 40f + frac * 220f);
            float angR = MathHelper.Pi - MathHelper.ToRadians(-8f + frac * 54f + Main.rand.NextFloat(-4f, 4f));
            bool parryR = (i == 5 && waveIdx % 2 == 0);
            byte modeR = parryR
                ? AxiomNeedleParryHelper.RollParryMode(ref _parryIssuedCounter, ref _healsSpawnedThisAttack, maxHealsPerAttack: 2, healEvery: 4)
                : (byte)1;
            float spdR = baseSpd * (modeR == 3 ? AxiomNeedleParryHelper.HealSpeedMult : 1f) * Main.rand.NextFloat(0.84f, 1.16f);
            SpawnFreeOrb(posR, angR.ToRotationVector2() * spdR, drag: 0.992f, minSpeed: spdR * 0.66f,
                gravityY: baseGrav * (modeR == 3 ? 0.36f : 1f), parryR ? 13.0f : 11.2f, modeR);
            if (i % 3 == 0) SpawnBokehFlash(posR, 24f, 1);
        }
    }

    private void SpawnArchNodes()
    {
        Vector2 domeCenter = GetDomeCenter();
        float rx = _arena.Width * 0.47f;
        float ry = _arena.Height * 0.88f;

        for (int i = 0; i < MaxArch; i++)
        {
            float ang = -MathHelper.Pi * 0.96f + (i / (float)(MaxArch - 1)) * (MathHelper.Pi * 0.92f);
            Vector2 pos = domeCenter + new Vector2(MathF.Cos(ang) * rx, MathF.Sin(ang) * ry);
            _archNodes[i] = new ArchNode
            {
                Active = true,
                Position = pos,
                AngleFromBottom = ang,
                ColorMode = (byte)(i % 2)
            };
        }
    }

    private void ExplodeAllArchNodes_OrbsOnly()
    {
        float spdMult = GeneralSpeedMult * _orbProfile.ProjectileSpeedMult * _phase.SpeedMult;
        for (int i = 0; i < MaxArch; i++)
        {
            if (!_archNodes[i].Active) continue;
            ArchNode node = _archNodes[i];
            _archNodes[i].Active = false;

            float outAng = node.AngleFromBottom;
            float inAng = outAng + MathHelper.Pi;

            // 9 сфер × 12 узлов = 108 (-25% от 144)
            for (int o = 0; o < 9; o++)
            {
                float a = (o < 5 ? outAng : inAng) + Main.rand.NextFloat(-0.96f, 0.96f);
                float spd = Main.rand.NextFloat(5.8f, 11.0f) * spdMult;
                SpawnFreeOrb(node.Position + Main.rand.NextVector2Circular(12f, 12f), a.ToRotationVector2() * spd,
                    drag: 0.992f, minSpeed: 3.6f, gravityY: 0.025f, 10.6f, node.ColorMode);
            }
        }
    }

    private void SpawnArchSecondaryOrbBurst()
    {
        Vector2 domeCenter = GetDomeCenter();
        float rx = _arena.Width * 0.44f;
        float ry = _arena.Height * 0.80f;
        float spdMult = GeneralSpeedMult * _orbProfile.ProjectileSpeedMult * _phase.SpeedMult;

        // 3 вспышки × 5 сфер (-25% от 4 × 5)
        for (int k = 0; k < 3; k++)
        {
            float ang = Main.rand.NextFloat(-MathHelper.Pi * 0.96f, -MathHelper.Pi * 0.04f);
            Vector2 pos = domeCenter + new Vector2(MathF.Cos(ang) * rx, MathF.Sin(ang) * ry) + Main.rand.NextVector2Circular(46f, 40f);
            byte col = (byte)Main.rand.Next(2);

            for (int o = 0; o < 5; o++)
            {
                float a = ang + Main.rand.NextFloat(-1.40f, 1.40f);
                float spd = Main.rand.NextFloat(6.0f, 10.8f) * spdMult;
                SpawnFreeOrb(pos, a.ToRotationVector2() * spd, drag: 0.994f, minSpeed: 3.6f, gravityY: 0.022f, 10.4f, col);
            }
        }
    }

    private void SpawnLowCrossOrbSweep(int sweepIdx, Vector2 playerPos)
    {
        float sideSpd = 11.2f * SideSpeedMult * _orbProfile.ProjectileSpeedMult * _phase.SpeedMult;
        for (int s = 0; s < 4; s++)
        {
            float y = MathHelper.Lerp(_arena.Center.Y, _arena.Bottom - 44f, s / 3f) + Main.rand.NextFloat(-18f, 18f);
            bool fromLeft = ((sweepIdx + s) % 2 == 0);
            Vector2 pos = new(fromLeft ? _arena.Left + 10f : _arena.Right - 10f, y);
            Vector2 dir = new(fromLeft ? 1f : -1f, Main.rand.NextFloat(-0.14f, 0.14f));
            dir.Normalize();
            SpawnFreeOrb(pos, dir * sideSpd, 1f, 0f, 0f, 10.6f, (byte)(s % 2));
        }

        Vector2 origin = new(_arena.Center.X, _arena.Top + 60f);
        float aim = (playerPos - origin).SafeNormalize(Vector2.UnitY).ToRotation();
        float topSpd = 10.2f * GeneralSpeedMult * _orbProfile.ProjectileSpeedMult * _phase.SpeedMult;
        for (int k = -1; k <= 1; k++)
        {
            float a = aim + k * 0.16f;
            SpawnFreeOrb(origin, a.ToRotationVector2() * topSpd, 1f, 0f, 0f, 10.8f, (byte)(sweepIdx % 2));
        }
    }

    private void SpawnDoubleContractingDomeRings()
    {
        float startR = MathF.Min(_arena.Width * 0.46f, _arena.Height * 0.72f);
        float shrink = 3.55f * GeneralSpeedMult * _orbProfile.ProjectileSpeedMult;
        int idx = 0;

        // 26 + 28 сфер (-25% от 34 + 38)
        const int innerCount = 26;
        for (int i = 0; i < innerCount && idx < MaxDome; i++)
        {
            float ang = -MathHelper.Pi + (i / (float)(innerCount - 1)) * MathHelper.Pi;
            bool gold = (i == 8 || i == 17);
            _domeOrbs[idx++] = new ContractingDomeOrb
            {
                Active = true,
                AngleRad = ang,
                RadiusPx = startR,
                ShrinkSpeed = shrink,
                MinRadiusPx = 128f,
                RadiusSizePx = gold ? 13.0f : 11.2f,
                ColorMode = gold ? (byte)2 : (byte)0,
                IsOuterRing = false
            };
        }

        const int outerCount = 28;
        for (int i = 0; i < outerCount && idx < MaxDome; i++)
        {
            float ang = -MathHelper.Pi + ((i + 0.5f) / outerCount) * MathHelper.Pi;
            bool gold = (i == 9 || i == 19);
            _domeOrbs[idx++] = new ContractingDomeOrb
            {
                Active = true,
                AngleRad = ang,
                RadiusPx = startR + 120f,
                ShrinkSpeed = shrink,
                MinRadiusPx = 228f,
                RadiusSizePx = gold ? 13.0f : 11.2f,
                ColorMode = gold ? (byte)2 : (byte)1,
                IsOuterRing = true
            };
        }
    }

    /// <summary>
    /// Восходящий выброс чистых компактных сфер вверх при сужении полукруга (без звёздочек, -25% плотности).
    /// </summary>
    private void FireUpwardDomeOrbVolley(int volleyIdx)
    {
        Vector2 domeCenter = GetDomeCenter();
        float spdMult = GeneralSpeedMult * _orbProfile.ProjectileSpeedMult * _phase.SpeedMult;
        bool fireBoth = volleyIdx >= 4;

        for (int i = 0; i < MaxDome; i++)
        {
            if (!_domeOrbs[i].Active || _domeOrbs[i].Parried)
                continue;

            if (!fireBoth && _domeOrbs[i].IsOuterRing != (volleyIdx % 2 == 1))
                continue;

            Vector2 dir = _domeOrbs[i].AngleRad.ToRotationVector2();
            Vector2 pos = domeCenter + dir * _domeOrbs[i].RadiusPx;
            byte col = _domeOrbs[i].ColorMode == 2 ? (byte)(i % 2) : _domeOrbs[i].ColorMode;

            int perOrb = fireBoth ? 2 : 3;
            for (int k = 0; k < perOrb; k++)
            {
                float upwardBiasAng = MathHelper.Lerp(_domeOrbs[i].AngleRad, -MathHelper.PiOver2, 0.28f) + Main.rand.NextFloat(-0.22f, 0.22f);
                float spd = MathHelper.Lerp(9.2f, 15.2f, k / (float)Math.Max(1, perOrb - 1)) * spdMult * Main.rand.NextFloat(0.90f, 1.12f);
                bool goldOrb = (k == 0 && i % 13 == 6);
                SpawnFreeOrb(
                    pos + dir * 10f,
                    upwardBiasAng.ToRotationVector2() * spd,
                    drag: 1f, minSpeed: 0f, gravityY: 0f,
                    radius: goldOrb ? 11.5f : Main.rand.NextFloat(7.4f, 9.2f),
                    mode: goldOrb ? (byte)2 : col
                );
            }

            if (i % 6 == (volleyIdx % 6))
            {
                float inwardAng = _domeOrbs[i].AngleRad + MathHelper.Pi + ((volleyIdx % 2 == 0) ? 0.28f : -0.28f);
                SpawnFreeOrb(pos - dir * 8f, inwardAng.ToRotationVector2() * (8.2f * spdMult), 1f, 0f, 0f, 10.4f, col);
            }
        }

        // Веер из 7 сфер прямо вверх из короны купола (-22% от 9)
        for (int s = 0; s < 7; s++)
        {
            float frac = (s / 6f) * 2f - 1f;
            float ang = -MathHelper.PiOver2 + frac * 0.70f + Main.rand.NextFloat(-0.05f, 0.05f);
            float spd = Main.rand.NextFloat(11.6f, 16.0f) * spdMult;
            SpawnFreeOrb(
                domeCenter + ang.ToRotationVector2() * 145f,
                ang.ToRotationVector2() * spd,
                drag: 1f, minSpeed: 0f, gravityY: 0f,
                radius: 8.8f,
                mode: (byte)((volleyIdx + s) % 2)
            );
        }
    }

    private void UpdateEntities(Vector2 bossCenter)
    {
        float damp = _dissolving ? 0.25f : 1.0f;

        for (int i = 0; i < MaxOrbs; i++)
        {
            if (!_orbs[i].Active) continue;
            ref FreeOrb o = ref _orbs[i];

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
            if (o.GravityY > 0.0001f)
                o.Velocity.Y += o.GravityY * damp;

            o.Position += o.Velocity * damp;

            if (o.Position.X < _arena.Left - 200f || o.Position.X > _arena.Right + 200f
                || o.Position.Y < _arena.Top - 160f || o.Position.Y > _arena.Bottom + 120f)
                o.Active = false;
        }

        for (int i = 0; i < MaxDome; i++)
        {
            if (!_domeOrbs[i].Active) continue;
            ref ContractingDomeOrb d = ref _domeOrbs[i];
            if (d.Parried)
            {
                d.ParriedAge++;
                if (d.ParriedAge >= 20) d.Active = false;
                continue;
            }
            if (d.RadiusPx > d.MinRadiusPx)
                d.RadiusPx = Math.Max(d.MinRadiusPx, d.RadiusPx - d.ShrinkSpeed * damp);
        }

        for (int i = 0; i < MaxBokeh; i++)
        {
            if (!_bokeh[i].Active) continue;
            _bokeh[i].Age++;
            _bokeh[i].RadiusPx += 1.6f;
            if (_bokeh[i].Age >= _bokeh[i].MaxAge)
                _bokeh[i].Active = false;
        }
    }

    private bool ShouldRollParry(int every)
    {
        _parryRollCounter++;
        if (_parryRollCounter >= every) { _parryRollCounter = 0; return true; }
        return false;
    }

    private void SpawnFreeOrb(Vector2 pos, Vector2 vel, float drag, float minSpeed, float gravityY, float radius, byte mode)
    {
        for (int i = 0; i < MaxOrbs; i++)
        {
            if (_orbs[i].Active) continue;
            _orbs[i] = new FreeOrb
            {
                Active = true, Position = pos, Velocity = vel, Drag = drag,
                MinSpeed = minSpeed, GravityY = gravityY, RadiusPx = radius, ColorMode = mode
            };
            return;
        }
    }

    private void SpawnBokehFlash(Vector2 pos, float startR, byte col)
    {
        for (int i = 0; i < MaxBokeh; i++)
        {
            if (_bokeh[i].Active) continue;
            _bokeh[i] = new SideBokehFlash { Active = true, Position = pos, RadiusPx = startR, ColorMode = col, Age = 0, MaxAge = 18 };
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

        Vector2 domeCenter = GetDomeCenter();
        for (int i = 0; i < MaxDome; i++)
        {
            if (!_domeOrbs[i].Active || !AxiomNeedleParryHelper.IsParryableMode(_domeOrbs[i].ColorMode) || _domeOrbs[i].Parried) continue;
            Vector2 pos = domeCenter + _domeOrbs[i].AngleRad.ToRotationVector2() * _domeOrbs[i].RadiusPx;
            float r = parryRadius + _domeOrbs[i].RadiusSizePx + 18f;
            if (StarVesselPlayer.DistancePointToSegmentSq(pos, prevCenter, curCenter) <= r * r)
            {
                _domeOrbs[i].Parried = true;
                _domeOrbs[i].ParriedAge = 0;
                result = AxiomNeedleParryHelper.CreateParryResult(_domeOrbs[i].ColorMode, pos, 1.0f);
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

        for (int i = 0; i < MaxOrbs; i++)
        {
            if (!_orbs[i].Active || _orbs[i].Parried) continue;
            float hitR = _orbs[i].RadiusPx * 0.78f + greenHitboxRadius;
            if (StarVesselPlayer.DistancePointToSegmentSq(_orbs[i].Position, prevCenter, player.Center) <= hitR * hitR)
            { HurtPlayer(player, _damage); return; }
        }

        Vector2 domeCenter = GetDomeCenter();
        for (int i = 0; i < MaxDome; i++)
        {
            if (!_domeOrbs[i].Active || _domeOrbs[i].Parried) continue;
            Vector2 pos = domeCenter + _domeOrbs[i].AngleRad.ToRotationVector2() * _domeOrbs[i].RadiusPx;
            float hitR = _domeOrbs[i].RadiusSizePx * 0.78f + greenHitboxRadius;
            if (StarVesselPlayer.DistancePointToSegmentSq(pos, prevCenter, player.Center) <= hitR * hitR)
            { HurtPlayer(player, _damage); return; }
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
        EffectDrawing.DrawArenaEdgePulseGlow(sb, _arena, Color.Lerp(sapphire, emerald, 0.5f + 0.5f * MathF.Sin(Main.GlobalTimeWrappedHourly * 4.2f)), 0.34f);

        if (_castRingProgress < 1f)
            EffectDrawing.DrawBossCastShockRing(sb, _castRingOrigin, _castRingProgress, emerald, 380f);

        for (int i = 0; i < MaxBokeh; i++)
        {
            if (!_bokeh[i].Active) continue;
            float t = _bokeh[i].Age / (float)Math.Max(1, _bokeh[i].MaxAge);
            EffectDrawing.DrawPhase2BokehOrb3D(sb, _bokeh[i].Position, _bokeh[i].RadiusPx, _bokeh[i].ColorMode, MathF.Pow(1f - t, 1.4f) * 0.72f);
        }
    }

    public void DrawHazards(SpriteBatch sb)
    {
        float dissolveFade = _dissolving ? Math.Clamp(1f - _dissolveAge / 20f, 0f, 1f) : 1f;
        if (dissolveFade <= 0.01f)
            return;

        for (int i = 0; i < MaxArch; i++)
        {
            if (!_archNodes[i].Active) continue;
            EffectDrawing.DrawPhase2BulletOrb(sb, _archNodes[i].Position, 16f, _archNodes[i].ColorMode, dissolveFade);
            EffectDrawing.DrawPhase2BokehOrb3D(sb, _archNodes[i].Position, 26f, _archNodes[i].ColorMode, 0.55f * dissolveFade);
        }

        for (int i = 0; i < MaxOrbs; i++)
        {
            if (!_orbs[i].Active) continue;
            FreeOrb o = _orbs[i];
            float a = (o.Parried ? Math.Clamp(1f - o.ParriedAge / 26f, 0f, 1f) : 1f) * dissolveFade;
            EffectDrawing.DrawPhase2BulletOrb(sb, o.Position, o.RadiusPx, o.ColorMode, a);
            if (!_dissolving && !o.Parried && AxiomNeedleParryHelper.IsParryableMode(o.ColorMode))
                AxiomNeedleParryHelper.DrawParryMarker(sb, o.ColorMode, o.Position, a);
        }

        Vector2 domeCenter = GetDomeCenter();
        for (int i = 0; i < MaxDome; i++)
        {
            if (!_domeOrbs[i].Active) continue;
            ContractingDomeOrb d = _domeOrbs[i];
            Vector2 pos = domeCenter + d.AngleRad.ToRotationVector2() * d.RadiusPx;
            float a = (d.Parried ? Math.Clamp(1f - d.ParriedAge / 20f, 0f, 1f) : 1f) * dissolveFade;
            EffectDrawing.DrawPhase2BulletOrb(sb, pos, d.RadiusSizePx, d.ColorMode, a);
            if (!_dissolving && !d.Parried && AxiomNeedleParryHelper.IsParryableMode(d.ColorMode))
                AxiomNeedleParryHelper.DrawParryMarker(sb, d.ColorMode, pos, a);
        }
    }
}
