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
/// Пост-атаковый выброс The Zero Axiom после каждой обычной атаки:
/// ТОЛЬКО расширяющиеся кольца плазменных игл (круговые стены полностью убраны!).
/// </summary>
public sealed class AxiomInterludeBurst
{
    private struct BurstNeedle
    {
        public bool Active;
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

    private struct PendingRing
    {
        public bool Active;
        public int DelayTicks;
        public int WaveIdx;
        public float BaseAngle;
    }

    private const int MaxNeedles = 200;
    private const int MaxPendingRings = 8;

    private readonly BurstNeedle[] _needles = new BurstNeedle[MaxNeedles];
    private readonly PendingRing[] _pending = new PendingRing[MaxPendingRings];

    private Rectangle _arena;
    private int _damage;
    private int _bossNpcIndex;
    private float _speedMult = 1f;
    private bool _phase2Palette;
    private float _chainFlashProgress = 1f;
    private Vector2 _chainFlashOrigin;

    public void Clear()
    {
        for (int i = 0; i < MaxNeedles; i++) _needles[i].Active = false;
        for (int i = 0; i < MaxPendingRings; i++) _pending[i].Active = false;
        _chainFlashProgress = 1f;
    }

    public void Trigger(Vector2 bossOrigin, Rectangle arena, StarBossOrbProfile orbs, AxiomPhaseTuning phase, int baseDamage, int bossNpcIndex, int sequenceIndex)
    {
        _arena = arena;
        _damage = baseDamage;
        _bossNpcIndex = bossNpcIndex;
        _speedMult = orbs.ProjectileSpeedMult * phase.SpeedMult;
        _phase2Palette = phase.Phase >= AxiomBossPhase.Phase2;
        _chainFlashProgress = 0f;
        _chainFlashOrigin = bossOrigin;

        float baseAngle = Main.rand.NextFloat(0f, MathHelper.TwoPi);
        int ringCount = phase.Phase >= AxiomBossPhase.Phase2 ? 3 : 2;

        for (int r = 0; r < ringCount; r++)
            QueueRing(r * 13, r, baseAngle + r * 0.22f);
    }

    private void QueueRing(int delay, int waveIdx, float baseAngle)
    {
        for (int i = 0; i < MaxPendingRings; i++)
        {
            if (_pending[i].Active)
                continue;

            _pending[i] = new PendingRing
            {
                Active = true,
                DelayTicks = delay,
                WaveIdx = waveIdx,
                BaseAngle = baseAngle
            };
            return;
        }
    }

