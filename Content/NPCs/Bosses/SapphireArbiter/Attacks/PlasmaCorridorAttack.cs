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
/// АТАКА 2 — Склеенный плазменный коридор:
///  • Задняя (левая) стенка ВСЮ атаку утыкана алыми плазменными шипами.
///  • Бесшовная склейка: быстрый плавный S-коридор -> чистый ступенчатый коридор (БЕЗ вытянутых зубцов!).
///  • Каждый 6-й столб — сплошной золотой барьер для парирования.
/// </summary>
public sealed class PlasmaCorridorAttack : IAxiomAttack
{
    private const int SCorridorEndTick   = 255;
    private const int SpawnEndTick       = 540;
    private const int TotalDurationTicks = 620;

    private const float BackWallSpikeLengthPx = 50f;
    private const float UnifiedColumnSpacingPx = 86f;

    private struct CorridorColumn
    {
        public bool Active;
        public float WorldX;
        public float HalfWidthPx;
        public float TopWallEndY;
        public float BotWallStartY;
        public float Seed;
        public bool IsSteppedStyle;
        public bool IsParryBarrier;
        public bool WasParried;
        public int ParriedAge;
        public bool AlreadyHitPlayer;
    }

    private const int MaxColumns = 160;
    private readonly CorridorColumn[] _columns = new CorridorColumn[MaxColumns];

    private Rectangle _arena;
    private StarBossOrbProfile _orbs;
    private AxiomPhaseTuning _phase;
    private int _damage;
    private int _bossNpcIndex;

    private int _currentTick;
    private float _backWallReveal;
    private float _spawnAccumPx;
    private int _colIndex;
    private int _steppedWallCount;
    private float _stairCurrentY;
    private int _stairDir;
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

        _stairCurrentY = arena.Center.Y;
        _stairDir = -1;
        IsFinished = false;

