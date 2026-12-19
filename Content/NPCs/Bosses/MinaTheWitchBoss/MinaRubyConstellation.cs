#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Graphics.CameraModifiers;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

public sealed partial class MinaAmuletWardOrbProjectile
{
    private const float HeartRadius = 3f;
    private const int ThreadTicks = 56;
    private struct Node
    {
        public Vector2 Goal;
        public int Parent;
        public float Phase, Distance, LinkStart, LinkEnd, PullAt, Duration;
    }
    private Node[]? _nodes;
    private bool StarsArmed => Scattered && Age >= BreakAt + 48;

    private void ShakeRuby(float power) =>
        Main.instance.CameraModifiers.Add(new PunchCameraModifier(_fracture, _aim.ToRotationVector2(),
            power, 14f, 15, 2500f, "MinaRuby"));

    private Node[] EnsureNodes()
    {
        if (_nodes != null) return _nodes;
        Node[] nodes = new Node[StarCount];
        for (int i = 0; i < StarCount; i++)
        {
            float phase = i * 2.399963f + Projectile.identity * 0.27f;
            float radius = MathF.Sqrt((i + 0.5f) / StarCount);
            Vector2 point = _from + phase.ToRotationVector2() * _to * radius;
            nodes[i] = new Node { Goal = point, Phase = phase, Distance = Vector2.Distance(point, _fracture) };
        }
        Array.Sort(nodes, (a, b) => a.Distance.CompareTo(b.Distance));
        float far = Math.Max(1f, nodes[^1].Distance);
        // Each branch can only attach to a nearer node. The fracture is the root.
        for (int i = 0; i < nodes.Length; i++)
        {
            ref Node n = ref nodes[i];
            n.Parent = -1;
            float best = n.Distance;
            for (int j = 0; j < i; j++)
            {
                float edge = Vector2.Distance(n.Goal, nodes[j].Goal);
                if (edge >= best || nodes[j].Distance > n.Distance * 0.91f) continue;
                best = edge;
                n.Parent = j;
            }
            n.LinkStart = n.Parent < 0 ? 0f : nodes[n.Parent].LinkEnd;
            n.LinkEnd = ThreadTicks * n.Distance / far;
            float rank = i / (float)(StarCount - 1);
            n.PullAt = ThreadTicks + 82f * (1f - rank);
            n.Duration = 20f + 53f * rank;
        }
        return _nodes = nodes;
    }

    private static float Unit(float t) => Math.Clamp(t, 0f, 1f);
    private static float Pull(Node n, float recall) => Unit((recall - n.PullAt) / n.Duration);

    private Vector2 StarPoint(Node n, float age)
    {
        float launch = Unit(age / (31f + 11f * MathF.Abs(MathF.Sin(n.Phase))));
        float outwards = 1f - MathF.Pow(1f - launch, 3f);
        float t = Pull(n, age - (GatherAt - BreakAt));
        float fall = MathF.Pow(t, 2.45f);
        Vector2 drift = (n.Phase + age * 0.018f).ToRotationVector2() * 12f;
        Vector2 offset = n.Goal + drift - _fracture;
        float twist = MathF.Sin(n.Phase) * (0.25f * (1f - launch) + 0.72f * t * t);
        return _fracture + offset.RotatedBy(twist) * (outwards * (1f - fall));
    }

    private bool TouchesStar(Rectangle box)
    {
        Vector2 min = box.TopLeft(), max = min + box.Size();
        foreach (Node n in EnsureNodes())
        {
            if (Pull(n, Age - GatherAt) >= 1f) continue;
            Vector2 p = StarPoint(n, Age - BreakAt);
            if (Vector2.DistanceSquared(p, Vector2.Clamp(p, min, max)) <= HeartRadius * HeartRadius)
                return true;
        }
        return false;
    }

    private static void Ring(SpriteBatch sb, Vector2 pos, float diameter, float ratio, float angle, Color color, float alpha)
    {
        Texture2D ring = EffectDrawing.SoftShockwaveRing;
        sb.Draw(ring, pos, null, EffectDrawing.Emission(color, alpha), angle, ring.Size() * 0.5f,
            new Vector2(diameter / ring.Width, ratio * diameter / ring.Height), SpriteEffects.None, 0f);
    }

    private static void DrawCorona(SpriteBatch sb, Vector2 p, float radius, float time, float alpha)
    {
        Ring(sb, p, radius * 2.9f, 0.43f, time * 1.4f, Ruby, alpha);
        Ring(sb, p, radius * 2.45f, 0.59f, -time * 1.8f, Color.White, alpha * 0.76f);
        for (int i = 0; i < 3; i++)
        {
            float a = time * 3.8f + i * MathHelper.TwoPi / 3f;
            Vector2 offset = new Vector2(MathF.Cos(a), 0.43f * MathF.Sin(a)).RotatedBy(time * 1.4f);
            EffectDrawing.DrawSharpCrossFlare(p + offset * radius * 1.37f, a, 0.16f, 22f, 3f,
                Blood, Ruby, Color.White, alpha);
        }
    }

