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
    private const int SolidLightFloor = 79;
    private const int WallLightFloor = 53;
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
        // Material-specific grading: cool charcoal recesses, warm bronze
        // moldings, and muted neutral stone instead of one olive wash.
        Color grade = material switch
        {
            0 => new Color(207,195,182),
            1 => new Color(180,168,158),
            2 => new Color(230,206,171),
            3 => new Color(209,190,171),
            4 => new Color(215,193,166),
            5 => new Color(186,175,162),
            6 => new Color(166,175,185),
            7 => new Color(204,190,181),
            8 => new Color(174,191,205),
            _ => new Color(207,185,163)
        };
        tint = new Color(tint.R*grade.R/255,tint.G*grade.G/255,tint.B*grade.B/255);
        batch.Draw(_atlas.Value, position, source, tint);
        if (!wall && SubworldLibrary.SubworldSystem.IsActive<HolyMountainSubworld>())
            HolyMountainSceneArt.DrawSolidCell(i, j, batch);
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
