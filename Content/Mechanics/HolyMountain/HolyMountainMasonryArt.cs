#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.HolyMountain;

// Each band is a continuous 8 x 8 tile material, not 64 unrelated tile images.
// The source coordinates are world-anchored, so masonry joints cross tile seams.
public sealed class HolyMountainMasonryArt : ModSystem
{
    private const int TilePixels = 16;
    private const int PatternTiles = 8;
    private const int BandPixels = TilePixels * PatternTiles;
    private const int SolidLightFloor = 166;
    private const int WallLightFloor = 140;
    private const string AtlasPath = "helluvia01/Content/Mechanics/HolyMountain/Assets/MasonryAtlas";

    private static Asset<Texture2D>? _atlas;

    public override void Load()
    {
        if (!Main.dedServ)
            _atlas = ModContent.Request<Texture2D>(AtlasPath, AssetRequestMode.ImmediateLoad);
    }

    public override void Unload() => _atlas = null;

    internal static bool Draw(int i, int j, int material, bool wall, SpriteBatch batch)
    {
        if (_atlas == null)
            return true;

        int sx = (i & (PatternTiles - 1)) * TilePixels;
        int sy = material * BandPixels + (j & (PatternTiles - 1)) * TilePixels;
        Rectangle source = new(sx, sy, TilePixels, TilePixels);
        Vector2 offset = Main.drawToScreen ? Vector2.Zero : new Vector2(Main.offScreenRange);
        Vector2 position = new Vector2(i * TilePixels, j * TilePixels) - Main.screenPosition + offset;

        Color light = Lighting.GetColor(i, j);
        // The old solid silhouette was unreadable in unlit terrain. Keep the
        // material visible at a restrained baseline without emissive glow.
        int floor = wall ? WallLightFloor : SolidLightFloor;
        Color tint = new(Math.Max((int)light.R, floor),
            Math.Max((int)light.G, floor), Math.Max((int)light.B, floor));
        batch.Draw(_atlas.Value, position, source, tint);
        return false;
    }
}

public abstract class HolyMountainMasonryTile : ModTile
{
    // A valid Terraria framing texture is retained for the engine's fallback;
    // the actual appearance is drawn from the custom pixel-art atlas.
    public override string Texture => "Terraria/Images/Tiles_" + TileID.MarbleBlock;
    protected abstract int Material { get; }
    protected abstract Color MapColor { get; }

    public override void SetStaticDefaults()
    {
        Main.tileSolid[Type] = true;
        Main.tileBlockLight[Type] = true;
        Main.tileNoSunLight[Type] = true;
        Main.tileMergeDirt[Type] = false;
        MineResist = 999f;
        MinPick = 9999;
        AddMapEntry(MapColor);
    }

    public override bool CanKillTile(int i, int j, ref bool blockDamaged) => false;
    public override bool CanExplode(int i, int j) => false;
    public override bool Slope(int i, int j) => false;
    public override bool PreDraw(int i, int j, SpriteBatch spriteBatch) =>
        HolyMountainMasonryArt.Draw(i, j, Material, false, spriteBatch);
}

public abstract class HolyMountainMasonryWall : ModWall
{
    public override string Texture => "Terraria/Images/Wall_" + WallID.MarbleBlock;
    protected abstract int Material { get; }
    protected abstract Color MapColor { get; }
    protected abstract Vector3 Ambient { get; }

    public override void SetStaticDefaults()
    {
        Main.wallHouse[Type] = false;
        AddMapEntry(MapColor);
    }

    public override bool CanExplode(int i, int j) => false;
    public override void KillWall(int i, int j, ref bool fail) => fail = true;

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        Vector3 c = Ambient;
        r = c.X;
        g = c.Y;
        b = c.Z;
    }

    public override bool PreDraw(int i, int j, SpriteBatch spriteBatch)
    {
        bool fallback = HolyMountainMasonryArt.Draw(i, j, Material, true, spriteBatch);
        if (!fallback && SubworldLibrary.SubworldSystem.IsActive<HolyMountainSubworld>())
            HolyMountainSceneArt.DrawWallCell(i, j, spriteBatch);
        return fallback;
    }
}