    public void Update(Rectangle liveArena, Vector2 bossCenter)
    {
        _arena = liveArena;

        if (_chainFlashProgress < 1f)
            _chainFlashProgress = Math.Min(1f, _chainFlashProgress + 0.048f);

        for (int i = 0; i < MaxPendingRings; i++)
        {
            if (!_pending[i].Active)
                continue;

            if (_pending[i].DelayTicks > 0)
            {
                _pending[i].DelayTicks--;
                continue;
            }

            PendingRing ring = _pending[i];
            _pending[i].Active = false;
            SpawnNeedleRing(bossCenter, ring.BaseAngle, ring.WaveIdx);
        }

        for (int i = 0; i < MaxNeedles; i++)
        {
            if (!_needles[i].Active)
                continue;

            ref BurstNeedle n = ref _needles[i];
            if (n.Parried)
            {
                n.ParriedAge++;
                Vector2 toBoss = bossCenter - n.Position;
                if (toBoss.LengthSquared() <= 42f * 42f || n.ParriedAge >= 28)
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
            if (n.Position.X < _arena.Left - 90f
                || n.Position.X > _arena.Right + 90f
                || n.Position.Y < _arena.Top - 90f
                || n.Position.Y > _arena.Bottom + 90f)
            {
                n.Active = false;
            }
        }
    }

    private void SpawnNeedleRing(Vector2 origin, float baseAngle, int waveIdx)
    {
        const int count = 16;
        float step = MathHelper.TwoPi / count;
        float spd = (10.2f + waveIdx * 1.15f) * _speedMult;
        int goldSlotA = (waveIdx * 5) % count;
        int goldSlotB = (goldSlotA + count / 2) % count;

        for (int k = 0; k < count; k++)
        {
            float ang = baseAngle + k * step;
            Vector2 dir = ang.ToRotationVector2();
            bool gold = (k == goldSlotA || k == goldSlotB);
            byte mode = gold ? (byte)2 : ((waveIdx % 2 == 1 && k % 2 == 0) ? (byte)1 : (byte)0);

            for (int i = 0; i < MaxNeedles; i++)
            {
                if (_needles[i].Active)
                    continue;
                _needles[i] = new BurstNeedle
                {
                    Active = true,
                    Position = origin + dir * 24f,
                    Velocity = dir * spd,
                    Rotation = ang,
                    LengthPx = gold ? 50f : 42f,
                    WidthPx = gold ? 12.2f : 9.8f,
                    ColorMode = mode,
                    Parried = false,
                    ParriedAge = 0,
                    Seed01 = Main.rand.NextFloat()
                };
                break;
            }
        }

        if (!Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item12 with { Pitch = 0.25f + waveIdx * 0.12f, Volume = 0.42f }, origin);
    }

    public bool TryParry(Player player, Vector2 prevCenter, Vector2 curCenter, float parryRadius, out StarParryResult result)
    {
        for (int i = 0; i < MaxNeedles; i++)
        {
            if (!_needles[i].Active || _needles[i].ColorMode != 2 || _needles[i].Parried)
                continue;

            float catchR = parryRadius + 24f;
            if (StarVesselPlayer.DistancePointToSegmentSq(_needles[i].Position, prevCenter, curCenter) <= catchR * catchR)
            {
                _needles[i].Parried = true;
                _needles[i].ParriedAge = 0;
                result = new StarParryResult(true, _needles[i].Position, GaugeGain: 1, DamageScale: 1.0f);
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

            BurstNeedle n = _needles[i];
            float reach = n.LengthPx * 0.55f + greenHitboxRadius + 50f;
            if (MathF.Abs(player.Center.X - n.Position.X) > reach && MathF.Abs(prevCenter.X - n.Position.X) > reach)
                continue;
            if (MathF.Abs(player.Center.Y - n.Position.Y) > reach && MathF.Abs(prevCenter.Y - n.Position.Y) > reach)
                continue;

            float halfLen = n.LengthPx * 0.38f;
            float halfWid = n.WidthPx * 0.32f;
            float rSq = greenHitboxRadius * greenHitboxRadius;
            float dist = Vector2.Distance(prevCenter, player.Center);
            int steps = Math.Max(1, (int)MathF.Ceiling(dist / Math.Max(3f, greenHitboxRadius)));
            float cos = MathF.Cos(-n.Rotation);
            float sin = MathF.Sin(-n.Rotation);

            for (int k = 0; k <= steps; k++)
            {
                Vector2 p = Vector2.Lerp(prevCenter, player.Center, k / (float)steps) - n.Position;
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
        if (_chainFlashProgress < 1f)
            EffectDrawing.DrawAttackChainFlash(sb, _chainFlashOrigin, _chainFlashProgress, _phase2Palette ? new Color(46, 212, 255) : new Color(255, 68, 108));
    }

    public void DrawHazards(SpriteBatch sb)
    {
        bool anyNeedles = false;
        for (int i = 0; i < MaxNeedles; i++)
        {
            if (_needles[i].Active) { anyNeedles = true; break; }
        }
        if (!anyNeedles)
            return;

        bool shaderBatch = EffectDrawing.BeginAxiomNeedleBatch(sb, localNeedleSort01: 0f, phase2Palette: _phase2Palette);
        for (int i = 0; i < MaxNeedles; i++)
        {
            if (!_needles[i].Active)
                continue;

            BurstNeedle n = _needles[i];
            float alpha = n.Parried ? Math.Clamp(1f - n.ParriedAge / 28f, 0f, 1f) : 1f;
            EffectDrawing.DrawAxiomSculptedNeedle(sb, n.Position, n.Rotation, n.LengthPx, n.WidthPx, n.ColorMode, 0.72f, n.Seed01, alpha, shaderBatch, _phase2Palette);
        }
        EffectDrawing.EndAxiomNeedleBatch(sb, shaderBatch);

        for (int i = 0; i < MaxNeedles; i++)
        {
            if (!_needles[i].Active || _needles[i].ColorMode != 2 || _needles[i].Parried)
                continue;

            EffectDrawing.DrawParrySpikeMarker(sb, _needles[i].Position, 1f);
        }
    }
}
