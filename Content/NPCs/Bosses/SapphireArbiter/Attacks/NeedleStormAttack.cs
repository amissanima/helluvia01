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
/// АТАКА 1 — Needle Storm (откат плотности игл на комфортный уровень v8 + драйвовые спидлайны и импульсы):
///  • Акт 1 (0..220): Быстрые поднимающиеся крылья игл (6.4 px/tick, 2 пары — чистый драйв без спам-перегруза).
///  • Акт 2 (220..556, +40% дольше): Белая решётка + плавная гравитация + +40% плотности во 2-й волне + белые диагонали.
///  • Акт 3 (556..785): Фланги (красные вниз + белые вверх) + ЦЕНТР: только белые иглы в количестве x2, на 40% медленнее!
/// </summary>
public sealed class NeedleStormAttack : IAxiomAttack
{
    private const int Act1EndTick         = 220;
    private const int Act2Wave2StartTick  = 330;
    private const int Act2WhiteStartTick  = 460;
    private const int Act2EndTick         = 556;
    private const int Act3SpawnEndTick    = 720;
    private const int TotalDurationTicks  = 785;

    private struct Needle
    {
        public bool Active;
        public Vector2 Position;
        public Vector2 Velocity;
        public float Rotation;
        public float GravityY;
        public float MaxFallSpeed;
        public float LengthPx;
        public float WidthPx;
        public byte ColorMode;
        public bool Parried;
        public int ParriedAge;
        public float Seed01;
        public float Heat01;
    }

    private const int MaxNeedles = 860;
    private readonly Needle[] _needles = new Needle[MaxNeedles];

    private Rectangle _arena;
    private StarBossOrbProfile _orbs;
    private AxiomPhaseTuning _phase;
    private int _damage;
    private int _bossNpcIndex;

