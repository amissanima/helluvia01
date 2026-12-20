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
    private const int ArrivalDecay = 7;
    private const int NearRecallCount = 6, LinkFlashTicks = 11;
    private struct Node
    {
        public Vector2 Goal;
        public int Parent, ArrivalTick;
        public float Phase, Distance, LinkStart, LinkEnd, PullAt, Duration;
        public float Depth, ArcBow, ArcDepthDip;
    }
    private Node[]? _nodes;
    private bool StarsArmed => Scattered && Age >= BreakAt + 48;
    internal float BackgroundStars
    {
        get
        {
            if (!Scattered) return 0f;
            float recall = Age - GatherAt;
            return MathHelper.SmoothStep(0f, 1f, Unit((recall + 14f) / 12f)) *
                (1f - MathHelper.SmoothStep(0f, 1f, Unit((recall - ThreadTicks) / 40f)));
        }
    }

    internal float RecallBlur => 0f;

    internal float DeepSkyStretch => Scattered
        ? 0.029f * MathHelper.SmoothStep(0f, 1f, SpaceOpen)
            * MathHelper.SmoothStep(1f, 0f, Unit((Age - GatherAt - ThreadTicks) / (float)(Gather - ThreadTicks)))
        : 0f;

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
            float hDepth = MathF.Abs(MathF.Sin(phase * 3.71f + i * 1.13f));
            float depth = (i % 3) switch
            {
                0 => MathHelper.Lerp(0.18f, 0.44f, hDepth),
                1 => MathHelper.Lerp(0.48f, 0.74f, hDepth),
                _ => MathHelper.Lerp(0.78f, 1.00f, hDepth)
            };
            float arcBow = MathF.Sin(phase * 5.3f + i * 2.1f);
            float arcDip = MathF.Cos(phase * 4.1f - i * 1.7f) * 0.48f;
            nodes[i] = new Node
            {
                Goal = point,
                Phase = phase,
                Distance = Vector2.Distance(point, _fracture),
                Depth = depth,
                ArcBow = arcBow,
                ArcDepthDip = arcDip
            };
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
            // Use the travel/collision endpoint itself at integer ticks, not a second beat grid.
            int arrival = (int)(n.PullAt + n.Duration);
            n.ArrivalTick = Pull(n, arrival) >= 1f ? arrival : arrival + 1;
        }
        return _nodes = nodes;
    }

    private static float Unit(float t) => Math.Clamp(t, 0f, 1f);

    // Background-only branches. Never include these in EnsureNodes: that array
    // supplies hit tests, white contact cues, iris travel and the recall charge.
    private const int CanopyRoots = 8, CanopyBranchSize = 4;
    private readonly record struct CanopyNode(Vector2 Goal, int Anchor, int Parent, float Bow);
    private CanopyNode[]? _visualCanopy;
    private Node[]? _canopyAnchors;

    private CanopyNode[] EnsureCanopy(Node[] anchors)
    {
        if (_visualCanopy is not null && ReferenceEquals(_canopyAnchors, anchors))
            return _visualCanopy;

        CanopyNode[] canopy = new CanopyNode[CanopyRoots * CanopyBranchSize];
        Vector2 ellipse = Vector2.Max(_to, Vector2.One);
        float offset = 0.18f + 0.12f * MathF.Sin(Projectile.identity * 0.82f);
        for (int i = 0; i < CanopyRoots; i++)
        {
            float phase = offset + i * (MathHelper.TwoPi / CanopyRoots) + 0.14f * MathF.Sin(i * 2.73f);
            Vector2 direction = phase.ToRotationVector2();
            Vector2 start = direction * 0.33f;
            int anchor = 0;
            float nearest = float.MaxValue;
            for (int k = 0; k < anchors.Length; k++)
            {
                float error = Vector2.DistanceSquared((anchors[k].Goal - _from) / ellipse, start);
                if (error >= nearest) continue;
                nearest = error;
                anchor = k;
            }

            float bend = (i % 2 == 0 ? 1f : -1f) * (0.13f + 0.10f * MathF.Abs(MathF.Sin(i * 2.05f)));
            Vector2 Goal(float turn, float radius) => _from + direction.RotatedBy(turn) * radius * ellipse;
            int j = i * CanopyBranchSize;
            canopy[j] = new(Goal(bend * 0.44f, 0.43f + 0.10f * MathF.Sin(i * 1.85f)), anchor, -1, -bend * 2.8f);
            canopy[j + 1] = new(Goal(bend, 0.76f + 0.10f * MathF.Cos(i * 1.57f)), anchor, j, bend * 2.4f);
            canopy[j + 2] = new(Goal(bend * 1.37f, 1.21f + 0.14f * MathF.Sin(i * 1.19f)), anchor, j + 1, -bend * 2.1f);
            canopy[j + 3] = new(Goal(-bend * 1.48f, 0.61f + 0.10f * MathF.Sin(i * 2.19f)), anchor, j, -bend * 3.8f);
        }

        _canopyAnchors = anchors;
        return _visualCanopy = canopy;
    }

    private Vector2 CanopyPoint(CanopyNode n, Node anchor, Vector2 anchorAt, int age, int recall)
    {
        float open = MathHelper.SmoothStep(0f, 1f, Unit((age - 6f) / 44f));
        return anchorAt + (n.Goal - anchor.Goal) * (open * Remaining(anchor, recall));
    }

    private void DrawCanopy(SpriteBatch sb, Matrix transform, Node[] anchors, ReadOnlySpan<Vector2> anchorPoints,
        int age, int recall)
    {
        float presence = MathHelper.SmoothStep(0f, 1f, Unit((age - 14f) / 42f));
        if (presence <= 0.01f) return;

        CanopyNode[] canopy = EnsureCanopy(anchors);
        Span<Vector2> points = stackalloc Vector2[CanopyRoots * CanopyBranchSize];
        Rectangle visible = EffectDrawing.GetFullViewportRect(transform, minPaddingPx: 34);
        for (int i = 0; i < canopy.Length; i++)
        {
            CanopyNode n = canopy[i];
            Node anchor = anchors[n.Anchor];
            Vector2 start = n.Parent < 0 ? anchorPoints[n.Anchor] : points[n.Parent];
            Vector2 end = points[i] = CanopyPoint(n, anchor, anchorPoints[n.Anchor], age, recall);
            // All branches attached to this star recede with its real pull.
            // They have no independent flash, contact, wake or damaging core.
            float clear = 1f - MathHelper.SmoothStep(0f, 1f, Unit(Pull(anchor, recall) * 1.65f));
            float opacity = presence * clear * (i % CanopyBranchSize == 2 ? 0.74f : 1f);
            if (opacity <= 0.01f) continue;

            EffectDrawing.DrawMinaRubyCanopyThread(sb, start, end, n.Bow, opacity, visible);
            if (visible.Contains((int)end.X, (int)end.Y))
                EffectDrawing.DrawMinaRubyCanopyNode(sb, end, opacity);
        }
    }

    private static float Pull(Node n, float recall) => Unit((recall - n.PullAt) / n.Duration);
    private static float LinkReach(Node n, int recall) => Unit((recall - n.LinkStart) / (n.LinkEnd - n.LinkStart));

    private readonly record struct LinkContact(bool Lit, float Flash)
    {
        // The narrow core and all four arms expand by the same amount.
        public float Scale => 1f + 0.85f * Flash;
    }
    private static LinkContact LinkIgnition(Node n, int recall)
    {
        if (LinkReach(n, recall) < 1f) return default;
        float since = recall - n.LinkEnd;
        return new(true, MathHelper.SmoothStep(1f, 0f, Unit(since / LinkFlashTicks)));
    }

    internal float RecallRays
    {
        get
        {
            if (!Scattered || Age <= GatherAt + ThreadTicks) return 0f;
            int recall = Age - GatherAt;
            // The near cohort starts later than the first (outer) moving stars. Use its real pull threshold.
            Node leading = EnsureNodes()[NearRecallCount - 1];
            if (Pull(leading, recall) <= 0f) return 0f;
            float rise = MathHelper.SmoothStep(0f, 1f, Unit((recall - leading.PullAt) / 13f));
            float fade = MathHelper.SmoothStep(1f, 0f, Unit((recall - Gather + 26f) / 23f));
            return rise * fade;
        }
    }

    private readonly record struct RecallCross(int Collected, int Arrivals, float Snap,
        float Length, float Opacity, float Fill, float Flash);

    private RecallCross RecallFlare(int recall)
    {
        if (recall < ThreadTicks || recall >= Gather) return default;
        int collected = 0, arrivals = 0;
        float snap = 0f;
        // Evaluate the whole envelope from age, so draws never consume events and simultaneous hits add.
        foreach (Node n in EnsureNodes())
        {
            int since = recall - n.ArrivalTick;
            if (since < 0) continue;
            collected++;
            if (since == 0) arrivals++;
            if (since < ArrivalDecay)
                snap += MathHelper.SmoothStep(1f, 0f, since / (float)ArrivalDecay);
        }
        if (collected == 0) return default;
        // Read actual arrivals, including ties. The smaller central field is full
        // before the last few arrivals; its growing edge is not a second safe rim.
        float charge = MathHelper.SmoothStep(0f, 1f, Unit(collected / 21f));
        int left = Gather - recall;
        float ignition = MathHelper.SmoothStep(0f, 1f, Unit((8f - left) / 3f));
        float collapse = Unit(left / 5f);
        float flash = ignition * collapse;
        float length = MathHelper.Lerp(112f + 11f * collected, RefugeRadius * 4.7f, ignition) * collapse * collapse;
        return new(collected, arrivals, snap, length, (0.60f + 0.32f * collected / StarCount) * collapse,
            charge * collapse * collapse, flash);
    }

    private const int SpaceOpenTicks = 48;
    private const int OpeningWaveTicks = 84;
    internal const int PreCollapseTicks = 36;
    internal float SpaceOpen => !Scattered ? 1f : Unit((Age - BreakAt) / (float)SpaceOpenTicks);
    internal float PreCollapseProgress => !Scattered ? 0f : Unit((Age - (BlastAt - PreCollapseTicks)) / (float)PreCollapseTicks);

    internal float SpaceRadius(float far)
    {
        int sinceBreak = Age - BreakAt;
        if (sinceBreak < SpaceOpenTicks)
        {
            float openT = Unit(sinceBreak / (float)SpaceOpenTicks);
            float ease = 1f - MathF.Pow(1f - openT, 2.75f);
            return MathHelper.Lerp(32f, far * 1.24f, ease);
        }

        float recall = Age - GatherAt;
        if (recall <= 0f)
            return far * 1.28f;

        if (recall <= ThreadTicks)
        {
            float creep = MathHelper.SmoothStep(0f, 1f, Unit(recall / (float)ThreadTicks));
            return MathHelper.Lerp(far * 1.28f, far * 1.04f, creep);
        }

        return IrisRadius(far);
    }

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

    private void DrawInhale(SpriteBatch sb, Vector2 origin, float strength, float whitening)
    {
        EffectDrawing.DrawVortexSuctionArms(sb: sb, centerScreen: origin,
            time: strength * 4f, armCount: 7, outerRadiusPx: 560f - 220f * strength,
            innerRadiusPx: 48f, twistRadians: 1.8f, maxThicknessPx: 6f,
            darkColor: Blood, glowColor: Ruby, coreColor: Pearl, opacity: strength * 0.67f * (1f - whitening));

        Texture2D beam = MinaScenePass.RubyRay();
        for (int i = 0; i < 64; i++)
        {
            float t = (strength * 1.34f + i * 0.618034f) % 1f;
            float angle = i * 2.399963f + t * 0.16f;
            float distance = 46f + (1f - t * t) * (310f + i % 8 * 39f);
            Vector2 head = origin + angle.ToRotationVector2() * distance;
            float fade = strength * MathF.Sin(t * MathHelper.Pi) * (1f - whitening * 0.65f);
            sb.Draw(beam, head, null, EffectDrawing.Emission(Color.Lerp(i % 3 == 0 ? Ruby : Pearl, Color.White, whitening), fade),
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
    }

    private void DrawReformingRuby(SpriteBatch sb, Vector2 origin, Matrix transform)
    {
        float t = Reform;
        if (t <= 0f) return;
        float time = Main.GlobalTimeWrappedHourly;
        float size = MathHelper.Lerp(6f, 42f, t);
        float opacity = MathHelper.SmoothStep(0f, 1f, Unit(t * 2.5f));
        float fragments = 4f * t * (1f - t);
        Texture2D shard = EffectDrawing.SoftDiamondShard;
        for (int i = 0; i < 9; i++)
        {
            float angle = i * 2.399963f + 1.6f * t;
            float radius = MathHelper.Lerp(88f + 8f * (i % 4), size * 0.43f, t);
            Vector2 tip = origin + angle.ToRotationVector2() * radius;
            sb.Draw(shard, tip, null, EffectDrawing.Emission(i % 3 == 0 ? Pearl : Ruby, fragments * 0.88f),
                angle - 0.34f, shard.Size() * 0.5f, new Vector2(23f - 11f * t, 4f) / shard.Size(), SpriteEffects.None, 0f);
        }
        EffectDrawing.DrawSolarPlanetSphere(sb, _fracture, size, 0.45f, 0f, Blood, Ruby, Color.White, opacity, transform);
        EffectDrawing.DrawSphericalLightningCage(sb, origin, size * 0.57f, time * 2.1f, 0f,
            frontHalf: true, darkColor: Blood, glowColor: Ruby, coreColor: Color.White,
            arcCount: 3, opacity: opacity * 0.87f, thicknessPx: 1.6f);
        DrawCorona(sb, origin, size * 0.60f, time, opacity * (0.66f + 0.34f * 0.45f));
    }

    private void DrawRubyWake(SpriteBatch sb, Vector2 center, float progress)
    {
        float speed = _returnMotion.Length();
        if (speed < 0.5f) return;
        float alpha = 4f * progress * (1f - progress);
        Vector2 back = -_returnMotion / speed;
        float length = Math.Min(118f, speed * 6f);
        Texture2D ribbon = EffectDrawing.SoftBeamRibbon;
        for (int i = -1; i <= 1; i++)
        {
            Vector2 direction = back.RotatedBy(i * 0.16f);
            sb.Draw(ribbon, center - direction * 12f, null, EffectDrawing.Emission(i == 0 ? Pearl : Ruby, alpha * 0.81f),
                direction.ToRotation(), new Vector2(0f, ribbon.Height * 0.5f),
                new Vector2(length * (i == 0 ? 0.72f : 1f), i == 0 ? 5f : 13f) / ribbon.Size(), SpriteEffects.None, 0f);
        }
    }

    private void DrawRupture(SpriteBatch sb, Vector2 p, int age, float gathered, Matrix transform, bool silhouette = false, float whitening = 0f)
    {
        float lingering = (1f - whitening) * (1f - MathHelper.SmoothStep(0f, 1f, Unit((Age - BlastAt) / 21f)));
        float time = Main.GlobalTimeWrappedHourly;
        float flash = 1f - Unit(age / 47f);
        float rise = Unit((Age - GatherAt) / (float)Gather);
        float power = rise * rise;
        float beat = (age / 48f + 0.85f * power) % 1f;
        float envelope = (1f - beat) * (1f - beat);
        float waveSize = 146f + 332f * power;
        for (int orbit = 0; orbit < 3 && lingering > 0f; orbit++)
        {
            float t = (beat + orbit / 3f) % 1f;
            float angle = time * (orbit == 1 ? -1.12f : 0.82f) + orbit * MathHelper.Pi / 3f;
            float diameter = 41f + (1f - MathF.Pow(1f - t, 1.6f)) * waveSize;
            float depth = 0.36f + 0.28f * (0.5f + 0.5f * MathF.Sin(time * 1.85f + orbit * 2f));
            float opacity = MathF.Pow(1f - t, 1.45f) * lingering;
            Ring(sb, p, diameter, depth, angle, Ruby, 0.75f * opacity);
            Ring(sb, p, diameter * 0.85f, depth, angle, Color.White, 0.46f * opacity);
            EngraveWave(sb, p, diameter, depth, angle, opacity, age, orbit, false);
        }
        float pulse = MathF.Pow(envelope, 2f);
        float radius = 17f + pulse * 16f + 16f * gathered;
        Texture2D glow = EffectDrawing.SoftBloomCircle;
        float softLight = silhouette ? 0.11f : 1f;
        Color broadGlow = Color.Lerp(new Color(152, 152, 152), Ruby,
            MathHelper.SmoothStep(0f, 1f, Unit((age - 12f) / 20f)));
        sb.Draw(glow, p, null, EffectDrawing.Emission(broadGlow, (0.24f + 0.74f * pulse) * lingering * softLight), 0f,
            glow.Size() * 0.5f, (104f + 168f * pulse + 180f * gathered + 370f * flash) / glow.Width, SpriteEffects.None, 0f);
        sb.Draw(glow, p, null, EffectDrawing.Emission(broadGlow, envelope * (0.55f + 0.42f * power) * lingering * softLight),
            0f, glow.Size() * 0.5f, (195f + beat * 142f + 520f * power) / glow.Width, SpriteEffects.None, 0f);
        sb.Draw(glow, p, null, EffectDrawing.Emission(Color.White, 0.42f * envelope * lingering * softLight),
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
                Ring(sb, p, diameter, 0.90f + i * 0.03f, i * 1.3f, Color.White, 0.64f * fade);
                Ring(sb, p, diameter * 0.958f, 0.90f + i * 0.03f, i * 1.3f, Color.White, 0.25f * fade);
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
            Color.Black, Color.Lerp(Blood, Ruby, gathered), Color.Lerp(Blood, Color.White, gathered), lingering, transform);
        if (lingering > 0f)
        {
            DrawCorona(sb, p, radius, time, 0.83f * lingering);
            DrawAstrolabe(sb, p, age, 48f + 54f * power + 105f * flash, (0.63f + flash * 0.37f + power * 0.22f) * lingering);
        }
        if (Scattered && whitening < 1f)
        {
            envelope *= 1f - whitening;
            pulse *= 1f - whitening;
            float crest = 68f + 238f * (1f - envelope);
            Ring(sb, p, crest, 1f, 0f, Ruby, envelope);
            Ring(sb, p, crest * 0.89f, 1f, 0f, Color.White, 0.84f * envelope);
            sb.Draw(glow, p, null, EffectDrawing.Emission(Color.White, pulse * softLight), 0f,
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
            6f + 21f * flash + 8f * gathered, Blood, Ruby, Color.White, 0.90f * lingering, 0.49f);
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

    internal void DrawRefugeRimRays(SpriteBatch sb, Matrix transform)
    {
        float ambient = MathHelper.SmoothStep(0f, 1f, SpaceOpen) * (1f - 0.48f * PreCollapseProgress);
        float recall = RecallRays;
        int age = Age - GatherAt;
        float whitening = recall <= 0f ? 0f : age >= Gather - 8 ? 1f : RecallFlare(age).Fill;
        EffectDrawing.DrawMinaRefugeRays(sb, _fracture - Main.screenPosition, RefugeRadius, transform,
            ambient, recall, whitening);
    }

    internal void DrawRecallCharge(SpriteBatch sb)
    {
        RecallCross flare = RecallFlare(Age - GatherAt);
        EffectDrawing.DrawMinaRubyRecallCharge(sb, _fracture - Main.screenPosition, RefugeRadius,
            flare.Length, flare.Opacity, flare.Snap, flare.Fill, flare.Flash, Age - GatherAt);
    }

    internal void DrawRefugeSpectacle(SpriteBatch sb, Matrix transform, bool silhouette = false)
    {
        Vector2 origin = _fracture - Main.screenPosition;
        int age = Age - BreakAt, recall = Age - GatherAt;
        float screenSpan = (new Vector2(Main.screenWidth, Main.screenHeight) / Main.GameViewMatrix.Zoom).Length();

        if (!Scattered)
        {
            float blastP = Unit((Age - BlastAt) / (float)Math.Max(1, DockAt - BlastAt));
            EffectDrawing.DrawMinaStarCollapseSupernova(sb, _fracture, blastP, Projectile.identity * 3.7f, transform);

            var supernovaWave = EffectDrawing.BurningShockwaveProfile.SolarCrimson with
            {
                StartRadiusPx = RefugeRadius * 0.65f,
                MaxRadiusPx = screenSpan * 1.25f,
                EdgeThicknessPx = 38f,
                TrailLengthPx = 460f,
                EdgeJaggednessPx = 36f,
                Seed = Projectile.identity * 2.1f + 7f
            };
            EffectDrawing.DrawBurningShockwave(sb, _fracture, blastP, supernovaWave, opacity: 1.12f, transformMatrix: transform);

            DrawRubyRelease(sb, origin, Age - BlastAt);
            DrawRupture(sb, origin, age, 1f, transform);
            DrawReformingRuby(sb, origin, transform);
            return;
        }

        if (age >= 0 && age < OpeningWaveTicks)
        {
            float waveP = Unit(age / (float)OpeningWaveTicks);
            // This traveling corona is decorative. The refuge's exact rim is drawn separately.
            var startWave = EffectDrawing.MinaDeepSkyOpeningWave with
            {
                StartRadiusPx = 28f,
                MaxRadiusPx = Math.Max(1480f, screenSpan * 1.12f),
                EdgeJaggednessPx = 32f,
                NoiseFrequency = 8.4f,
                TrailTurbulence = 0.68f,
                FlowSpeed = 2.9f,
                ExpandEasePower = 2.15f,
                Seed = Projectile.identity * 1.3f + 3.1f
            };
            EffectDrawing.DrawBurningShockwave(sb, _fracture, waveP, startWave, opacity: 0.46f, transformMatrix: transform);
        }

        // Тонкое деликатное свечение (0.24f), чтобы не мутить глубокое многоцветное звёздное небо
        float preCollapse = PreCollapseProgress;
        float atmoFade = SpaceOpen * 0.24f * (1f - preCollapse * 0.65f);
        EffectDrawing.DrawMinaCosmicAtmosphereLighting(sb, _fracture, age, atmoFade);

        RecallCross flare = RecallFlare(recall);
        float whitening = recall >= Gather - 8 ? 1f : flare.Fill;

        Node[] nodes = EnsureNodes();
        Span<Vector2> points = stackalloc Vector2[StarCount];
        Span<int> order = stackalloc int[StarCount];
        for (int i = 0; i < StarCount; i++)
        {
            points[i] = StarPoint(nodes[i], age) - Main.screenPosition;
            order[i] = i;
        }

        DrawCanopy(sb, transform, nodes, points, age, recall);

        if (recall > 0)
        {
            for (int i = 1; i < StarCount; i++)
            {
                int key = order[i];
                float keyZ = nodes[key].Parent < 0
                    ? (0.85f + nodes[key].Depth) * 0.5f
                    : (nodes[nodes[key].Parent].Depth + nodes[key].Depth) * 0.5f;
                int j = i - 1;
                while (j >= 0)
                {
                    int other = order[j];
                    float otherZ = nodes[other].Parent < 0
                        ? (0.85f + nodes[other].Depth) * 0.5f
                        : (nodes[nodes[other].Parent].Depth + nodes[other].Depth) * 0.5f;
                    if (otherZ <= keyZ) break;
                    order[j + 1] = order[j];
                    j--;
                }
                order[j + 1] = key;
            }

            for (int k = 0; k < StarCount; k++)
            {
                int idx = order[k];
                Node n = nodes[idx];
                float t = Pull(n, recall);
                if (t >= 1f) continue;

                Vector2 a = n.Parent < 0 ? origin : points[n.Parent];
                float depthA = n.Parent < 0 ? 0.90f : nodes[n.Parent].Depth;
                float reach = LinkReach(n, recall);
                EffectDrawing.DrawMinaDepthFilament(
                    sb, a, points[idx], depthA, n.Depth,
                    n.ArcBow, n.ArcDepthDip, reach, n.Phase, 1f - t * t
                );
            }
        }

        if (Inhale > 0f) DrawInhale(sb, origin, Inhale, whitening);
        if (whitening < 1f)
            DrawRupture(sb, origin, age, flare.Collected / (float)StarCount, transform, silhouette, whitening);

        if (preCollapse > 0f)
            EffectDrawing.DrawMinaStarCollapsePreExplosion(sb, _fracture, preCollapse, transform);
    }

    private void DrawConstellationStars(SpriteBatch sb)
    {
        int age = Age - BreakAt, recall = Age - GatherAt;
        float time = Main.GlobalTimeWrappedHourly;
        float screenSpan = (new Vector2(Main.screenWidth, Main.screenHeight) / Main.GameViewMatrix.Zoom).Length();
        Node[] nodes = EnsureNodes();

        Span<int> order = stackalloc int[StarCount];
        for (int i = 0; i < StarCount; i++) order[i] = i;
        for (int i = 1; i < StarCount; i++)
        {
            int key = order[i];
            float keyD = nodes[key].Depth;
            int j = i - 1;
            while (j >= 0 && nodes[order[j]].Depth > keyD)
            {
                order[j + 1] = order[j];
                j--;
            }
            order[j + 1] = key;
        }

        for (int k = 0; k < StarCount; k++)
        {
            int i = order[k];
            Node n = nodes[i];
            float t = Pull(n, recall);
            if (t >= 1f) continue;

            float liveDepth = MathHelper.Lerp(n.Depth, 1.0f, t * t);
            Vector2 worldPt = StarPoint(n, age);
            Vector2 p = worldPt - Main.screenPosition;
            float distCore = Vector2.Distance(worldPt, _fracture);

            float centerHeat = 0f;
            if (t > 0f)
            {
                float prox = 1f - Math.Clamp(distCore / Math.Max(260f, Math.Min(n.Distance, 680f)), 0f, 1f);
                centerHeat = Math.Clamp(MathF.Pow(prox, 1.25f) * 0.85f + MathF.Pow(t, 1.6f) * 0.65f, 0f, 1f);
            }

            LinkContact contact = LinkIgnition(n, recall);
            float hit = contact.Flash;

            if (hit > 0f)
                Ring(sb, p, (20f + (recall - n.LinkEnd) * 3.2f) * MathHelper.Lerp(0.65f, 1.25f, liveDepth),
                    1f, 0f, Pearl, hit * 0.65f);

            if (t > 0f)
            {
                int trailSteps = centerHeat > 0.35f ? 6 : 4;
                Vector2 segHead = p;
                Color outerWake = Color.Lerp(new Color(255, 42, 82), new Color(255, 196, 118), centerHeat * 0.75f);
                outerWake.A = 0;
                Color innerWake = new(255, 246, 250, 0);

                for (int s = 1; s <= trailSteps; s++)
                {
                    float frac = 1f - s / (float)(trailSteps + 1);
                    Vector2 segTail = StarPoint(n, age - s * 0.65f) - Main.screenPosition;
                    float wScale = MathHelper.Lerp(0.55f, 1.25f, liveDepth) * (1f + 0.95f * centerHeat);
                    float wakeAlpha = Math.Clamp(t * 0.85f + centerHeat * 0.45f, 0f, 1f) * frac;
                    MinaTheWitchBoss.Stroke(sb, segTail, segHead, 4.2f * frac * wScale, outerWake * wakeAlpha);
                    MinaTheWitchBoss.Stroke(sb, segTail, segHead, (1.6f + 1.4f * centerHeat) * frac * wScale, innerWake * wakeAlpha);
                    segHead = segTail;
                }
            }

            float pulse = 0.5f + 0.5f * MathF.Sin(age * (0.082f + (i % 4) * 0.018f) + n.Phase);
            float waveBoost = EffectDrawing.EvaluateCosmicLightWave(age, distCore, screenSpan);

            EffectDrawing.DrawMinaCosmicStar(
                sb: sb,
                screenCenter: p,
                depth: liveDepth,
                pulse: pulse,
                ignitionFlash: hit,
                lit: contact.Lit,
                phase: n.Phase,
                time: time,
                scaleMult: 1f,
                waveLightBoost: waveBoost,
                centerHeat: centerHeat
            );
        }
    }
}
