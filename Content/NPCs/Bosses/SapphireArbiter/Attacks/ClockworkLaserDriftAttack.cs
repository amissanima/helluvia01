#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using helluvia01.Content.Mechanics.StarVessel;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.SapphireArbiter.Attacks;

/// <summary>
/// АТАКА 6 — Ornate Clockwork White Lasers + Light Corner Drift + Invert Reversal:
///  • Красивые, эффектные вращающиеся белые плазменные лазеры (DrawOrnateClockworkLaserSegment:
///    алая корона, парные энергетические рельсы, бегущие световые кристаллы, орнаментальные ворота на разрывах).
///  • Вращаются медленнее и плавнее (0.0068 rad/tick -> после 5с Invert + 0.4с стопа реверс -0.0094 rad/tick).
///  • Ощутимо меньше игл (~в 2.8x меньше спавна, чище читаемость, больше фокуса на лазерах).
///  • Через 3 сек после реверса иглы получают гравитацию и до падения растворяются с резким PixelSort!
/// </summary>
public sealed class ClockworkLaserDriftAttack : IAxiomAttack
{
    private const int LaserTelegraphTicks   = 28;
    private const int InvertFreezeStartTick = 396; // 6.6с (+30% длительности)
    private const int InvertFreezeEndTick   = 420; // +0.4с (24 тика полной заморозки + Invert)
    private const int GravityTriggerTick    = 670; // +4.16с обратного вращения (+30% длительности)
    private const int PixelSortDissolveTick = 698; // Не долетая до пола -> резкий PixelSort
    private const int TotalDurationTicks    = 724; // ~12.07с (+30% overall к прежним 558 тикам)

    private const int BeamCount = 6;
    private const float BeamMaxReachPx = 2250f;
    private const float BeamHalfWidthPx = 10.0f;

