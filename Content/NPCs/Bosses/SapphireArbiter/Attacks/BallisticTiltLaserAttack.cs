#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using helluvia01.Content.Graphics;
using helluvia01.Content.Mechanics.StarVessel;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.SapphireArbiter.Attacks;

/// <summary>
/// АТАКА 3 — Edge-Saturated Ballistic Barrage (чуть медленнее, ощутимо меньше игл в центре, ощутимо больше у краёв):
///  • Угловых лазеров и шатания экрана нет — чистая баллистика.
///  • ~84% всех баллистических дуг плотно заливают левый и правый края/углы экрана (отсидеться по краям невозможно!),
///    в то время как в центральной зоне экрана игл ощутимо меньше — там можно ювелирно маневрировать.
///  • Скорость полёта и гравитация чуть смягчены для более плавного, читаемого ритма.
///  • В финале — резкий PixelSort и растворение всех игл.
/// </summary>
public sealed class BallisticTiltLaserAttack : IAxiomAttack
{
    private const int PixelSortWipeTick = 400; // ~6.6с
    private const int DissolveEndTick   = 428;

    private struct BallisticNeedle
    {
        public bool Active;
        public Vector2 Position;
        public Vector2 Velocity;
        public float Rotation;
        public float GravityY;
        public float LengthPx;
        public float WidthPx;
        public byte ColorMode; // 0 = Crimson, 1 = White, 2 = Imperial Gold (Parryable)
        public bool Parried;
        public int ParriedAge;
        public float Seed01;
        public float Heat01;
    }

    private const int MaxNeedles = 960;
    private readonly BallisticNeedle[] _needles = new BallisticNeedle[MaxNeedles];

    private Rectangle _arena;
    private StarBossOrbProfile _orbs;
    private AxiomPhaseTuning _phase;
    private int _damage;
    private int _bossNpcIndex;

