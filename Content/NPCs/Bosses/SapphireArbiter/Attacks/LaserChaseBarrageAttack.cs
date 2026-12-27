#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using helluvia01.Content.Mechanics.StarVessel;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.SapphireArbiter.Attacks;

/// <summary>
/// НОВАЯ АТАКА 8 — Velocity Purge (Не слишком много умеренных игл + шквал быстрых прицельных лазеров):
///  • Умеренный поток не слишком быстрых плазменных игл (включая золотые парируемые), чтобы нужно было выбирать маршрут.
///  • Непрерывная КУЧА быстрых лазеров (5–6 выстрелов/сек с коротким телеграфом ~0.35с), бьющих прямо в точку игрока:
///    пока игрок быстро и непрерывно двигается мышью — он чисто проскакивает мимо каждого разряда;
///    стоит замедлиться или остановиться — мгновенный перекрёстный удар!
/// </summary>
public sealed class LaserChaseBarrageAttack : IAxiomAttack
{
    private const int ActiveEndTick      = 450; // 7.5с чистого адреналина
    private const int TotalDurationTicks = 485;

    private struct DriftNeedle
    {
        public bool Active;
        public Vector2 Position;
        public Vector2 Velocity;
        public float Rotation;
        public float LengthPx;
        public float WidthPx;
        public byte ColorMode; // 0 = Crimson, 1 = White, 2 = Imperial Gold (Parryable)
        public bool Parried;
        public int ParriedAge;
        public float Seed01;
    }

    private struct ChaseLaser
    {
        public bool Active;
        public Vector2 StartWorld;
        public Vector2 EndWorld;
        public Vector2 LockPointWorld;
        public int Age;
        public int TelegraphTicks;
        public int FireTicks;
        public float HalfWidthPx;
        public bool IsPunishCross;
        public bool SoundPlayed;

        public bool IsDamaging => Active && Age >= TelegraphTicks && Age < TelegraphTicks + FireTicks;
    }

    private const int MaxNeedles = 260;
    private const int MaxLasers  = 48;

    private readonly DriftNeedle[] _needles = new DriftNeedle[MaxNeedles];
    private readonly ChaseLaser[] _lasers = new ChaseLaser[MaxLasers];

    private Rectangle _arena;
    private StarBossOrbProfile _orbs;
    private AxiomPhaseTuning _phase;
    private int _damage;
    private int _bossNpcIndex;

    private float _needleSpawnAccum;
    private int _laserCooldown;
    private int _punishCooldown;
    private int _slowMoveTicks;
    private int _laserAngleIndex;
    private int _parryRollCounter;
    private int _parryIssuedCounter;
    private int _healsSpawnedThisAttack;
    private float _edgeHeat;

    public bool IsFinished { get; private set; }

    public void Begin(Rectangle arena, StarBossOrbProfile orbs, AxiomPhaseTuning phase, int baseDamage, int bossNpcIndex)
    {
        Clear();
        _arena = arena;
        _orbs = orbs;
        _phase = phase;
        _damage = baseDamage;
        _bossNpcIndex = bossNpcIndex;
        _laserCooldown = 14;
        IsFinished = false;
    }

    public void Clear()
    {
        for (int i = 0; i < MaxNeedles; i++)
            _needles[i].Active = false;
        for (int i = 0; i < MaxLasers; i++)
            _lasers[i].Active = false;
        _needleSpawnAccum = 0f;
        _laserCooldown = 0;
        _punishCooldown = 0;
        _slowMoveTicks = 0;
        _laserAngleIndex = 0;
        _parryRollCounter = 0;
        _parryIssuedCounter = 0;
        _healsSpawnedThisAttack = 0;
        _edgeHeat = 0f;
        IsFinished = false;
    }

    public Vector2 ResolveBossTargetPosition(int tick, Rectangle liveArena) =>
        new(liveArena.Center.X + MathF.Sin(tick * 0.032f) * 260f, liveArena.Top + 120f + MathF.Cos(tick * 0.05f) * 26f);

