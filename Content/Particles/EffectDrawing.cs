using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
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

    internal static void Clear() => textures.Clear();

    internal static Color Surface(Color straight, float opacity) =>
        Color.FromNonPremultiplied(straight.R, straight.G, straight.B, straight.A) * Math.Clamp(opacity, 0f, 1f);

    internal static Color Emission(Color straight, float intensity)
    {
        Color color = Surface(straight, intensity);
        color.A = 0; // Preserve the destination while adding the texture's covered light.
        return color;
    }
}
