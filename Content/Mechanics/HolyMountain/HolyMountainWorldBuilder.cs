using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.HolyMountain;

internal static class HolyMountainWorldBuilder
{
    internal static void Build()
    {
        int stone = ModContent.TileType<HolyMountainStone>();
        int wall = ModContent.WallType<HolyMountainWall>();
        for (int x = 40; x < HolyMountainLayout.Width - 40; x++)
        for (int y = 50; y < HolyMountainLayout.Height - 48; y++)
        {
            Tile tile = Main.tile[x, y];
            tile.ClearEverything();
            tile.TileType = (ushort)stone;
            tile.HasTile = true;
            tile.WallType = (ushort)wall;
        }

        Carve(HolyMountainLayout.Sanctuary, wall);
        Carve(HolyMountainLayout.Passage, wall);
        Carve(HolyMountainLayout.Work, wall);
        Main.spawnTileX = HolyMountainLayout.Spawn.X;
        Main.spawnTileY = HolyMountainLayout.Spawn.Y;
    }

    private static void Carve(Rectangle room, int wall)
    {
        for (int x = room.Left; x < room.Right; x++)
        for (int y = room.Top; y < room.Bottom; y++)
        {
            Tile tile = Main.tile[x, y];
            tile.ClearTile();
            tile.WallType = (ushort)wall;
        }
    }
}