    public void Update(int tick, Rectangle liveArena, Player target, Vector2 bossCenter, Action<float> pulseBossCast)
    {
        _arena = liveArena;

        if (tick >= TotalDurationTicks)
        {
            Clear();
            IsFinished = true;
            return;
        }

        if (_edgeHeat > 0f)
            _edgeHeat = Math.Max(0f, _edgeHeat - 0.04f);

        // =====================================================================
        // 1. УМЕРЕННЫЙ ПОТОК НЕ СЛИШКОМ БЫСТРЫХ ИГЛ (ЗАДАЮТ МАРШРУТ ДВИЖЕНИЯ)
        // =====================================================================
        if (tick < ActiveEndTick - 24)
        {
            float needlesPerTick = 0.24f * _phase.DensityMult * (1f + _orbs.BonusProjectileCount * 0.06f);
            _needleSpawnAccum += needlesPerTick;

            float spd = 4.6f * _orbs.ProjectileSpeedMult * _phase.SpeedMult;
            while (_needleSpawnAccum >= 1f)
            {
                _needleSpawnAccum -= 1f;
                bool golden = ShouldRollParryNeedle(11);
                byte mode = golden ? AxiomNeedleParryHelper.RollParryMode(ref _parryIssuedCounter, ref _healsSpawnedThisAttack, maxHealsPerAttack: 2, healEvery: 4) : (Main.rand.NextBool(4) ? (byte)1 : (byte)0);

                // Случайный вход с любой из 4 сторон арены
                int side = Main.rand.Next(4);
                Vector2 spawnPos = side switch
                {
                    0 => new Vector2(_arena.Left + 8f, Main.rand.NextFloat(_arena.Top + 36f, _arena.Bottom - 36f)),
                    1 => new Vector2(_arena.Right - 8f, Main.rand.NextFloat(_arena.Top + 36f, _arena.Bottom - 36f)),
                    2 => new Vector2(Main.rand.NextFloat(_arena.Left + 36f, _arena.Right - 36f), _arena.Top + 8f),
                    _ => new Vector2(Main.rand.NextFloat(_arena.Left + 36f, _arena.Right - 36f), _arena.Bottom - 8f)
                };

                Vector2 aimTarget = _arena.Center.ToVector2() + new Vector2(
                    Main.rand.NextFloat(-_arena.Width * 0.38f, _arena.Width * 0.38f),
                    Main.rand.NextFloat(-_arena.Height * 0.36f, _arena.Height * 0.36f)
                );
                Vector2 vel = (aimTarget - spawnPos).SafeNormalize(Vector2.UnitY) * (spd * (mode == 3 ? AxiomNeedleParryHelper.HealSpeedMult : 1f) * Main.rand.NextFloat(0.84f, 1.18f));
                SpawnNeedle(spawnPos, vel, mode, golden ? 48f : 40f, golden ? 12.0f : 9.8f);
            }
        }

        // =====================================================================
        // 2. КУЧА БЫСТРЫХ ПРИЦЕЛЬНЫХ ЛАЗЕРОВ (НЕЛЬЗЯ ПЕРЕСТАВАТЬ БЫСТРО ДВИГАТЬСЯ!)
        // =====================================================================
        if (tick < ActiveEndTick)
        {
            // Отслеживаем скорость звезды: если игрок тормозит (< 5.2 px/tick), накапливается штрафной крест-залп!
            float playerSpdSq = target.velocity.LengthSquared();
            if (playerSpdSq < 5.2f * 5.2f)
                _slowMoveTicks++;
            else
                _slowMoveTicks = Math.Max(0, _slowMoveTicks - 2);

            if (_laserCooldown > 0)
                _laserCooldown--;
            if (_punishCooldown > 0)
                _punishCooldown--;

            if (_laserCooldown <= 0)
            {
                // Быстрый непрерывный шквал (~каждые 9–11 тиков -> ~5–6 лазеров в секунду!)
                int baseCd = Math.Max(6, (int)(10 * _orbs.AttackCadenceMult / _phase.SpeedMult));
                _laserCooldown = baseCd;
                _laserAngleIndex++;

                // Берём точку прямо на игроке (или с крошечным упреждением) и проводим луч через всю арену
                Vector2 lockPoint = target.Center + target.velocity * 2.5f;
                lockPoint.X = Math.Clamp(lockPoint.X, _arena.Left + 24f, _arena.Right - 24f);
                lockPoint.Y = Math.Clamp(lockPoint.Y, _arena.Top + 24f, _arena.Bottom - 24f);

                // Разные углы (вертикаль, горизонталь, диагонали) — не даёт просто ездить по одной линии!
                float baseAng = (_laserAngleIndex * 1.17f) + Main.rand.NextFloat(-0.22f, 0.22f);
                int teleTicks = Math.Max(16, (int)(22 / _phase.SpeedMult)); // ~0.35с на быстрый уход!
                SpawnLaserThroughPoint(lockPoint, baseAng, teleTicks, fireTicks: 10, halfWidth: 11.5f, isPunishCross: false);

                // На каждом 4-м залпе — парный пересекающийся луч для ещё большего драйва
                if (_laserAngleIndex % 4 == 0)
                    SpawnLaserThroughPoint(lockPoint, baseAng + MathHelper.PiOver2, teleTicks + 3, fireTicks: 10, halfWidth: 10.5f, isPunishCross: false);

                pulseBossCast(0.32f);
            }

            // Если игрок реально притормозил / встал -> мгновенный карающий X-крест прямо по нему!
            if (_slowMoveTicks >= 12 && _punishCooldown <= 0)
            {
                _slowMoveTicks = 0;
                _punishCooldown = 26;
                _edgeHeat = 0.85f;
                float crossAng = Main.rand.NextFloat(0f, MathHelper.PiOver2);
                SpawnLaserThroughPoint(target.Center, crossAng, telegraphTicks: 17, fireTicks: 11, halfWidth: 12.5f, isPunishCross: true);
                SpawnLaserThroughPoint(target.Center, crossAng + MathHelper.PiOver2, telegraphTicks: 17, fireTicks: 11, halfWidth: 12.5f, isPunishCross: true);
                pulseBossCast(0.75f);
            }
        }

        UpdateLasers();
        UpdateNeedles(bossCenter);
    }

