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
/// АТАКА 7 — 3D Z-Depth Parabolic Fountain -> High-Speed Sky Needle Barrage:
///  • Axiom опускается ниже — прямо в СЕРЕДИНУ экрана на глубине Z (прекрасно виден в центре 3D-шахты!).
///  • Количество игл увеличено на +15% (wavesPerTick 0.110f вместо 0.095f).
///  • Из середины экрана босс выпускает веера плазменных игл по 3D-параболе вперёд по оси Z за верхний край ->
///    затем они стремительно обрушиваются на игрока сверху!
/// </summary>
public sealed class DepthParabolaBarrageAttack : IAxiomAttack
{
    private const int LaunchEndTick      = 420;
    private const int TotalDurationTicks = 525;

    private const float BossDepthZ = 2.05f;

    private struct DepthArcNeedle
    {
        public bool Active;
        public float X;
        public float Y;
        public float Z;
        public float Vx;
        public float Vy;
        public float Vz;
        public float GravityY;
        public float TargetDropNormX;
        public byte ColorMode;
        public float Seed01;
        public Vector2 PrevScreen;
        public bool HasPrev;
    }

    private struct FallingPlaneNeedle
    {
        public bool Active;
        public int DelayTicks;
        public Vector2 Position;
        public Vector2 Velocity;
        public float Rotation;
        public float LengthPx;
        public float WidthPx;
        public byte ColorMode;
        public bool Parried;
        public int ParriedAge;
        public float Seed01;
    }

    private const int MaxArcNeedles = 320;
    private const int MaxFallNeedles = 720;

    private readonly DepthArcNeedle[] _arcs = new DepthArcNeedle[MaxArcNeedles];
    private readonly FallingPlaneNeedle[] _falling = new FallingPlaneNeedle[MaxFallNeedles];
    private readonly int[] _zSortScratch = new int[MaxArcNeedles];

    private Rectangle _arena;
    private StarBossOrbProfile _orbs;
    private AxiomPhaseTuning _phase;
    private int _damage;
    private int _bossNpcIndex;

    private float _bossDepthScale = 1f;
    private float _depthTunnelAlpha;
    private float _arcSpawnAccum;
    private int _waveCounter;
    private int _parryRollCounter;
    private int _parryIssuedCounter;
    private int _healsSpawnedThisAttack;
    private float _topEdgeHeat;

    public bool IsFinished { get; private set; }
    public float BossDepthScale => _bossDepthScale;

    public void Begin(Rectangle arena, StarBossOrbProfile orbs, AxiomPhaseTuning phase, int baseDamage, int bossNpcIndex)
    {
        Clear();
        _arena = arena;
        _orbs = orbs;
        _phase = phase;
        _damage = baseDamage;
        _bossNpcIndex = bossNpcIndex;
        _bossDepthScale = 1f;
        IsFinished = false;
    }

    public void Clear()
    {
        for (int i = 0; i < MaxArcNeedles; i++)
            _arcs[i].Active = false;
        for (int i = 0; i < MaxFallNeedles; i++)
            _falling[i].Active = false;
        _bossDepthScale = 1f;
        _depthTunnelAlpha = 0f;
        _arcSpawnAccum = 0f;
        _waveCounter = 0;
        _parryRollCounter = 0;
        _parryIssuedCounter = 0;
        _healsSpawnedThisAttack = 0;
        _topEdgeHeat = 0f;
        IsFinished = false;
    }

    // Босс встаёт чётко в СЕРЕДИНУ экрана, чтобы его было прекрасно видно!
    public Vector2 ResolveBossTargetPosition(int tick, Rectangle liveArena) =>
        liveArena.Center.ToVector2();

    private Vector2 ResolveVanishingPoint() =>
        _arena.Center.ToVector2();