    private void DrawRupture(SpriteBatch sb, Vector2 p, int age, float gathered)
    {
        float time = Main.GlobalTimeWrappedHourly;
        float flash = 1f - Unit(age / 36f);
        float pulse = 0.5f + 0.5f * MathF.Sin(time * 6f);
        float radius = 21f + pulse * 3f + 16f * gathered;
        Texture2D glow = EffectDrawing.SoftBloomCircle;
        sb.Draw(glow, p, null, EffectDrawing.Emission(Ruby, 0.62f + 0.28f * pulse), 0f,
            glow.Size() * 0.5f, (128f + 180f * gathered + 370f * flash) / glow.Width, SpriteEffects.None, 0f);
        if (age < 52)
        {
            for (int i = 0; i < 4; i++)
            {
                float t = Unit((age - i * 4f) / 36f);
                if (t <= 0f || t >= 1f) continue;
                Ring(sb, p, 70f + (1f - MathF.Pow(1f - t, 3f)) * (890f - i * 104f),
                    0.73f + i * 0.06f, i * 1.3f, i % 2 == 0 ? Ruby : Color.White, 1f - t);
            }
            for (int i = 0; i < 28; i++)
            {
                Vector2 d = (i * 2.399963f).ToRotationVector2();
                float t = Unit(age / (28f + i % 8 * 3f));
                Vector2 tip = p + d * (36f + (1f - (1f - t) * (1f - t)) * (210f + i % 6 * 62f));
                Vector2 cut = d.RotatedBy(i + age * 0.12f) * (34f * (1f - t));
                MinaTheWitchBoss.Stroke(sb, tip, tip + cut, 5f, new Color(255, 18, 39, 0) * (1f - t));
                MinaTheWitchBoss.Stroke(sb, tip, tip + cut * 0.78f, 1.6f, new Color(255, 220, 229, 0) * (1f - t));
            }
        }
        EffectDrawing.DrawSolarPlanetSphere(sb, _fracture, radius * 1.45f, gathered, 1.5f,
            Color.Black, Color.Lerp(Blood, Ruby, gathered), Color.Lerp(Blood, Color.White, gathered), 1f);
        DrawCorona(sb, p, radius, time, 0.92f);
        EffectDrawing.DrawSharpCrossFlare(p, 0.08f, 0.16f, 72f + 435f * flash + 170f * gathered,
            6f + 21f * flash + 8f * gathered, Blood, Ruby, Color.White, 0.90f, 0.49f);
    }

    private static void DrawFilament(SpriteBatch sb, Vector2 a, Vector2 b, float reach, float phase, float alpha)
    {
        Vector2 d = b - a;
        if (reach <= 0f || d.LengthSquared() < 4f || alpha < 0.01f) return;
        Vector2 side = new Vector2(-d.Y, d.X).SafeNormalize(Vector2.UnitY);
        float time = Main.GlobalTimeWrappedHourly;
        float beat = (time * 1.8f + phase) % 1f;
        Vector2 last = a;
        for (int j = 1; j <= 12; j++)
        {
            float t = j * reach / 12f;
            float flicker = MathF.Sin(phase + time * 7f + t * 9f);
            float wave = MathF.Sin(t * MathHelper.Pi) * (6f * flicker + 2f * MathF.Sin(t * 23f - time * 14f));
            Vector2 next = a + d * t + side * wave;
            float spark = MathF.Max(0f, 1f - 8f * MathF.Abs(t - beat));
            MinaTheWitchBoss.Stroke(sb, last, next, 4.1f + spark, new Color(235, 27, 62, 0) * (0.38f * alpha));
            MinaTheWitchBoss.Stroke(sb, last, next, 1.2f + spark * 1.4f,
                new Color(255, 234, 243, 0) * ((0.78f + 0.20f * flicker + spark * 0.4f) * alpha));
            last = next;
        }
        if (reach < 1f) EffectDrawing.DrawSharpCrossFlare(last, d.ToRotation(), 0.16f, 29f, 4f, Blood, Ruby, Color.White, alpha);
    }

    private void DrawConstellation(SpriteBatch sb)
    {
        int age = Age - BreakAt, recall = Age - GatherAt;
        Node[] nodes = EnsureNodes();
        Vector2 origin = _fracture - Main.screenPosition;
        Span<Vector2> points = stackalloc Vector2[StarCount];
        int collected = 0;
        for (int i = 0; i < StarCount; i++)
        {
            Node n = nodes[i];
            points[i] = StarPoint(n, age) - Main.screenPosition;
            float t = Pull(n, recall);
            if (t >= 1f) { collected++; continue; }
            if (recall > 0)
            {
                Vector2 a = n.Parent < 0 ? origin : points[n.Parent];
                float reach = Unit((recall - n.LinkStart) / Math.Max(1f, n.LinkEnd - n.LinkStart));
                DrawFilament(sb, a, points[i], reach, n.Phase, 1f - t * t);
            }
        }
        DrawRupture(sb, origin, age, collected / (float)StarCount);
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        for (int i = 0; i < StarCount; i++)
        {
            Node n = nodes[i];
            float t = Pull(n, recall);
            if (t >= 1f) continue;
            Vector2 p = points[i];
            float pulse = 0.5f + 0.5f * MathF.Sin(age * (0.085f + i % 4 * 0.019f) + n.Phase);
            if (t > 0f)
            {
                Vector2 prev = StarPoint(n, age - 1f) - Main.screenPosition;
                MinaTheWitchBoss.Stroke(sb, prev, p, 3f, new Color(255, 94, 117, 0) * t);
                MinaTheWitchBoss.Stroke(sb, prev, p, 1.2f, new Color(255, 235, 244, 0) * t);
            }
            sb.Draw(bloom, p, null, EffectDrawing.Emission(Ruby, 0.32f + 0.19f * pulse), 0f,
                bloom.Size() * 0.5f, (23f + pulse * 16f) / bloom.Width, SpriteEffects.None, 0f);
            EffectDrawing.DrawSharpCrossFlare(p, n.Phase * 0.07f, 0.15f, 22f + pulse * 32f,
                3.2f + pulse * 2.7f, Blood, Ruby, Color.White, 0.65f + pulse * 0.35f, 0.69f);
        }
    }
}
