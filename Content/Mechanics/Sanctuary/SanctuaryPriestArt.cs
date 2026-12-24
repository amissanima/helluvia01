using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Sanctuary;

// Share the sanctuary palette across the dialogue portrait and every world pose.
// Never mutate the content manager's texture. Build the small sheets once per load.
public sealed class SanctuaryPriestArt : ModSystem
{
    private readonly Dictionary<string, Texture2D> _sheets = new();
    private const float CrossBrightness = .68f;
    private const float OutlineOpacity = .76f;

    internal Texture2D Sheet(string path)
    {
        if (_sheets.TryGetValue(path, out var cached) && !cached.IsDisposed) return cached;
        var source = ModContent.Request<Texture2D>(path, AssetRequestMode.ImmediateLoad).Value;
        int w = source.Width;
        var pixels = new Color[w * source.Height];
        source.GetData(pixels);
        for (int i = 0; i < pixels.Length; i++)
        {
            Color c = pixels[i];
            if (c.A == 0) continue;
            // Keep the spell above the hand and the gold embroidery intact.
            int row = i / w % 64;
            if (row >= 34 && row <= 46 && c.B > c.R + 45 && c.G > c.R + 35)
                pixels[i] = Color.Lerp(new Color(42, 63, 107), c, CrossBrightness);
            else if (c.R < 64 && c.G < 58 && c.B < 81 &&
                (i % w == 0 || i % w == w - 1 || row == 0 || row == 63 ||
                 pixels[i-1].A == 0 || pixels[i+1].A == 0 ||
                 pixels[i-w].A == 0 || pixels[i+w].A == 0))
                pixels[i] = c * OutlineOpacity;
        }
        var result = new Texture2D(source.GraphicsDevice, w, source.Height);
        result.SetData(pixels);
        _sheets[path] = result;
        return result;
    }

    public override void Unload()
    {
        if (_sheets.Count == 0) return;
        var old = new List<Texture2D>(_sheets.Values);
        _sheets.Clear();
        Main.QueueMainThreadAction(() =>
        {
            foreach (var sheet in old) sheet.Dispose();
        });
    }
}
