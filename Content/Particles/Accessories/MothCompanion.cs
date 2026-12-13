#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using helluvia01.Content.Mechanics.Accessories;

namespace helluvia01.Content.Particles.Accessories;

/// <summary>Client-only reusable fluttering companion. World-space state, no projectile slots.</summary>
internal sealed class MothCompanion
{
    private readonly float seed;
    private readonly int index;
    private float clock, flap, rest;
    private int idleTicks, diveTicks, diveDuration;
    private Vector2 diveStart, diveGoal, previousPlayer, velocity;
    private bool initialized;
    private Vector2[]? pollen;
    private int pollenHead, pollenTimer, pollenFilled;
    internal int PollenFilled => pollenFilled;
    internal Vector2 PollenAt(int age) => pollen![(pollenHead - 1 - age + pollen!.Length) % pollen.Length];
    internal Vector2 Position { get; private set; }
    internal float Rotation { get; private set; }
    internal float Flap => flap;
    internal float Rest => rest;
    internal bool Diving => diveTicks > 0;

    internal MothCompanion(int index, int owner)
    { this.index = index; seed = index * 2.71f + owner * 0.618f; }

    internal void Dive(Vector2 point, int duration)
    {
        if (!initialized) return;
        diveStart = Position; diveGoal = point;
        diveDuration = Math.Max(1, duration); diveTicks = diveDuration;
    }

    internal void Update(Player player, MothVisualProfile cfg)
    {
        Vector2 center = player.Center;
        clock += 1f / 60f;
        int count = Math.Clamp(cfg.PollenCount, 1, 16);
        if (pollen == null || pollen.Length != count)
        { pollen = new Vector2[count]; pollenHead = pollenTimer = pollenFilled = 0; }
        if (!initialized || Vector2.DistanceSquared(previousPlayer, center) > cfg.TeleportDistance * cfg.TeleportDistance ||
            Vector2.DistanceSquared(Position, center) > cfg.TeleportDistance * cfg.TeleportDistance * 4f)
        {
            initialized = true; Position = center + new Vector2(index == 0 ? -26f : 26f, -23f * player.gravDir);
            velocity = Vector2.Zero; rest = 0f; diveTicks = 0; idleTicks = 0; pollenHead = pollenTimer = pollenFilled = 0;
        }
        previousPlayer = center;
        bool idle = player.velocity.LengthSquared() < 0.09f && player.itemAnimation == 0 && !player.mount.Active;
        idleTicks = idle ? idleTicks + 1 : 0;
        bool perch = idleTicks > cfg.PerchDelay + index * 35 && !Diving;
        float phase = clock * 1.65f + seed;
        Vector2 orbit = new(
            MathF.Sin(phase) * cfg.FollowRadius + MathF.Sin(clock * 2.73f + seed) * 7f,
            (-22f + MathF.Cos(phase * 0.79f + seed) * 15f + MathF.Sin(clock * 3.2f + seed) * 4f) * player.gravDir);
        Vector2 goal = center + orbit - player.velocity * (2.1f + index * 0.35f);
        Vector2 perchGoal = center + new Vector2((index == 0 ? -6f : 6f) * player.direction, (-player.height * 0.5f - 3f) * player.gravDir);
        if (perch) goal = perchGoal;
        if (Diving)
        {
            float t = (diveDuration - diveTicks + 1f) / diveDuration;
            Vector2 delta = diveGoal - diveStart;
            Vector2 normal = delta.SafeNormalize(Vector2.UnitX).RotatedBy(MathHelper.PiOver2);
            goal = Vector2.Lerp(diveStart, diveGoal, MathHelper.SmoothStep(0f, 1f, t)) + normal * (MathF.Sin(MathHelper.Pi * t) * (index == 0 ? 13f : -13f));
            Vector2 old = Position; Position = goal; velocity = Position - old;
            diveTicks--;
        }
        else
        {
            Vector2 pull = (goal - Position) * cfg.Acceleration;
            velocity = (velocity + pull) * cfg.Drag;
            float speed = velocity.Length();
            if (speed > cfg.MaxSpeed) velocity *= cfg.MaxSpeed / speed;
            Position += velocity;
        }
        bool landed = perch && Vector2.DistanceSquared(Position, perchGoal) < 9f;
        if (landed) { Position = perchGoal; velocity *= 0.25f; }
        rest = MathHelper.Lerp(rest, landed ? 1f : 0f, 0.15f);
        float targetAngle = landed ? (player.gravDir < 0 ? MathHelper.Pi : 0f) :
            velocity.LengthSquared() > 0.09f ? velocity.ToRotation() + MathHelper.PiOver2 : Rotation;
        Rotation += MathHelper.WrapAngle(targetAngle - Rotation) * 0.16f;
        if (++pollenTimer >= Math.Max(1, cfg.PollenSampleInterval))
        {
            pollenTimer = 0;
            if (!landed && velocity.LengthSquared() > 0.15f)
            {
                pollen[pollenHead] = Position; pollenHead = (pollenHead + 1) % pollen.Length;
                pollenFilled = Math.Min(pollenFilled + 1, pollen.Length);
            }
            else pollenFilled = 0;
        }
        flap = (flap + MathHelper.TwoPi * cfg.FlutterFrequency * (Diving ? 1.28f : 1f) / 60f) % MathHelper.TwoPi;
    }
}
