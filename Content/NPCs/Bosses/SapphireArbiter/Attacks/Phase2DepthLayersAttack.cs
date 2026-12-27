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
/// ФАЗА 2 — АТАКА 2 — Fullscreen Layered Abyss Silhouettes (+50% игл, декоративные боковые Z-иглы, быстрое движение в глубине!):
///  • Слой силуэтов появляется НА ВЕСЬ ЭКРАН (мягкая позиционная Z-перспектива + полный масштаб размера 1/Z ->
///    иглы никогда не сжимаются в центр, а сразу заполняют все 100% экрана!).
///  • Количество боевых игл увеличено ровно на +50% (14×9 = 126 игл в слое вместо 84!).
///  • Пока иглы летят на глубине (Z > 1.0), они движутся БЫСТРО (~4.2x быстрее), а при приближении к слою игрока (Z = 1.0)
///    плавно замедляются до исходной медленной скорости!
///  • По левому и правому краям арены добавлено 72 декоративные 3D-иглы на разной глубине Z (0.45..4.6),
///    создающих невероятный объёмный коридор глубины (не дамажат, живут в чистом 3D-параллаксе).
/// </summary>
public sealed class Phase2DepthLayersAttack : IAxiomAttack
{
    private const int LayerCycleTicks   = 120; // 2.0с на фазу слоя
    private const int GravityStartTick  = 600; // На 10-й секунде -> гравитация
    private const int PixelSortWipeTick = 720; // +2с падения -> резкий PixelSort
    private const int DissolveEndTick   = 748;

    private struct DepthLayerNeedle
    {
        public bool Active;
        public int WaveId;
        public int AgeInWave;
        public Vector2 AnchorWorld;
        public Vector2 BaseDriftVel;
        public float DepthZ;
        public float Rotation;
        public float ChaoticSpin;     // Лёгкое хаотичное вращение в глубине и на плоскости
        public float HeadOnAlign01;   // 0 = хаотично, 1 = выровнена остриём прямо в экран перед броском!
        public float LengthPx;
        public float WidthPx;
        public byte ColorMode; // 0 = Sapphire, 1 = Emerald, 2 = Imperial Gold (Parryable)
        public bool Parried;
        public int ParriedAge;
        public float Seed01;
        public float GravityY;
    }

    private struct DecoSideNeedle
    {
        public Vector2 AnchorWorld;
        public float DepthZ;
        public float VerticalSpeed;
        public float Rotation;
        public float LengthPx;
        public float WidthPx;
        public byte ColorMode;
        public float Seed01;
    }

    private const int MaxNeedles = 3500; // Увеличенный пул под +50% плотности
    private const int DecoSideCount = 72;

    private readonly DepthLayerNeedle[] _needles = new DepthLayerNeedle[MaxNeedles];
    private readonly DecoSideNeedle[] _decoSide = new DecoSideNeedle[DecoSideCount];
    private readonly int[] _sortScratch = new int[MaxNeedles];
    private readonly int[] _decoSortScratch = new int[DecoSideCount];

    private Rectangle _arena;
    private StarBossOrbProfile _orbs;
    private AxiomPhaseTuning _phase;
    private int _damage;
    private int _bossNpcIndex;

    private int _waveCounter;
    private Vector2 _playerParallaxNorm;
    private bool _gravityPhase;
    private bool _dissolving;
    private int _dissolveAge;
    private float _localNeedleSort;
    private float _lockFlashPulse;
    private bool _lockFlashEmerald;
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

