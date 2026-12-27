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
/// АТАКА 5 — Fast Falling Horizontal Plasma Walls (1, 2 и 3 проёма + частые небольшие золотые стенки для парирования в проёмах!):
///  • Поддерживает стены с 1, 2 и 3 проёмами (как на скриншоте 1).
///  • На стенах с 2 и 3 проёмами часто ставится НЕБОЛЬШАЯ золотая стенка для парирования прямо внутри одного из проёмов:
///    можно пробить её Пробелом за +1 к шкале или объехать через соседний открытый проём!
/// </summary>
public sealed class FallingWallsAttack : IAxiomAttack
{
    private const int SpawnEndTick       = 680;
    private const int TotalDurationTicks = 780;
    private const float MaxGapShiftNorm  = 0.30f;

    private struct FallingWall
    {
        public bool Active;
        public float WorldY;
        public float HalfThicknessPx;
        public float Seed;
        public bool IsAccentStyle;

        // До 3-х проёмов в одной стене (GapCount = 1..3)
        public int GapCount;
        public float Gap0X;
        public float Gap0HalfW;
        public float Gap1X;
        public float Gap1HalfW;
        public float Gap2X;
        public float Gap2HalfW;

        public float SlideAmpX;
        public float SlideFreq;
        public float SlidePhase;

        // Полная сплошная золотая стена (редко)
        public bool IsFullParryBarrier;
        public bool FullWasParried;
        public int FullParriedAge;
        public bool FullAlreadyHit;

        // НЕБОЛЬШАЯ золотая стенка для парирования внутри одного из проёмов (часто на 2- и 3-проёмных стенах!)
        public int ParryGapIndex; // -1 = нет, 0/1/2 = индекс проёма, закрытого малой золотой стенкой
        public bool SmallGateParried;
        public int SmallGateParriedAge;
        public bool SmallGateAlreadyHit;
    }

    private const int MaxWalls = 48;
    private readonly FallingWall[] _walls = new FallingWall[MaxWalls];

    private Rectangle _arena;
    private StarBossOrbProfile _orbs;
    private AxiomPhaseTuning _phase;
    private int _damage;
    private int _bossNpcIndex;