    private struct FloatingNeedle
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
        public float Heat01;
    }

    private const int MaxNeedles = 320;
    private readonly FloatingNeedle[] _needles = new FloatingNeedle[MaxNeedles];

    private static readonly (float GapStart, float GapEnd)[] BeamGaps =
    [
        (250f, 435f),
        (615f, 810f),
        (360f, 550f),
        (250f, 435f),
        (615f, 810f),
        (360f, 550f)
    ];

    private Rectangle _arena;
    private StarBossOrbProfile _orbs;
    private AxiomPhaseTuning _phase;
    private int _damage;
    private int _bossNpcIndex;

    private int _currentTick;
    private Vector2 _bossOriginWorld;
    private float _wheelAngle;
    private float _angularSpeed;
    private bool _lasersActive;
    private bool _frozen;
    private bool _gravityPhase;
    private bool _dissolving;
    private int _dissolveAge;
    private float _localNeedleSort;
    private float _spawnAccum;
    private int _cornerCycle;
    private int _parryRollCounter;
    private int _parryIssuedCounter;
    private int _healsSpawnedThisAttack;
    private float _castRingProgress = 1f;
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

        _bossOriginWorld = new Vector2(arena.Center.X, arena.Top + 74f);
        _wheelAngle = MathHelper.PiOver2 - (MathHelper.TwoPi / BeamCount);
        // Более медленное, величественное вращение лазеров (~23°/с)
        _angularSpeed = 0.0068f * _phase.SpeedMult * (1f + (orbs.ProjectileSpeedMult - 1f) * 0.28f);
        _lasersActive = true;
        IsFinished = false;
    }

    public void Clear()
    {
        for (int i = 0; i < MaxNeedles; i++)
            _needles[i].Active = false;
        _currentTick = 0;
        _lasersActive = false;
        _frozen = false;
        _gravityPhase = false;
        _dissolving = false;
        _dissolveAge = 0;
        _localNeedleSort = 0f;
        _spawnAccum = 0f;
        _cornerCycle = 0;
        _parryRollCounter = 0;
        _parryIssuedCounter = 0;
        _healsSpawnedThisAttack = 0;
        _castRingProgress = 1f;
        IsFinished = false;
    }

    public Vector2 ResolveBossTargetPosition(int tick, Rectangle liveArena) =>
        new(liveArena.Center.X, liveArena.Top + 74f);

    public void Update(int tick, Rectangle liveArena, Player target, Vector2 bossCenter, Action<float> pulseBossCast)
    {
        _arena = liveArena;
        _currentTick = tick;
        _bossOriginWorld = bossCenter;

        if (tick >= TotalDurationTicks)
        {
            Clear();
            IsFinished = true;
            return;
        }

        if (_castRingProgress < 1f)
            _castRingProgress = Math.Min(1f, _castRingProgress + 0.045f);

        if (tick == InvertFreezeStartTick)
        {
            _frozen = true;
            pulseBossCast(1.0f);

            if (!Main.dedServ)
            {
                StarVesselArenaSystem.TriggerChoreographyInvert(InvertFreezeEndTick - InvertFreezeStartTick);
                SoundEngine.PlaySound(SoundID.Item119 with { Pitch = -0.35f, Volume = 0.85f }, bossCenter);
            }
        }
        else if (tick == InvertFreezeEndTick)
        {
            _frozen = false;
            // Резкий реверс в обратную сторону, но тоже в комфортном темпе
            _angularSpeed = -MathF.Abs(_angularSpeed) * 1.38f;
            _castRingProgress = 0f;
            _castRingOrigin = bossCenter;
            pulseBossCast(1.0f);

            if (!Main.dedServ)
            {
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                    bossCenter, Main.rand.NextVector2Unit(), 10.0f, 18f, 14, 2400f, "ZeroAxiomClockReverse"));
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.40f, Volume = 0.82f }, bossCenter);
            }
        }
        else if (tick == GravityTriggerTick)
        {
            _lasersActive = false;
            _gravityPhase = true;
            _castRingProgress = 0f;
            _castRingOrigin = bossCenter;
            pulseBossCast(0.95f);

            for (int i = 0; i < MaxNeedles; i++)
            {
                if (!_needles[i].Active || _needles[i].Parried)
                    continue;
                _needles[i].Velocity *= 0.42f;
                _needles[i].GravityY = Main.rand.NextFloat(0.42f, 0.58f);
                _needles[i].Heat01 = 0.88f;
            }

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item15 with { Pitch = -0.35f, Volume = 0.68f }, bossCenter);
        }
        else if (tick == PixelSortDissolveTick)
        {
            _dissolving = true;
            _dissolveAge = 0;
            _localNeedleSort = 1.0f;

            if (!Main.dedServ)
            {
                StarVesselArenaSystem.TriggerChoreographyPixelSort(
                    _arena.Center.ToVector2(),
                    strength: 1.0f,
                    angle: MathHelper.PiOver2,
                    threshold: 0.12f,
                    streakLength: 0.24f,
                    decay: 0.14f,
                    bridgeDurationTicks: 26
                );
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.18f, Volume = 0.72f }, bossCenter);
            }
        }

        if (_frozen)
            return;

        if (_dissolving)
        {
            _dissolveAge++;
            UpdateNeedles(bossCenter, gravityScale: 0.25f);
            return;
        }

        if (_lasersActive && tick >= LaserTelegraphTicks)
            _wheelAngle += _angularSpeed;

        // ОЩУТИМО МЕНЬШЕ игл (~0.28 вместо 0.78 -> почти в 3 раза чище экран!)
        if (!_gravityPhase)
        {
            float perTick = 0.252f * _phase.DensityMult * (1f + _orbs.BonusProjectileCount * 0.08f);
            _spawnAccum += perTick;

            float driftSpd = 2.85f * _orbs.ProjectileSpeedMult * _phase.SpeedMult;
            while (_spawnAccum >= 1f)
            {
                _spawnAccum -= 1f;
                _cornerCycle = (_cornerCycle + 1) % 4;

                bool golden = ShouldRollParryNeedle(10);
                byte mode = golden ? AxiomNeedleParryHelper.RollParryMode(ref _parryIssuedCounter, ref _healsSpawnedThisAttack, maxHealsPerAttack: 2, healEvery: 4) : (Main.rand.NextBool(4) ? (byte)1 : (byte)0);

                Vector2 spawnPos = _cornerCycle switch
                {
                    0 => new Vector2(_arena.Left + Main.rand.NextFloat(8f, 180f), _arena.Top + Main.rand.NextFloat(8f, 140f)),
                    1 => new Vector2(_arena.Right - Main.rand.NextFloat(8f, 180f), _arena.Top + Main.rand.NextFloat(8f, 140f)),
                    2 => new Vector2(_arena.Right - Main.rand.NextFloat(8f, 180f), _arena.Bottom - Main.rand.NextFloat(8f, 140f)),
                    _ => new Vector2(_arena.Left + Main.rand.NextFloat(8f, 180f), _arena.Bottom - Main.rand.NextFloat(8f, 140f))
                };

                Vector2 aimTarget = _arena.Center.ToVector2() + new Vector2(
                    Main.rand.NextFloat(-_arena.Width * 0.36f, _arena.Width * 0.36f),
                    Main.rand.NextFloat(-_arena.Height * 0.34f, _arena.Height * 0.34f)
                );
                Vector2 vel = (aimTarget - spawnPos).SafeNormalize(Vector2.UnitY) * (driftSpd * (mode == 3 ? AxiomNeedleParryHelper.HealSpeedMult : 1f) * Main.rand.NextFloat(0.78f, 1.22f));

                SpawnNeedle(spawnPos, vel, mode, golden ? 48f : Main.rand.NextFloat(36f, 44f), golden ? 11.8f : 9.6f);
            }
        }

        UpdateNeedles(bossCenter, gravityScale: 1.0f);
    }

    private void UpdateNeedles(Vector2 bossCenter, float gravityScale)
    {
        for (int i = 0; i < MaxNeedles; i++)
        {
            if (!_needles[i].Active)
                continue;

            ref FloatingNeedle n = ref _needles[i];

            if (n.Parried)
            {
                n.ParriedAge++;
                Vector2 toBoss = bossCenter - n.Position;
                if (toBoss.LengthSquared() <= 40f * 40f || n.ParriedAge >= 28)
                {
                    n.Active = false;
                    continue;
                }
                Vector2 dir = toBoss.SafeNormalize(-Vector2.UnitY);
                n.Position += dir * 42f;
                n.Rotation = dir.ToRotation();
                continue;
            }

            if (n.GravityY > 0.001f)
            {
                n.Velocity.Y = Math.Min(18f, n.Velocity.Y + n.GravityY * gravityScale);
                if (n.Velocity.LengthSquared() > 0.2f)
                    n.Rotation = n.Rotation.AngleLerp(n.Velocity.ToRotation(), 0.22f);
            }

            // Подлетают с углов на +50% быстрее (1.50x), а ближе к центру плавно замедляются до исходной текущей (1.00x)!
            float speedCurve = 1.0f;
            if (n.GravityY <= 0.001f)
            {
                Vector2 arenaCenter = _arena.Center.ToVector2();
                float halfDiag = MathF.Sqrt(_arena.Width * _arena.Width + _arena.Height * _arena.Height) * 0.5f;
                float distNorm = Math.Clamp(Vector2.Distance(n.Position, arenaCenter) / Math.Max(120f, halfDiag * 0.72f), 0f, 1f);
                speedCurve = MathHelper.Lerp(1.00f, 1.50f, distNorm * distNorm);
            }
            n.Position += n.Velocity * speedCurve;

            if (n.Position.X < _arena.Left - 80f
                || n.Position.X > _arena.Right + 80f
                || n.Position.Y < _arena.Top - 80f
                || n.Position.Y > _arena.Bottom + 80f)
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

    private void SpawnNeedle(Vector2 pos, Vector2 velocity, byte colorMode, float lengthPx, float widthPx)
    {
        for (int i = 0; i < MaxNeedles; i++)
        {
            if (_needles[i].Active)
                continue;

            _needles[i] = new FloatingNeedle
            {
                Active = true,
                Position = pos,
                Velocity = velocity,
                Rotation = velocity.ToRotation(),
                GravityY = 0f,
                LengthPx = lengthPx,
                WidthPx = widthPx,
                ColorMode = colorMode,
                Parried = false,
                ParriedAge = 0,
                Seed01 = Main.rand.NextFloat(),
                Heat01 = 0.30f
            };
            return;
        }
    }

    public bool TryParry(Player player, Vector2 prevCenter, Vector2 curCenter, float parryRadius, out StarParryResult result)
    {
        if (_dissolving)
        {
            result = default;
            return false;
        }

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
                result = AxiomNeedleParryHelper.CreateParryResult(_needles[i].ColorMode, _needles[i].Position, 1.0f);
                return true;
            }
        }

        result = default;
        return false;
    }

    public void CheckCollisions(Player player, Vector2 prevCenter, float greenHitboxRadius)
    {
        if (_dissolving || _frozen || player.immune || player.creativeGodMode || player.dead)
            return;

        if (_lasersActive && _currentTick >= LaserTelegraphTicks)
        {
            float stepAng = MathHelper.TwoPi / BeamCount;
            for (int b = 0; b < BeamCount; b++)
            {
                float ang = _wheelAngle + b * stepAng;
                Vector2 dir = ang.ToRotationVector2();
                var (gapStart, gapEnd) = BeamGaps[b];

                Vector2 seg1A = _bossOriginWorld + dir * 48f;
                Vector2 seg1B = _bossOriginWorld + dir * gapStart;
                if (StarVesselPlayer.SweptCircleIntersectsBeam(prevCenter, player.Center, greenHitboxRadius, seg1A, seg1B, BeamHalfWidthPx))
                {
                    HurtPlayer(player, (int)(_damage * 1.15f));
                    return;
                }

                Vector2 seg2A = _bossOriginWorld + dir * gapEnd;
                Vector2 seg2B = _bossOriginWorld + dir * BeamMaxReachPx;
                if (StarVesselPlayer.SweptCircleIntersectsBeam(prevCenter, player.Center, greenHitboxRadius, seg2A, seg2B, BeamHalfWidthPx))
                {
                    HurtPlayer(player, (int)(_damage * 1.15f));
                    return;
                }
            }
        }

        for (int i = 0; i < MaxNeedles; i++)
        {
            if (!_needles[i].Active || _needles[i].Parried)
                continue;

            FloatingNeedle n = _needles[i];
            float reach = n.LengthPx * 0.55f + greenHitboxRadius + 56f;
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

    private static bool SweptCircleHitsNeedle(Vector2 segA, Vector2 segB, float radius, in FloatingNeedle n)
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
            float dx = lx - cx;
            float dy = ly - cy;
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

    public void DrawUnderlay(SpriteBatch sb)
    {
        bool reversed = _angularSpeed < 0f;
        float pulse = _gravityPhase ? 0.55f : (reversed ? 0.48f : 0.28f);
        EffectDrawing.DrawArenaEdgePulseGlow(sb, _arena, reversed ? new Color(255, 62, 118) : new Color(220, 32, 68), pulse);

        if (_lasersActive)
        {
            Vector2 originScreen = _bossOriginWorld - Main.screenPosition;
            Color ringCol = EffectDrawing.Emission(reversed ? new Color(255, 196, 224) : new Color(255, 224, 232), 0.16f);
            EffectDrawing.DrawCrispCircleOutline(sb, originScreen, 342f, 56, 1.2f, ringCol);
            EffectDrawing.DrawCrispCircleOutline(sb, originScreen, 712f, 72, 1.2f, ringCol);

            // Вращающееся геометрическое кольцо-излучатель прямо вокруг босса!
            EffectDrawing.DrawCrispRectOutline(sb, originScreen, new Vector2(54f), _wheelAngle, 1.8f,
                EffectDrawing.Emission(Color.White, 0.58f));
            EffectDrawing.DrawCrispRectOutline(sb, originScreen, new Vector2(64f), -_wheelAngle * 1.4f, 1.3f,
                EffectDrawing.Emission(new Color(255, 86, 128), 0.45f));
        }

        if (_castRingProgress < 1f)
            EffectDrawing.DrawBossCastShockRing(sb, _castRingOrigin, _castRingProgress, Color.White, 360f);
    }

    public void DrawHazards(SpriteBatch sb)
    {
        if (_lasersActive)
        {
            float tele01 = _currentTick < LaserTelegraphTicks
                ? Math.Clamp(_currentTick / (float)LaserTelegraphTicks, 0f, 1f)
                : 1f;
            bool live = _currentTick >= LaserTelegraphTicks;
            bool reversed = _angularSpeed < 0f;
            float stepAng = MathHelper.TwoPi / BeamCount;

            for (int b = 0; b < BeamCount; b++)
            {
                float ang = _wheelAngle + b * stepAng;
                Vector2 dir = ang.ToRotationVector2();
                var (gapStart, gapEnd) = BeamGaps[b];

                Vector2 wA1 = _bossOriginWorld + dir * 46f;
                Vector2 wB1 = _bossOriginWorld + dir * gapStart;
                Vector2 wA2 = _bossOriginWorld + dir * gapEnd;
                Vector2 wB2 = _bossOriginWorld + dir * BeamMaxReachPx;

                if (!live)
                {
                    Color teleCol = EffectDrawing.Emission(new Color(240, 246, 255), MathHelper.Lerp(0.18f, 0.80f, tele01));
                    EffectDrawing.DrawCrispLine(sb, wA1 - Main.screenPosition, wB1 - Main.screenPosition, 2.5f, teleCol);
                    EffectDrawing.DrawCrispLine(sb, wA2 - Main.screenPosition, wB2 - Main.screenPosition, 2.5f, teleCol);
                }
                else
                {
                    EffectDrawing.DrawOrnateClockworkLaserSegment(sb, wA1, wB1, BeamHalfWidthPx, capStart: false, capEnd: true, reversed, seed: b * 1.7f);
                    EffectDrawing.DrawOrnateClockworkLaserSegment(sb, wA2, wB2, BeamHalfWidthPx, capStart: true, capEnd: false, reversed, seed: b * 1.7f + 4.3f);
                }
            }
        }

        float dissolveFade = _dissolving ? Math.Clamp(1f - (_dissolveAge / 22f), 0f, 1f) : 1f;
        if (dissolveFade <= 0.01f)
            return;

        bool shaderBatch = EffectDrawing.BeginAxiomNeedleBatch(sb, _localNeedleSort);
        for (int i = 0; i < MaxNeedles; i++)
        {
            if (!_needles[i].Active)
                continue;

            FloatingNeedle n = _needles[i];
            float alpha = n.Parried ? Math.Clamp(1f - n.ParriedAge / 28f, 0f, 1f) : dissolveFade;
            EffectDrawing.DrawAxiomSculptedNeedle(
                sb,
                n.Position,
                n.Rotation,
                n.LengthPx,
                n.WidthPx,
                n.ColorMode,
                n.Heat01,
                n.Seed01,
                alpha,
                shaderBatch
            );
        }
        EffectDrawing.EndAxiomNeedleBatch(sb, shaderBatch);

        if (!_dissolving)
        {
            for (int i = 0; i < MaxNeedles; i++)
            {
                if (!_needles[i].Active || !AxiomNeedleParryHelper.IsParryableMode(_needles[i].ColorMode) || _needles[i].Parried)
                    continue;

                AxiomNeedleParryHelper.DrawParryMarker(sb, _needles[i].ColorMode, _needles[i].Position, 1f);
            }
        }
    }
}
