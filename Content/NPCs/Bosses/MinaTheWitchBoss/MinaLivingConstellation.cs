#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using helluvia01.Content.Particles;
using helluvia01.Content.Graphics;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

public sealed partial class MinaAmuletWardOrbProjectile
{
    private const float ThreadRange = 490f;
    private const float ThreadSpring = 0.12f;
    private const float ThreadDamping = 0.78f;
    private const int DistantCount = 64;
    private const float FarThreadLight = 0.123904f;
    private const float FarStarLight = 0.185856f;
    private const int SparkTicks = 15;

    private static Vector2 FarOrbit(Vector2 delta, float t, float twist)
    {
        float fall = t * t;
        return delta.RotatedBy(twist * fall) * (1f - fall * (0.65f + 0.35f * t));
    }

    // These points live only in the draw pass. No hit tests or recall counters.
    private void DrawDistantSky(SpriteBatch sb, int age, int recall)
    {
        float open = MathHelper.SmoothStep(0f, 1f, Unit((age - 8f) / 64f));
        if (open < 0.01f || recall >= Gather - 6) return;
        Span<float> visibility = stackalloc float[DistantCount];
        Vector2 half = new Vector2(Main.screenWidth, Main.screenHeight) * 0.5f;
        Vector2 zoom = Main.GameViewMatrix.Zoom;
        Vector2 camera = Main.screenPosition + half;
        Vector2 travel = camera - _from + (Main.LocalPlayer.Center - camera) * 0.35f;
        Vector2 extent = half * 1.62f / zoom;
        Span<Vector2> rest = stackalloc Vector2[DistantCount];
        Vector2 origin = _fracture - Main.screenPosition;
        float scale = 1f / zoom.Y;
        Span<Vector2> points = stackalloc Vector2[DistantCount];
        Rectangle view = EffectDrawing.GetFullViewportRect(Main.GameViewMatrix.TransformationMatrix, minPaddingPx: 56);
        Texture2D beam = EffectDrawing.SoftBeamRibbon;
        Texture2D glow = EffectDrawing.SoftBloomCircle;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Color ice = new(133, 176, 255);
        Color pearl = new(211, 237, 255);
        for (int i = 0; i < DistantCount; i++)
        {
            float angle = i * 2.399963f + Projectile.identity * 0.27f + 1.21f;
            // Choose neighbours in the stationary pattern so the links never jump.
            rest[i] = angle.ToRotationVector2() * MathF.Sqrt((i + 0.5f) / DistantCount);
            float depth = 0.5f + 0.5f * MathF.Sin(angle * 2.13f);
            float rate = MathHelper.Lerp(0.18f, 0.46f, depth);
            Vector2 drift = new Vector2(MathF.Sin(angle + age * 0.012f),
                MathF.Cos(angle * 1.7f + age * 0.009f)) * (6f + depth * 9f);
            Vector2 goal = half + rest[i] * extent - travel * rate + drift / zoom;
            // Keep the departure schedule independent of camera movement.
            float distance = Unit((_from - _fracture + rest[i] * _to).Length() /
                Math.Max(1f, Math.Max(_to.X, _to.Y) + Vector2.Distance(_from, _fracture)));
            float start = ThreadTicks + 61f * (1f - distance) + 5f * depth;
            float end = Gather - 6f - 24f * distance - 4f * depth;
            float t = Unit((recall - start) / (end - start));
            float twist = 0.84f + 0.45f * MathF.Sin(angle * 1.7f);
            if (MinaGravityWake.Active)
                goal += MinaGravityWake.Offset(goal + Main.screenPosition, out _) * (0.35f + depth * 0.4f);
            Vector2 delta = (goal - origin) * open;
            Vector2 p = points[i] = origin + FarOrbit(delta, t, twist);
            float fade = visibility[i] = open * (1f - MathHelper.SmoothStep(0f, 1f, Unit((t - 0.83f) / 0.17f)));
            if (fade < 0.01f) continue;
            if (t > 0f)
            {
                Vector2 tail = origin + FarOrbit(delta, Unit(t - 2f / (end - start)), twist) - p;
                sb.Draw(beam, p, null, EffectDrawing.Emission(ice, FarStarLight * fade * t),
                    tail.ToRotation(), new Vector2(0f, beam.Height * 0.5f),
                    new Vector2(Math.Min(tail.Length(), 80f * scale) / beam.Width,
                        4f * scale / beam.Height), SpriteEffects.None, 0f);
            }
            int parent = -1;
            float best = float.MaxValue;
            for (int j = 0; j < i; j++)
            {
                float d = Vector2.DistanceSquared(rest[i], rest[j]);
                if (d < best) { parent = j; best = d; }
            }
            if (parent < 0 || visibility[parent] < 0.01f) continue;
            Vector2 a = points[parent];
            if (Math.Max(a.X, p.X) < view.Left || Math.Min(a.X, p.X) > view.Right ||
                Math.Max(a.Y, p.Y) < view.Top || Math.Min(a.Y, p.Y) > view.Bottom) continue;

            Vector2 axis = p - a;
            float rotation = axis.ToRotation();
            float span = axis.Length() / beam.Width;
            Vector2 pivot = new(0f, beam.Height * 0.5f);
            float light = FarThreadLight * Math.Min(fade, visibility[parent]) * (0.89f + 0.11f * MathF.Sin(age * 0.04f + angle));
            sb.Draw(beam, a, null, EffectDrawing.Emission(ice, 0.18f * light), rotation,
                pivot, new Vector2(span, 8f * scale / beam.Height), SpriteEffects.None, 0f);
            sb.Draw(beam, a, null, EffectDrawing.Emission(pearl, 0.48f * light), rotation,
                pivot, new Vector2(span, 2.1f * scale / beam.Height), SpriteEffects.None, 0f);
        }

        // Cap the strands with a luminous diamond so the nodes stay visible
        // even when a thin flare falls between pixels.
        for (int i = 0; i < DistantCount; i++)
        {
            float opacity = visibility[i];
            if (opacity < 0.01f) continue;
            Vector2 p = points[i];
            if (!view.Contains((int)p.X, (int)p.Y)) continue;
            float pulse = 0.5f + 0.5f * MathF.Sin(age * 0.047f + i * 2.399963f);
            float size = 0.72f * (i % 5 == 0 ? 1.22f : 1f) * (0.85f + 0.24f * pulse) * scale;
            sb.Draw(glow, p, null, EffectDrawing.Emission(ice, FarStarLight * opacity * 0.47f), 0f,
                glow.Size() * 0.5f, 46f * size / glow.Width, SpriteEffects.None, 0f);
            sb.Draw(diamond, p, null, EffectDrawing.Emission(pearl, FarStarLight * opacity), 0f,
                diamond.Size() * 0.5f, 13f * size / diamond.Width, SpriteEffects.None, 0f);
            EffectDrawing.DrawSharpCrossFlare(p, MathHelper.PiOver4, 0.16f, 37f * size, 4.8f * size,
                new Color(31, 45, 95), ice, pearl, FarStarLight * opacity * (0.70f + 0.22f * pulse), 0.33f);
        }
    }

