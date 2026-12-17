using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.HolyMountain;

public sealed class HolyMountainStone : ModTile
{
    public override string Texture => "Terraria/Images/Tiles_" + TileID.MarbleBlock;

    public override void SetStaticDefaults()
    {
        Main.tileSolid[Type] = true;
        Main.tileBlockLight[Type] = true;
        Main.tileNoSunLight[Type] = true;
        MineResist = 999f;
        MinPick = 9999;
        AddMapEntry(new Color(170, 158, 136));
    }

    public override bool CanKillTile(int i, int j, ref bool blockDamaged) => false;
    public override bool CanExplode(int i, int j) => false;
    public override bool Slope(int i, int j) => false;
}

public sealed class HolyMountainWall : ModWall
{
    public override string Texture => "Terraria/Images/Wall_" + WallID.MarbleBlock;

    public override void SetStaticDefaults()
    {
        Main.wallHouse[Type] = false;
        AddMapEntry(new Color(86, 78, 63));
    }

    public override bool CanExplode(int i, int j) => false;
    public override void KillWall(int i, int j, ref bool fail) => fail = true;
    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        r = 0.35f;
        g = 0.30f;
        b = 0.22f;
    }
}