    private float _spawnAccumPx;
    private float _nextRowSpacingPx;
    private int _wallIndex;
    private float _lastGapCenterNorm;
    private float _edgeDrivePulse;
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
        _nextRowSpacingPx = 110f;
        _lastGapCenterNorm = 0.56f;
        IsFinished = false;
    }

    public void Clear()
    {
        for (int i = 0; i < MaxWalls; i++)
            _walls[i].Active = false;
        _spawnAccumPx = 0f;
        _wallIndex = 0;
        _edgeDrivePulse = 0f;
        _castRingProgress = 1f;
        IsFinished = false;
    }

    private float GetFallSpeed() =>
        13.8f * (1f + (_orbs.ProjectileSpeedMult - 1f) * 0.28f) * _phase.SpeedMult;

    public Vector2 ResolveBossTargetPosition(int tick, Rectangle liveArena) =>
        new(liveArena.Center.X + MathF.Sin(tick * 0.036f) * (liveArena.Width * 0.22f), liveArena.Top + 105f);

    public void Update(int tick, Rectangle liveArena, Player target, Vector2 bossCenter, Action<float> pulseBossCast)
    {
        _arena = liveArena;

        if (tick >= TotalDurationTicks)
        {
            Clear();
            IsFinished = true;
            return;
        }

        if (_castRingProgress < 1f)
            _castRingProgress = Math.Min(1f, _castRingProgress + 0.045f);
        if (_edgeDrivePulse > 0f)
            _edgeDrivePulse = Math.Max(0f, _edgeDrivePulse - 0.04f);

        float fallSpeed = GetFallSpeed();
        float progress = Math.Clamp(tick / (float)SpawnEndTick, 0f, 1f);
        if (progress > 0.78f)
            fallSpeed *= MathHelper.Lerp(1f, 1.16f, (progress - 0.78f) / 0.22f);

        for (int i = 0; i < MaxWalls; i++)
        {
            if (!_walls[i].Active)
                continue;

            _walls[i].WorldY += fallSpeed;

            if (_walls[i].FullWasParried)
            {
                _walls[i].FullParriedAge++;
                if (_walls[i].FullParriedAge >= 15)
                {
                    _walls[i].Active = false;
                    continue;
                }
            }

            if (_walls[i].SmallGateParried && _walls[i].SmallGateParriedAge < 16)
                _walls[i].SmallGateParriedAge++;

            if (_walls[i].WorldY > _arena.Bottom + 50f)
                _walls[i].Active = false;
        }

        if (tick <= SpawnEndTick)
        {
            _spawnAccumPx += fallSpeed;
            while (_spawnAccumPx >= _nextRowSpacingPx)
            {
                _spawnAccumPx -= _nextRowSpacingPx;
                float exactY = _arena.Top + _spawnAccumPx;
                SpawnNextWall(exactY, bossCenter, pulseBossCast);
            }
        }
    }

    private float StepGapNorm(float desiredNorm)
    {
        float clamped = Math.Clamp(desiredNorm, _lastGapCenterNorm - MaxGapShiftNorm, _lastGapCenterNorm + MaxGapShiftNorm);
        clamped = Math.Clamp(clamped, 0.12f, 0.88f);
        _lastGapCenterNorm = clamped;
        return clamped;
    }

    private void SpawnNextWall(float exactSpawnY, Vector2 bossCenter, Action<float> pulseBossCast)
    {
        _wallIndex++;

        float w = _arena.Width;
        float baseGapHalf = Math.Clamp((118f - _orbs.OrbCount * 1.4f) * _phase.GapTightnessMult, 88f, 124f);

        // Полная сплошная золотая стена раз в 9 стен
        if (_wallIndex % 9 == 0)
        {
            InsertWall(new FallingWall
            {
                Active = true,
                WorldY = exactSpawnY,
                HalfThicknessPx = 12f,
                Seed = _wallIndex * 1.93f,
                IsFullParryBarrier = true,
                ParryGapIndex = -1
            });
            _nextRowSpacingPx = 250f;
            _castRingProgress = 0f;
            _castRingOrigin = bossCenter;
            pulseBossCast(0.90f);

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item15 with { Pitch = 0.52f, Volume = 0.45f }, bossCenter);
            return;
        }

        // 1. Скоростной зигзаг-свип + парный проём с малой золотой стенкой на каждой 2-й стене (Стены 1..5)
        if (_wallIndex <= 5)
        {
            float desired = _wallIndex switch
            {
                1 => 0.64f,
                2 => 0.82f,
                3 => 0.54f,
                4 => 0.26f,
                _ => 0.48f
            };
            float gapNorm = StepGapNorm(desired);

            // На чётных стенах добавляем второй проём и закрываем один из них НЕБОЛЬШОЙ золотой стенкой для парирования!
            bool addSecondWithGate = (_wallIndex % 2 == 0);
            float secondNorm = gapNorm < 0.5f ? Math.Min(0.84f, gapNorm + 0.34f) : Math.Max(0.16f, gapNorm - 0.34f);

            InsertWall(new FallingWall
            {
                Active = true,
                WorldY = exactSpawnY,
                HalfThicknessPx = 11f,
                Seed = _wallIndex * 1.71f,
                IsAccentStyle = addSecondWithGate,
                GapCount = addSecondWithGate ? 2 : 1,
                Gap0X = _arena.Left + gapNorm * w,
                Gap0HalfW = baseGapHalf * 1.04f,
                Gap1X = _arena.Left + secondNorm * w,
                Gap1HalfW = baseGapHalf * 0.96f,
                ParryGapIndex = addSecondWithGate ? 0 : -1 // Малая золотая стенка прямо на пути — бей Пробелом или обходи!
            });

            _nextRowSpacingPx = 250f;
            return;
        }

        // 2. Развилки с 2 и 3 проёмами (как на скриншоте 1) — ПОЧТИ НА КАЖДОЙ стоит небольшая золотая стенка в одном из проёмов!
        if (_wallIndex <= 14)
        {
            bool threeGaps = (_wallIndex % 2 == 0);
            if (threeGaps)
            {
                // 3 равномерных проёма по ширине арены; один из них (чаще всего ближний к игроку) закрыт малой золотой стенкой!
                float shift = ((_wallIndex / 2) % 2 == 0) ? -0.04f : +0.04f;
                float g0 = 0.17f + shift;
                float g1 = 0.50f + shift;
                float g2 = 0.83f + shift;
                int gateSlot = (_wallIndex / 2) % 3; // Чередуем: левый, центральный, правый проём
                _lastGapCenterNorm = gateSlot == 0 ? g0 : (gateSlot == 1 ? g1 : g2);

                InsertWall(new FallingWall
                {
                    Active = true,
                    WorldY = exactSpawnY,
                    HalfThicknessPx = 11f,
                    Seed = _wallIndex * 2.13f,
                    IsAccentStyle = true,
                    GapCount = 3,
                    Gap0X = _arena.Left + g0 * w,
                    Gap0HalfW = baseGapHalf * 0.84f,
                    Gap1X = _arena.Left + g1 * w,
                    Gap1HalfW = baseGapHalf * 0.86f,
                    Gap2X = _arena.Left + g2 * w,
                    Gap2HalfW = baseGapHalf * 0.84f,
                    ParryGapIndex = gateSlot
                });
            }
            else
            {
                // 2 проёма; на 2 из 3 двухпроёмных стен — малая золотая стенка в одном из проёмов!
                float nearNorm = StepGapNorm(_lastGapCenterNorm + ((_wallIndex % 4 == 1) ? 0.18f : -0.18f));
                float farNorm = nearNorm < 0.5f ? Math.Min(0.84f, nearNorm + 0.36f) : Math.Max(0.16f, nearNorm - 0.36f);
                bool hasSmallGate = (_wallIndex % 3 != 0);

                InsertWall(new FallingWall
                {
                    Active = true,
                    WorldY = exactSpawnY,
                    HalfThicknessPx = 11f,
                    Seed = _wallIndex * 2.13f,
                    IsAccentStyle = false,
                    GapCount = 2,
                    Gap0X = _arena.Left + nearNorm * w,
                    Gap0HalfW = baseGapHalf * 0.96f,
                    Gap1X = _arena.Left + farNorm * w,
                    Gap1HalfW = baseGapHalf * 0.96f,
                    ParryGapIndex = hasSmallGate ? (_wallIndex % 2) : -1
                });
            }

            _nextRowSpacingPx = 240f;
            return;
        }

        // 3. Скользящие окна (Стены 15..20)
        if (_wallIndex <= 20)
        {
            float baseNorm = StepGapNorm(0.50f + ((_wallIndex % 2 == 0) ? 0.12f : -0.12f));
            InsertWall(new FallingWall
            {
                Active = true,
                WorldY = exactSpawnY,
                HalfThicknessPx = 11f,
                Seed = _wallIndex * 1.49f,
                IsAccentStyle = true,
                GapCount = 1,
                Gap0X = _arena.Left + baseNorm * w,
                Gap0HalfW = baseGapHalf * 1.06f,
                SlideAmpX = w * 0.14f,
                SlideFreq = 2.25f,
                SlidePhase = _wallIndex * 1.45f,
                ParryGapIndex = -1
            });

            _nextRowSpacingPx = 260f;
            return;
        }

        // 4. Финальный скоростной микс (2- и 3-проёмные стены с частыми малыми золотыми стенками!)
        int cycle = (_wallIndex - 21) % 4;
        if (cycle is 0 or 2)
        {
            float g0 = 0.20f + (cycle == 2 ? 0.05f : -0.03f);
            float g1 = 0.50f + (cycle == 2 ? 0.04f : -0.04f);
            float g2 = 0.80f + (cycle == 2 ? 0.03f : -0.05f);
            int gateSlot = (_wallIndex % 3);
            _lastGapCenterNorm = g1;

            InsertWall(new FallingWall
            {
                Active = true,
                WorldY = exactSpawnY,
                HalfThicknessPx = 10.5f,
                Seed = _wallIndex * 1.83f,
                IsAccentStyle = true,
                GapCount = 3,
                Gap0X = _arena.Left + g0 * w,
                Gap0HalfW = baseGapHalf * 0.82f,
                Gap1X = _arena.Left + g1 * w,
                Gap1HalfW = baseGapHalf * 0.84f,
                Gap2X = _arena.Left + g2 * w,
                Gap2HalfW = baseGapHalf * 0.82f,
                ParryGapIndex = gateSlot
            });
            _nextRowSpacingPx = 235f;
        }
        else
        {
            float nextNorm = StepGapNorm(_lastGapCenterNorm + (cycle == 1 ? +0.22f : -0.22f));
            float otherNorm = nextNorm < 0.5f ? Math.Min(0.84f, nextNorm + 0.34f) : Math.Max(0.16f, nextNorm - 0.34f);

            InsertWall(new FallingWall
            {
                Active = true,
                WorldY = exactSpawnY,
                HalfThicknessPx = 11f,
                Seed = _wallIndex * 2.07f,
                IsAccentStyle = false,
                GapCount = 2,
                Gap0X = _arena.Left + nextNorm * w,
                Gap0HalfW = baseGapHalf * 0.96f,
                Gap1X = _arena.Left + otherNorm * w,
                Gap1HalfW = baseGapHalf * 0.96f,
                ParryGapIndex = (cycle == 1) ? 0 : -1
            });
            _nextRowSpacingPx = 245f;
        }
    }

    private float GetLiveGap0X(in FallingWall w)
    {
        if (w.SlideAmpX <= 0.1f)
            return w.Gap0X;

        float x = w.Gap0X + MathF.Sin(Main.GlobalTimeWrappedHourly * w.SlideFreq + w.SlidePhase) * w.SlideAmpX;
        return Math.Clamp(x, _arena.Left + w.Gap0HalfW + 24f, _arena.Right - w.Gap0HalfW - 24f);
    }

    private bool TryGetSmallParryGateInterval(in FallingWall w, out float leftX, out float rightX)
    {
        leftX = rightX = 0f;
        if (w.IsFullParryBarrier || w.ParryGapIndex < 0 || w.ParryGapIndex >= w.GapCount)
            return false;

        float cx, hw;
        if (w.ParryGapIndex == 0) { cx = GetLiveGap0X(in w); hw = w.Gap0HalfW; }
        else if (w.ParryGapIndex == 1) { cx = w.Gap1X; hw = w.Gap1HalfW; }
        else { cx = w.Gap2X; hw = w.Gap2HalfW; }

        leftX = Math.Clamp(cx - hw, _arena.Left, _arena.Right);
        rightX = Math.Clamp(cx + hw, _arena.Left, _arena.Right);
        return rightX - leftX > 8f;
    }

    private int BuildWallSolidSegments(in FallingWall w, Span<Vector2> outSegments)
    {
        Span<Vector2> gaps = stackalloc Vector2[3];
        int gCount = Math.Clamp(w.GapCount, 1, 3);

        float g0x = GetLiveGap0X(in w);
        gaps[0] = new Vector2(Math.Clamp(g0x - w.Gap0HalfW, _arena.Left, _arena.Right), Math.Clamp(g0x + w.Gap0HalfW, _arena.Left, _arena.Right));
        if (gCount >= 2)
            gaps[1] = new Vector2(Math.Clamp(w.Gap1X - w.Gap1HalfW, _arena.Left, _arena.Right), Math.Clamp(w.Gap1X + w.Gap1HalfW, _arena.Left, _arena.Right));
        if (gCount >= 3)
            gaps[2] = new Vector2(Math.Clamp(w.Gap2X - w.Gap2HalfW, _arena.Left, _arena.Right), Math.Clamp(w.Gap2X + w.Gap2HalfW, _arena.Left, _arena.Right));

        // Сортируем проёмы по X слева направо (макс 3 элемента)
        for (int i = 1; i < gCount; i++)
        {
            Vector2 key = gaps[i];
            int j = i - 1;
            while (j >= 0 && gaps[j].X > key.X)
            {
                gaps[j + 1] = gaps[j];
                j--;
            }
            gaps[j + 1] = key;
        }

        int count = 0;
        float cursor = _arena.Left;
        for (int g = 0; g < gCount; g++)
        {
            if (gaps[g].X - cursor > 4f)
                outSegments[count++] = new Vector2(cursor, gaps[g].X);
            cursor = Math.Max(cursor, gaps[g].Y);
        }
        if (_arena.Right - cursor > 4f)
            outSegments[count++] = new Vector2(cursor, _arena.Right);

        return count;
    }

    private void InsertWall(FallingWall wall)
    {
        for (int i = 0; i < MaxWalls; i++)
        {
            if (_walls[i].Active)
                continue;

            _walls[i] = wall;
            return;
        }
    }

    public bool TryParry(Player player, Vector2 prevCenter, Vector2 curCenter, float parryRadius, out StarParryResult result)
    {
        for (int i = 0; i < MaxWalls; i++)
        {
            if (!_walls[i].Active)
                continue;

            // 1. Полная сплошная золотая стена
            if (_walls[i].IsFullParryBarrier && !_walls[i].FullWasParried)
            {
                Rectangle barrierRect = new(
                    _arena.Left,
                    (int)(_walls[i].WorldY - _walls[i].HalfThicknessPx - 28f),
                    _arena.Width,
                    (int)((_walls[i].HalfThicknessPx + 28f) * 2f)
                );

                if (StarVesselPlayer.SweptCircleIntersectsRect(prevCenter, curCenter, parryRadius, barrierRect))
                {
                    _walls[i].FullWasParried = true;
                    _walls[i].FullParriedAge = 0;
                    _edgeDrivePulse = 0.65f;
                    result = new StarParryResult(true, new Vector2(curCenter.X, _walls[i].WorldY), GaugeGain: 1, DamageScale: 1.25f);
                    return true;
                }
                continue;
            }

            // 2. НЕБОЛЬШАЯ золотая стенка внутри проёма
            if (!_walls[i].SmallGateParried && TryGetSmallParryGateInterval(in _walls[i], out float gL, out float gR))
            {
                Rectangle smallGateRect = new(
                    (int)(gL - 10f),
                    (int)(_walls[i].WorldY - _walls[i].HalfThicknessPx - 28f),
                    (int)((gR - gL) + 20f),
                    (int)((_walls[i].HalfThicknessPx + 28f) * 2f)
                );

                if (StarVesselPlayer.SweptCircleIntersectsRect(prevCenter, curCenter, parryRadius, smallGateRect))
                {
                    _walls[i].SmallGateParried = true;
                    _walls[i].SmallGateParriedAge = 0;
                    _edgeDrivePulse = 0.55f;
                    result = new StarParryResult(true, new Vector2(Math.Clamp(curCenter.X, gL, gR), _walls[i].WorldY), GaugeGain: 1, DamageScale: 1.15f);
                    return true;
                }
            }
        }

        result = default;
        return false;
    }

    public void CheckCollisions(Player player, Vector2 prevCenter, float greenHitboxRadius)
    {
        if (player.immune || player.creativeGodMode || player.dead)
            return;

        Span<Vector2> segments = stackalloc Vector2[4];

        for (int i = 0; i < MaxWalls; i++)
        {
            ref FallingWall w = ref _walls[i];
            if (!w.Active)
                continue;

            if (w.IsFullParryBarrier)
            {
                if (w.FullWasParried || w.FullAlreadyHit)
                    continue;

                Rectangle fullWall = new(_arena.Left, (int)(w.WorldY - w.HalfThicknessPx), _arena.Width, (int)(w.HalfThicknessPx * 2f));
                if (StarVesselPlayer.SweptCircleIntersectsRect(prevCenter, player.Center, greenHitboxRadius, fullWall))
                {
                    w.FullAlreadyHit = true;
                    HurtPlayer(player, (int)(_damage * 1.15f));
                    return;
                }
                continue;
            }

            // Небольшая золотая стенка внутри проёма (если игрок не спарировал её Пробелом)
            if (!w.SmallGateParried && !w.SmallGateAlreadyHit && TryGetSmallParryGateInterval(in w, out float gL, out float gR))
            {
                Rectangle smallRect = new((int)gL, (int)(w.WorldY - w.HalfThicknessPx), (int)(gR - gL), (int)(w.HalfThicknessPx * 2f));
                if (StarVesselPlayer.SweptCircleIntersectsRect(prevCenter, player.Center, greenHitboxRadius, smallRect))
                {
                    w.SmallGateAlreadyHit = true;
                    HurtPlayer(player, _damage);
                    return;
                }
            }

            int segCount = BuildWallSolidSegments(in w, segments);
            for (int s = 0; s < segCount; s++)
            {
                float x0 = segments[s].X;
                float x1 = segments[s].Y;
                if (x1 - x0 <= 3f)
                    continue;

                Rectangle segRect = new((int)x0, (int)(w.WorldY - w.HalfThicknessPx), (int)(x1 - x0), (int)(w.HalfThicknessPx * 2f));
                if (StarVesselPlayer.SweptCircleIntersectsRect(prevCenter, player.Center, greenHitboxRadius, segRect))
                {
                    HurtPlayer(player, _damage);
                    return;
                }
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
        EffectDrawing.DrawArenaDirectionalSpeedlines(
            sb,
            _arena,
            directionRad: MathHelper.PiOver2,
            intensity01: 0.80f,
            primaryTint: new Color(242, 34, 76),
            accentTint: new Color(255, 210, 224),
            speedScale: 1.75f,
            edgeBiased: true
        );

        float pulse = Math.Max(0.24f + 0.12f * MathF.Sin(Main.GlobalTimeWrappedHourly * 7.5f), _edgeDrivePulse);
        EffectDrawing.DrawArenaEdgePulseGlow(sb, _arena, new Color(242, 32, 74), pulse);

        if (_castRingProgress < 1f)
            EffectDrawing.DrawBossCastShockRing(sb, _castRingOrigin, _castRingProgress, new Color(255, 214, 92), 250f);
    }

    public void DrawHazards(SpriteBatch sb)
    {
        Span<Vector2> segments = stackalloc Vector2[4];

        for (int i = 0; i < MaxWalls; i++)
        {
            FallingWall w = _walls[i];
            if (!w.Active)
                continue;

            float edgeIn = Math.Clamp((w.WorldY - _arena.Top) / 36f, 0f, 1f);
            float edgeOut = Math.Clamp((_arena.Bottom - w.WorldY) / 36f, 0f, 1f);
            float alpha = Math.Min(edgeIn, edgeOut);
            if (alpha <= 0.01f)
                continue;

            if (w.IsFullParryBarrier)
            {
                float split01 = w.FullWasParried ? Math.Clamp(w.FullParriedAge / 15f, 0f, 1f) : 0f;
                EffectDrawing.DrawFallingHorizontalParryBarrier(sb, _arena.Left, _arena.Right, w.WorldY, w.HalfThicknessPx, split01, w.Seed, alpha);
                continue;
            }

            // 1. Основные алые плазменные сегменты стены
            int segCount = BuildWallSolidSegments(in w, segments);
            float sy = w.WorldY - Main.screenPosition.Y;
            float lipH = w.HalfThicknessPx + 4.5f;
            Color lipCol = w.SlideAmpX > 0.1f
                ? new Color(255, 224, 236)
                : (w.IsAccentStyle ? new Color(255, 192, 212) : new Color(255, 148, 174));

            for (int s = 0; s < segCount; s++)
            {
                float x0 = segments[s].X;
                float x1 = segments[s].Y;
                EffectDrawing.DrawFallingHorizontalWallSegment(sb, x0, x1, w.WorldY, w.HalfThicknessPx, w.IsAccentStyle, w.Seed + s * 2.7f, alpha);

                if (x0 > _arena.Left + 6f)
                {
                    float sx = x0 - Main.screenPosition.X;
                    EffectDrawing.DrawCrispLine(sb, new Vector2(sx, sy - lipH), new Vector2(sx, sy + lipH), 2.8f, EffectDrawing.Emission(lipCol, 0.96f * alpha));
                }
                if (x1 < _arena.Right - 6f)
                {
                    float sx = x1 - Main.screenPosition.X;
                    EffectDrawing.DrawCrispLine(sb, new Vector2(sx, sy - lipH), new Vector2(sx, sy + lipH), 2.8f, EffectDrawing.Emission(lipCol, 0.96f * alpha));
                }
            }

            // 2. Небольшая золотая стенка для парирования внутри одного из проёмов!
            if (TryGetSmallParryGateInterval(in w, out float gL, out float gR) && (!w.SmallGateParried || w.SmallGateParriedAge < 15))
            {
                float smallSplit = w.SmallGateParried ? Math.Clamp(w.SmallGateParriedAge / 15f, 0f, 1f) : 0f;
                EffectDrawing.DrawFallingHorizontalParryBarrier(sb, gL + 2f, gR - 2f, w.WorldY, w.HalfThicknessPx * 0.92f, smallSplit, w.Seed + 9.3f, alpha);
            }
        }
    }
}