    // Sample the actor's sweep against the same quadratic used by the renderer.
    private static bool BrushesThread(Vector2 last, Vector2 at, float radius, Vector2 a,
        Vector2 axis, Vector2 normal, float bend, float reach, out float contact)
    {
        float distance = Vector2.Distance(last, at);
        if (distance > 420f) { last = at; distance = 0f; }
        int steps = 1 + (int)(distance / radius);
        float best = radius * radius;
        contact = -1f;
        for (int k = 0; k <= steps; k++)
        {
            Vector2 local = Vector2.Lerp(last, at, k / (float)steps) - a;
            float u = Math.Clamp(Vector2.Dot(local, axis) / axis.LengthSquared(), 0f, reach);
            Vector2 delta = local - axis * u - normal * (4f * bend * u * (1f - u));
            float d = delta.LengthSquared();
            if (d >= best) continue;
            best = d;
            contact = u;
        }
        return contact >= 0f;
    }

    private struct ThreadMotion
    {
        public float Offset, Speed, Contact;
        public bool PlayerTouch, MinaTouch;
        public int Flash;
    }

    private ThreadMotion[]? _threads;
    private Node[]? _threadGraph;
    private ulong _lastThreadTick;
    private Vector2 _lastMina, _lastPlayer;

    // Only the transverse component of motion bends a strand. Never move its stars.
    private static float ThreadImpulse(Vector2 at, Vector2 step, Vector2 a, Vector2 axis, Vector2 normal)
    {
        float speed = step.Length();
        if (speed < 0.01f || speed > 420f) return 0f;
        Vector2 nearest = a + axis * Unit(Vector2.Dot(at - a, axis) / axis.LengthSquared());
        float near = 1f - Unit(Vector2.Distance(at, nearest) / ThreadRange);
        return Vector2.Dot(step, normal) * Math.Min(1f, 80f / speed) * near * near;
    }

