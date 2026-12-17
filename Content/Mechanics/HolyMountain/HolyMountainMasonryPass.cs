using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.HolyMountain;

// Architectural material assignment, independent of collision generation.
// Whole courses and structural masses share a material; never randomize each
// block independently, as that destroys the continuous masonry pattern.
internal static class HolyMountainMasonryPass
{
    private const int BridgeDeckThickness = 4;
    private const int UndercroftHeight = 56;
    private const int GateHalfWidth = 7;
    private const int TemplePlinthHalfWidth = 16;
    private const int SecretFloor = 236;
    private const int FoundationCourseHeight = 12;

    internal static void Apply()
    {
        ushort stone = (ushort)ModContent.TileType<HolyMountainStone>();
        ushort weathered = (ushort)ModContent.TileType<HolyMountainWeatheredStone>();
        ushort cornice = (ushort)ModContent.TileType<HolyMountainCornice>();
        ushort pillar = (ushort)ModContent.TileType<HolyMountainPillar>();
        ushort relief = (ushort)ModContent.TileType<HolyMountainReliefStone>();
        ushort rubble = (ushort)ModContent.TileType<HolyMountainRubbleStone>();
        ushort sanctuaryWall = (ushort)ModContent.WallType<HolyMountainWall>();
        ushort recess = (ushort)ModContent.WallType<HolyMountainRecessWall>();
        ushort templeWall = (ushort)ModContent.WallType<HolyMountainTempleWall>();
        ushort reliefWall = (ushort)ModContent.WallType<HolyMountainReliefWall>();

        Rectangle sanctuary = HolyMountainLayout.Sanctuary;
        Rectangle passage = HolyMountainLayout.Passage;
        Rectangle temple = HolyMountainLayout.Work;
        int floor = HolyMountainLayout.FloorY;
        int center = HolyMountainLayout.AzothAnchor.X;

        for (int x = 40; x < HolyMountainLayout.Width - 40; x++)
        for (int y = 50; y < HolyMountainLayout.Height - 48; y++)
        {
            Tile tile = Main.tile[x, y];
            bool inPassage = x >= passage.Left && x < passage.Right;
            bool inTemple = x >= temple.Left && x < temple.Right;
            bool inSanctuary = x >= sanctuary.Left && x < sanctuary.Right;
            bool gate = Math.Abs(x - temple.Left) <= GateHalfWidth;
            bool exposedTop = !Main.tile[x, y - 1].HasTile;
            bool exposedBottom = !Main.tile[x, y + 1].HasTile;
            bool exposedSide = !Main.tile[x - 1, y].HasTile || !Main.tile[x + 1, y].HasTile;

            if (tile.HasTile && tile.TileType == stone)
            {
                ushort material = stone;
                // Large coherent regions of weathered rubble and compact ashlar.
                if (inSanctuary && y < floor || Patch(x, y) % 5 == 0)
                    material = weathered;

                // Continuous bridge deck and foundation moldings.
                if (y >= floor && y < floor + BridgeDeckThickness && inPassage)
                    material = y == floor + 1 || y == floor + BridgeDeckThickness - 1 ? cornice : relief;
                else if (inPassage && y >= floor + BridgeDeckThickness &&
                         y < floor + BridgeDeckThickness + UndercroftHeight)
                    material = y < floor + BridgeDeckThickness + 5 ? cornice :
                        y >= floor + BridgeDeckThickness + UndercroftHeight - 3 ? relief : pillar;
                else if (gate && y >= passage.Top - 8 && y < floor)
                    material = exposedBottom || exposedTop ? cornice : pillar;
                else if (inTemple && Math.Abs(x - center) <= TemplePlinthHalfWidth &&
                         y >= floor - 8 && y < floor)
                    material = exposedTop ? cornice : relief;
                else if (y == floor || y == SecretFloor)
                    material = inSanctuary && y == floor ? weathered : cornice;
                else if (y < floor && y >= floor - 2 && exposedTop)
                    material = rubble;
                else if (inTemple && y < floor && (exposedBottom || exposedSide))
                    material = exposedBottom ? cornice : pillar;
                else if (y > floor + 5 && y < floor + 2 * FoundationCourseHeight &&
                         (x % 32 >= 10 && x % 32 < 14))
                    material = relief;
                else if (y < floor && inSanctuary && (exposedBottom || exposedSide))
                    material = rubble;

                // A recessed bedding course separates the bright moldings from
                // the deep foundation. Keep the deck and the secret shaft intact.
                if (inTemple && y > floor && y <= floor + 3)
                    material = y == floor + 1 ? relief : weathered;
                if (inPassage && y == floor + BridgeDeckThickness &&
                    Main.tile[x, y - 1].HasTile && exposedSide)
                    material = relief;
                // Soften the threshold shoulders without changing the opening.
                if (gate && y >= passage.Top - 8 && y < floor &&
                    Math.Abs(x - temple.Left) >= GateHalfWidth - 1 && !exposedBottom)
                    material = weathered;

                tile.TileType = material;
            }

            // Replace every vanilla wall within this subworld's generated mass.
            // Retain the original recess/arch distinction in the composition.
            if (tile.WallType == WallID.ObsidianBrick)
                tile.WallType = recess;
            else if (tile.WallType == WallID.MarbleBlock)
                tile.WallType = reliefWall;
            else if (tile.WallType == sanctuaryWall && inTemple)
            {
                bool panel = Math.Abs(x - center) <= 12 && y >= floor - 72 && y < floor - 12;
                bool sidePanel = (Math.Abs(x - (temple.Left + 20)) <= 3 ||
                                  Math.Abs(x - (temple.Right - 20)) <= 3) &&
                                 y >= floor - 42 && y < floor - 4;
                tile.WallType = panel || sidePanel ? reliefWall : templeWall;
            }
        }
    }

    private static uint Patch(int x, int y)
    {
        unchecked
        {
            uint v = (uint)(x / 12 + 23) * 374761393u ^ (uint)(y / 8 + 19) * 668265263u;
            return (v ^ (v >> 13)) * 1274126177u;
        }
    }
}
