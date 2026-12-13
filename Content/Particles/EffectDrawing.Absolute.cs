using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    private static Texture2D softSpot;
    private static Texture2D ray;
    internal static Texture2D TaperedRay
    {
        get
        {
            if (ray != null) return ray;
            const int w = 128, h = 64;
            var pixels = new Color[w * h];
            for (int x = 0; x < w; x++)
            {
                float width = 1f - x / (float)w;
                for (int y = 0; y < h; y++)
                {
                    float edge = Math.Max(0, 1 - Math.Abs(2f * y / (h - 1) - 1) / width);
                    pixels[y * w + x] = Color.White * (edge * edge);
                }
            }
            ray = new Texture2D(Main.instance.GraphicsDevice, w, h);
            ray.SetData(pixels);
            return ray;
        }
    }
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

    internal static void ClearAbsoluteTextures()
    {
        var owned = softSpot;
        softSpot = null;
        if (owned != null) Main.QueueMainThreadAction(owned.Dispose);
        var ownedRay = ray;
        ray = null;
        if (ownedRay != null) Main.QueueMainThreadAction(ownedRay.Dispose);
    }
}

public sealed class AbsoluteTextureSystem : ModSystem
{
    public override void Unload() => EffectDrawing.ClearAbsoluteTextures();
}