    public void Update(int tick, Rectangle liveArena, Player target, Vector2 bossCenter, Action<float> pulseBossCast)
    {
        _arena = liveArena;

        if (tick >= TotalDurationTicks)
        {
            Clear();
            IsFinished = true;
            return;
        }

        bool inDeepZ = tick < TotalDurationTicks - 34;
        // 0.56x масштаб в глубине Z — чёткое ощущение дистанции и при этом прекрасно читаемый силуэт в центре экрана!
        _bossDepthScale = MathHelper.Lerp(_bossDepthScale, inDeepZ ? 0.56f : 1.0f, 0.14f);
        _depthTunnelAlpha = MathHelper.Lerp(_depthTunnelAlpha, inDeepZ ? 1f : 0f, 0.12f);
        if (_topEdgeHeat > 0f)
            _topEdgeHeat = Math.Max(0f, _topEdgeHeat - 0.04f);

        if (tick >= 16 && tick <= LaunchEndTick)
        {
            // +15% больше игл (0.110f вместо 0.095f)
            float wavesPerTick = 0.110f * _phase.DensityMult * (1f + _orbs.BonusProjectileCount * 0.08f);
            _arcSpawnAccum += wavesPerTick;

            while (_arcSpawnAccum >= 1f)
            {
                _arcSpawnAccum -= 1f;
                _waveCounter++;
                pulseBossCast(0.68f);

                int needlesInSalvo = 5 + (_orbs.BonusProjectileCount >= 2 ? 1 : 0);
                float focusNorm = (_waveCounter % 3 == 0)
                    ? Math.Clamp((target.Center.X - _arena.Left) / Math.Max(1f, (float)_arena.Width), 0.14f, 0.86f)
                    : 0.5f;
                float spreadSpan = (_waveCounter % 3 == 0) ? 0.44f : 0.90f;

                for (int k = 0; k < needlesInSalvo; k++)
                {
                    float frac = needlesInSalvo == 1 ? 0f : (k / (float)(needlesInSalvo - 1)) - 0.5f;
                    float dropNormX = Math.Clamp(focusNorm + frac * spreadSpan + Main.rand.NextFloat(-0.05f, 0.05f), 0.04f, 0.96f);

                    bool golden = ShouldRollParryNeedle(16);
                    byte mode = golden ? AxiomNeedleParryHelper.RollParryMode(ref _parryIssuedCounter, ref _healsSpawnedThisAttack, maxHealsPerAttack: 2, healEvery: 4) : (Main.rand.NextBool(4) ? (byte)1 : (byte)0);

                    // Выстрел из центра экрана высокой 3D-параболой вперёд по Z и вверх за потолок!
                    float spreadWorldX = (dropNormX - 0.5f) * (_arena.Width * 0.72f);
                    float vz = -Main.rand.NextFloat(0.050f, 0.064f) * _orbs.DepthApproachSpeedMult;
                    float estTicks = (BossDepthZ - 0.24f) / MathF.Abs(vz);
                    float vx = spreadWorldX / Math.Max(14f, estTicks);
                    float vy = -Main.rand.NextFloat(22.5f, 29.0f);

                    SpawnArcNeedle(
                        startX: Main.rand.NextFloat(-20f, 20f),
                        startY: -20f,
                        startZ: BossDepthZ,
                        vx: vx,
                        vy: vy,
                        vz: vz,
                        gravityY: 0.28f,
                        targetDropNormX: dropNormX,
                        colorMode: mode
                    );
                }

                if (_waveCounter % 2 == 0 && !Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item12 with { Pitch = 0.35f, Volume = 0.34f }, bossCenter);
            }
        }

        Vector2 vanishing = ResolveVanishingPoint();
        for (int i = 0; i < MaxArcNeedles; i++)
        {
            if (!_arcs[i].Active)
                continue;

            ref DepthArcNeedle a = ref _arcs[i];
            float safeZPrev = Math.Max(0.20f, a.Z);
            a.PrevScreen = vanishing + new Vector2(a.X, a.Y) / safeZPrev;
            a.HasPrev = true;

            a.Vy += a.GravityY;
            a.X += a.Vx;
            a.Y += a.Vy;
            a.Z += a.Vz;

            Vector2 projected = vanishing + new Vector2(a.X, a.Y) / Math.Max(0.18f, a.Z);

            bool exitedOverTop = projected.Y < _arena.Top - 55f && a.Z < 1.35f;
            bool passedCamera = a.Z <= 0.22f;

            if (exitedOverTop || passedCamera)
            {
                QueueFastRainFromArc(in a);
                a.Active = false;
            }
        }

        for (int i = 0; i < MaxFallNeedles; i++)
        {
            if (!_falling[i].Active)
                continue;

            ref FallingPlaneNeedle f = ref _falling[i];

            if (f.DelayTicks > 0)
            {
                f.DelayTicks--;
                if (f.DelayTicks == 0)
                    _topEdgeHeat = Math.Min(1f, _topEdgeHeat + 0.14f);
                continue;
            }

            if (f.Parried)
            {
                f.ParriedAge++;
                Vector2 toBoss = bossCenter - f.Position;
                if (toBoss.LengthSquared() <= 44f * 44f || f.ParriedAge >= 30)
                {
                    f.Active = false;
                    continue;
                }
                Vector2 dir = toBoss.SafeNormalize(-Vector2.UnitY);
                f.Position += dir * 44f;
                f.Rotation = dir.ToRotation();
                continue;
            }

            f.Position += f.Velocity;

            if (f.Position.Y > _arena.Bottom + 75f
                || f.Position.X < _arena.Left - 80f
                || f.Position.X > _arena.Right + 80f)
            {
                f.Active = false;
            }
        }
    }