    private void SpawnLaserThroughPoint(Vector2 lockPoint, float angleRad, int telegraphTicks, int fireTicks, float halfWidth, bool isPunishCross)
    {
        Vector2 dir = angleRad.ToRotationVector2();
        // Находим точки пересечения прямой с границами арены, чтобы излучатель стоял аккуратно на кромке!
        Vector2 start = IntersectRayWithArenaBorder(lockPoint, -dir);
        Vector2 end   = IntersectRayWithArenaBorder(lockPoint,  dir);

        for (int i = 0; i < MaxLasers; i++)
        {
            if (_lasers[i].Active)
                continue;

            _lasers[i] = new ChaseLaser
            {
                Active = true,
                StartWorld = start,
                EndWorld = end,
                LockPointWorld = lockPoint,
                Age = 0,
                TelegraphTicks = telegraphTicks,
                FireTicks = fireTicks,
                HalfWidthPx = halfWidth,
                IsPunishCross = isPunishCross,
                SoundPlayed = false
            };

            if (!Main.dedServ && !isPunishCross && _laserAngleIndex % 2 == 0)
                SoundEngine.PlaySound(SoundID.Item15 with { Pitch = 0.55f, Volume = 0.28f }, lockPoint);
            else if (!Main.dedServ && isPunishCross)
                SoundEngine.PlaySound(SoundID.Item15 with { Pitch = 0.80f, Volume = 0.45f }, lockPoint);
            return;
        }
    }

    private Vector2 IntersectRayWithArenaBorder(Vector2 origin, Vector2 dir)
    {
        float tMin = 2400f;
        if (dir.X > 0.0001f) tMin = Math.Min(tMin, (_arena.Right - origin.X) / dir.X);
        else if (dir.X < -0.0001f) tMin = Math.Min(tMin, (_arena.Left - origin.X) / dir.X);

        if (dir.Y > 0.0001f) tMin = Math.Min(tMin, (_arena.Bottom - origin.Y) / dir.Y);
        else if (dir.Y < -0.0001f) tMin = Math.Min(tMin, (_arena.Top - origin.Y) / dir.Y);

        return origin + dir * Math.Max(0f, tMin);
    }