    private int _currentTick;
    private float _whiteGridPulse;
    private float _localNeedleSort;
    private float _centerZoneAlpha;
    private float _edgeDrivePulse;
    private float _castRingProgress = 1f;
    private Vector2 _castRingOrigin;
    private float _spawnAccum;
    private int _parryRollCounter;
    private int _parryIssuedCounter;
    private int _healsSpawnedThisAttack;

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
        _currentTick = 0;
        _whiteGridPulse = 0f;
        _localNeedleSort = 0f;
        _centerZoneAlpha = 0f;
        _edgeDrivePulse = 0f;
        _castRingProgress = 1f;
        _spawnAccum = 0f;
        _parryRollCounter = 0;
        _parryIssuedCounter = 0;
        _healsSpawnedThisAttack = 0;
        IsFinished = false;
    }

    public Vector2 ResolveBossTargetPosition(int tick, Rectangle liveArena)
    {
        Vector2 c = liveArena.Center.ToVector2();
        if (tick < Act1EndTick)
            return c + new Vector2(MathF.Sin(tick * 0.032f) * 110f, -liveArena.Height * 0.28f);
        if (tick < Act2EndTick)
            return c + new Vector2(MathF.Sin(tick * 0.042f) * 160f, -liveArena.Height * 0.30f);
        return c + new Vector2(MathF.Sin(tick * 0.025f) * 60f, -liveArena.Height * 0.30f);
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

        if (_whiteGridPulse > 0f)
            _whiteGridPulse = Math.Max(0f, _whiteGridPulse - 0.035f);
        if (_localNeedleSort > 0f)
            _localNeedleSort = Math.Max(0f, _localNeedleSort - 0.055f);
        if (_edgeDrivePulse > 0f)
            _edgeDrivePulse = Math.Max(0f, _edgeDrivePulse - 0.032f);
        if (_castRingProgress < 1f)
            _castRingProgress = Math.Min(1f, _castRingProgress + 0.042f);

        float targetZoneAlpha = (tick >= Act2EndTick && tick <= TotalDurationTicks - 28) ? 1f : 0f;
        _centerZoneAlpha = MathHelper.Lerp(_centerZoneAlpha, targetZoneAlpha, 0.12f);

        if (tick == Act1EndTick)
        {
            _whiteGridPulse = 1.0f;
            _edgeDrivePulse = 1.0f;
            _castRingProgress = 0f;
            _castRingOrigin = bossCenter;
            pulseBossCast(1.0f);

            float maxFall = 12.2f * _orbs.ProjectileSpeedMult * _phase.SpeedMult;
            for (int i = 0; i < MaxNeedles; i++)
            {
                if (!_needles[i].Active || _needles[i].Parried)
                    continue;

                _needles[i].Velocity.X *= 0.45f;
                _needles[i].GravityY = Main.rand.NextFloat(0.24f, 0.36f);
                _needles[i].MaxFallSpeed = maxFall * Main.rand.NextFloat(0.88f, 1.15f);
                _needles[i].Heat01 = 0.52f;
            }

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.08f, Volume = 0.72f }, bossCenter);
                PulseCamera(bossCenter, 6.5f, 14f, 12);
                ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(255, 225, 236), 0.14f, 2, 14, bossCenter);
            }
        }
        else if (tick == Act1EndTick + 58)
        {
            _whiteGridPulse = Math.Max(_whiteGridPulse, 0.45f);
            _edgeDrivePulse = Math.Max(_edgeDrivePulse, 0.72f);
            _localNeedleSort = 0.80f;
            pulseBossCast(0.85f);
            TriggerSubtleBeat(bossCenter, shakeStrength: 8.5f, sortStrength: 0.40f, streak: 0.055f, bridgeTicks: 15);
        }
        else if (tick == Act2Wave2StartTick)
        {
            _whiteGridPulse = Math.Max(_whiteGridPulse, 0.62f);
            _edgeDrivePulse = 1.0f;
            _localNeedleSort = 1.0f;
            _castRingProgress = 0f;
            _castRingOrigin = bossCenter;
            pulseBossCast(1.0f);

            float boostedFall = 15.0f * _orbs.ProjectileSpeedMult * _phase.SpeedMult;
            for (int i = 0; i < MaxNeedles; i++)
            {
                if (!_needles[i].Active || _needles[i].Parried)
                    continue;
                _needles[i].GravityY = Math.Max(_needles[i].GravityY, 0.38f);
                _needles[i].MaxFallSpeed = boostedFall * Main.rand.NextFloat(0.90f, 1.14f);
                _needles[i].Heat01 = 0.92f;
            }

            TriggerSubtleBeat(bossCenter, shakeStrength: 11.0f, sortStrength: 0.52f, streak: 0.072f, bridgeTicks: 18);
        }
        else if (tick == Act2WhiteStartTick)
        {
            pulseBossCast(0.90f);
            _whiteGridPulse = Math.Max(_whiteGridPulse, 0.38f);
            _edgeDrivePulse = Math.Max(_edgeDrivePulse, 0.75f);
        }
        else if (tick == Act2EndTick)
        {
            _localNeedleSort = 1.0f;
            _whiteGridPulse = 0.55f;
            _edgeDrivePulse = 0.95f;
            _castRingProgress = 0f;
            _castRingOrigin = bossCenter;
            pulseBossCast(1.0f);

            for (int i = 0; i < MaxNeedles; i++)
            {
                if (_needles[i].Active && _needles[i].ColorMode == 1)
                    _needles[i].Active = false;
            }

            if (!Main.dedServ)
            {
                PulseCamera(bossCenter, 11.0f, 18f, 14);
                ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(235, 36, 78), 0.14f, 2, 16, bossCenter);
                StarVesselArenaSystem.TriggerChoreographyPixelSort(
                    bossCenter,
                    strength: 0.92f,
                    angle: -0.35f,
                    threshold: 0.14f,
                    streakLength: 0.18f,
                    decay: 0.18f,
                    bridgeDurationTicks: 22
                );
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.10f, Volume = 0.72f }, bossCenter);
            }
        }

        if (tick < Act1EndTick)
            RunAct1_FastRisingWings(tick, pulseBossCast);
        else if (tick < Act2EndTick)
            RunAct2_GravityFallAndWhiteAssault(tick, pulseBossCast);
        else
            RunAct3_FlanksAndDoubleWhiteCenter(tick);

        UpdateNeedles(bossCenter);
    }

    /// <summary>Акт 1: Откат плотности на комфортный уровень v8 (0.28f, 2 пары) при 2x скорости.</summary>
    private void RunAct1_FastRisingWings(int tick, Action<float> pulseBossCast)
    {
        float density = _phase.DensityMult * (1f + _orbs.BonusProjectileCount * 0.10f);
        _spawnAccum += 0.27f * density;

        float speed = 6.4f * _orbs.ProjectileSpeedMult * _phase.SpeedMult;

        while (_spawnAccum >= 1f)
        {
            _spawnAccum -= 1f;

            for (int p = 0; p < 2; p++)
            {
                bool golden = ShouldRollParryNeedle(15);
                byte mode = golden ? AxiomNeedleParryHelper.RollParryMode(ref _parryIssuedCounter, ref _healsSpawnedThisAttack, maxHealsPerAttack: 2, healEvery: 4) : (byte)0;

                float leftFrac = Main.rand.NextFloat(0.08f, 0.80f);
                Vector2 leftPos = Main.rand.NextBool(3, 4)
                    ? new Vector2(_arena.Left + 10f, MathHelper.Lerp(_arena.Top + 40f, _arena.Bottom - 70f, leftFrac))
                    : new Vector2(MathHelper.Lerp(_arena.Left + 24f, _arena.Left + _arena.Width * 0.30f, Main.rand.NextFloat()), _arena.Bottom - 10f);
                float leftAng = MathHelper.ToRadians(Main.rand.NextFloat(-54f, -34f));
                SpawnNeedle(leftPos, leftAng.ToRotationVector2() * (speed * (mode == 3 ? AxiomNeedleParryHelper.HealSpeedMult : 1f) * Main.rand.NextFloat(0.86f, 1.16f)),
                    mode, golden ? 50f : Main.rand.NextFloat(42f, 50f), golden ? 12.5f : 10.2f);

                float rightFrac = Main.rand.NextFloat(0.08f, 0.80f);
                Vector2 rightPos = Main.rand.NextBool(3, 4)
                    ? new Vector2(_arena.Right - 10f, MathHelper.Lerp(_arena.Top + 40f, _arena.Bottom - 70f, rightFrac))
                    : new Vector2(MathHelper.Lerp(_arena.Right - _arena.Width * 0.30f, _arena.Right - 24f, Main.rand.NextFloat()), _arena.Bottom - 10f);
                float rightAng = MathHelper.ToRadians(Main.rand.NextFloat(-146f, -126f));
                SpawnNeedle(rightPos, rightAng.ToRotationVector2() * (speed * Main.rand.NextFloat(0.86f, 1.16f)),
                    0, Main.rand.NextFloat(42f, 50f), 10.2f);
            }

            if (tick % 8 == 0)
            {
                float cx = MathHelper.Lerp(_arena.Left + _arena.Width * 0.24f, _arena.Right - _arena.Width * 0.24f, Main.rand.NextFloat());
                float ang = -MathHelper.PiOver2 + Main.rand.NextFloat(-0.14f, 0.14f);
                SpawnNeedle(new Vector2(cx, _arena.Bottom - 8f), ang.ToRotationVector2() * (speed * 0.92f), 0, 44f, 10f);
                pulseBossCast(0.28f);
            }
        }
    }

    private void RunAct2_GravityFallAndWhiteAssault(int tick, Action<float> pulseBossCast)
    {
        bool wave2 = tick >= Act2Wave2StartTick;
        bool whiteSubWave = tick >= Act2WhiteStartTick;

        float waveDensityMult = wave2 ? 1.40f : 1.00f;
        if (whiteSubWave)
            waveDensityMult *= 0.85f;

        // Откат базовой плотности до комфортного уровня v8 (0.62f)
        float spawnRatePerTick = 0.62f * waveDensityMult * _phase.DensityMult * (1f + _orbs.BonusProjectileCount * 0.10f);
        _spawnAccum += spawnRatePerTick;

        float maxFall = (wave2 ? 14.8f : 11.4f) * _orbs.ProjectileSpeedMult * _phase.SpeedMult;
        float grav = wave2 ? 0.34f : 0.25f;

        while (_spawnAccum >= 1f)
        {
            _spawnAccum -= 1f;
            bool golden = ShouldRollParryNeedle(18);
            byte mode = golden ? AxiomNeedleParryHelper.RollParryMode(ref _parryIssuedCounter, ref _healsSpawnedThisAttack, maxHealsPerAttack: 2, healEvery: 4) : (byte)0;
            bool isHeal = mode == AxiomNeedleParryHelper.ColorModeParryHeal;
            float hSpd = isHeal ? AxiomNeedleParryHelper.HealSpeedMult : 1f;

            float x = Main.rand.NextFloat(_arena.Left + 24f, _arena.Right - 24f);
            Vector2 startVel = new Vector2(Main.rand.NextFloat(-0.6f, 0.6f), Main.rand.NextFloat(1.8f, 3.8f)) * hSpd;
            SpawnNeedle(
                new Vector2(x, _arena.Top + 6f),
                startVel,
                mode,
                lengthPx: golden ? 52f : 44f,
                widthPx: golden ? 12.5f : 10.2f,
                heat: wave2 ? 0.90f : 0.45f,
                gravityY: grav * (isHeal ? AxiomNeedleParryHelper.HealGravityMult : 1f) * Main.rand.NextFloat(0.88f, 1.14f),
                maxFallSpeed: maxFall * hSpd * Main.rand.NextFloat(0.88f, 1.15f)
            );
        }

        if (whiteSubWave && tick % Math.Max(3, (int)(4 * _orbs.AttackCadenceMult)) == 0)
        {
            float whiteSpeed = 16.2f * _orbs.ProjectileSpeedMult * _phase.SpeedMult;
            int burst = 2 + (_orbs.BonusProjectileCount >= 2 ? 1 : 0);

            for (int i = 0; i < burst; i++)
            {
                bool golden = ShouldRollParryNeedle(16);
                byte wMode = golden ? AxiomNeedleParryHelper.RollParryMode(ref _parryIssuedCounter, ref _healsSpawnedThisAttack, maxHealsPerAttack: 2, healEvery: 4) : (byte)1;
                Vector2 spawnPos = Main.rand.NextBool(3, 5)
                    ? new Vector2(MathHelper.Lerp(_arena.Center.X - 60f, _arena.Right - 10f, Main.rand.NextFloat()), _arena.Top + 6f)
                    : new Vector2(_arena.Right - 8f, MathHelper.Lerp(_arena.Top + 12f, _arena.Center.Y + 90f, Main.rand.NextFloat()));

                float ang = MathHelper.ToRadians(Main.rand.NextFloat(132f, 146f));
                Vector2 vel = ang.ToRotationVector2() * (whiteSpeed * Main.rand.NextFloat(0.90f, 1.14f));
                SpawnNeedle(spawnPos, vel * (wMode == 3 ? AxiomNeedleParryHelper.HealSpeedMult : 1f), wMode, golden ? 52f : 48f, golden ? 12.5f : 10.5f, heat: 0.40f);
            }

            if (tick % 12 == 0)
                pulseBossCast(0.55f);
        }
    }

    /// <summary>
    /// Акт 3: Фланги + ЦЕНТР только с белыми иглами (x2 количество, 0.60x скорость, без красных!).
    /// </summary>
    private void RunAct3_FlanksAndDoubleWhiteCenter(int tick)
    {
        if (tick > Act3SpawnEndTick)
            return;

        if (tick % 4 != 0)
            return;

        float thirdW = _arena.Width / 3f;
        float leftFlankEnd = _arena.Left + thirdW;
        float rightFlankStart = _arena.Right - thirdW;

        float flankDownSpd = 11.4f * _orbs.ProjectileSpeedMult * _phase.SpeedMult;
        float flankUpSpd   = 11.8f * _orbs.ProjectileSpeedMult * _phase.SpeedMult;
        float centerWhiteUpSpd = flankUpSpd * 0.60f;

        for (int k = 0; k < 2; k++)
        {
            float lxRed = Main.rand.NextFloat(_arena.Left + 18f, leftFlankEnd - 8f);
            SpawnNeedle(new Vector2(lxRed, _arena.Top + 6f), new Vector2(Main.rand.NextFloat(-0.3f, 0.3f), flankDownSpd), 0, 46f, 10.5f, heat: 0.78f);

            float lxWhite = Main.rand.NextFloat(_arena.Left + 18f, leftFlankEnd - 8f);
            SpawnNeedle(new Vector2(lxWhite, _arena.Bottom - 6f), new Vector2(Main.rand.NextFloat(-0.3f, 0.3f), -flankUpSpd), 1, 46f, 10.5f, heat: 0.35f);

            float rxRed = Main.rand.NextFloat(rightFlankStart + 8f, _arena.Right - 18f);
            SpawnNeedle(new Vector2(rxRed, _arena.Top + 6f), new Vector2(Main.rand.NextFloat(-0.3f, 0.3f), flankDownSpd), 0, 46f, 10.5f, heat: 0.78f);

            float rxWhite = Main.rand.NextFloat(rightFlankStart + 8f, _arena.Right - 18f);
            SpawnNeedle(new Vector2(rxWhite, _arena.Bottom - 6f), new Vector2(Main.rand.NextFloat(-0.3f, 0.3f), -flankUpSpd), 1, 46f, 10.5f, heat: 0.35f);
        }

        // В центре только белые (x2 -> 4 за волну) + редкие золотые, без красных
        for (int w = 0; w < 4; w++)
        {
            bool golden = ShouldRollParryNeedle(14);
            byte cMode = golden ? AxiomNeedleParryHelper.RollParryMode(ref _parryIssuedCounter, ref _healsSpawnedThisAttack, maxHealsPerAttack: 2, healEvery: 4) : (byte)1;
            float cx = Main.rand.NextFloat(leftFlankEnd + 10f, rightFlankStart - 10f);
            float spdVar = centerWhiteUpSpd * (cMode == 3 ? AxiomNeedleParryHelper.HealSpeedMult : 1f) * Main.rand.NextFloat(0.90f, 1.12f);
            SpawnNeedle(
                new Vector2(cx, _arena.Bottom - 6f),
                new Vector2(Main.rand.NextFloat(-0.22f, 0.22f), -spdVar),
                cMode,
                golden ? 50f : 44f,
                golden ? 12.2f : 10.2f,
                heat: 0.22f
            );
        }
    }

    private void UpdateNeedles(Vector2 bossCenter)
    {
        for (int i = 0; i < MaxNeedles; i++)
        {
            if (!_needles[i].Active)
                continue;

            ref Needle n = ref _needles[i];

            if (n.Parried)
            {
                n.ParriedAge++;
                Vector2 toBoss = bossCenter - n.Position;
                if (toBoss.LengthSquared() <= 40f * 40f || n.ParriedAge >= 32)
                {
                    n.Active = false;
                    continue;
                }
                Vector2 dir = toBoss.SafeNormalize(-Vector2.UnitY);
                n.Position += dir * 40f;
                n.Rotation = dir.ToRotation();
                continue;
            }

            if (n.GravityY > 0.001f)
            {
                n.Velocity.Y = Math.Min(n.MaxFallSpeed, n.Velocity.Y + n.GravityY);
                if (n.Velocity.LengthSquared() > 0.25f)
                    n.Rotation = n.Rotation.AngleLerp(n.Velocity.ToRotation(), 0.22f);
            }

            n.Position += n.Velocity;

            if (n.Position.X < _arena.Left - 85f
                || n.Position.X > _arena.Right + 85f
                || n.Position.Y < _arena.Top - 95f
                || n.Position.Y > _arena.Bottom + 85f)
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

    private void SpawnNeedle(
        Vector2 pos,
        Vector2 velocity,
        byte colorMode,
        float lengthPx,
        float widthPx,
        float heat = 0.25f,
        float gravityY = 0f,
        float maxFallSpeed = 14f)
    {
        for (int i = 0; i < MaxNeedles; i++)
        {
            if (_needles[i].Active)
                continue;

            _needles[i] = new Needle
            {
                Active = true,
                Position = pos,
                Velocity = velocity,
                Rotation = velocity.ToRotation(),
                GravityY = gravityY,
                MaxFallSpeed = maxFallSpeed,
                LengthPx = lengthPx,
                WidthPx = widthPx,
                ColorMode = colorMode,
                Parried = false,
                ParriedAge = 0,
                Seed01 = Main.rand.NextFloat(),
                Heat01 = heat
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
        if (player.immune || player.creativeGodMode || player.dead)
            return;

        for (int i = 0; i < MaxNeedles; i++)
        {
            if (!_needles[i].Active || _needles[i].Parried)
                continue;

            Needle n = _needles[i];
            float reach = n.LengthPx * 0.55f + greenHitboxRadius + 56f;
            if (MathF.Abs(player.Center.X - n.Position.X) > reach && MathF.Abs(prevCenter.X - n.Position.X) > reach)
                continue;
            if (MathF.Abs(player.Center.Y - n.Position.Y) > reach && MathF.Abs(prevCenter.Y - n.Position.Y) > reach)
                continue;

            if (SweptCircleHitsRotatedNeedle(prevCenter, player.Center, greenHitboxRadius, in n))
            {
                PlayerDeathReason reason = (uint)_bossNpcIndex < Main.maxNPCs
                    ? PlayerDeathReason.ByNPC(_bossNpcIndex)
                    : PlayerDeathReason.ByOther(0);
                player.Hurt(reason, _damage, hitDirection: 0, dodgeable: false);
                return;
            }
        }
    }

    private static bool SweptCircleHitsRotatedNeedle(Vector2 segA, Vector2 segB, float radius, in Needle n)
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

    private void TriggerSubtleBeat(Vector2 origin, float shakeStrength, float sortStrength, float streak, int bridgeTicks)
    {
        if (Main.dedServ)
            return;

        PulseCamera(origin, shakeStrength, 18f, 15);
        StarVesselArenaSystem.TriggerChoreographyPixelSort(
            origin,
            strength: sortStrength,
            angle: MathHelper.PiOver2,
            threshold: 0.20f,
            streakLength: streak,
            decay: 0.17f,
            bridgeDurationTicks: bridgeTicks
        );
        SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.35f, Volume = 0.58f }, origin);
    }

    private static void PulseCamera(Vector2 origin, float strength, float cps, int frames)
    {
        Main.instance.CameraModifiers.Add(new PunchCameraModifier(
            origin,
            Main.rand.NextVector2Unit(),
            strength,
            cps,
            frames,
            2400f,
            "ZeroAxiomNeedleBeat"
        ));
    }

    public void DrawUnderlay(SpriteBatch sb)
    {
        // Драйвовые кинетические спидлайны, меняющие направление по ходу актов!
        float flowDir = _currentTick < Act1EndTick ? -MathHelper.PiOver2 : MathHelper.PiOver2;
        float flowInt = _currentTick < Act1EndTick ? 0.55f : (_currentTick >= Act2Wave2StartTick ? 0.92f : 0.72f);
        float flowSpd = _currentTick >= Act2Wave2StartTick ? 1.45f : 1.0f;
        EffectDrawing.DrawArenaDirectionalSpeedlines(sb, _arena, flowDir, flowInt,
            new Color(235, 32, 72), new Color(255, 224, 234), flowSpd, edgeBiased: true);

        // Пульсирующая краевая аура энергии
        float ambientPulse = 0.24f + 0.12f * MathF.Sin(Main.GlobalTimeWrappedHourly * 6f);
        EffectDrawing.DrawArenaEdgePulseGlow(sb, _arena, new Color(245, 32, 74), Math.Max(ambientPulse, _edgeDrivePulse));

        if (_whiteGridPulse > 0.005f)
            EffectDrawing.DrawWhitePulseGrid(sb, _arena, _whiteGridPulse);

        if (_castRingProgress < 1f)
            EffectDrawing.DrawBossCastShockRing(sb, _castRingOrigin, _castRingProgress, new Color(255, 72, 112), 280f);

        if (_centerZoneAlpha > 0.01f)
        {
            float thirdW = _arena.Width / 3f;
            float x1 = _arena.Left + thirdW - Main.screenPosition.X;
            float x2 = _arena.Right - thirdW - Main.screenPosition.X;
            float yTop = _arena.Top - Main.screenPosition.Y;
            float yBot = _arena.Bottom - Main.screenPosition.Y;
            Color guide = EffectDrawing.Emission(new Color(220, 240, 255), 0.38f * _centerZoneAlpha);
            EffectDrawing.DrawCrispLine(sb, new Vector2(x1, yTop), new Vector2(x1, yBot), 1.8f, guide);
            EffectDrawing.DrawCrispLine(sb, new Vector2(x2, yTop), new Vector2(x2, yBot), 1.8f, guide);
        }
    }

    public void DrawHazards(SpriteBatch sb)
    {
        bool shaderBatch = EffectDrawing.BeginAxiomNeedleBatch(sb, _localNeedleSort);
        for (int i = 0; i < MaxNeedles; i++)
        {
            if (!_needles[i].Active)
                continue;

            Needle n = _needles[i];
            float alpha = n.Parried ? Math.Clamp(1f - n.ParriedAge / 32f, 0f, 1f) : 1f;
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

        for (int i = 0; i < MaxNeedles; i++)
        {
            if (!_needles[i].Active || !AxiomNeedleParryHelper.IsParryableMode(_needles[i].ColorMode) || _needles[i].Parried)
                continue;

            AxiomNeedleParryHelper.DrawParryMarker(sb, _needles[i].ColorMode, _needles[i].Position, 1f);
        }
    }
}
