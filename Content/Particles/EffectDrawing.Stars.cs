using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    // Opposite rays share a centered diamond, so every axis has equal reach on both sides.
    internal static void DrawSymmetricStar(SpriteBatch sb, Vector2 center, float length, float thickness, Color glow, float opacity,
        bool translucent = false)
    {
        Texture2D ray = SoftSharpDiamond;
        Vector2 origin = ray.Size() * 0.5f;
        for (int axis = 0; axis < 4; axis++)
        {
            bool diagonal = (axis & 1) != 0;
            float angle = axis * MathHelper.PiOver4;
            Vector2 scale = new(length * (diagonal ? 0.46f : 1f) / ray.Width,
                thickness * (diagonal ? 0.67f : 1f) / ray.Height);
            float glowPower = opacity * (diagonal ? 0.63f : 1.05f);
            float corePower = opacity * (diagonal ? 0.20f : 0.68f);
            sb.Draw(ray, center, null, translucent ? Surface(glow, glowPower * 0.75f) : Emission(glow, glowPower),
                angle, origin, scale * new Vector2(1f, 1.35f), SpriteEffects.None, 0f);
            sb.Draw(ray, center, null, translucent ? Surface(Color.White, corePower * 0.80f) : Emission(Color.White, corePower),
                angle, origin, scale * new Vector2(0.88f, 0.50f), SpriteEffects.None, 0f);
        }
    }
}