        InitDecorativeSideNeedles();
        SpawnDepthSilhouetteLayer(waveId: 0);
        _waveCounter = 1;
        IsFinished = false;
    }

    public void Clear()
    {
        for (int i = 0; i < MaxNeedles; i++) _needles[i].Active = false;
        _waveCounter = 0;
        _gravityPhase = false;
        _dissolving = false;
        _dissolveAge = 0;
        _localNeedleSort = 0f;
        _lockFlashPulse = 0f;
        _castRingProgress = 1f;
        IsFinished = false;
    }

    private void InitDecorativeSideNeedles()
    {
        for (int i = 0; i < DecoSideCount; i++)
        {
            bool leftSide = (i % 2 == 0);
            // Плотно обрамляют левый и правый фланги на разной глубине Z (от ближнего переднего плана 0.50 до бездны 4.4!)
            float z = MathHelper.Lerp(0.50f, 4.40f, (i / (float)DecoSideCount));
            float sideSpan = _arena.Width * 0.16f;
            float x = leftSide
                ? Main.rand.NextFloat(_arena.Left - 24f, _arena.Left + sideSpan)
                : Main.rand.NextFloat(_arena.Right - sideSpan, _arena.Right + 24f);
            float y = Main.rand.NextFloat(_arena.Top - 60f, _arena.Bottom + 60f);
            bool goUp = (i % 3 == 0);

            _decoSide[i] = new DecoSideNeedle
            {
                AnchorWorld = new Vector2(x, y),
                DepthZ = z,
                VerticalSpeed = (goUp ? -1f : 1f) * Main.rand.NextFloat(1.4f, 4.2f) * (1f / Math.Max(0.55f, z * 0.65f)),
                Rotation = (goUp ? -MathHelper.PiOver2 : MathHelper.PiOver2) + (leftSide ? 0.12f : -0.12f),
                LengthPx = Main.rand.NextFloat(44f, 76f),
                WidthPx = Main.rand.NextFloat(9.5f, 14.5f),
                ColorMode = (byte)(i % 2), // Чередование сапфира и изумруда
                Seed01 = Main.rand.NextFloat()
            };
        }
    }

    /// <summary>
    /// Специальная полноэкранная 3D-проекция для слоёв силуэтов:
    /// при Z > 1.0 сохраняет распределение по ВСЕМУ экрану (100% ширины и высоты!), при этом даёт сильный 3D-параллакс
    /// и полный перспективный размер 1/Z, а при Z < 1.0 эффектно разлетается в экран камеры!
    /// </summary>
    private Vector2 ProjectFullscreenLayerWorld(Vector2 anchorWorld, float depthZ)
    {
        Vector2 van = _arena.Center.ToVector2();
        float safeZ = Math.Max(0.16f, depthZ);
        float invZ = 1f / safeZ;

        // На глубине (Z > 1): позиционный масштаб мягкий (0.86..1.0), чтобы силуэты покрывали ВЕСЬ экран!
        // На пролёте в экран (Z < 1): полный 1/Z, чтобы иглы зрелищно вылетали прямо в камеру!
        float posScale = safeZ >= 1.0f
            ? MathHelper.Lerp(1.0f, 0.86f, Math.Clamp((safeZ - 1.0f) / 3.2f, 0f, 1f))
            : invZ;

        float parallaxAmt = safeZ >= 1.0f
            ? -Math.Clamp((safeZ - 1.0f) / 3.2f, 0f, 1f) * 95f
            : (invZ - 1.0f) * 120f;

        Vector2 parallaxShift = -_playerParallaxNorm * parallaxAmt;
        return van + (anchorWorld - van) * posScale + parallaxShift;
    }

    public Vector2 ResolveBossTargetPosition(int tick, Rectangle liveArena) =>
        new(liveArena.Center.X + MathF.Sin(tick * 0.022f) * 140f, liveArena.Top + 104f);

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

        if (_lockFlashPulse > 0f)
            _lockFlashPulse = Math.Max(0f, _lockFlashPulse - 0.055f);
        if (_castRingProgress < 1f)
            _castRingProgress = Math.Min(1f, _castRingProgress + 0.045f);

        // Обновляем боковые декоративные 3D-иглы
        for (int i = 0; i < DecoSideCount; i++)
        {
            _decoSide[i].AnchorWorld.Y += _decoSide[i].VerticalSpeed;
            if (_decoSide[i].AnchorWorld.Y > _arena.Bottom + 110f)
                _decoSide[i].AnchorWorld.Y = _arena.Top - 95f;
            else if (_decoSide[i].AnchorWorld.Y < _arena.Top - 110f)
                _decoSide[i].AnchorWorld.Y = _arena.Bottom + 95f;
        }

        if (tick > 0 && tick < GravityStartTick && tick % LayerCycleTicks == 0)
        {
            _lockFlashPulse = 1.0f;
            _lockFlashEmerald = ((_waveCounter - 1) % 2 == 1);
            _castRingProgress = 0f;
            _castRingOrigin = bossCenter;
            pulseBossCast(0.92f);

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item29 with { Pitch = _lockFlashEmerald ? 0.45f : 0.15f, Volume = 0.72f }, bossCenter);

            if (tick <= GravityStartTick - LayerCycleTicks)
                SpawnDepthSilhouetteLayer(_waveCounter++);
        }

        if (tick == GravityStartTick)
        {
            _gravityPhase = true;
            _castRingProgress = 0f;
            _castRingOrigin = bossCenter;
            pulseBossCast(1.0f);

            for (int i = 0; i < MaxNeedles; i++)
            {
                if (!_needles[i].Active || _needles[i].Parried) continue;
                _needles[i].GravityY = Main.rand.NextFloat(0.20f, 0.32f);
                _needles[i].BaseDriftVel *= 0.45f;
            }

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.10f, Volume = 0.78f }, bossCenter);
                ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(48, 224, 182), 0.14f, 2, 16, bossCenter);
            }
        }
        else if (tick == PixelSortWipeTick)
        {
            _dissolving = true;
            _dissolveAge = 0;
            _localNeedleSort = 1.0f;

            if (!Main.dedServ)
            {
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                    _arena.Center.ToVector2(), Vector2.UnitY, 11.5f, 18f, 14, 2600f, "Phase2LayersWipe"));
                StarVesselArenaSystem.TriggerChoreographyPixelSort(
                    _arena.Center.ToVector2(), 1.0f, MathHelper.PiOver2, 0.12f, 0.24f, 0.14f, 26);
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.22f, Volume = 0.75f }, bossCenter);
            }
        }

        if (_dissolving)
        {
            _dissolveAge++;
            UpdateNeedles(bossCenter, gravityScale: 0.25f);
            return;
        }

        UpdateNeedles(bossCenter, gravityScale: 1.0f);
    }

    private void SpawnDepthSilhouetteLayer(int waveId)
    {
        byte baseColor = (byte)(waveId % 2);
        // Плотный bullet-hell слой: 23 × 15 = 345 игл в каждом полноэкранном слое (+40% больше!)
        const int cols = 23;
        const int rows = 15;
        float padX = 32f;
        float padY = 28f;
        float stepX = (_arena.Width - padX * 2f) / Math.Max(1, cols - 1);
        float stepY = (_arena.Height - padY * 2f) / Math.Max(1, rows - 1);

        float driftAngle = (waveId * 1.15f) + Main.rand.NextFloat(-0.25f, 0.25f);
        float baseDriftSpd = 1.02f * _orbs.ProjectileSpeedMult; // Иглы быстрее на +15%!

        int spawned = 0;
        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < cols; c++)
            {
                float wx = _arena.Left + padX + c * stepX + ((r % 2 == 1) ? stepX * 0.35f : 0f) + Main.rand.NextFloat(-stepX * 0.24f, stepX * 0.24f);
                float wy = _arena.Top + padY + r * stepY + Main.rand.NextFloat(-stepY * 0.24f, stepY * 0.24f);
                wx = Math.Clamp(wx, _arena.Left + 18f, _arena.Right - 18f);
                wy = Math.Clamp(wy, _arena.Top + 18f, _arena.Bottom - 18f);

                bool isHeal = (waveId is 1 or 3) && (spawned == 172); // Строго 2 зелёных хилящих снаряда за ВСЮ атаку!
                bool isGolden = !isHeal && (spawned % 27 == 13);
                byte mode = isHeal ? AxiomNeedleParryHelper.ColorModeParryHeal : (isGolden ? (byte)2 : baseColor);
                float ang = driftAngle + Main.rand.NextFloat(-0.20f, 0.20f);
                float spdMult = isHeal ? AxiomNeedleParryHelper.HealSpeedMult : 1.0f;
                Vector2 vel = ang.ToRotationVector2() * (baseDriftSpd * spdMult * Main.rand.NextFloat(0.78f, 1.24f));

                InsertNeedle(new DepthLayerNeedle
                {
                    Active = true,
                    WaveId = waveId,
                    AgeInWave = 0,
                    AnchorWorld = new Vector2(wx, wy),
                    BaseDriftVel = vel,
                    DepthZ = 4.2f,
                    Rotation = Main.rand.NextFloat(0f, MathHelper.TwoPi), // Хаотичная ориентация каждой иглы!
                    ChaoticSpin = Main.rand.NextFloat(-0.024f, 0.024f),
                    HeadOnAlign01 = 0f,
                    LengthPx = (isGolden || isHeal) ? 54f : Main.rand.NextFloat(42f, 50f),
                    WidthPx = (isGolden || isHeal) ? 12.8f : 10.8f,
                    ColorMode = mode,
                    Seed01 = Main.rand.NextFloat(),
                    GravityY = 0f
                });
                spawned++;
            }
        }
    }

    private void InsertNeedle(DepthLayerNeedle n)
    {
        for (int i = 0; i < MaxNeedles; i++)
        {
            if (!_needles[i].Active) { _needles[i] = n; return; }
        }
    }

    private void UpdateNeedles(Vector2 bossCenter, float gravityScale)
    {
        for (int i = 0; i < MaxNeedles; i++)
        {
            if (!_needles[i].Active) continue;
            ref DepthLayerNeedle n = ref _needles[i];

            if (n.Parried)
            {
                n.ParriedAge++;
                Vector2 proj = ProjectFullscreenLayerWorld(n.AnchorWorld, n.DepthZ);
                Vector2 toBoss = bossCenter - proj;
                if (toBoss.LengthSquared() <= 44f * 44f || n.ParriedAge >= 26) { n.Active = false; continue; }
                Vector2 dir = toBoss.SafeNormalize(-Vector2.UnitY);
                n.AnchorWorld += dir * 44f;
                n.DepthZ = MathHelper.Lerp(n.DepthZ, 1.0f, 0.25f);
                n.Rotation = dir.ToRotation();
                continue;
            }

            if (_gravityPhase)
            {
                n.BaseDriftVel.Y = Math.Min(15.5f, n.BaseDriftVel.Y + n.GravityY * gravityScale);
                n.AnchorWorld += n.BaseDriftVel;
                if (n.BaseDriftVel.LengthSquared() > 0.15f)
                    n.Rotation = n.Rotation.AngleLerp(n.BaseDriftVel.ToRotation(), 0.16f);

                if (n.DepthZ > 1.0f)
                    n.DepthZ = MathHelper.Lerp(n.DepthZ, 1.0f, 0.08f);
                else if (n.DepthZ < 0.85f)
                    n.DepthZ -= 0.015f;

                if (n.AnchorWorld.Y > _arena.Bottom + 110f || n.DepthZ <= 0.16f)
                    n.Active = false;
                continue;
            }

            n.AgeInWave++;

            // КЛЮЧЕВАЯ МЕХАНИКА: пока иглы летят на глубине (Z > 1.0), они движутся БЫСТРО (~4.2x),
            // а при приближении к слою игрока (Z -> 1.0) плавно замедляются ровно до исходной скорости (1.0x)!
            float depthExcess01 = Math.Clamp((n.DepthZ - 1.0f) / 3.2f, 0f, 1f);
            float deepSpeedBoost = 1.0f + 3.2f * (depthExcess01 * depthExcess01);
            n.AnchorWorld += n.BaseDriftVel * deepSpeedBoost;

            // Тороидальный перенос у краёв — слой всегда остаётся на весь экран!
            if (n.AnchorWorld.X < _arena.Left - 36f) n.AnchorWorld.X = _arena.Right + 32f;
            else if (n.AnchorWorld.X > _arena.Right + 36f) n.AnchorWorld.X = _arena.Left - 32f;
            if (n.AnchorWorld.Y < _arena.Top - 36f) n.AnchorWorld.Y = _arena.Bottom + 32f;
            else if (n.AnchorWorld.Y > _arena.Bottom + 36f) n.AnchorWorld.Y = _arena.Top - 32f;

            if (n.AgeInWave < LayerCycleTicks)
            {
                float t = n.AgeInWave / (float)LayerCycleTicks;
                float ease = 1f - MathF.Pow(1f - t, 1.65f);
                n.DepthZ = MathHelper.Lerp(4.2f, 1.0f, ease);
                n.Rotation += n.ChaoticSpin;
                n.HeadOnAlign01 = 0f;
            }
            else if (n.AgeInWave < LayerCycleTicks * 2)
            {
                n.DepthZ = 1.0f;
                int preLaunchStart = LayerCycleTicks * 2 - 28; // За 28 тиков (~0.46с) до вылета в экран!
                if (n.AgeInWave < preLaunchStart)
                {
                    n.Rotation += n.ChaoticSpin * 0.45f;
                    n.HeadOnAlign01 = 0f;
                }
                else
                {
                    // Выравниваются остриём прямо в экран (радиально от точки схода на зрителя!)
                    float alignT = (n.AgeInWave - preLaunchStart) / 28f;
                    n.HeadOnAlign01 = alignT * alignT * (3f - 2f * alignT);
                    Vector2 outDir = (n.AnchorWorld - _arena.Center.ToVector2()).SafeNormalize(Vector2.UnitY);
                    n.Rotation = n.Rotation.AngleLerp(outDir.ToRotation(), 0.24f);
                }
            }
            else
            {
                n.HeadOnAlign01 = 1f;
                Vector2 outDir = (n.AnchorWorld - _arena.Center.ToVector2()).SafeNormalize(Vector2.UnitY);
                n.Rotation = n.Rotation.AngleLerp(outDir.ToRotation(), 0.35f);
                float flyT = (n.AgeInWave - LayerCycleTicks * 2) / 68f;
                n.DepthZ = MathHelper.Lerp(1.0f, 0.14f, flyT * flyT);
                if (n.DepthZ <= 0.16f)
                    n.Active = false;
            }
        }
    }

    private bool IsNeedleDamagingNow(in DepthLayerNeedle n)
    {
        if (!n.Active || n.Parried || _dissolving)
            return false;
        if (_gravityPhase)
            return n.DepthZ >= 0.80f && n.DepthZ <= 1.24f;
        return n.AgeInWave >= LayerCycleTicks + 2 && n.AgeInWave < LayerCycleTicks * 2 - 4;
    }

    public bool TryParry(Player player, Vector2 prevCenter, Vector2 curCenter, float parryRadius, out StarParryResult result)
    {
        if (_dissolving) { result = default; return false; }

        for (int i = 0; i < MaxNeedles; i++)
        {
            if (!_needles[i].Active || !AxiomNeedleParryHelper.IsParryableMode(_needles[i].ColorMode) || _needles[i].Parried) continue;
            if (!IsNeedleDamagingNow(in _needles[i])) continue;

            Vector2 pos = ProjectFullscreenLayerWorld(_needles[i].AnchorWorld, _needles[i].DepthZ);
            float r = parryRadius + 28f;
            if (StarVesselPlayer.DistancePointToSegmentSq(pos, prevCenter, curCenter) <= r * r)
            {
                _needles[i].Parried = true;
                _needles[i].ParriedAge = 0;
                result = AxiomNeedleParryHelper.CreateParryResult(_needles[i].ColorMode, pos, 1.0f);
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

        float rSq = greenHitboxRadius * greenHitboxRadius;

        for (int i = 0; i < MaxNeedles; i++)
        {
            if (!IsNeedleDamagingNow(in _needles[i])) continue;

            DepthLayerNeedle n = _needles[i];
            Vector2 pos = ProjectFullscreenLayerWorld(n.AnchorWorld, n.DepthZ);
            float reach = n.LengthPx * 0.55f + greenHitboxRadius + 50f;
            if (MathF.Abs(player.Center.X - pos.X) > reach && MathF.Abs(prevCenter.X - pos.X) > reach) continue;
            if (MathF.Abs(player.Center.Y - pos.Y) > reach && MathF.Abs(prevCenter.Y - pos.Y) > reach) continue;

            float halfLen = n.LengthPx * 0.36f;
            float halfWid = n.WidthPx * 0.30f;
            float dist = Vector2.Distance(prevCenter, player.Center);
            int steps = Math.Max(1, (int)MathF.Ceiling(dist / Math.Max(3f, greenHitboxRadius)));
            float cos = MathF.Cos(-n.Rotation);
            float sin = MathF.Sin(-n.Rotation);

            for (int k = 0; k <= steps; k++)
            {
                Vector2 p = Vector2.Lerp(prevCenter, player.Center, k / (float)steps) - pos;
                float lx = p.X * cos - p.Y * sin;
                float ly = p.X * sin + p.Y * cos;
                float cx = Math.Clamp(lx, -halfLen, halfLen);
                float cy = Math.Clamp(ly, -halfWid, halfWid);
                float dx = lx - cx, dy = ly - cy;
                if (dx * dx + dy * dy <= rSq)
                {
                    PlayerDeathReason reason = (uint)_bossNpcIndex < Main.maxNPCs
                        ? PlayerDeathReason.ByNPC(_bossNpcIndex)
                        : PlayerDeathReason.ByOther(0);
                    player.Hurt(reason, _damage, hitDirection: 0, dodgeable: false);
                    return;
                }
            }
        }
    }

    public void DrawUnderlay(SpriteBatch sb)
    {
        Color tint = _lockFlashEmerald ? new Color(34, 242, 148) : new Color(38, 162, 255);
        EffectDrawing.Draw3DDepthWarpParticles(sb, _arena, _arena.Center.ToVector2(), _playerParallaxNorm, 0.58f, speedScale: 1.0f);
        EffectDrawing.DrawArenaEdgePulseGlow(sb, _arena, tint, 0.24f + 0.58f * _lockFlashPulse);

        if (_castRingProgress < 1f)
            EffectDrawing.DrawBossCastShockRing(sb, _castRingOrigin, _castRingProgress, tint, 360f);

        // Декоративные боковые 3D-иглы в глубине (Z >= 1.0)
        DrawDecorativeSideNeedlesPass(sb, foregroundPass: false);

        // Боевые силуэтные слои (Z > 1.06) на весь экран!
        DrawDepthNeedlePass(sb, foregroundPass: false);
    }

    public void DrawHazards(SpriteBatch sb)
    {
        DrawDepthNeedlePass(sb, foregroundPass: true);

        // Декоративные боковые 3D-иглы переднего плана (Z < 1.0 — крупные, проплывают прямо у кромок камеры!)
        DrawDecorativeSideNeedlesPass(sb, foregroundPass: true);
    }

    private void DrawDecorativeSideNeedlesPass(SpriteBatch sb, bool foregroundPass)
    {
        int count = 0;
        for (int i = 0; i < DecoSideCount; i++)
        {
            bool isFront = _decoSide[i].DepthZ < 1.0f;
            if (isFront != foregroundPass) continue;
            _decoSortScratch[count++] = i;
        }
        if (count == 0) return;

        for (int i = 1; i < count; i++)
        {
            int idx = _decoSortScratch[i];
            float keyZ = _decoSide[idx].DepthZ;
            int j = i - 1;
            while (j >= 0 && _decoSide[_decoSortScratch[j]].DepthZ < keyZ)
            {
                _decoSortScratch[j + 1] = _decoSortScratch[j];
                j--;
            }
            _decoSortScratch[j + 1] = idx;
        }

        Vector2 van = _arena.Center.ToVector2();
        float dissolveFade = _dissolving ? Math.Clamp(1f - _dissolveAge / 22f, 0f, 1f) : 1f;

        if (!foregroundPass)
        {
            for (int k = 0; k < count; k++)
            {
                ref readonly DecoSideNeedle d = ref _decoSide[_decoSortScratch[k]];
                float safeZ = Math.Max(1.0f, d.DepthZ);
                float scale = 1f / safeZ;
                Vector2 proj = ProjectFullscreenLayerWorld(d.AnchorWorld, safeZ);
                float a = MathHelper.Lerp(0.16f, 0.42f, 1f - Math.Clamp((safeZ - 1f) / 3.4f, 0f, 1f)) * dissolveFade;
                EffectDrawing.Draw3DDepthSilhouetteNeedle(sb, proj, d.Rotation, d.LengthPx * scale, d.WidthPx * scale, d.ColorMode, 0.85f, a);
            }
            return;
        }

        // Передний параллаксный боковой слой (полупрозрачные крупные силуэты вдоль левой и правой кромок!)
        bool batch = EffectDrawing.BeginAxiomNeedleBatch(sb, 0f, phase2Palette: true);
        for (int k = 0; k < count; k++)
        {
            ref readonly DecoSideNeedle d = ref _decoSide[_decoSortScratch[k]];
            float safeZ = Math.Max(0.42f, d.DepthZ);
            float scale = 1f / safeZ;
            Vector2 proj = EffectDrawing.Project3DParallaxWorld(d.AnchorWorld, safeZ, van, _playerParallaxNorm, 165f);
            float alpha = MathHelper.Lerp(0.20f, 0.46f, safeZ) * dissolveFade;
            EffectDrawing.DrawAxiomSculptedNeedle(sb, proj, d.Rotation, d.LengthPx * scale, d.WidthPx * scale, d.ColorMode, 0.35f, d.Seed01, alpha, batch, phase2Palette: true);
        }
        EffectDrawing.EndAxiomNeedleBatch(sb, batch);
    }

    private void DrawDepthNeedlePass(SpriteBatch sb, bool foregroundPass)
    {
        int count = 0;
        for (int i = 0; i < MaxNeedles; i++)
        {
            if (!_needles[i].Active) continue;
            bool isFront = _needles[i].DepthZ <= 1.06f;
            if (isFront != foregroundPass) continue;
            _sortScratch[count++] = i;
        }
        if (count == 0)
            return;

        for (int i = 1; i < count; i++)
        {
            int idx = _sortScratch[i];
            float keyZ = _needles[idx].DepthZ;
            int j = i - 1;
            while (j >= 0 && _needles[_sortScratch[j]].DepthZ < keyZ)
            {
                _sortScratch[j + 1] = _sortScratch[j];
                j--;
            }
            _sortScratch[j + 1] = idx;
        }

        float dissolveFade = _dissolving ? Math.Clamp(1f - _dissolveAge / 22f, 0f, 1f) : 1f;

        if (!foregroundPass)
        {
            for (int k = 0; k < count; k++)
            {
                ref readonly DepthLayerNeedle n = ref _needles[_sortScratch[k]];
                float safeZ = Math.Max(1.06f, n.DepthZ);
                float scale = 1f / safeZ;
                float approach01 = 1f - Math.Clamp((safeZ - 1.0f) / 3.2f, 0f, 1f);
                Vector2 proj = ProjectFullscreenLayerWorld(n.AnchorWorld, safeZ);

                float alpha = MathHelper.Lerp(0.28f, 0.88f, approach01) * dissolveFade;
                EffectDrawing.Draw3DDepthSilhouetteNeedle(
                    sb, proj, n.Rotation,
                    n.LengthPx * scale, n.WidthPx * scale,
                    n.ColorMode, silhouetteBlend01: 1f - approach01 * 0.55f, alpha: alpha
                );
            }
            return;
        }

        bool batch = EffectDrawing.BeginAxiomNeedleBatch(sb, _dissolving ? _localNeedleSort : 0f, phase2Palette: true);

        for (int k = 0; k < count; k++)
        {
            ref readonly DepthLayerNeedle n = ref _needles[_sortScratch[k]];
            float safeZ = Math.Max(0.16f, n.DepthZ);
            float scale = Math.Min(3.4f, 1f / safeZ);
            Vector2 proj = ProjectFullscreenLayerWorld(n.AnchorWorld, safeZ);

            float flyPastFade = safeZ < 0.96f ? Math.Clamp((safeZ - 0.16f) / 0.80f, 0f, 1f) : 1f;
            float alpha = (n.Parried ? Math.Clamp(1f - n.ParriedAge / 26f, 0f, 1f) : flyPastFade) * dissolveFade;
            float heat = safeZ >= 0.94f ? 0.88f : 0.45f;

            // При выравнивании остриём в экран (HeadOnAlign01 -> 1) длина перспективно сжимается,
            // а ширина слегка растёт — реалистичный 3D-ракурс летящей прямо в зрителя иглы!
            float lenScale = MathHelper.Lerp(1.0f, 0.56f, n.HeadOnAlign01);
            float widScale = MathHelper.Lerp(1.0f, 1.32f, n.HeadOnAlign01);

            EffectDrawing.DrawAxiomSculptedNeedle(
                sb, proj, n.Rotation,
                n.LengthPx * scale * lenScale, n.WidthPx * scale * widScale,
                n.ColorMode, Math.Max(heat, n.HeadOnAlign01), n.Seed01, alpha, batch, phase2Palette: true
            );
        }

        EffectDrawing.EndAxiomNeedleBatch(sb, batch);

        // Вспышка-блик на острие игл, развернувшихся прямо в экран!
        for (int k = 0; k < count; k++)
        {
            ref readonly DepthLayerNeedle n = ref _needles[_sortScratch[k]];
            if (n.HeadOnAlign01 <= 0.25f || n.Parried)
                continue;
            float safeZ = Math.Max(0.16f, n.DepthZ);
            float scale = Math.Min(3.0f, 1f / safeZ);
            float flyFade = safeZ < 0.96f ? Math.Clamp((safeZ - 0.16f) / 0.80f, 0f, 1f) : 1f;
            Vector2 proj = ProjectFullscreenLayerWorld(n.AnchorWorld, safeZ);
            Vector2 tipPos = proj + n.Rotation.ToRotationVector2() * (n.LengthPx * scale * 0.22f);
            EffectDrawing.Draw3DHeadOnNeedleTipFlare(sb, tipPos, n.HeadOnAlign01 * flyFade * dissolveFade, n.ColorMode, scale * 0.85f);
        }

        if (!_dissolving)
        {
            for (int k = 0; k < count; k++)
            {
                ref readonly DepthLayerNeedle n = ref _needles[_sortScratch[k]];
                if (AxiomNeedleParryHelper.IsParryableMode(n.ColorMode) && !n.Parried && IsNeedleDamagingNow(in n))
                {
                    Vector2 proj = ProjectFullscreenLayerWorld(n.AnchorWorld, n.DepthZ);
                    AxiomNeedleParryHelper.DrawParryMarker(sb, n.ColorMode, proj, 1f);
                }
            }
        }
    }
}
