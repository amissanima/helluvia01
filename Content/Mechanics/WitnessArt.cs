using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

[Autoload(Side = ModSide.Client)]
public sealed class WitnessArt : ModSystem
{
    internal const string Root = "helluvia01/Content/Assets/LastWitness/";
    private static readonly Dictionary<string, Asset<Texture2D>> assets = new();
    private static readonly Dictionary<(string Prefix, int Number), string> frames = new();
    internal static string Frame(string prefix, int number) => frames[(prefix, number)];

    private static readonly Dictionary<string,string[]> galleries = new();
    internal static string[] Gallery(string folder) => galleries[folder];

    public override void Load()
    {
        const string folder = "Content/Assets/LastWitness/";
        foreach (string file in Mod.GetFileNames())
            if (file.StartsWith(folder) && (file.EndsWith(".rawimg") || file.EndsWith(".png")))
            {
                string key = file[folder.Length..file.LastIndexOf('.')];
                int split = key.LastIndexOf('_') + 1;
                if (split > 0 && int.TryParse(key.Substring(split), out int number))
                    frames[(key[..split],number)] = key;
                assets[key] = ModContent.Request<Texture2D>(Root + key, AssetRequestMode.ImmediateLoad);
            }
        foreach (var group in assets.Keys.GroupBy(key => key[..key.LastIndexOf('/')]))
            galleries[group.Key] = group.OrderBy(key => key,System.StringComparer.Ordinal).ToArray();
    }
    internal static Texture2D Get(string key) => assets[key].Value;
    internal static void Draw(string key, Vector2 pos, Vector2 size, Color color, float angle = 0,
        SpriteEffects flip = SpriteEffects.None)
    {
        Texture2D tex = Get(key);
        Main.spriteBatch.Draw(tex, pos, null, color, angle, tex.Size() / 2, size / tex.Size(), flip, 0);
    }
    public override void Unload() { galleries.Clear(); frames.Clear(); assets.Clear(); }
}