        float baseGap = GetBaseSGapHalf();
        for (int k = 0; k < 2; k++)
        {
            float x = arena.Right - (1 - k) * UnifiedColumnSpacingPx;
            float funnel = (2 - k) * 40f;
            InsertColumn(new CorridorColumn
            {
                Active = true,
                WorldX = x,
                HalfWidthPx = 12f,
                TopWallEndY = arena.Center.Y - (baseGap + funnel),
                BotWallStartY = arena.Center.Y + (baseGap + funnel),
                Seed = k * 1.67f,
                IsSteppedStyle = false
            });
        }
    }

    public void Clear()
    {
        for (int i = 0; i < MaxColumns; i++)
            _columns[i].Active = false;
        _currentTick = 0;
        _backWallReveal = 0f;
        _spawnAccumPx = 0f;
        _colIndex = 0;
        _steppedWallCount = 0;
        _edgeDrivePulse = 0f;
        _castRingProgress = 1f;
        IsFinished = false;
    }

    private float GetScrollSpeed() =>
        24.05f * (1f + (_orbs.ProjectileSpeedMult - 1f) * 0.26f) * (1f + (_phase.SpeedMult - 1f) * 0.50f);

    private float GetBaseSGapHalf() =>
        Math.Clamp((112f - _orbs.OrbCount * 1.1f) * _phase.GapTightnessMult, 88f, 118f);

    private float GetBaseSteppedGapHalf() =>
        Math.Clamp((108f - _orbs.OrbCount * 1.0f) * _phase.GapTightnessMult, 88f, 114f);

    public Vector2 ResolveBossTargetPosition(int tick, Rectangle liveArena)
    {
        Vector2 c = liveArena.Center.ToVector2();
        if (tick < SCorridorEndTick)
            return new Vector2(liveArena.Right - 130f, c.Y + MathF.Sin(tick * 0.052f) * (liveArena.Height * 0.24f));
        return new Vector2(liveArena.Right - 130f, MathHelper.Lerp(c.Y, _stairCurrentY, 0.55f));
    }

    public void Update(int tick, Rectangle liveArena, Player target, Vector2 bossCenter, Action<float> pulseBossCast)
    {
        _arena = liveArena;
        _currentTick = tick;

        if (tick >= TotalDurationTicks)
        {
            Clear();
            IsFinished = true;
            return;
        }

        float targetReveal = tick < TotalDurationTicks - 24 ? 1f : 0f;
        _backWallReveal = MathHelper.Lerp(_backWallReveal, targetReveal, 0.16f);
        if (_castRingProgress < 1f)
            _castRingProgress = Math.Min(1f, _castRingProgress + 0.045f);
        if (_edgeDrivePulse > 0f)
            _edgeDrivePulse = Math.Max(0f, _edgeDrivePulse - 0.038f);

        if (tick == SCorridorEndTick)
        {
            _steppedWallCount = 0;
            _castRingProgress = 0f;
            _castRingOrigin = bossCenter;
            _edgeDrivePulse = 1.0f;
            pulseBossCast(1.0f);

            if (!Main.dedServ)
            {
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                    bossCenter, Main.rand.NextVector2Unit(), 7.0f, 16f, 10, 2200f, "ZeroAxiomCorridorShift"));
                ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(255, 56, 98), 0.14f, 2, 14, bossCenter);
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.36f, Volume = 0.65f }, bossCenter);
            }
        }

        float scrollSpeed = GetScrollSpeed();

        for (int i = 0; i < MaxColumns; i++)
        {
            if (!_columns[i].Active)
                continue;

            _columns[i].WorldX -= scrollSpeed;

            if (_columns[i].WasParried)
            {
                _columns[i].ParriedAge++;
                if (_columns[i].ParriedAge >= 15)
                {
                    _columns[i].Active = false;
                    continue;
                }
            }

            if (_columns[i].WorldX < _arena.Left - 50f)
                _columns[i].Active = false;
        }

        if (tick <= SpawnEndTick)
        {
            _spawnAccumPx += scrollSpeed;
            while (_spawnAccumPx >= UnifiedColumnSpacingPx)
            {
                _spawnAccumPx -= UnifiedColumnSpacingPx;
                _colIndex++;

                float exactSpawnX = _arena.Right - _spawnAccumPx;
                bool isStepped = tick >= SCorridorEndTick;

                // Каждый 6-й столб — сплошной золотой барьер для парирования
                if (_colIndex % 6 == 0)
                {
                    InsertColumn(new CorridorColumn
                    {
                        Active = true,
                        WorldX = exactSpawnX,
                        HalfWidthPx = 12f,
                        TopWallEndY = _stairCurrentY,
                        BotWallStartY = _stairCurrentY,
                        Seed = _colIndex * 1.43f,
                        IsSteppedStyle = isStepped,
                        IsParryBarrier = true
                    });
                    pulseBossCast(0.60f);
                    continue;
                }

                if (!isStepped)
                {
                    float tNorm = tick / (float)SCorridorEndTick;
                    float sCurve = MathF.Sin(tNorm * MathHelper.TwoPi * 2.15f);
                    float gapHalf = GetBaseSGapHalf();
                    float ampY = (_arena.Height * 0.5f) - gapHalf - 46f;
                    float gapY = _arena.Center.Y + sCurve * Math.Max(40f, ampY);
                    _stairCurrentY = gapY;

                    InsertColumn(new CorridorColumn
                    {
                        Active = true,
                        WorldX = exactSpawnX,
                        HalfWidthPx = 12f,
                        TopWallEndY = gapY - gapHalf,
                        BotWallStartY = gapY + gapHalf,
                        Seed = _colIndex * 1.71f,
                        IsSteppedStyle = false
                    });
                }
                else
                {
                    // Чистый симметричный ступенчатый коридор (БЕЗ продлений/зубцов!)
                    _steppedWallCount++;
                    float gapHalf = GetBaseSteppedGapHalf();
                    float topLim = _arena.Top + gapHalf + 52f;
                    float botLim = _arena.Bottom - gapHalf - 52f;

                    if (_steppedWallCount > 1 && ((_steppedWallCount - 1) % 3 == 0))
                    {
                        float stepPx = 126f;
                        if (_stairCurrentY + _stairDir * stepPx < topLim)
                            _stairDir = +1;
                        else if (_stairCurrentY + _stairDir * stepPx > botLim)
                            _stairDir = -1;

                        _stairCurrentY = Math.Clamp(_stairCurrentY + _stairDir * stepPx, topLim, botLim);
                    }

                    InsertColumn(new CorridorColumn
                    {
                        Active = true,
                        WorldX = exactSpawnX,
                        HalfWidthPx = 11f,
                        TopWallEndY = _stairCurrentY - gapHalf,
                        BotWallStartY = _stairCurrentY + gapHalf,
                        Seed = _colIndex * 1.87f,
                        IsSteppedStyle = true
                    });
                }
            }
        }
    }

    private void InsertColumn(CorridorColumn col)
    {
        for (int i = 0; i < MaxColumns; i++)
        {
            if (_columns[i].Active)
                continue;

            _columns[i] = col;
            return;
        }
    }

    public bool TryParry(Player player, Vector2 prevCenter, Vector2 curCenter, float parryRadius, out StarParryResult result)
    {
        int bestIdx = -1;
        float bestDx = float.MaxValue;

        for (int i = 0; i < MaxColumns; i++)
        {
            if (!_columns[i].Active || !_columns[i].IsParryBarrier || _columns[i].WasParried)
                continue;

            Rectangle barrierRect = new(
                (int)(_columns[i].WorldX - _columns[i].HalfWidthPx - 38f),
                _arena.Top,
                (int)((_columns[i].HalfWidthPx + 38f) * 2f),
                _arena.Height
            );

            if (StarVesselPlayer.SweptCircleIntersectsRect(prevCenter, curCenter, parryRadius, barrierRect))
            {
                float dx = MathF.Abs(_columns[i].WorldX - curCenter.X);
                if (dx < bestDx)
                {
                    bestDx = dx;
                    bestIdx = i;
                }
            }
        }

        if (bestIdx >= 0)
        {
            _columns[bestIdx].WasParried = true;
            _columns[bestIdx].ParriedAge = 0;
            _edgeDrivePulse = Math.Max(_edgeDrivePulse, 0.55f);
            result = new StarParryResult(true, new Vector2(_columns[bestIdx].WorldX, curCenter.Y), GaugeGain: 1, DamageScale: 1.15f);
            return true;
        }

        result = default;
        return false;
    }

    public void CheckCollisions(Player player, Vector2 prevCenter, float greenHitboxRadius)
    {
        if (player.immune || player.creativeGodMode || player.dead)
            return;

        if (_backWallReveal > 0.35f)
        {
            float liveLen = BackWallSpikeLengthPx * _backWallReveal * 0.78f;
            Rectangle backSpikeRect = new(_arena.Left, _arena.Top, (int)liveLen, _arena.Height);
            if (StarVesselPlayer.SweptCircleIntersectsRect(prevCenter, player.Center, greenHitboxRadius, backSpikeRect))
            {
                HurtPlayer(player, _damage);
                return;
            }
        }

        for (int i = 0; i < MaxColumns; i++)
        {
            ref CorridorColumn c = ref _columns[i];
            if (!c.Active || c.WasParried)
                continue;

            if (c.IsParryBarrier)
            {
                if (c.AlreadyHitPlayer)
                    continue;

                Rectangle fullWall = new((int)(c.WorldX - c.HalfWidthPx), _arena.Top, (int)(c.HalfWidthPx * 2f), _arena.Height);
                if (StarVesselPlayer.SweptCircleIntersectsRect(prevCenter, player.Center, greenHitboxRadius, fullWall))
                {
                    c.AlreadyHitPlayer = true;
                    HurtPlayer(player, (int)(_damage * 1.15f));
                    return;
                }
                continue;
            }

            if (c.TopWallEndY > _arena.Top + 2f)
            {
                Rectangle topRect = new((int)(c.WorldX - c.HalfWidthPx), _arena.Top, (int)(c.HalfWidthPx * 2f), (int)(c.TopWallEndY - _arena.Top));
                if (StarVesselPlayer.SweptCircleIntersectsRect(prevCenter, player.Center, greenHitboxRadius, topRect))
                {
                    HurtPlayer(player, _damage);
                    return;
                }
            }

            if (_arena.Bottom - c.BotWallStartY > 2f)
            {
                Rectangle botRect = new((int)(c.WorldX - c.HalfWidthPx), (int)c.BotWallStartY, (int)(c.HalfWidthPx * 2f), (int)(_arena.Bottom - c.BotWallStartY));
                if (StarVesselPlayer.SweptCircleIntersectsRect(prevCenter, player.Center, greenHitboxRadius, botRect))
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
        bool inStepped = _currentTick >= SCorridorEndTick;
        EffectDrawing.DrawArenaDirectionalSpeedlines(
            sb,
            _arena,
            directionRad: MathHelper.Pi,
            intensity01: inStepped ? 0.92f : 0.75f,
            primaryTint: new Color(242, 32, 74),
            accentTint: inStepped ? new Color(255, 224, 132) : new Color(255, 198, 214),
            speedScale: inStepped ? 2.45f : 2.05f,
            edgeBiased: false
        );

        float pulse = Math.Max(0.26f + 0.12f * MathF.Sin(Main.GlobalTimeWrappedHourly * 8f), _edgeDrivePulse);
        EffectDrawing.DrawArenaEdgePulseGlow(sb, _arena, inStepped ? new Color(255, 58, 96) : new Color(228, 24, 64), pulse);

        if (_castRingProgress < 1f)
            EffectDrawing.DrawBossCastShockRing(sb, _castRingOrigin, _castRingProgress, new Color(255, 198, 92), 260f);
    }

    public void DrawHazards(SpriteBatch sb)
    {
        if (_backWallReveal > 0.01f)
            EffectDrawing.DrawBackWallPlasmaSpikes(sb, _arena, BackWallSpikeLengthPx, _backWallReveal);

        for (int i = 0; i < MaxColumns; i++)
        {
            CorridorColumn c = _columns[i];
            if (!c.Active)
                continue;

            float edgeIn = Math.Clamp((_arena.Right - c.WorldX) / 36f, 0f, 1f);
            float edgeOut = Math.Clamp((c.WorldX - _arena.Left) / 36f, 0f, 1f);
            float alpha = Math.Min(edgeIn, edgeOut);
            if (alpha <= 0.01f)
                continue;

            if (c.IsParryBarrier)
            {
                float split01 = c.WasParried ? Math.Clamp(c.ParriedAge / 15f, 0f, 1f) : 0f;
                EffectDrawing.DrawLabyrinthParryBarrier(sb, c.WorldX, _arena.Top, _arena.Bottom, c.HalfWidthPx, split01, c.Seed, alpha);
                continue;
            }

            EffectDrawing.DrawLabyrinthWallSegment(sb, c.WorldX, _arena.Top, c.TopWallEndY, c.HalfWidthPx, c.IsSteppedStyle, c.Seed, alpha);
            EffectDrawing.DrawLabyrinthWallSegment(sb, c.WorldX, c.BotWallStartY, _arena.Bottom, c.HalfWidthPx, c.IsSteppedStyle, c.Seed + 3.1f, alpha);

            float sx = c.WorldX - Main.screenPosition.X;
            float lipW = c.HalfWidthPx + 4f;
            Color lipCol = c.IsSteppedStyle ? new Color(255, 212, 224) : new Color(255, 148, 174);

            EffectDrawing.DrawCrispLine(sb, new Vector2(sx - lipW, c.TopWallEndY - Main.screenPosition.Y), new Vector2(sx + lipW, c.TopWallEndY - Main.screenPosition.Y), 2.6f, EffectDrawing.Emission(lipCol, 0.96f * alpha));
            EffectDrawing.DrawCrispLine(sb, new Vector2(sx - lipW, c.BotWallStartY - Main.screenPosition.Y), new Vector2(sx + lipW, c.BotWallStartY - Main.screenPosition.Y), 2.6f, EffectDrawing.Emission(lipCol, 0.96f * alpha));
        }
    }
}
