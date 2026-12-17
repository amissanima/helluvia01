#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;

namespace helluvia01.Content.Mechanics.Accessories;

/// <summary>Inertial angular-chain cloth with pinned shoulder, gravity-biased rest and length-preserving links.</summary>
internal sealed class WardrobeCapeCloth
{
    private const float RestAngle = .19f;
    private const float MaxBackAngle = .83f;
    private const float MaxFrontAngle = .12f;
    private const float AngularSpring = .10f;
    private const float AngularDamping = .80f;
    private const float SpeedInfluence = .035f;
    private const float TurnInertia = .027f;
    private const float Flutter = .032f;
    internal Vector2[] Points { get; private set; } = Array.Empty<Vector2>();
    private float[] angles = Array.Empty<float>(), angularVelocity = Array.Empty<float>();
    private Vector2 lastAnchor, lastVelocity;
    private float gravity;
    private int direction;
    internal void Update(Player p, WeepingVeilVisualProfile cfg)
    {
        Vector2 anchor = p.MountedCenter + new Vector2(-p.direction * cfg.AnchorX, p.gravDir * cfg.AnchorY);
        int n = Math.Clamp(cfg.Segments, 4, 48);
        bool reset = angles.Length != n || gravity != p.gravDir || direction != p.direction ||
            Vector2.DistanceSquared(lastAnchor, anchor) > cfg.ResetDistance * cfg.ResetDistance;
        if (reset)
        {
            Points = new Vector2[n + 1]; angles = new float[n]; angularVelocity = new float[n];
            Array.Fill(angles, RestAngle); lastVelocity = p.velocity;
        }
        direction = p.direction; gravity = p.gravDir; lastAnchor = anchor;
        float back = -p.direction;
        float speed = Math.Abs(p.velocity.X);
        float accel = MathHelper.Clamp((p.velocity.X - lastVelocity.X) * p.direction, -5f, 5f);
        lastVelocity = p.velocity;
        bool grounded = Math.Abs(p.velocity.Y) < .05f && !p.mount.Active;
        float target = MathHelper.Clamp(RestAngle + speed * SpeedInfluence + accel * TurnInertia +
            MathHelper.Clamp(-p.velocity.Y * p.gravDir * .012f, -.10f, .10f), .04f, MaxBackAngle);
        float time = Main.GameUpdateCount / 60f;
        for (int i = 0; i < n; i++)
        {
            float u = (i + 1f) / n;
            float desired = MathHelper.Lerp(RestAngle, target, .35f + .65f * u) +
                Flutter * u * MathF.Sin(time * 4f - u * 5f + p.whoAmI);
            float neighbor = i == 0 ? desired : angles[i - 1];
            angularVelocity[i] = (angularVelocity[i] + (desired - angles[i]) * AngularSpring +
                (neighbor - angles[i]) * .075f) * AngularDamping;
            angles[i] = MathHelper.Clamp(angles[i] + angularVelocity[i], -MaxFrontAngle, MaxBackAngle);
        }
        // On the ground preserve the overall shape and shorten the chain only enough to clear the floor.
        float length = Math.Max(.5f, cfg.SegmentLength);
        float drop = 0f;
        for (int i = 0; i < n; i++) drop += MathF.Cos(angles[i]) * length;
        if (grounded)
        {
            float ground = p.gravDir > 0f ? p.Bottom.Y - 2f : p.Top.Y + 2f;
            // Hem width contributes to the lowest visible corner when the fabric is tilted.
            float hemAllowance = cfg.ClothWidth * .5f * Math.Abs(MathF.Sin(angles[n - 1]));
            float clearance = Math.Max(8f, (ground - anchor.Y) * p.gravDir - hemAllowance);
            length *= Math.Min(1f, clearance / Math.Max(1f, drop));
        }
        Points[0] = anchor;
        for (int i = 0; i < n; i++)
            Points[i + 1] = Points[i] + new Vector2(back * MathF.Sin(angles[i]), p.gravDir * MathF.Cos(angles[i])) * length;
    }
}
