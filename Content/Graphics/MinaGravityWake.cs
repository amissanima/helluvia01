using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Graphics;

internal static class MinaGravityWake
{
    private const int Life = 25;
    private const float Radius = 205f;
    private readonly record struct Segment(Vector2 Start, Vector2 Axis, float Length, ulong Tick);
    private static readonly Segment[] Trail = new Segment[32];
    private static int _head, _count;
    private static Vector2 _origin, _tip;

    internal static bool Active => _count != 0 && Main.GameUpdateCount - Trail[_head].Tick < Life;
    internal static void Reset() => _count = 0;

    internal static void Trace(Vector2 origin, Vector2 tip)
    {
        ulong now = Main.GameUpdateCount;
        bool continuing = Active && origin == _origin && now - Trail[_head].Tick <= 2;
        Vector2 start = continuing ? _tip : origin;
        Vector2 step = tip - start;
        float length = step.Length();
        if (length < 1f) return;
        _origin = origin;
        _tip = tip;
        _head = (_head + 1) % Trail.Length;
        Trail[_head] = new Segment(start, step / length, length, now);
        _count = Math.Min(_count + 1, Trail.Length);
    }

    // Evaluate in world units before the game camera transform. Only decorative
    // geometry is displaced. Collisions and the positions of hostile stars stay put.
    internal static Vector2 Offset(Vector2 point, out Vector2 streak)
    {
        streak = Vector2.Zero;
        if (!Active) return Vector2.Zero;
        Vector2 shift = Vector2.Zero;
        float total = 0f;
        for (int i = 0; i < _count; i++)
        {
            ref readonly Segment s = ref Trail[(_head - i + Trail.Length) % Trail.Length];
            float t = (Main.GameUpdateCount - s.Tick) / (float)Life;
            if (t >= 1f) break;
            Vector2 relative = point - s.Start;
            float along = Math.Clamp(Vector2.Dot(relative, s.Axis), 0f, s.Length);
            Vector2 side = relative - along * s.Axis;
            float w = 1f - side.LengthSquared() / (Radius * Radius);
            if (w <= 0f) continue;
            w *= w * Math.Min(1f, s.Length / 70f);
            float decay = (1f - t) * (1f - t);
            float pull = decay * MathF.Cos(t * 8.7f);
            shift += (s.Axis * 62f - side * 0.40f) * (w * pull);
            streak += s.Axis * (w * decay * 47f);
            total += w;
        }
        float norm = 1f / Math.Max(1f, total);
        streak *= norm;
        return shift * norm;
    }

    internal static Vector2 Padding()
    {
        Viewport viewport = Main.instance.GraphicsDevice.Viewport;
        return new Vector2(viewport.Width - Main.screenWidth, viewport.Height - Main.screenHeight) * 0.5f;
    }

    // Background targets have padding outside the visible screen.
    internal static void WarpStar(SpriteBatch sb, ref Vector2 pos, Vector2 padding, Matrix inverseView, Color tint, float light)
    {
        if (!Active) return;
        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        Vector2 local = Vector2.Transform(pos - padding, inverseView);
        Vector2 offset = Offset(local + Main.screenPosition, out Vector2 streak);
        pos += Vector2.TransformNormal(offset, view);
        Vector2 tail = Vector2.TransformNormal(streak, view);
        if (tail.LengthSquared() < 4f) return;
        Texture2D beam = EffectDrawing.SoftBeamRibbon;
        sb.Draw(beam, pos - tail, null, EffectDrawing.Emission(tint, light * 0.65f),
            tail.ToRotation(), new Vector2(0f, beam.Height * 0.5f),
            new Vector2(tail.Length() / beam.Width, 3.2f / beam.Height), SpriteEffects.None, 0f);
    }
}
