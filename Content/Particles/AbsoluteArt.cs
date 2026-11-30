using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;

namespace helluvia01.Content.Particles;

internal static class AbsoluteArt
{
    internal const string Root = "helluvia01/Content/Assets/Absolute/";
    internal static readonly Color Ivory = new(255, 239, 206), Gold = new(248, 193, 126), Lilac = new(183, 159, 243);
    internal static readonly string[] Feathers = { "Particles/FeatherA", "Particles/FeatherB", "Particles/ShardA" };
    internal static readonly string[] Eyes = Frames("Eyes/Blink/");
    private static string[] Frames(string folder) => new[] { folder+"00", folder+"01", folder+"02", folder+"03", folder+"04", folder+"05" };
    internal static float Ramp(float value, float start, float end) =>
        MathHelper.SmoothStep(0, 1, Math.Clamp((value - start) / (end - start), 0f, 1f));

    internal static void Draw(string sprite, Vector2 world, Vector2 size, float rotation, Color tint,
    float opacity = 1f, List<DrawData> layer = null, Rectangle? source = null, bool emission = false,
    SpriteEffects effects = SpriteEffects.None)
{
    if (opacity <= .001f || size.X <= 0 || size.Y <= 0) return;
    var texture = EffectDrawing.Texture(Root + sprite).Value;
    Vector2 extent = source?.Size() ?? texture.Size();
    Color color = emission ? EffectDrawing.Emission(tint, opacity) : EffectDrawing.Surface(tint, opacity);
    var data = new DrawData(texture, world - Main.screenPosition, source, color,
        rotation, extent * .5f, size / extent, effects, 0f);
    if (layer == null) Main.EntitySpriteDraw(data);
    else layer.Add(data);
}

    internal static void Blade(Vector2 grip, float angle, float scale, float time, float open,
        List<DrawData> layer = null, float opacity = 1f, bool flip = false)
    {
        Vector2 axis = angle.ToRotationVector2(), normal = new(-axis.Y, axis.X);
        float breath = .5f + .5f * MathF.Sin(time * .048f);
        int dir = flip ? -1 : 1;
        SpriteEffects fx = flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

        // Холст 80x112, рукоять в (17, 91). При отражении по горизонтали компенсируем угол и смещение центра.
        float rotation = flip ? angle + MathHelper.Pi - 0.99f : angle + 0.99f;
        Vector2 hiltToCenter = new Vector2(23f * dir, -35f).RotatedBy(rotation) * scale;
        Vector2 center = grip + hiltToCenter;

        float split = Ramp(open, .25f, .95f);
        Draw("Sword/Item", center, new Vector2(80, 112) * scale, rotation, Color.White, opacity * (1 - split), layer, effects: fx);
        Draw("Sword/Glow/Item", center, new Vector2(80, 112) * scale, rotation, Ivory,
            opacity * (.12f + breath * .18f) * (1 - split), layer, emission: true, effects: fx);

        Vector2 size = new Vector2(104, 104) * scale;
        Draw("Sword/Grip", grip + axis * (7 * scale), new Vector2(34) * scale, rotation, Ivory, opacity * split, layer, effects: fx);
        Draw("Sword/Layers/Core", center, size, rotation, Color.White, opacity * split * (.72f + .28f * breath), layer, emission: true, effects: fx);

        float gap = (.8f + breath + 14f * split) * scale;
        for (int i = 0; i < 2; i++)
        {
            int side = i == 0 ? -1 : 1;
            Vector2 offset = normal * (side * gap);
            Draw(i == 0 ? "Sword/Layers/HelixA" : "Sword/Layers/HelixB",
                center + offset, size, rotation + side * dir * split * .27f, Ivory,
                opacity * (.14f + .20f * breath) * (1f - split), layer, emission: true, effects: fx);
            Draw(i == 0 ? "Sword/Layers/FragmentHelixA" : "Sword/Layers/FragmentHelixB",
                center + offset * 1.45f, size, rotation + side * dir * split * .48f, Color.White,
                opacity * split, layer, effects: fx);
        }

        float orbit = time * .042f;
        for (int i = 0; i < 3; i++)
        {
            float phase = MathF.Sin(orbit * (i + 1));
            Draw("Halo/Ring", center + axis * ((i - 1) * 19f * scale),
                new Vector2(35 + 3 * i, 3 + 12 * Math.Abs(phase)) * scale,
                angle + MathHelper.PiOver2 + phase * .58f, i == 1 ? Lilac : Gold,
                (.35f + .38f * split) * opacity, layer, emission: true);
        }

        float alignment = MathF.Pow(Math.Abs(MathF.Cos(orbit)), 60);
        Draw("Throne/Effects/CrossFlash", center, new Vector2(42, 29) * scale, angle,
            Ivory, alignment * opacity, layer, emission: true);
    }
}
