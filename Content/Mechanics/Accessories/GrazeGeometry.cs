#nullable enable
using System;
using Microsoft.Xna.Framework;

namespace helluvia01.Content.Mechanics.Accessories;

/// <summary>Swept relative-motion AABB: includes projectile extent, catches tunnelling.</summary>
public static class GrazeGeometry
{
    public static bool Inside(Vector2 p, Vector2 half) => MathF.Abs(p.X) <= half.X && MathF.Abs(p.Y) <= half.Y;
    public static bool Intersects(Vector2 a, Vector2 b, Vector2 half)
    {
        Vector2 d = b - a;
        float enter = 0f, exit = 1f;
        return Clip(a.X, d.X, half.X, ref enter, ref exit) && Clip(a.Y, d.Y, half.Y, ref enter, ref exit);
    }
    private static bool Clip(float p, float d, float half, ref float enter, ref float exit)
    {
        if (MathF.Abs(d) < 0.00001f) return MathF.Abs(p) <= half;
        float t1 = (-half - p) / d, t2 = (half - p) / d;
        if (t1 > t2) (t1, t2) = (t2, t1);
        enter = MathF.Max(enter, t1); exit = MathF.Min(exit, t2);
        return enter <= exit;
    }
}