    private void QueueFastRainFromArc(in DepthArcNeedle arc)
    {
        float fallSpeed = 16.4f * _orbs.ProjectileSpeedMult * _phase.SpeedMult;
        float baseX = _arena.Left + arc.TargetDropNormX * _arena.Width;

        for (int c = 0; c < 2; c++)
        {
            float dropX = Math.Clamp(baseX + (c == 0 ? 0f : Main.rand.NextFloat(-68f, 68f)), _arena.Left + 22f, _arena.Right - 22f);
            byte mode = (c == 0) ? arc.ColorMode : (Main.rand.NextBool(4) ? (byte)1 : (byte)0);
            float ang = MathHelper.PiOver2 + Main.rand.NextFloat(-0.07f, 0.07f);
            float spd = fallSpeed * (mode == 3 ? AxiomNeedleParryHelper.HealSpeedMult : 1f) * Main.rand.NextFloat(0.88f, 1.22f);

            SpawnFallingNeedle(
                delayTicks: 10 + c * 7 + Main.rand.Next(0, 6),
                pos: new Vector2(dropX, _arena.Top - 16f),
                vel: ang.ToRotationVector2() * spd,
                colorMode: mode,
                lengthPx: AxiomNeedleParryHelper.IsParryableMode(mode) ? 52f : Main.rand.NextFloat(44f, 54f),
                widthPx: AxiomNeedleParryHelper.IsParryableMode(mode) ? 12.6f : 10.2f
            );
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

    private void SpawnArcNeedle(float startX, float startY, float startZ, float vx, float vy, float vz, float gravityY, float targetDropNormX, byte colorMode)
    {
        for (int i = 0; i < MaxArcNeedles; i++)
        {
            if (_arcs[i].Active)
                continue;

            _arcs[i] = new DepthArcNeedle
            {
                Active = true,
                X = startX,
                Y = startY,
                Z = startZ,
                Vx = vx,
                Vy = vy,
                Vz = vz,
                GravityY = gravityY,
                TargetDropNormX = targetDropNormX,
                ColorMode = colorMode,
                Seed01 = Main.rand.NextFloat(),
                HasPrev = false
            };
            return;
        }
    }

    private void SpawnFallingNeedle(int delayTicks, Vector2 pos, Vector2 vel, byte colorMode, float lengthPx, float widthPx)
    {
        for (int i = 0; i < MaxFallNeedles; i++)
        {
            if (_falling[i].Active)
                continue;

            _falling[i] = new FallingPlaneNeedle
            {
                Active = true,
                DelayTicks = delayTicks,
                Position = pos,
                Velocity = vel,
                Rotation = vel.ToRotation(),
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
        for (int i = 0; i < MaxFallNeedles; i++)
        {
            if (!_falling[i].Active || _falling[i].DelayTicks > 0 || !AxiomNeedleParryHelper.IsParryableMode(_falling[i].ColorMode) || _falling[i].Parried)
                continue;

            float catchR = parryRadius + 26f;
            if (StarVesselPlayer.DistancePointToSegmentSq(_falling[i].Position, prevCenter, curCenter) <= catchR * catchR)
            {
                _falling[i].Parried = true;
                _falling[i].ParriedAge = 0;
                result = AxiomNeedleParryHelper.CreateParryResult(_falling[i].ColorMode, _falling[i].Position, 1.0f);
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

        for (int i = 0; i < MaxFallNeedles; i++)
        {
            if (!_falling[i].Active || _falling[i].DelayTicks > 0 || _falling[i].Parried)
                continue;

            FallingPlaneNeedle f = _falling[i];
            float reach = f.LengthPx * 0.55f + greenHitboxRadius + 56f;
            if (MathF.Abs(player.Center.X - f.Position.X) > reach && MathF.Abs(prevCenter.X - f.Position.X) > reach)
                continue;
            if (MathF.Abs(player.Center.Y - f.Position.Y) > reach && MathF.Abs(prevCenter.Y - f.Position.Y) > reach)
                continue;

            if (SweptCircleHitsNeedle(prevCenter, player.Center, greenHitboxRadius, in f))
            {
                PlayerDeathReason reason = (uint)_bossNpcIndex < Main.maxNPCs
                    ? PlayerDeathReason.ByNPC(_bossNpcIndex)
                    : PlayerDeathReason.ByOther(0);
                player.Hurt(reason, _damage, hitDirection: 0, dodgeable: false);
                return;
            }
        }
    }

    private static bool SweptCircleHitsNeedle(Vector2 segA, Vector2 segB, float radius, in FallingPlaneNeedle n)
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
        if (_depthTunnelAlpha > 0.01f)
        {
            Vector2 vanScreen = ResolveVanishingPoint() - Main.screenPosition;
            float time = Main.GlobalTimeWrappedHourly;

            for (int r = 0; r < 5; r++)
            {
                float cyc = (time * 0.65f + r * 0.2f) % 1f;
                float z = MathHelper.Lerp(2.3f, 0.45f, cyc);
                float scale = 1f / z;
                Vector2 half = new Vector2(_arena.Width * 0.25f, _arena.Height * 0.25f) * scale;
                float ringA = MathF.Sin(cyc * MathHelper.Pi) * 0.22f * _depthTunnelAlpha;
                EffectDrawing.DrawCrispRectOutline(sb, vanScreen, half, 0f, 1.35f, EffectDrawing.Emission(new Color(235, 36, 76), ringA));
            }
        }

        EffectDrawing.DrawArenaDirectionalSpeedlines(
            sb,
            _arena,
            directionRad: MathHelper.PiOver2,
            intensity01: 0.72f,
            primaryTint: new Color(242, 34, 76),
            accentTint: new Color(255, 212, 224),
            speedScale: 1.65f,
            edgeBiased: true
        );

        if (_topEdgeHeat > 0.02f)
        {
            Texture2D bloom = EffectDrawing.SoftBloomCircle;
            Vector2 topMid = new Vector2(_arena.Center.X, _arena.Top) - Main.screenPosition;
            sb.Draw(bloom, topMid, null, EffectDrawing.Emission(new Color(255, 58, 96), 0.34f * _topEdgeHeat),
                0f, bloom.Size() * 0.5f, new Vector2((_arena.Width * 1.05f) / bloom.Width, 140f / bloom.Height), SpriteEffects.None, 0f);
        }

        DrawDepthArcNeedles(sb);
    }

    private void DrawDepthArcNeedles(SpriteBatch sb)
    {
        int count = 0;
        for (int i = 0; i < MaxArcNeedles; i++)
        {
            if (_arcs[i].Active)
                _zSortScratch[count++] = i;
        }
        if (count == 0)
            return;

        for (int i = 1; i < count; i++)
        {
            int idx = _zSortScratch[i];
            float keyZ = _arcs[idx].Z;
            int j = i - 1;
            while (j >= 0 && _arcs[_zSortScratch[j]].Z < keyZ)
            {
                _zSortScratch[j + 1] = _zSortScratch[j];
                j--;
            }
            _zSortScratch[j + 1] = idx;
        }

        Vector2 vanishing = ResolveVanishingPoint();
        bool shaderBatch = EffectDrawing.BeginAxiomNeedleBatch(sb, localNeedleSort01: 0f);

        for (int k = 0; k < count; k++)
        {
            ref readonly DepthArcNeedle a = ref _arcs[_zSortScratch[k]];
            float safeZ = Math.Max(0.20f, a.Z);
            float scale = 1f / safeZ;
            Vector2 worldProj = vanishing + new Vector2(a.X, a.Y) * scale;

            float rot = a.HasPrev && Vector2.DistanceSquared(worldProj, a.PrevScreen) > 1f
                ? (worldProj - a.PrevScreen).ToRotation()
                : -MathHelper.PiOver2;

            float depthFade = MathHelper.Lerp(0.38f, 0.85f, Math.Clamp((BossDepthZ - safeZ) / (BossDepthZ - 0.5f), 0f, 1f));
            float nearFade = safeZ < 0.36f ? Math.Clamp((safeZ - 0.20f) / 0.16f, 0f, 1f) : 1f;
            float alpha = depthFade * nearFade;

            float len = Math.Clamp(44f * scale, 16f, 118f);
            float wid = Math.Clamp(9.5f * scale, 4f, 26f);

            EffectDrawing.DrawAxiomSculptedNeedle(
                sb,
                worldProj,
                rot,
                len,
                wid,
                a.ColorMode,
                heat01: 0.45f,
                a.Seed01,
                alpha,
                shaderBatch
            );
        }

        EffectDrawing.EndAxiomNeedleBatch(sb, shaderBatch);
    }

    public void DrawHazards(SpriteBatch sb)
    {
        bool shaderBatch = EffectDrawing.BeginAxiomNeedleBatch(sb, localNeedleSort01: 0f);
        for (int i = 0; i < MaxFallNeedles; i++)
        {
            if (!_falling[i].Active || _falling[i].DelayTicks > 0)
                continue;

            FallingPlaneNeedle f = _falling[i];
            float alpha = f.Parried ? Math.Clamp(1f - f.ParriedAge / 30f, 0f, 1f) : 1f;
            EffectDrawing.DrawAxiomSculptedNeedle(
                sb,
                f.Position,
                f.Rotation,
                f.LengthPx,
                f.WidthPx,
                f.ColorMode,
                heat01: 0.72f,
                f.Seed01,
                alpha,
                shaderBatch
            );
        }
        EffectDrawing.EndAxiomNeedleBatch(sb, shaderBatch);

        for (int i = 0; i < MaxFallNeedles; i++)
        {
            if (!_falling[i].Active || _falling[i].DelayTicks > 0 || !AxiomNeedleParryHelper.IsParryableMode(_falling[i].ColorMode) || _falling[i].Parried)
                continue;

            AxiomNeedleParryHelper.DrawParryMarker(sb, _falling[i].ColorMode, _falling[i].Position, 1f);
        }
    }
}