    private void DrawLivingThreads(SpriteBatch sb, Node[] nodes, ReadOnlySpan<Vector2> stars,
        ReadOnlySpan<int> order, int age, int recall, Span<float> sparks)
    {
        if ((uint)BossIndex >= Main.maxNPCs || Main.npc[BossIndex].ModNPC is not MinaTheWitchBoss) return;
        ulong now = Main.GameUpdateCount;
        Vector2 player = Main.LocalPlayer.Center;
        Vector2 mina = Main.npc[BossIndex].Center;
        if (_threads == null || !ReferenceEquals(_threadGraph, nodes) || now - _lastThreadTick > 2)
        {
            _threads = new ThreadMotion[StarCount];
            _threadGraph = nodes;
            _lastPlayer = player;
            _lastMina = mina;
        }

        float presence = MathHelper.SmoothStep(0f, 1f, Unit((age - 14f) / 42f));
        foreach (int i in order)
        {
            Node n = nodes[i];
            float pull = Pull(n, recall);
            if (pull >= 1f || (n.Parent < 0 && recall <= 0)) continue;
            Vector2 a = n.Parent < 0 ? _fracture : stars[n.Parent];
            Vector2 b = stars[i];
            Vector2 axis = b - a;
            float length = axis.Length();
            if (length < 3f) continue;
            Vector2 normal = new Vector2(-axis.Y, axis.X) / length;
            ref ThreadMotion motion = ref _threads[i];
            if (_lastThreadTick != now)
            {
                float force = ThreadImpulse(player, player - _lastPlayer, a, axis, normal)
                    + ThreadImpulse(mina, mina - _lastMina, a, axis, normal);
                motion.Speed = (motion.Speed - motion.Offset * ThreadSpring + force * 0.32f) * ThreadDamping;
                motion.Offset = Math.Clamp(motion.Offset + motion.Speed, -44f, 44f);
            }

            float bend = Math.Clamp(motion.Offset, -length * 0.09f, length * 0.09f);
            float depthA = n.Parent < 0 ? 0.9f : nodes[n.Parent].Depth;
            float reach = LinkReach(n, recall);
            float visible = n.Parent < 0 ? reach : presence;
            if (_lastThreadTick != now && visible > 0.15f && pull < 0.92f)
            {
                float extent = n.Parent < 0 ? reach : 1f;
                bool playerHit = BrushesThread(_lastPlayer, player, 18f, a, axis, normal, bend, extent, out float pu);
                bool minaHit = BrushesThread(_lastMina, mina, 23f, a, axis, normal, bend, extent, out float mu);
                if (motion.Flash > 0) motion.Flash--;
                if ((playerHit && !motion.PlayerTouch) || (minaHit && !motion.MinaTouch))
                {
                    motion.Contact = playerHit && !motion.PlayerTouch ? pu : mu;
                    motion.Flash = SparkTicks;
                }
                motion.PlayerTouch = playerHit;
                motion.MinaTouch = minaHit;
            }
            float flash = motion.Flash / (float)SparkTicks;
            flash *= flash * (1f - pull);
            if (flash > 0.01f)
            {
                float u = motion.Contact;
                Vector2 point = a + axis * u + normal * (4f * bend * u * (1f - u)) - Main.screenPosition;
                EffectDrawing.DrawSharpCrossFlare(point, axis.ToRotation(), 0.15f,
                    32f + flash * 84f, 8f, Blood, Ruby, Color.White, flash, 0.44f);
                EffectDrawing.DrawMinaDepthFilament(sb, a - Main.screenPosition, b - Main.screenPosition,
                    1f, 1f, 0f, 0f, n.Parent < 0 ? reach : 1f, n.Phase, flash, bend);
                sparks[i] = Math.Max(sparks[i], flash);
                if (n.Parent >= 0) sparks[n.Parent] = Math.Max(sparks[n.Parent], flash);
            }
            // A faint complete thread remains beneath the travelling recall pulse.
            if (n.Parent >= 0 && reach < 1f)
                EffectDrawing.DrawMinaDepthFilament(sb, a - Main.screenPosition, b - Main.screenPosition,
                    depthA, n.Depth, 0f, n.ArcDepthDip * 0.35f, 1f, n.Phase,
                    presence * 0.34f * (1f - reach), bend);
            if (reach > 0f)
                EffectDrawing.DrawMinaDepthFilament(sb, a - Main.screenPosition, b - Main.screenPosition,
                    depthA, n.Depth, 0f, n.ArcDepthDip * 0.35f, reach, n.Phase, 1f - pull * pull, bend);
        }
        _lastPlayer = player;
        _lastMina = mina;
        _lastThreadTick = now;
    }
}
