using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

public sealed partial class MinaTheWitchBoss
{
    private const int WeaveTicks = 18;
    private const int SnapTicks = 14;
    private const int ThreadPieces = 16;

    private struct WardAnchor
    {
        public bool Present, Docked;
        public ulong Seen, Changed;
        public Vector2 Position, Departure;
        public float Depth;
    }

    private readonly WardAnchor[] _anchorsTriad = new WardAnchor[3];
    private Vector2 _threadLag, _threadOrigin;
    private ulong _threadTick;

    // Called after each orb has resolved its motion. All state is cosmetic and per boss.
    internal void TrackWardThread(int slot, Vector2 position, float angle, bool docked)
    {
        if ((uint)slot >= 3) return;
        ulong now = Main.GameUpdateCount;
        if (_threadTick != now)
        {
            Vector2 step = NPC.Center - _threadOrigin;
            _threadLag = now - _threadTick > 1 || step.LengthSquared() > 420f * 420f
                ? Vector2.Zero : _threadLag * 0.72f - step * 0.86f;
            if (_threadLag.LengthSquared() > 135f * 135f)
                _threadLag = Vector2.Normalize(_threadLag) * 135f;
            _threadOrigin = NPC.Center;
            _threadTick = now;
        }

        ref WardAnchor a = ref _anchorsTriad[slot];
        bool fresh = !a.Present || now - a.Seen > 1;
        if (fresh || a.Docked != docked)
        {
            a.Changed = now;
            // Joining a fight mid-attack must not create a false break.
            a.Departure = fresh ? Vector2.Zero : a.Position;
        }
        a.Seen = now;
        a.Present = true;
        a.Docked = docked;
        a.Position = position;
        a.Depth = MathF.Sin(angle);
    }

    private static readonly Color ThreadSilver = new(193, 215, 249);

    private static void ThreadLight(SpriteBatch sb, Vector2 point, float angle, float size, float alpha)
    {
        Texture2D glow = EffectDrawing.SoftBloomCircle;
        sb.Draw(glow, point, null, EffectDrawing.Emission(ThreadSilver, 0.48f * alpha),
            0f, glow.Size() * 0.5f, size * 1.7f / glow.Width, SpriteEffects.None, 0f);
        EffectDrawing.DrawSharpCrossFlare(point, angle, 0.14f, size, size * 0.095f,
            new Color(52, 56, 83), ThreadSilver, Color.White, alpha, 0.32f);
    }

    private void DrawWardThreads(SpriteBatch sb, Vector2 screen, float opacity, bool front)
    {
        ulong now = Main.GameUpdateCount;
        if (opacity <= 0f || now - _threadTick > 1) return;
        float time = Main.GlobalTimeWrappedHourly;
        Texture2D pixel = Terraria.GameContent.TextureAssets.MagicPixel.Value;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;

        for (int edge = 0; edge < 3; edge++)
        {
            WardAnchor a = _anchorsTriad[edge], b = _anchorsTriad[(edge + 1) % 3];
            if (!a.Present || !b.Present || now - a.Seen > 1 || now - b.Seen > 1) continue;
            if (!a.Docked && !b.Docked) continue;
            // Orient the edge from the remaining orb to the launching / returning one.
            if (!a.Docked || (b.Docked && a.Changed > b.Changed)) (a, b) = (b, a);
            float age = now - b.Changed;
            bool snapping = !b.Docked;
            if (snapping && (age >= SnapTicks || b.Departure == Vector2.Zero)) continue;

            Vector2 start = a.Position - screen;
            Vector2 end = (snapping ? b.Departure : b.Position) - screen;
            Vector2 axis = end - start;
            float length = axis.Length();
            if (length < 1f || length > 650f) continue;
            Vector2 normal = new Vector2(-axis.Y, axis.X) / length;
            float beat = (time * 0.57f + edge / 3f) % 1f;
            float breath = 0.5f + 0.5f * MathF.Sin(time * 2.8f + edge * 2.0944f);
            float snap = Math.Min(1f, age / SnapTicks);
            float weave = MathHelper.SmoothStep(0f, 1f, Math.Min(1f, age / WeaveTicks));
            float reach = snapping ? (1f - snap) * (1f - snap) : weave;
            Vector2 bend = _threadLag + normal * (2f + 5f * breath);
            if (snapping) bend += normal * (32f * MathF.Sin(snap * MathHelper.Pi));
            float intensity = opacity * (snapping ? 1f - snap : 0.52f + 0.30f * breath);
            Vector2 prev = start;
            for (int j = 1; j <= ThreadPieces; j++)
            {
                float u = reach * j / ThreadPieces;
                Vector2 point = start + axis * u + bend * (4f * u * (1f - u));
                float depth = MathHelper.Lerp(a.Depth, b.Depth, u);
                Vector2 delta = point - prev;
                float span = delta.Length();
                if ((depth >= 0f) == front && span > 0.1f)
                {
                    float wave = Math.Max(0f, 1f - MathF.Abs(u - beat) * 7f);
                    float light = intensity * (0.66f + 0.28f * depth + wave * wave * 0.7f);
                    float width = 1.12f + 0.38f * depth + wave * 0.55f;
                    float rotation = delta.ToRotation();
                    sb.Draw(bloom, (prev + point) * 0.5f, null, EffectDrawing.Emission(ThreadSilver, light * 0.42f),
                        rotation, bloom.Size() * 0.5f, new Vector2((span * 3.6f + 4f) / bloom.Width,
                        width * 9f / bloom.Height), SpriteEffects.None, 0f);
                    sb.Draw(pixel, prev, new Rectangle(0, 0, 1, 1), EffectDrawing.Emission(ThreadSilver, light),
                        rotation, new Vector2(0f, 0.5f), new Vector2(span + 0.45f, width), SpriteEffects.None, 0f);
                }
                prev = point;
            }

            float tip = reach < 1f ? reach : beat;
            if ((MathHelper.Lerp(a.Depth, b.Depth, tip) >= 0f) != front) continue;
            Vector2 spark = start + axis * tip + bend * (4f * tip * (1f - tip));
            ThreadLight(sb, spark, time + edge, reach < 1f ? 31f : 14f, intensity);
            if (snapping)
            {
                for (int k = 0; k < 7; k++)
                {
                    float angle = k * 2.39996f + edge;
                    Vector2 shard = end + angle.ToRotationVector2() * (snap * (22f + k * 6f));
                    ThreadLight(sb, shard, angle, 16f - snap * 10f, intensity);
                }
            }
            else if (age >= WeaveTicks && age < WeaveTicks + 10)
                ThreadLight(sb, end, time, 44f, opacity * (1f - (age - WeaveTicks) / 10f));
        }
    }
}