    private void UpdateLasers()
    {
        for (int i = 0; i < MaxLasers; i++)
        {
            if (!_lasers[i].Active)
                continue;

            ref ChaseLaser l = ref _lasers[i];
            l.Age++;

            if (l.Age == l.TelegraphTicks && !l.SoundPlayed)
            {
                l.SoundPlayed = true;
                _edgeHeat = Math.Min(1f, _edgeHeat + 0.14f);
                if (!Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = l.IsPunishCross ? 0.52f : 0.32f, Volume = l.IsPunishCross ? 0.50f : 0.32f }, l.LockPointWorld);
            }

            if (l.Age >= l.TelegraphTicks + l.FireTicks)
                l.Active = false;
        }
    }

    private void UpdateNeedles(Vector2 bossCenter)
    {
        for (int i = 0; i < MaxNeedles; i++)
        {
            if (!_needles[i].Active)
                continue;

            ref DriftNeedle n = ref _needles[i];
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

            n.Position += n.Velocity;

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

            _needles[i] = new DriftNeedle
            {
                Active = true,
                Position = pos,
                Velocity = velocity,
                Rotation = velocity.ToRotation(),
                LengthPx = lengthPx,
                WidthPx = widthPx,
                ColorMode = colorMode,
                Parried = false,
                ParriedAge = 0,
                Seed01 = Main.rand.NextFloat()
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

        // 1. Быстрые прицельные лазеры
        for (int i = 0; i < MaxLasers; i++)
        {
            ChaseLaser l = _lasers[i];
            if (!l.IsDamaging)
                continue;

            if (StarVesselPlayer.SweptCircleIntersectsBeam(prevCenter, player.Center, greenHitboxRadius, l.StartWorld, l.EndWorld, l.HalfWidthPx * 0.85f))
            {
                HurtPlayer(player, (int)(_damage * 1.12f));
                return;
            }
        }

        // 2. Умеренные иглы
        for (int i = 0; i < MaxNeedles; i++)
        {
            if (!_needles[i].Active || _needles[i].Parried)
                continue;

            DriftNeedle n = _needles[i];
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

    private static bool SweptCircleHitsNeedle(Vector2 segA, Vector2 segB, float radius, in DriftNeedle n)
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
        EffectDrawing.DrawArenaEdgePulseGlow(sb, _arena, new Color(252, 34, 78), 0.24f + 0.56f * _edgeHeat);
    }

    public void DrawHazards(SpriteBatch sb)
    {
        // 1. Все быстрые охотящиеся лазеры (телеграфы + разряды)
        for (int i = 0; i < MaxLasers; i++)
        {
            ChaseLaser l = _lasers[i];
            if (!l.Active)
                continue;

            float tele01 = l.Age < l.TelegraphTicks
                ? Math.Clamp(l.Age / (float)Math.Max(1, l.TelegraphTicks), 0f, 1f)
                : 0f;
            float fire01 = l.Age >= l.TelegraphTicks
                ? Math.Clamp(1f - MathF.Pow((l.Age - l.TelegraphTicks) / (float)Math.Max(1, l.FireTicks), 1.8f), 0f, 1f)
                : 0f;

            EffectDrawing.DrawChaseStrikeLaser(sb, l.StartWorld, l.EndWorld, l.LockPointWorld, tele01, fire01, l.HalfWidthPx, l.IsPunishCross);
        }

        // 2. Умеренные иглы за 1 GPU-батч
        bool shaderBatch = EffectDrawing.BeginAxiomNeedleBatch(sb, localNeedleSort01: 0f);
        for (int i = 0; i < MaxNeedles; i++)
        {
            if (!_needles[i].Active)
                continue;

            DriftNeedle n = _needles[i];
            float alpha = n.Parried ? Math.Clamp(1f - n.ParriedAge / 28f, 0f, 1f) : 1f;
            EffectDrawing.DrawAxiomSculptedNeedle(
                sb,
                n.Position,
                n.Rotation,
                n.LengthPx,
                n.WidthPx,
                n.ColorMode,
                heat01: 0.38f,
                n.Seed01,
                alpha,
                shaderBatch
            );
        }
        EffectDrawing.EndAxiomNeedleBatch(sb, shaderBatch);

        for (int i = 0; i < MaxNeedles; i++)
        {
            if (!_needles[i].Active || !AxiomNeedleParryHelper.IsParryableMode(_needles[i].ColorMode) || _needles[i].Parried)
                continue;

            AxiomNeedleParryHelper.DrawParryMarker(sb, _needles[i].ColorMode, _needles[i].Position, 1f);
        }
    }
}
