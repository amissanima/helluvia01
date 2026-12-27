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
/// АТАКА 4 — Shifting Central Pocket Nova (8 секунд + резкий PixelSort):
///  • Босс в центре сверху выпускает ПЛОТНЕЙШИЕ круговые слои игл по всему экрану, оставляя РОВНО 1 КАРМАН
///    посередине (~20% ширины экрана).
///  • Карман плавно смещается то влево, то вправо — игрок обязан вести звезду внутри кармана,
///    так как всё снаружи забито сплошными плотными слоями игл!
///  • Внутри самого кармана периодически пролетают одиночные ОЧЕНЬ БЫСТРЫЕ иглы (в том числе золотые парируемые),
///    не давая расслабиться внутри просвета.
///  • Спустя ровно 8 секунд (480 тиков) — резкий PixelSort и чистое исчезновение всех игл.
/// </summary>
public sealed class AcceleratingNovaAttack : IAxiomAttack
{
    private const int ActiveDurationTicks = 480; // Ровно 8 секунд
    private const int DissolveEndTick     = 510;

    private struct NovaNeedle
    {
        public bool Active;
        public Vector2 Position;
        public Vector2 UnitDir;
        public float BaseSpeed;
        public float Rotation;
        public float LengthPx;
        public float WidthPx;
        public byte ColorMode; // 0 = Crimson Wall, 1 = Fast White Sniper, 2 = Imperial Gold (Parryable)
        public bool IsPocketSniper;
        public bool Parried;
        public int ParriedAge;
        public float Seed01;
    }

    private const int MaxNeedles = 1500;
    private readonly NovaNeedle[] _needles = new NovaNeedle[MaxNeedles];

    private Rectangle _arena;
    private StarBossOrbProfile _orbs;
    private AxiomPhaseTuning _phase;
    private int _damage;
    private int _bossNpcIndex;

    private int _currentTick;
    private int _currentSecond;
    private float _speedEscalation;
    private float _glowEscalation;
    private float _wallSpawnAccum;
    private int _ringCount;
    private int _pocketSniperCooldown;
    private int _sniperShotIndex;

    private float _pocketCenterAngle;
    private float _pocketHalfAngle;
    private Vector2 _bossOriginWorld;
    private float _secondRingProgress = 1f;
    private Vector2 _secondRingOrigin;
    private bool _dissolving;
    private int _dissolveAge;
    private float _localNeedleSort;

    public bool IsFinished { get; private set; }

    public void Begin(Rectangle arena, StarBossOrbProfile orbs, AxiomPhaseTuning phase, int baseDamage, int bossNpcIndex)
    {
        Clear();
        _arena = arena;
        _orbs = orbs;
        _phase = phase;
        _damage = baseDamage;
        _bossNpcIndex = bossNpcIndex;

        _speedEscalation = 1.0f;
        _glowEscalation = 0.16f;
        _bossOriginWorld = new Vector2(arena.Center.X, arena.Top + arena.Height * 0.16f);
        _secondRingOrigin = _bossOriginWorld;
        _pocketCenterAngle = MathHelper.PiOver2;
        _pocketHalfAngle = ComputePocketHalfAngle(arena);
        _pocketSniperCooldown = 36;
        IsFinished = false;
    }

    public void Clear()
    {
        for (int i = 0; i < MaxNeedles; i++)
            _needles[i].Active = false;
        _currentTick = 0;
        _currentSecond = 0;
        _speedEscalation = 1.0f;
        _glowEscalation = 0f;
        _wallSpawnAccum = 0f;
        _ringCount = 0;
        _pocketSniperCooldown = 0;
        _sniperShotIndex = 0;
        _secondRingProgress = 1f;
        _dissolving = false;
        _dissolveAge = 0;
        _localNeedleSort = 0f;
        IsFinished = false;
    }

    /// <summary>
    /// Вычисляет полуугол кармана так, чтобы на основной игровой высоте экрана просвет занимал ровно ~20% ширины арены!
    /// </summary>
    private static float ComputePocketHalfAngle(Rectangle arena)
    {
        float halfPocketWidthPx = arena.Width * 0.10f; // 20% / 2 = 10% ширины экрана
        float refDy = Math.Max(260f, arena.Height * 0.56f);
        return Math.Clamp(MathF.Atan2(halfPocketWidthPx, refDy), 0.18f, 0.42f);
    }

