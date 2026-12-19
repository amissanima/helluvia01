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
            n.LinkEnd = Math.Clamp(MathF.Round(ThreadTicks * (n.Distance / far)), 1f, ThreadTicks);
            float best = n.Distance;
            for (int j = 0; j < i; j++)
            {
                float edge = Vector2.Distance(n.Goal, nodes[j].Goal);
                if (edge >= best || nodes[j].Distance > n.Distance * 0.91f ||
                    nodes[j].LinkEnd >= n.LinkEnd) continue;
                best = edge;
                n.Parent = j;
            }
            n.LinkStart = n.Parent < 0 ? 0f : nodes[n.Parent].LinkEnd;
            float rank = i / (float)(StarCount - 1);
            n.PullAt = ThreadTicks + 82f * (1f - rank);
            n.Duration = 20f + 53f * rank;
        }
        return _nodes = nodes;
    }

    private static float Unit(float t) => Math.Clamp(t, 0f, 1f);
    private static float Pull(Node n, float recall) => Unit((recall - n.PullAt) / n.Duration);

    internal float IrisRadius(float far)
    {
        // Keep the entire sky dark while the threads travel out.
        float recall = Age - GatherAt;
        float full = far * 1.06f;
        if (recall <= ThreadTicks) return full;

        // Use the same eased travel as each star, with a short trailing edge.
        float remaining = 0f, outer = 0f;
        foreach (Node n in EnsureNodes())
        {
            remaining += Remaining(n, recall - 6f);
            Vector2 delta = (StarPoint(n, Age - BreakAt) - _fracture) * Main.GameViewMatrix.Zoom;
            outer = Math.Max(outer, delta.Length());
        }
        float cover = remaining / StarCount;
        return Math.Min(full, Math.Max(full * cover, outer * 1.06f + 56f * cover));
    }

    private static float Remaining(Node n, float recall) =>
        1f - MathF.Pow(Pull(n, recall), 2.45f);

    private Vector2 StarPoint(Node n, float age)
    {
        float launch = Unit(age / (31f + 11f * MathF.Abs(MathF.Sin(n.Phase))));
        float outwards = 1f - MathF.Pow(1f - launch, 3f);
        float t = Pull(n, age - (GatherAt - BreakAt));
        float remaining = Remaining(n, age - (GatherAt - BreakAt));
        Vector2 drift = (n.Phase + age * 0.018f).ToRotationVector2() * 12f;
        Vector2 offset = n.Goal + drift - _fracture;
        float twist = MathF.Sin(n.Phase) * (0.25f * (1f - launch) + 0.72f * t * t);
        return _fracture + offset.RotatedBy(twist) * (outwards * remaining);
    }

    private bool TouchesStar(Rectangle box)
    {
        if (Age >= GatherAt && InsideRefuge(box.Center.ToVector2())) return false;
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

    private void DrawInhale(SpriteBatch sb, Vector2 origin, float strength)
    {
        EffectDrawing.DrawVortexSuctionArms(sb: sb, centerScreen: origin,
            time: strength * 4f, armCount: 7, outerRadiusPx: 560f - 220f * strength,
            innerRadiusPx: 48f, twistRadians: 1.8f, maxThicknessPx: 6f,
            darkColor: Blood, glowColor: Ruby, coreColor: Pearl, opacity: strength * 0.67f);

        Texture2D beam = MinaScenePass.RubyRay();
        for (int i = 0; i < 64; i++)
        {
            float t = (strength * 1.34f + i * 0.618034f) % 1f;
            float angle = i * 2.399963f + t * 0.16f;
            float distance = 46f + (1f - t * t) * (310f + i % 8 * 39f);
            Vector2 head = origin + angle.ToRotationVector2() * distance;
            float fade = strength * MathF.Sin(t * MathHelper.Pi);
            sb.Draw(beam, head, null, EffectDrawing.Emission(i % 3 == 0 ? Ruby : Pearl, fade),
                angle - 0.12f, new Vector2(0f, beam.Height * 0.5f),
                new Vector2((42f + t * 180f) / beam.Width, (4f + i % 5 * 3f) / beam.Height),
                SpriteEffects.None, 0f);
        }
    }

    private void DrawRubyRelease(SpriteBatch sb, Vector2 origin, int age)
    {
        float t = Unit(age / (float)(DockAt - BlastAt));
        float fade = (1f - t) * (1f - t);
        float span = (new Vector2(Main.screenWidth, Main.screenHeight) / Main.GameViewMatrix.Zoom).Length();
        Texture2D ray = MinaScenePass.RubyRay();
        Vector2 pivot = new(0f, ray.Height * 0.5f);
        for (int layer = 0; layer < 3; layer++)
        {
            int count = 54 + 31 * layer;
            Color tint = layer == 0 ? Ruby : layer == 1 ? new Color(255, 76, 103) : Pearl;
            float width = layer == 0 ? 296f : layer == 1 ? 89f : 21f;
            for (int i = 0; i < count; i++)
            {
                float seed = i * 7.31f + layer * 3.4f;
                float depth = 0.74f + 0.26f * MathF.Sin(seed);
                float angle = (i + 0.32f * MathF.Cos(seed)) * MathHelper.TwoPi / count + layer * 0.23f;
                float distance = RefugeRadius + depth * (layer * 22f + t * t * (280f + layer * 340f));
                float length = span * (0.84f + 0.82f * t) * depth;
                Vector2 start = origin + angle.ToRotationVector2() * distance;
                sb.Draw(ray, start, null, EffectDrawing.Emission(tint, fade * depth * 0.88f),
                    angle, pivot, new Vector2(length / ray.Width, width * depth / ray.Height),
                    SpriteEffects.None, 0f);
            }
        }
        EffectDrawing.DrawExactHazardRing(sb, _fracture, RefugeRadius, 6f,
            Projectile.rotation, 1f - t, true, Blood, Ruby, Pearl);
    }

    private void DrawRupture(SpriteBatch sb, Vector2 p, int age, float gathered)
    {
        float time = Main.GlobalTimeWrappedHourly;
        float flash = 1f - Unit(age / 47f);
        float rise = Unit((Age - GatherAt) / (float)Gather);
        float power = rise * rise;
        float beat = (age / 48f + 0.85f * power) % 1f;
        float envelope = (1f - beat) * (1f - beat);
        float waveSize = 146f + 332f * power;
        for (int orbit = 0; orbit < 3; orbit++)
        {
            float t = (beat + orbit / 3f) % 1f;
            float angle = time * (orbit == 1 ? -1.12f : 0.82f) + orbit * MathHelper.Pi / 3f;
            float diameter = 41f + (1f - MathF.Pow(1f - t, 1.6f)) * waveSize;
            float depth = 0.36f + 0.28f * (0.5f + 0.5f * MathF.Sin(time * 1.85f + orbit * 2f));
            float opacity = MathF.Pow(1f - t, 1.45f);
            Ring(sb, p, diameter, depth, angle, Ruby, 0.75f * opacity);
            Ring(sb, p, diameter * 0.85f, depth, angle, Color.White, 0.46f * opacity);
            EngraveWave(sb, p, diameter, depth, angle, opacity, age, orbit, false);
        }
        float pulse = MathF.Pow(envelope, 2f);
        float radius = 17f + pulse * 16f + 16f * gathered;
        Texture2D glow = EffectDrawing.SoftBloomCircle;
        sb.Draw(glow, p, null, EffectDrawing.Emission(Ruby, 0.24f + 0.74f * pulse), 0f,
            glow.Size() * 0.5f, (104f + 168f * pulse + 180f * gathered + 370f * flash) / glow.Width, SpriteEffects.None, 0f);
        sb.Draw(glow, p, null, EffectDrawing.Emission(Ruby, envelope * (0.55f + 0.42f * power)),
            0f, glow.Size() * 0.5f, (195f + beat * 142f + 520f * power) / glow.Width, SpriteEffects.None, 0f);
        sb.Draw(glow, p, null, EffectDrawing.Emission(Color.White, 0.42f * envelope),
            0f, glow.Size() * 0.5f, (64f + 122f * power) / glow.Width, SpriteEffects.None, 0f);
        if (age < 68)
        {
            float screen = (new Vector2(Main.screenWidth, Main.screenHeight) / Main.GameViewMatrix.Zoom).Length();
            for (int i = 0; i < 4; i++)
            {
                float t = Unit((age - i * 5f) / 52f);
                if (t <= 0f || t >= 1f) continue;
                float diameter = 74f + (1f - MathF.Pow(1f - t, 2.45f)) * screen * (1.12f - i * 0.095f);
                float fade = 1f - MathHelper.SmoothStep(0f, 1f, t);
                Ring(sb, p, diameter, 0.90f + i * 0.03f, i * 1.3f, i % 2 == 0 ? Ruby : Color.White, 0.64f * fade);
                Ring(sb, p, diameter * 0.958f, 0.90f + i * 0.03f, i * 1.3f, Ruby, 0.25f * fade);
                EngraveWave(sb, p, diameter, 0.90f + i * 0.03f, i * 1.3f, fade, age, i, true);
            }
            if (age < 30)
            {
                EffectDrawing.DrawSphericalLightningCage(sb, p, 46f + age * 5.8f, time * 6f, 3f,
                    frontHalf: true, darkColor: Blood, glowColor: Ruby, coreColor: Color.White,
                    arcCount: 6, opacity: 1f - age / 30f, thicknessPx: 3.5f);
                EffectDrawing.DrawSharpCrossFlare(p, MathHelper.PiOver2, 0.17f, 670f * flash,
                    27f * flash, Blood, Ruby, Color.White, flash, 0.32f);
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
        DrawCorona(sb, p, radius, time, 0.83f);
        DrawAstrolabe(sb, p, age, 48f + 54f * power + 105f * flash, 0.63f + flash * 0.37f + power * 0.22f);
        if (Scattered)
        {
            float crest = 68f + 238f * (1f - envelope);
            Ring(sb, p, crest, 1f, 0f, Ruby, envelope);
            Ring(sb, p, crest * 0.89f, 1f, 0f, Color.White, 0.84f * envelope);
            sb.Draw(glow, p, null, EffectDrawing.Emission(Color.White, pulse), 0f,
                glow.Size() * 0.5f, (82f + 88f * pulse) / glow.Width, SpriteEffects.None, 0f);
            EffectDrawing.DrawSharpCrossFlare(p, MathHelper.PiOver2, 0.12f, 240f * pulse + 12f,
                18f * pulse + 2f, Blood, Ruby, Color.White, pulse, 0.42f);
        }
        if (Age >= BlastAt)
        {
            int release = Age - BlastAt;
            float t = Unit(release / 32f);
            float diameter = 2f * RefugeRadius / Front;
            EngraveWave(sb, p, diameter, 1f, 0f, 1f - t, release, 0, true);
            float front = diameter + 1420f * (1f - MathF.Pow(1f - t, 2.2f));
            Ring(sb, p, front, 1f, 0f, Pearl, 0.39f * (1f - t));
            EngraveWave(sb, p, front, 1f, 0f, 1f - t, release, 1, true);
        }
        EffectDrawing.DrawSharpCrossFlare(p, 0.08f, 0.16f, 72f + 435f * flash + 170f * gathered,
            6f + 21f * flash + 8f * gathered, Blood, Ruby, Color.White, 0.90f, 0.49f);
    }

    private static void DrawFilament(SpriteBatch sb, Vector2 a, Vector2 b, float reach, float phase, float alpha)
    {
        Vector2 d = b - a;
        float length = d.Length() * reach;
        if (length < 1f || alpha < 0.01f) return;
        Texture2D ribbon = EffectDrawing.SoftBeamRibbon;
        float angle = d.ToRotation();
        Vector2 origin = new(0f, ribbon.Height * 0.5f);
        float time = Main.GlobalTimeWrappedHourly;
        float shimmer = 0.92f + 0.08f * MathF.Sin(time * 4f + phase);
        void Layer(float width, Color color, float power)
        {
            sb.Draw(ribbon, a, null, EffectDrawing.Emission(color, power * alpha * shimmer),
                angle, origin, new Vector2(length / ribbon.Width, width / ribbon.Height), SpriteEffects.None, 0f);
        }
        Layer(21f, new Color(245, 48, 89), 0.17f);
        Layer(8f, new Color(255, 181, 204), 0.42f);
        Layer(3.4f, Color.White, 0.99f);
        float beat = (time * 0.83f + phase) % 1f;
        Vector2 glint = a + d * reach * beat;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        sb.Draw(bloom, glint, null, EffectDrawing.Emission(Color.White, 0.48f * alpha * MathF.Sin(beat * MathHelper.Pi)),
            angle, bloom.Size() * 0.5f, new Vector2(Math.Min(length, 86f) / bloom.Width, 8f / bloom.Height), SpriteEffects.None, 0f);
        if (reach < 1f)
            EffectDrawing.DrawSharpCrossFlare(a + d * reach, angle, 0.16f, 39f, 4f, Blood, Ruby, Color.White, alpha);
    }

    private bool InsideRefuge(Vector2 point) =>
        Vector2.DistanceSquared(point, _fracture) <= RefugeRadius * RefugeRadius;

    private void DrawRefuge(SpriteBatch sb, Vector2 origin, int recall)
    {
        float time = Main.GlobalTimeWrappedHourly;
        Vector2 center = new(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        Vector2 extent = (center - new Vector2(65f)) / Main.GameViewMatrix.Zoom;
        Vector2 offset = origin - center;
        float ratio = Math.Max(MathF.Abs(offset.X) / Math.Max(1f, extent.X),
            MathF.Abs(offset.Y) / Math.Max(1f, extent.Y));
        // Keep a direction cue on screen even if the player kites away before recall.
        if (ratio > 1f)
        {
            Vector2 hint = center + offset / ratio;
            Vector2 axis = offset.SafeNormalize(Vector2.UnitX);
            float pulse = 0.75f + 0.25f * MathF.Sin(time * 9f);
            for (int i = -1; i <= 1; i += 2)
                MinaTheWitchBoss.Stroke(sb, hint - axis.RotatedBy(i * 0.56f) * 18f, hint,
                    3f, new Color(255, 216, 228, 0) * pulse);
            EffectDrawing.DrawSharpCrossFlare(hint - axis * 26f, time, 0.15f, 41f, 5f,
                Blood, Ruby, Color.White, pulse);
        }
        if (recall < 0) return;
        float t = Unit(recall / (float)Gather);
        float alpha = 0.42f + 0.58f * Unit(recall / 18f);
        bool inside = InsideRefuge(Main.LocalPlayer.Center);
        Color rim = inside ? new Color(255, 224, 162) : new Color(255, 56, 92);
        EffectDrawing.DrawExactHazardRing(sb, _fracture, RefugeRadius, 5.5f, time * 0.85f,
            alpha, t > 0.80f, Blood, rim, Color.White);
        float countdown = RefugeRadius + 326f * (1f - t);
        EffectDrawing.DrawExactHazardRing(sb, _fracture, countdown, 2.6f, -time,
            alpha * (0.34f + 0.55f * t), false, Blood, Color.White, Ruby);
        for (int i = 0; i < 8; i++)
        {
            Vector2 dir = (time * 0.32f + i * MathHelper.PiOver4).ToRotationVector2();
            Vector2 tip = origin + dir * (RefugeRadius + 10f + 11f * (1f - (time * 1.6f % 1f)));
            for (int side = -1; side <= 1; side += 2)
                MinaTheWitchBoss.Stroke(sb, tip, tip + dir.RotatedBy(side * 0.56f) * 14f,
                    2.1f, new Color(255, 244, 237, 0) * alpha);
        }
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
                float reach = Unit((recall - n.LinkStart) / Math.Max(0.001f, n.LinkEnd - n.LinkStart));
                DrawFilament(sb, a, points[i], reach, n.Phase, 1f - t * t);
            }
        }
        if (Inhale > 0f) DrawInhale(sb, origin, Inhale);
        DrawRupture(sb, origin, age, collected / (float)StarCount);
        DrawRefuge(sb, origin, recall);
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        for (int i = 0; i < StarCount; i++)
        {
            Node n = nodes[i];
            float t = Pull(n, recall);
            if (t >= 1f) continue;
            Vector2 p = points[i];
            float since = recall - MathF.Ceiling(n.LinkEnd);
            float hit = since >= 0f ? MathF.Pow(1f - Unit(since / 19f), 2f) : 0f;
            if (hit > 0f)
            {
                Ring(sb, p, 18f + since * 5.2f, 1f, 0f, Color.White, hit * 0.84f);
                sb.Draw(bloom, p, null, EffectDrawing.Emission(Color.White, hit * 1.36f), 0f,
                    bloom.Size() * 0.5f, (44f + hit * 68f) / bloom.Width, SpriteEffects.None, 0f);
            }
            float pulse = 0.5f + 0.5f * MathF.Sin(age * (0.085f + i % 4 * 0.019f) + n.Phase);
            if (t > 0f)
            {
                Vector2 prev = StarPoint(n, age - 1f) - Main.screenPosition;
                MinaTheWitchBoss.Stroke(sb, prev, p, 3f, new Color(255, 94, 117, 0) * t);
                MinaTheWitchBoss.Stroke(sb, prev, p, 1.2f, new Color(255, 235, 244, 0) * t);
            }
            sb.Draw(bloom, p, null, EffectDrawing.Emission(Ruby, 0.32f + 0.19f * pulse + hit), 0f,
                bloom.Size() * 0.5f, (23f + pulse * 16f + hit * 142f) / bloom.Width, SpriteEffects.None, 0f);
            EffectDrawing.DrawSharpCrossFlare(p, n.Phase * 0.07f, 0.15f, 22f + pulse * 32f + hit * 100f,
                3.2f + pulse * 2.7f + 9f * hit, Blood, Ruby, Color.White, 0.65f + pulse * 0.35f + 0.35f * hit, 0.69f);
        }
    }
}