    private float _spawnAccum;
    private int _shotCounter;
    private int _parryRollCounter;
    private int _parryIssuedCounter;
    private int _healsSpawnedThisAttack;
    private bool _dissolving;
    private int _dissolveAge;
    private float _localNeedleSort;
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
        IsFinished = false;
    }

    public void Clear()
    {
        for (int i = 0; i < MaxNeedles; i++)
            _needles[i].Active = false;
        _spawnAccum = 0f;
        _shotCounter = 0;
        _parryRollCounter = 0;
        _parryIssuedCounter = 0;
        _healsSpawnedThisAttack = 0;
        _dissolving = false;
        _dissolveAge = 0;
        _localNeedleSort = 0f;
        _castRingProgress = 1f;
        IsFinished = false;
    }

    public Vector2 ResolveBossTargetPosition(int tick, Rectangle liveArena) =>
        new(liveArena.Right - 110f, liveArena.Center.Y + MathF.Sin(tick * 0.042f) * (liveArena.Height * 0.14f));

    public void Update(int tick, Rectangle liveArena, Player target, Vector2 bossCenter, Action<float> pulseBossCast)
    {
        _arena = liveArena;

        if (tick >= DissolveEndTick)
        {
            Clear();
            IsFinished = true;
            return;
        }

        if (_castRingProgress < 1f)
            _castRingProgress = Math.Min(1f, _castRingProgress + 0.045f);

        if (tick == PixelSortWipeTick)
        {
            _dissolving = true;
            _dissolveAge = 0;
            _localNeedleSort = 1.0f;
            _castRingProgress = 0f;
            _castRingOrigin = bossCenter;
            pulseBossCast(1.0f);

            if (!Main.dedServ)
            {
                ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(255, 62, 102), 0.14f, 2, 14, bossCenter);
                StarVesselArenaSystem.TriggerChoreographyPixelSort(
                    bossCenter,
                    strength: 0.98f,
                    angle: MathHelper.PiOver2,
                    threshold: 0.12f,
                    streakLength: 0.22f,
                    decay: 0.14f,
                    bridgeDurationTicks: 24
                );
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.15f, Volume = 0.74f }, bossCenter);
            }
        }

        if (_dissolving)
        {
            _dissolveAge++;
            UpdateBallisticNeedles(bossCenter, gravityMult: 0.35f);
            return;
        }

        // =====================================================================
        // БАЛЛИСТИКА: ЧУТЬ МЕДЛЕННЕЕ, МАЛО В ЦЕНТРЕ, ОЧЕНЬ ПЛОТНО У КРАЁВ!
        // =====================================================================
        float spawnRate = 2.45f * _phase.DensityMult * (1f + _orbs.BonusProjectileCount * 0.12f);
        _spawnAccum += spawnRate;

        // Смягчённая скорость полёта (~0.82x от прошлой версии)
        float speedFactor = 0.82f * _orbs.ProjectileSpeedMult * _phase.SpeedMult;
        float w = _arena.Width;

        while (_spawnAccum >= 1f)
        {
            _spawnAccum -= 1f;
            _shotCounter++;

            bool golden = ShouldRollParryNeedle(20);
            byte mode = golden ? AxiomNeedleParryHelper.RollParryMode(ref _parryIssuedCounter, ref _healsSpawnedThisAttack, maxHealsPerAttack: 2, healEvery: 4) : (Main.rand.NextBool(5) ? (byte)1 : (byte)0);

            // Распределение по 16-шаговому циклу (ещё меньше игл в центре!):
            //   8 выстрелов -> ЛЕВЫЙ КРАЙ и ЛЕВЫЕ УГЛЫ (0..25% ширины)
            //   7 выстрелов -> ПРАВЫЙ КРАЙ и ПРАВЫЕ УГЛЫ (75..100% ширины)
            //   1 выстрел   -> ЦЕНТР (28..72% ширины) — всего ~6% игл в центре!
            int slot = _shotCounter % 16;
            Vector2 vel;
            float grav;

            if (slot == 15)
            {
                // РЕДКАЯ ЦЕНТРАЛЬНАЯ ИГЛА (1 из 16 -> центр максимально чистый!)
                grav = Main.rand.NextFloat(0.18f, 0.24f) * _phase.SpeedMult;
                float targetX = MathHelper.Lerp(_arena.Left + w * 0.30f, _arena.Right - w * 0.30f, Main.rand.NextFloat());
                float targetY = Main.rand.NextFloat(_arena.Center.Y, _arena.Bottom - 40f);
                float vUp = Main.rand.NextFloat(13.5f, 18.8f) * MathF.Sqrt(speedFactor);
                vel = SolveBallisticVelocity(bossCenter + new Vector2(0f, -14f), new Vector2(targetX, targetY), vUp, grav);
            }
            else if (slot % 2 == 0)
            {
                // ЛЕВЫЙ КРАЙ И ЛЕВЫЕ УГЛЫ (8 из 16 -> плотнейший заслон 0%..25% ширины!)
                if (slot is 4 or 12)
                {
                    grav = Main.rand.NextFloat(0.11f, 0.18f) * _phase.SpeedMult;
                    float angDeg = Main.rand.NextFloat(154f, 206f);
                    float spd = Main.rand.NextFloat(13.0f, 18.2f) * speedFactor;
                    vel = MathHelper.ToRadians(angDeg).ToRotationVector2() * spd;
                }
                else
                {
                    grav = Main.rand.NextFloat(0.18f, 0.26f) * _phase.SpeedMult;
                    float edgeBias = MathF.Pow(Main.rand.NextFloat(), 1.65f);
                    float targetX = _arena.Left + 8f + edgeBias * (w * 0.24f);
                    float targetY = Main.rand.NextFloat(_arena.Top + 140f, _arena.Bottom - 20f);
                    float vUp = Main.rand.NextFloat(14.5f, 20.8f) * MathF.Sqrt(speedFactor);
                    vel = SolveBallisticVelocity(bossCenter + new Vector2(0f, -14f), new Vector2(targetX, targetY), vUp, grav);
                }
            }
            else
            {
                // ПРАВЫЙ КРАЙ И ПРАВЫЕ УГЛЫ (7 из 16 -> плотнейший заслон 75%..100% ширины!)
                grav = Main.rand.NextFloat(0.22f, 0.32f) * _phase.SpeedMult;
                float edgeBias = MathF.Pow(Main.rand.NextFloat(), 1.65f);
                float targetX = _arena.Right - 8f - edgeBias * (w * 0.24f);
                float targetY = Main.rand.NextFloat(_arena.Top + 160f, _arena.Bottom - 20f);
                float vUp = Main.rand.NextFloat(11.5f, 18.8f) * MathF.Sqrt(speedFactor);
                vel = SolveBallisticVelocity(bossCenter + new Vector2(0f, -14f), new Vector2(targetX, targetY), vUp, grav);
            }

            if (mode == AxiomNeedleParryHelper.ColorModeParryHeal)
            {
                vel *= AxiomNeedleParryHelper.HealSpeedMult;
                grav *= AxiomNeedleParryHelper.HealGravityMult;
            }
            Vector2 spawnPos = bossCenter + Main.rand.NextVector2Circular(18f, 20f);
            SpawnNeedle(spawnPos, vel, grav, mode, golden ? 52f : Main.rand.NextFloat(40f, 48f), golden ? 12.6f : 10.2f);
        }

        if (tick % 24 == 0)
        {
            pulseBossCast(0.50f);
            if (tick % 72 == 0)
            {
                _castRingProgress = 0f;
                _castRingOrigin = bossCenter;
            }
        }

        UpdateBallisticNeedles(bossCenter, gravityMult: 1.0f);
    }

    private static Vector2 SolveBallisticVelocity(Vector2 origin, Vector2 target, float vUp, float grav)
    {
        float dy = target.Y - origin.Y;
        float disc = Math.Max(4f, vUp * vUp + 2f * grav * dy);
        float flightTicks = (vUp + MathF.Sqrt(disc)) / Math.Max(0.05f, grav);
        float vx = (target.X - origin.X) / Math.Max(20f, flightTicks);
        return new Vector2(vx, -vUp);
    }

    private void UpdateBallisticNeedles(Vector2 bossCenter, float gravityMult)
    {
        for (int i = 0; i < MaxNeedles; i++)
        {
            if (!_needles[i].Active)
                continue;

            ref BallisticNeedle n = ref _needles[i];

            if (n.Parried)
            {
                n.ParriedAge++;
                Vector2 toBoss = bossCenter - n.Position;
                if (toBoss.LengthSquared() <= 40f * 40f || n.ParriedAge >= 30)
                {
                    n.Active = false;
                    continue;
                }
                Vector2 dir = toBoss.SafeNormalize(-Vector2.UnitY);
                n.Position += dir * 42f;
                n.Rotation = dir.ToRotation();
                continue;
            }

            n.Velocity.Y += n.GravityY * gravityMult;
            float maxSpd = 23.5f * _orbs.ProjectileSpeedMult;
            if (n.Velocity.LengthSquared() > maxSpd * maxSpd)
                n.Velocity = Vector2.Normalize(n.Velocity) * maxSpd;

            n.Position += n.Velocity;
            if (n.Velocity.LengthSquared() > 0.2f)
                n.Rotation = n.Velocity.ToRotation();

            if (n.Position.Y > _arena.Bottom + 120f
                || n.Position.Y < _arena.Top - 1250f
                || n.Position.X < _arena.Left - 240f
                || n.Position.X > _arena.Right + 240f)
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

    private void SpawnNeedle(Vector2 pos, Vector2 velocity, float gravityY, byte colorMode, float lengthPx, float widthPx)
    {
        for (int i = 0; i < MaxNeedles; i++)
        {
            if (_needles[i].Active)
                continue;

            _needles[i] = new BallisticNeedle
            {
                Active = true,
                Position = pos,
                Velocity = velocity,
                Rotation = velocity.ToRotation(),
                GravityY = gravityY,
                LengthPx = lengthPx,
                WidthPx = widthPx,
                ColorMode = colorMode,
                Parried = false,
                ParriedAge = 0,
                Seed01 = Main.rand.NextFloat(),
                Heat01 = 0.50f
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
                result = AxiomNeedleParryHelper.CreateParryResult(_needles[i].ColorMode, _needles[i].Position, 1.0f);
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

        for (int i = 0; i < MaxNeedles; i++)
        {
            if (!_needles[i].Active || _needles[i].Parried)
                continue;

            BallisticNeedle n = _needles[i];
            float reach = n.LengthPx * 0.55f + greenHitboxRadius + 56f;
            if (MathF.Abs(player.Center.X - n.Position.X) > reach && MathF.Abs(prevCenter.X - n.Position.X) > reach)
                continue;
            if (MathF.Abs(player.Center.Y - n.Position.Y) > reach && MathF.Abs(prevCenter.Y - n.Position.Y) > reach)
                continue;

            if (SweptCircleHitsNeedle(prevCenter, player.Center, greenHitboxRadius, in n))
            {
                PlayerDeathReason reason = (uint)_bossNpcIndex < Main.maxNPCs
                    ? PlayerDeathReason.ByNPC(_bossNpcIndex)
                    : PlayerDeathReason.ByOther(0);
                player.Hurt(reason, _damage, hitDirection: 0, dodgeable: false);
                return;
            }
        }
    }

    private static bool SweptCircleHitsNeedle(Vector2 segA, Vector2 segB, float radius, in BallisticNeedle n)
    {
        float halfLen = n.LengthPx * 0.40f;
        float halfWid = n.WidthPx * 0.34f;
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

    public void DrawUnderlay(SpriteBatch sb)
    {
        EffectDrawing.DrawArenaDirectionalSpeedlines(
            sb,
            _arena,
            directionRad: MathHelper.PiOver2 + 0.28f,
            intensity01: 0.56f,
            primaryTint: new Color(242, 32, 74),
            accentTint: new Color(255, 206, 220),
            speedScale: 1.15f,
            edgeBiased: true
        );

        float pulse = 0.25f + 0.14f * MathF.Sin(Main.GlobalTimeWrappedHourly * 6.5f);
        EffectDrawing.DrawArenaEdgePulseGlow(sb, _arena, new Color(245, 36, 78), pulse);

        if (_castRingProgress < 1f)
            EffectDrawing.DrawBossCastShockRing(sb, _castRingOrigin, _castRingProgress, new Color(255, 78, 118), 280f);
    }

    public void DrawHazards(SpriteBatch sb)
    {
        float dissolveFade = _dissolving ? Math.Clamp(1f - (_dissolveAge / 22f), 0f, 1f) : 1f;
        if (dissolveFade <= 0.01f)
            return;

        bool shaderBatch = EffectDrawing.BeginAxiomNeedleBatch(sb, _localNeedleSort);
        for (int i = 0; i < MaxNeedles; i++)
        {
            if (!_needles[i].Active)
                continue;

            BallisticNeedle n = _needles[i];
            float alpha = n.Parried ? Math.Clamp(1f - n.ParriedAge / 30f, 0f, 1f) : dissolveFade;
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