    public Vector2 ResolveBossTargetPosition(int tick, Rectangle liveArena) =>
        new(liveArena.Center.X, liveArena.Top + liveArena.Height * 0.16f);

    public void Update(int tick, Rectangle liveArena, Player target, Vector2 bossCenter, Action<float> pulseBossCast)
    {
        _arena = liveArena;
        _currentTick = tick;
        _bossOriginWorld = bossCenter;

        if (tick >= DissolveEndTick)
        {
            Clear();
            IsFinished = true;
            return;
        }

        if (_secondRingProgress < 1f)
            _secondRingProgress = Math.Min(1f, _secondRingProgress + 0.048f);

        // =====================================================================
        // 1. ПЛАВНОЕ СМЕЩЕНИЕ ЦЕНТРАЛЬНОГО КАРМАНА (ТО ВЛЕВО, ТО ВПРАВО)
        // =====================================================================
        _pocketHalfAngle = ComputePocketHalfAngle(liveArena) * _phase.GapTightnessMult;
        // Ещё больший угол размаха и в 2 раза быстрее само вращение/виляние кармана!
        float tSec = tick / 60f;
        float sway = MathF.Sin(tSec * 4.30f) * 0.72f + MathF.Sin(tSec * 1.96f) * 0.18f;
        _pocketCenterAngle = MathHelper.PiOver2 + sway;

        // Каждую секунду небольшая ступенька ускорения и усиления свечения
        if (tick < ActiveDurationTicks)
        {
            int sec = tick / 60;
            if (sec > _currentSecond)
            {
                _currentSecond = sec;
                _speedEscalation = 1.0f + _currentSecond * 0.075f; // 1.00 -> 1.52x
                _glowEscalation = Math.Clamp(0.18f + _currentSecond * 0.115f, 0f, 1f);
                _secondRingProgress = 0f;
                _secondRingOrigin = bossCenter;
                pulseBossCast(0.85f);

                if (!Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item15 with { Pitch = -0.08f + _currentSecond * 0.10f, Volume = 0.50f }, bossCenter);
            }
        }
        else if (tick == ActiveDurationTicks)
        {
            _dissolving = true;
            _dissolveAge = 0;
            _localNeedleSort = 1.0f;
            pulseBossCast(1.0f);

            if (!Main.dedServ)
            {
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                    bossCenter, Main.rand.NextVector2Unit(), 13.0f, 20f, 16, 2600f, "ZeroAxiomNovaWipe"));
                ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(255, 64, 104), 0.15f, 2, 16, bossCenter);
                StarVesselArenaSystem.TriggerChoreographyPixelSort(
                    bossCenter,
                    strength: 1.0f,
                    angle: -0.45f,
                    threshold: 0.11f,
                    streakLength: 0.24f,
                    decay: 0.14f,
                    bridgeDurationTicks: 24
                );
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.35f, Volume = 0.80f }, bossCenter);
            }
        }

        if (_dissolving)
        {
            _dissolveAge++;
            UpdateNeedles(bossCenter, speedScale: 0.25f);
            return;
        }

        // =====================================================================
        // 2. ПЛОТНЕЙШИЕ КРУГОВЫЕ СЛОИ ИГЛ ВОКРУГ КАРМАНА (ВСЁ СНАРУЖИ ЗАБИТО!)
        // =====================================================================
        // Высокая частота колец (~каждые 6–7 тиков -> сплошная стена плотных слоёв снаружи кармана!)
        float ringsPerTick = (0.155f + _currentSecond * 0.008f) * _phase.DensityMult;
        _wallSpawnAccum += ringsPerTick;

        while (_wallSpawnAccum >= 1f)
        {
            _wallSpawnAccum -= 1f;
            _ringCount++;

            // 46 спиц на полный круг -> непроходимый плотный забор снаружи 20%-го кармана!
            const int spokes = 52;
            float stepAng = MathHelper.TwoPi / spokes;
            float ringJitter = (_ringCount % 2 == 0) ? 0f : (stepAng * 0.5f);
            float wallSpeed = (11.2f + _currentSecond * 0.32f) * _orbs.ProjectileSpeedMult * _phase.SpeedMult;

            // 2а. Плотный круговой слой везде ЗА ПРЕДЕЛАМИ кармана
            for (int s = 0; s < spokes; s++)
            {
                float ang = ringJitter + s * stepAng;
                float diff = MathF.Abs(MathHelper.WrapAngle(ang - _pocketCenterAngle));
                if (diff < _pocketHalfAngle)
                    continue; // Внутри 20% кармана плотные слои НЕ спавнятся!

                Vector2 dir = ang.ToRotationVector2();
                SpawnNeedle(
                    bossCenter + dir * 24f,
                    dir,
                    wallSpeed,
                    colorMode: 0,
                    isPocketSniper: false,
                    lengthPx: 46f,
                    widthPx: 11.4f
                );
            }

            // 2б. Чёткие граничные иглы ровно по двум кромкам кармана (делают силуэт кармана бритвенно ровным!)
            for (int side = -1; side <= 1; side += 2)
            {
                float edgeAng = _pocketCenterAngle + side * _pocketHalfAngle;
                Vector2 dir = edgeAng.ToRotationVector2();
                SpawnNeedle(
                    bossCenter + dir * 24f,
                    dir,
                    wallSpeed,
                    colorMode: 0,
                    isPocketSniper: false,
                    lengthPx: 50f,
                    widthPx: 12.2f
                );
            }

            if (_ringCount % 4 == 0 && !Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item12 with { Pitch = 0.22f + _currentSecond * 0.06f, Volume = 0.28f }, bossCenter);
        }

        // =====================================================================
        // 3. ОДИНОЧНЫЕ БЫСТРЫЕ ИГЛЫ ВНУТРИ САМОГО КАРМАНА (ПЕРИОДИЧЕСКИ!)
        // =====================================================================
        if (_pocketSniperCooldown > 0)
            _pocketSniperCooldown--;

        if (_pocketSniperCooldown <= 0)
        {
            _sniperShotIndex++;
            // Каждые ~26..34 тика (~2 одиночных быстрых выстрела в секунду, чуть чаще под конец)
            int cd = Math.Max(18, (int)((33 - _currentSecond * 1.4f) * _orbs.AttackCadenceMult));
            _pocketSniperCooldown = cd;

            // Внутри кармана выпускаются только парируемые снаряды (каждый 5-й — зелёный хилящий на 40% медленнее!)
            bool isHeal = (_sniperShotIndex == 3 || _sniperShotIndex == 9); // Строго 2 хилящих снаряда за атаку!
            byte mode = isHeal ? AxiomNeedleParryHelper.ColorModeParryHeal : AxiomNeedleParryHelper.ColorModeParryGold;

            float aimAng = (target.Center - bossCenter).SafeNormalize(Vector2.UnitY).ToRotation();
            float playerDiff = MathHelper.WrapAngle(aimAng - _pocketCenterAngle);
            float sniperAngle;
            if (_sniperShotIndex % 2 == 1 && MathF.Abs(playerDiff) < _pocketHalfAngle * 0.82f)
            {
                sniperAngle = aimAng + Main.rand.NextFloat(-0.035f, 0.035f);
            }
            else
            {
                sniperAngle = _pocketCenterAngle + Main.rand.NextFloat(-_pocketHalfAngle * 0.72f, _pocketHalfAngle * 0.72f);
            }

            Vector2 dir = sniperAngle.ToRotationVector2();
            float fastSniperSpd = (24.5f + _currentSecond * 0.60f) * (isHeal ? AxiomNeedleParryHelper.HealSpeedMult : 1f) * _orbs.ProjectileSpeedMult * _phase.SpeedMult;

            SpawnNeedle(
                bossCenter + dir * 24f,
                dir,
                fastSniperSpd,
                mode,
                isPocketSniper: true,
                lengthPx: 58f,
                widthPx: 13.4f
            );

            pulseBossCast(0.60f);
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item12 with { Pitch = 0.68f, Volume = 0.46f }, bossCenter);
        }

        UpdateNeedles(bossCenter, speedScale: _speedEscalation);
    }

    private void UpdateNeedles(Vector2 bossCenter, float speedScale)
    {
        for (int i = 0; i < MaxNeedles; i++)
        {
            if (!_needles[i].Active)
                continue;

            ref NovaNeedle n = ref _needles[i];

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
                n.Position += dir * 44f;
                n.Rotation = dir.ToRotation();
                continue;
            }

            // Одиночные иглы в кармане и так очень быстрые — применяем мягкий множитель, чтобы они оставались честными
            float mul = n.IsPocketSniper ? MathHelper.Lerp(1f, speedScale, 0.45f) : speedScale;
            n.Position += n.UnitDir * (n.BaseSpeed * mul);

            if (n.Position.X < _arena.Left - 85f
                || n.Position.X > _arena.Right + 85f
                || n.Position.Y < _arena.Top - 85f
                || n.Position.Y > _arena.Bottom + 85f)
            {
                n.Active = false;
            }
        }
    }

    private void SpawnNeedle(Vector2 pos, Vector2 unitDir, float baseSpeed, byte colorMode, bool isPocketSniper, float lengthPx, float widthPx)
    {
        for (int i = 0; i < MaxNeedles; i++)
        {
            if (_needles[i].Active)
                continue;

            _needles[i] = new NovaNeedle
            {
                Active = true,
                Position = pos,
                UnitDir = unitDir,
                BaseSpeed = baseSpeed,
                Rotation = unitDir.ToRotation(),
                LengthPx = lengthPx,
                WidthPx = widthPx,
                ColorMode = colorMode,
                IsPocketSniper = isPocketSniper,
                Parried = false,
                ParriedAge = 0,
                Seed01 = Main.rand.NextFloat()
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

            float catchR = parryRadius + 28f;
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

            NovaNeedle n = _needles[i];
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

    private static bool SweptCircleHitsNeedle(Vector2 segA, Vector2 segB, float radius, in NovaNeedle n)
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

    public void DrawUnderlay(SpriteBatch sb)
    {
        // Радиальные спидлайны по периметру экрана
        EffectDrawing.DrawArenaRadialDriveLines(sb, _bossOriginWorld, _arena, 0.28f + 0.72f * _glowEscalation,
            new Color(242, 32, 74), new Color(255, 224, 232));

        // Тонкие чертёжные лучи-границы, подчёркивающие живые края смещающегося 20%-го кармана!
        if (!_dissolving)
        {
            Vector2 originScreen = _bossOriginWorld - Main.screenPosition;
            Color guideCol = EffectDrawing.Emission(new Color(255, 198, 214), 0.24f);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 dir = (_pocketCenterAngle + side * _pocketHalfAngle).ToRotationVector2();
                EffectDrawing.DrawCrispLine(sb, originScreen + dir * 40f, originScreen + dir * 2100f, 1.5f, guideCol);
            }
        }

        EffectDrawing.DrawArenaEdgePulseGlow(sb, _arena, new Color(252, 38, 82), 0.20f + 0.54f * _glowEscalation);

        if (_secondRingProgress < 1f)
            EffectDrawing.DrawBossCastShockRing(sb, _secondRingOrigin, _secondRingProgress, new Color(255, 62, 102), 260f + _currentSecond * 30f);
    }

    public void DrawHazards(SpriteBatch sb)
    {
        float dissolveFade = _dissolving ? Math.Clamp(1f - (_dissolveAge / 22f), 0f, 1f) : 1f;
        if (dissolveFade <= 0.01f)
            return;

        float liveHeat = Math.Clamp(_glowEscalation, 0f, 1f);

        bool shaderBatch = EffectDrawing.BeginAxiomNeedleBatch(sb, _localNeedleSort);
        for (int i = 0; i < MaxNeedles; i++)
        {
            if (!_needles[i].Active)
                continue;

            NovaNeedle n = _needles[i];
            float alpha = n.Parried ? Math.Clamp(1f - n.ParriedAge / 28f, 0f, 1f) : dissolveFade;
            EffectDrawing.DrawAxiomSculptedNeedle(
                sb,
                n.Position,
                n.Rotation,
                n.LengthPx,
                n.WidthPx,
                n.ColorMode,
                n.IsPocketSniper ? 0.95f : liveHeat,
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
