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

    internal static void Glow(Vector2 center, Vector2 size, float angle, float opacity,
        List<DrawData> layer = null, Color? tint = null)
    {
        if (opacity <= .001f || size.X <= 0 || size.Y <= 0) return;
        var spot = EffectDrawing.SoftSpot;
        var data = new DrawData(spot, center - Main.screenPosition, null, EffectDrawing.Emission(tint ?? Gold, opacity),
            angle, spot.Size() * .5f, size / spot.Size(), SpriteEffects.None, 0);
        if (layer == null) Main.EntitySpriteDraw(data);
        else layer.Add(data);
    }

    internal static void Laser(Vector2 origin, Vector2 direction, float length, float opacity, float width = 1f)
    {
        if (length <= 0 || opacity <= 0) return;
        var spot = EffectDrawing.TaperedRay;
        Vector2 center = origin - Main.screenPosition;
        Vector2 root = new(0, spot.Height * .5f);
        float angle = direction.ToRotation();
        Main.EntitySpriteDraw(spot, center, null, EffectDrawing.Emission(Ivory, .75f * opacity),
            angle, root, new Vector2(length, 27 * width) / spot.Size(), SpriteEffects.None);
        Main.EntitySpriteDraw(spot, center, null, EffectDrawing.Emission(Color.White, opacity),
            angle, root, new Vector2(length, 8 * width) / spot.Size(), SpriteEffects.None);
    }

    internal static void Lightning(Vector2 origin, Vector2 direction, float length, float radius, float phase, float opacity)
    {
        if (opacity <= .01f || length < 2) return;
        Vector2 normal = new(-direction.Y, direction.X);
        int steps = Math.Clamp((int)(length / 16), 4, 80);
        Vector2 previous = origin;
        for (int i = 1; i <= steps; i++)
        {
            float t = i / (float)steps;
            float coil = MathF.Sin(t * 21 + phase) + .27f * MathF.Sin(i * 13.7f + MathF.Floor(phase * 2));
            Vector2 next = origin + direction * (length * t) + normal * (radius * coil * MathF.Sin(MathHelper.Pi * t));
            Vector2 segment = next - previous;
            Main.EntitySpriteDraw(Terraria.GameContent.TextureAssets.MagicPixel.Value, previous - Main.screenPosition,
                new Rectangle(0, 0, 1, 1), EffectDrawing.Emission(Color.White, opacity), segment.ToRotation(),
                new Vector2(0, .5f), new Vector2(segment.Length() + 1, 1.8f), SpriteEffects.None);
            previous = next;
        }
    }

    internal static void Draw(string sprite, Vector2 world, Vector2 size, float rotation, Color tint,
        float opacity = 1f, List<DrawData> layer = null, Rectangle? source = null, bool emission = false)
    {
        if (opacity <= .001f || size.X <= 0 || size.Y <= 0) return;
        var texture = EffectDrawing.Texture(Root + sprite).Value;
        Vector2 extent = source?.Size() ?? texture.Size();
        Color color = emission ? EffectDrawing.Emission(tint, opacity) : EffectDrawing.Surface(tint, opacity);
        var data = new DrawData(texture, world - Main.screenPosition, source, color,
            rotation, extent * .5f, size / extent, SpriteEffects.None, 0f);
        if (layer == null) Main.EntitySpriteDraw(data);
        else layer.Add(data);
    }

    internal static void Blade(Vector2 grip, float angle, float scale, float time, float open,
        List<DrawData> layer = null, float opacity = 1f)
    {
        Vector2 axis = angle.ToRotationVector2(), normal = new(-axis.Y, axis.X);
        float breath = .5f + .5f * MathF.Sin(time * .048f);
        // Sword/Item and its glow share an 80x112 canvas. Register both at its painted hilt (17, 91).
        float rotation = angle + 1.02f;
        Vector2 center = grip + new Vector2(23,-35).RotatedBy(rotation) * scale;
        float split = Ramp(open,.32f,.96f);
        Glow(center, new Vector2(111, 36) * scale, angle, opacity * (.18f + .1f * breath), layer);
        Draw("Sword/Item",center,new Vector2(80,112)*scale,rotation,Color.White,opacity*(1-split),layer);
        Draw("Sword/Glow/Item",center, new Vector2(80,112)*scale,rotation,Ivory,
            opacity*(.05f + breath*.13f)*(1-split),layer);
        Vector2 size = new Vector2(104, 104) * scale;
        Draw("Sword/Grip", grip + axis * (7 * scale), new Vector2(34) * scale, rotation, Ivory, opacity*split, layer);
        Draw("Sword/Layers/Core", center, size, rotation, Color.White, opacity * split * (.62f + .36f * breath), layer);
        float gap = (.8f + breath + 15f * split) * scale;
        for (int i = 0; i < 2; i++)
        {
            int side = i == 0 ? -1 : 1;
            Vector2 offset = normal * (side * gap);
            Draw(i == 0 ? "Sword/Layers/HelixA" : "Sword/Layers/HelixB",
                center + offset, size, rotation + side * split * .27f, Ivory, opacity * (.05f+.17f*breath) * (1f-split), layer);
            Draw(i == 0 ? "Sword/Layers/FragmentHelixA" : "Sword/Layers/FragmentHelixB",
                center + offset * 1.5f, size, rotation + side * split * .48f, Color.White, opacity * split, layer);
        }
        float orbit = time * .042f;
        for (int i = 0; i < 3; i++)
        {
            float phase = MathF.Sin(orbit * (i + 1));
            Draw("Halo/Ring", center + axis * ((i - 1) * 19f * scale),
                new Vector2(35 + 3*i, 3 + 12*Math.Abs(phase)) * scale,
                angle + MathHelper.PiOver2 + phase * .58f, i == 1 ? Lilac : Gold, (.28f + .34f*split) * opacity, layer);
        }
        float alignment = MathF.Pow(Math.Abs(MathF.Cos(orbit)), 60);
        Draw("Throne/Effects/CrossFlash", center, new Vector2(42, 29) * scale, angle,
            Ivory, alignment * opacity, layer);
    }
}
