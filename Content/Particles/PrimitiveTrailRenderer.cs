#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;

namespace helluvia01.Content.Particles;

/// <summary>
/// Универсальный вершинный рендерер плавных шлейфов, дуг и лент (в стиле Calamity PrimitiveRenderer).
/// </summary>
internal static class PrimitiveTrailRenderer
{
    private static VertexPositionColorTexture[] _buffer = new VertexPositionColorTexture[256];

    /// <summary>
    /// Рисует сплошную сужающуюся ленту по списку мировых координат (от головы [0] к хвосту [Count-1]).
    /// Автоматически управляет перезапуском SpriteBatch и восстанавливает его состояние.
    /// </summary>
    public static void DrawTrail(
        IReadOnlyList<Vector2> worldPoints,
        Func<float, float> widthFunc,
        Func<float, Color> colorFunc,
        Texture2D? patternTexture = null,
        BlendState? blendState = null,
        float uvRepeat = 1f)
    {
        int count = worldPoints.Count;
        if (count < 2)
            return;

        int requiredVerts = count * 2;
        if (_buffer.Length < requiredVerts)
            _buffer = new VertexPositionColorTexture[Math.Max(requiredVerts, _buffer.Length * 2)];

        Vector2 prevPos = Vector2.Zero;
        int validCount = 0;

        for (int i = 0; i < count; i++)
        {
            Vector2 current = worldPoints[i];
            if (current == Vector2.Zero)
                break;

            float progress = i / (float)(count - 1);

            Vector2 tangent;
            if (i == 0)
            {
                Vector2 next = worldPoints[1];
                tangent = (current - next).SafeNormalize(Vector2.UnitX);
            }
            else
            {
                tangent = (prevPos - current).SafeNormalize(Vector2.UnitX);
            }

            Vector2 normal = new(-tangent.Y, tangent.X);
            float halfWidth = widthFunc(progress) * 0.5f;
            Color color = colorFunc(progress);

            Vector2 screenPos = current - Main.screenPosition;
            float u = progress * uvRepeat;

            _buffer[validCount * 2] = new VertexPositionColorTexture(
                new Vector3(screenPos + normal * halfWidth, 0f), color, new Vector2(u, 0f));
            _buffer[validCount * 2 + 1] = new VertexPositionColorTexture(
                new Vector3(screenPos - normal * halfWidth, 0f), color, new Vector2(u, 1f));

            prevPos = current;
            validCount++;
        }

        if (validCount < 2)
            return;

        SpriteBatch sb = Main.spriteBatch;
        GraphicsDevice gd = Main.instance.GraphicsDevice;

        sb.End();
        sb.Begin(
            SpriteSortMode.Immediate,
            blendState ?? BlendState.Additive,
            patternTexture != null ? SamplerState.LinearWrap : SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Main.GameViewMatrix.TransformationMatrix);

        gd.Textures[0] = patternTexture ?? TextureAssets.MagicPixel.Value;
        gd.DrawUserPrimitives(PrimitiveType.TriangleStrip, _buffer, 0, (validCount - 1) * 2);

        sb.End();
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            Main.DefaultSamplerState,
            DepthStencilState.None,
            Main.Rasterizer,
            null,
            Main.GameViewMatrix.TransformationMatrix);
    }

    /// <summary>
    /// Удобный хелпер для двухцветного градиентного шлейфа с плавным входом и острым сужением к концу.
    /// </summary>
    public static void DrawGradientTrail(
        IReadOnlyList<Vector2> worldPoints,
        float baseWidth,
        Color startColor,
        Color endColor,
        float opacity = 1f,
        bool headTaper = true,
        Texture2D? patternTexture = null)
    {
        DrawTrail(
            worldPoints,
            progress =>
            {
                float decay = 1f - progress;
                float taper = headTaper ? MathHelper.Clamp(progress * 5f, 0.15f, 1f) : 1f;
                return baseWidth * taper * MathF.Pow(decay, 1.25f);
            },
            progress =>
            {
                float decay = 1f - progress;
                float taper = headTaper ? MathHelper.Clamp(progress * 5f, 0.15f, 1f) : 1f;
                Color c = Color.Lerp(startColor, endColor, progress);
                return c * (decay * decay * 0.88f * opacity * taper);
            },
            patternTexture,
            BlendState.Additive
        );
    }
}