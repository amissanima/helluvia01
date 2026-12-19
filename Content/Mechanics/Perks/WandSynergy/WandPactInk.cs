using System;
using helluvia01.Content.Mechanics.TinkerWands.Engine;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace helluvia01.Content.Mechanics.Perks.WandSynergy;

// One small stamp made from the existing EffectDrawing materials. Not a damage tell or a post-process.
internal static class WandPactInk
{
    internal const int Count = 7;
    internal const int Duration = 18;

    private readonly record struct Style(Color Ink, int Points, float Spin, float Width, float Height, float Opening);
    private static readonly Style[] Styles =
    [
        new(new(91, 221, 255),  2,  0.20f, 0.65f, 1.00f,  0.10f), // ink nib
        new(new(255, 198, 94),  4, -0.55f, 0.82f, 0.82f,  0.78f), // closing proof
        new(new(128, 234, 153), 5,  1.65f, 1.00f, 0.72f, -0.20f), // tumbling lots
        new(new(255, 125, 211), 3, -0.28f, 0.72f, 1.00f,  0.00f), // three voices
        new(new(189, 128, 255), 2,  0.75f, 1.15f, 0.60f,  0.10f), // braided fuse
        new(new(255, 105, 51),  6, -0.42f, 0.52f, 1.00f,  0.53f), // hourglass sand
        new(new(255, 57, 103),  7, -1.85f, 1.05f, 0.85f, -0.10f)  // reverse inscription
    ];

    internal static int LeadIndex(WandPactMark marks)
    {
        for (int i = Count - 1; i >= 0; i--)
            if (((int)marks & (1 << i)) != 0) return i;
        return -1;
    }

    internal static void Draw(SpriteBatch batch, Vector2 center, float aim, float radius, int index, float progress)
    {
        if ((uint)index >= Count || progress < 0f || progress >= 1f || radius < 2f) return;
        Style style = Styles[index];
        float gather = MathHelper.SmoothStep(0f, 1f, Math.Min(1f, progress / .21f));
        float recover = MathHelper.SmoothStep(0f, 1f, Math.Clamp((progress - .21f) / .79f, 0f, 1f));
        float pulse = gather * (1f - recover);
        float arcRadius = radius * (1.12f - .59f * gather + .89f * recover);
        Color core = Color.Lerp(style.Ink, Color.White, .73f);
        Color dark = Color.Lerp(new Color(10, 6, 25), style.Ink, .16f);
        Vector2 oval = new(style.Width, style.Height);

        Stamp(EffectDrawing.SoftBloomCircle, center, new Vector2(radius * 2.6f), 0f,
            EffectDrawing.Emission(style.Ink, pulse * .45f));
        Stamp(EffectDrawing.SoftShockwaveRing, center, oval * (2.6f * arcRadius), aim,
            EffectDrawing.Surface(dark, pulse * .86f));
        Stamp(EffectDrawing.SoftShockwaveRing, center, oval * (2.2f * arcRadius), aim,
            EffectDrawing.Emission(style.Ink, pulse * .52f));

        for (int j = 0; j < style.Points; j++)
        {
            float a = style.Opening + j * MathHelper.TwoPi / style.Points + style.Spin * progress;
            Vector2 offset = (a.ToRotationVector2() * oval * arcRadius).RotatedBy(aim);
            Vector2 size = new Vector2(.60f + .38f * gather, .26f) * radius;
            Stamp(EffectDrawing.SoftSharpDiamond, center + offset, size * 1.24f, a + aim,
                EffectDrawing.Surface(dark, .83f * pulse));
            Stamp(EffectDrawing.SoftSharpDiamond, center + offset, size, a + aim,
                EffectDrawing.Emission(style.Ink, pulse));
        }

        float flash = pulse * (1f - Math.Clamp(Math.Abs(progress - .24f) * 3.6f, 0f, 1f));
        Stamp(EffectDrawing.PointedStarRay, center, new Vector2(1.9f, .43f) * radius,
            aim + style.Opening, EffectDrawing.Emission(core, flash));

        void Stamp(Texture2D texture, Vector2 at, Vector2 size, float angle, Color tint)
        {
            Vector2 dimensions = new(texture.Width, texture.Height);
            batch.Draw(texture, at, null, tint, angle, dimensions * .5f, size / dimensions, SpriteEffects.None, 0f);
        }
    }
}
