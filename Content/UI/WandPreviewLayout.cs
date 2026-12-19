using System;
using System.Numerics;

namespace helluvia01.Content.Mechanics.TinkerWands.UI;

internal static class WandPreviewLayout
{
    public const int PreviewHeight = 116;
    public static readonly Vector2 SceneSize = new(420f, 88f);

    public static WandEditorLayout Editor(Vector2 screen, int capacity)
    {
        float available = Math.Max(1f, screen.X - 24f);
        int columns = Math.Clamp((int)(available - 24f) / 50, 1, Math.Clamp(capacity, 1, 13));
        int rows = Math.Max(1, (capacity + columns - 1) / columns);
        float width = Math.Min(available, Math.Max(520f, 24f + columns * 50f));
        float height = 244f + 50f * rows;
        float left = Math.Clamp(screen.X - width - 12f, 12f, 75f);
        float top = Math.Clamp(screen.Y - height - 8f, 8f, 280f);
        return new(columns, rows, left, top, width, height, 82 + 50 * rows);
    }

    public static WandPreviewFit Fit(Vector2 topLeft, Vector2 size)
    {
        float scale = Math.Max(0f, Math.Min(size.X / SceneSize.X, size.Y / SceneSize.Y));
        return new(topLeft + (size - SceneSize * scale) * 0.5f, scale);
    }
}

internal readonly record struct WandEditorLayout(int Columns, int Rows, float Left, float Top, float Width, float Height, int PreviewTop);

internal readonly record struct WandPreviewFit(Vector2 Origin, float Scale)
{
    public Vector2 Map(Vector2 local) => Origin + local * Scale;

    // Contain each rotated quad geometrically in the aspect-fitted canvas. The incoming
    // Terraria UI batch needs no scissor, shader, render target or state transitions.
    public Vector2 ClipStamp(Vector2 center, Vector2 size, float angle)
    {
        Vector2 distance = Vector2.Min(center, WandPreviewLayout.SceneSize - center);
        if (distance.X <= 0f || distance.Y <= 0f || size.X <= 0f || size.Y <= 0f)
            return Vector2.Zero;
        float c = Math.Abs(MathF.Cos(angle));
        float s = Math.Abs(MathF.Sin(angle));
        float halfWidth = (c * size.X + s * size.Y) * 0.5f;
        float halfHeight = (s * size.X + c * size.Y) * 0.5f;
        return size * (Scale * Math.Min(1f, Math.Min(distance.X / halfWidth, distance.Y / halfHeight)));
    }
}
