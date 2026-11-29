using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

// Both materials use a premultiplied texture in Terraria's AlphaBlend batch.
internal static class EffectDrawing
{
    // Keep asset handles (owned by tML) across draws and particle births.
    private static readonly Dictionary<string, Asset<Texture2D>> textures = new(StringComparer.Ordinal);

    internal static Asset<Texture2D> Texture(string path)
    {
        if (!textures.TryGetValue(path, out var asset))
        {
            asset = ModContent.Request<Texture2D>(path);
            textures.Add(path, asset);
        }
        return asset;
    }

    private static Texture2D softSpot;
    internal static Texture2D SoftSpot
    {
        get
        {
            if (softSpot != null) return softSpot;
            const int size = 96;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x, y) * (2f / (size - 1)) - Vector2.One;
                    float weight = Math.Max(0, 1 - p.LengthSquared());
                    pixels[y * size + x] = Color.White * (weight * weight * weight);
                }
            softSpot = new Texture2D(Main.instance.GraphicsDevice, size, size);
            softSpot.SetData(pixels);
            return softSpot;
        }
    }

    internal static void Clear()
    {
        textures.Clear();
        var owned = softSpot;
        softSpot = null;
        if (owned != null) Main.QueueMainThreadAction(owned.Dispose);
    }

    internal static Color Surface(Color straight, float opacity) =>
        Color.FromNonPremultiplied(straight.R, straight.G, straight.B, straight.A) * Math.Clamp(opacity, 0f, 1f);

    internal static Color Emission(Color straight, float intensity)
    {
        Color color = Surface(straight, intensity);
        color.A = 0; // Preserve the destination while adding the texture's covered light.
        return color;
    }
}
