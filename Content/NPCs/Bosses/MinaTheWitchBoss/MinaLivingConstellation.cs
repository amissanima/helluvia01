#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

public sealed partial class MinaAmuletWardOrbProjectile
{
    private const float ThreadRange = 490f;
    private const float ThreadSpring = 0.12f;
    private const float ThreadDamping = 0.78f;
    private struct ThreadMotion
    {
        public float Offset, Speed;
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
        ReadOnlySpan<int> order, int age, int recall)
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
