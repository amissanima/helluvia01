#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;

namespace helluvia01.Content.Mechanics.Accessories;

/// <summary>World-space Verlet spine with a pinned shoulder and a soft, back-biased rest pose.</summary>
internal sealed class VeilCloth
{
    internal Vector2[] Points { get; private set; } = Array.Empty<Vector2>();
    private Vector2[] previous = Array.Empty<Vector2>();
    private float lastGravity;

    internal static Vector2 Anchor(Player p, WeepingVeilVisualProfile cfg) =>
        p.MountedCenter + new Vector2(-p.direction * cfg.AnchorX, cfg.AnchorY * p.gravDir);

    internal void Update(Player p, WeepingVeilVisualProfile cfg)
    {
        Vector2 anchor = Anchor(p, cfg);
        int segments = Math.Clamp(cfg.Segments, 4, 48);
        float length = Math.Max(0.5f, cfg.SegmentLength);
        if (Points.Length != segments + 1 || lastGravity != p.gravDir ||
            Vector2.DistanceSquared(Points[0], anchor) > cfg.ResetDistance * cfg.ResetDistance)
        {
            Points = new Vector2[segments + 1]; previous = new Vector2[segments + 1];
            Vector2 down = new Vector2(-p.direction * 0.23f, p.gravDir).SafeNormalize(Vector2.UnitY);
            for (int i = 0; i <= segments; i++) Points[i] = previous[i] = anchor + down * (i * length);
        }
        lastGravity = p.gravDir;
        float time = Main.GameUpdateCount / 60f;
        float back = -p.direction;
        // Keep a grounded veil from hanging through the floor. The rest-pose pull
        // guides the free end backward instead of compressing it into the feet.
        bool grounded = Math.Abs(p.velocity.Y) < 0.05f && !p.mount.Active;
        float ground = p.gravDir > 0f ? p.Bottom.Y - 3f : p.Top.Y + 3f;
        for (int i = 1; i <= segments; i++)
        {
            float t = i / (float)segments;
            Vector2 current = Points[i];
            Vector2 velocity = (current - previous[i]) * cfg.Drag;
            if (velocity.LengthSquared() > 64f) velocity = velocity.SafeNormalize(Vector2.Zero) * 8f;
            previous[i] = current;
            float flutter = MathF.Sin(time * 4.1f - t * 5.3f + p.whoAmI * 0.91f);
            Vector2 rest = anchor + new Vector2(back * (5f + (grounded ? 36f : 14f) * t), p.gravDir * length * i * (grounded ? 0.58f : 0.90f));
            Vector2 softRest = (rest - current) * (0.008f + (1f - t) * 0.012f);
            Points[i] = current + velocity + new Vector2(back * cfg.Wind + flutter * cfg.Wind * t,
                p.gravDir * cfg.Gravity) + softRest;
        }
        // Pinned shoulder. Constraints preserve length instead of stretching with sprint speed.
        for (int k = 0; k < Math.Clamp(cfg.ConstraintIterations, 1, 12); k++)
        {
            Points[0] = anchor;
            for (int i = 0; i < segments; i++)
            {
                Vector2 delta = Points[i + 1] - Points[i];
                float dist = delta.Length();
                if (dist < 0.0001f) { Points[i + 1] = Points[i] + new Vector2(0f, p.gravDir * length); continue; }
                Vector2 correction = delta * ((dist - length) / dist);
                if (i == 0) Points[i + 1] -= correction;
                else { Points[i] += correction * 0.5f; Points[i + 1] -= correction * 0.5f; }
            }
            if (grounded)
                for (int i = 1; i <= segments; i++)
                {
                    Vector2 point = Points[i];
                    if ((point.Y - ground) * p.gravDir > 0f) point.Y = ground;
                    Points[i] = point;
                }
        }
        // A final anchored forward projection prevents runaway elongation during
        // very fast Calamity movement, dashes, and reversals. Cap each link at 105%.
        Points[0] = anchor;
        float maxLength = length * 1.05f;
        for (int i = 0; i < segments; i++)
        {
            Vector2 delta = Points[i + 1] - Points[i];
            float dist = delta.Length();
            if (dist > maxLength) Points[i + 1] = Points[i] + delta * (maxLength / dist);
            if (grounded)
            {
                Vector2 point = Points[i + 1];
                if ((point.Y - ground) * p.gravDir > 0f) point.Y = ground;
                Points[i + 1] = point;
            }
        }
    }
}
