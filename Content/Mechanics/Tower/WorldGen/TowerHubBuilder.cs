#nullable enable
using System;
using helluvia01.Content.Mechanics.Tower.Archetypes;
using helluvia01.Content.Tiles.Tower;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Tower.Generation;

internal static class TowerHubBuilder
{
    internal static void Carve(
        int leftX,
        int topY,
        int width,
        int height,
        int wallType,
        int gateCenterX,
        TowerFloorLayoutData layout)
    {
        int innerLeft = Math.Max(leftX + 12, gateCenterX - 66);
        int innerRight = Math.Min(leftX + width - 12, gateCenterX + 66);
        int innerTop = topY;
        int innerBottom = topY + height; // Y = 82 — сам этот ряд остаётся твёрдым полом хаба!

        // Вырезаем полость хаба СТРОГО до innerBottom - 1, оставляя Y = innerBottom твёрдым полом
        for (int y = innerTop; y <= innerBottom - 1; y++)
        {
            for (int x = innerLeft; x <= innerRight; x++)
            {
                if (!WorldGen.InWorld(x, y, 4))
                    continue;

                Tile t = Main.tile[x, y];
                t.ClearTile();
                t.WallType = (ushort)wallType;
            }
        }

        // Украшаем хаб витражами, фресками и люстрами
        int midHubY = innerTop + height / 2;
        for (int wx = innerLeft + 24; wx <= innerRight - 24; wx += 18)
        {
            if (Math.Abs(wx - gateCenterX) <= 10)
                continue;

            for (int wy = midHubY - 5; wy <= midHubY + 3; wy++)
            {
                for (int dx = -2; dx <= 2; dx++)
                {
                    if (WorldGen.InWorld(wx + dx, wy, 4))
                        Main.tile[wx + dx, wy].WallType = WallID.RedStainedGlass;
                }
            }
            WorldGen.PlaceObject(wx, innerTop, TileID.Chandeliers, mute: true, style: 29);
        }

        layout.HubSpawnTile = new Point(gateCenterX, innerBottom - 2);

        // Подиум и портал эвакуации слева (innerLeft + 14)
        int leftPortalX = innerLeft + 14;
        for (int px = leftPortalX - 3; px <= leftPortalX + 3; px++)
        {
            Tile pTile = Main.tile[px, innerBottom - 1];
            pTile.HasTile = true;
            pTile.TileType = (ushort)ModContent.TileType<TowerSolidCrackedTile>();
        }
        WorldGen.PlaceObject(leftPortalX, innerBottom - 2, ModContent.TileType<TowerEvacuatePortalTile>(), mute: true);
        layout.HubEvacuatePortalTile = new Point(leftPortalX, innerBottom - 3);

        // Подиум и портал подъёма на следующий этаж справа (innerRight - 14)
        int rightPortalX = innerRight - 14;
        for (int px = rightPortalX - 3; px <= rightPortalX + 3; px++)
        {
            Tile pTile = Main.tile[px, innerBottom - 1];
            pTile.HasTile = true;
            pTile.TileType = (ushort)ModContent.TileType<TowerSolidCrackedTile>();
        }
        WorldGen.PlaceObject(rightPortalX, innerBottom - 2, ModContent.TileType<TowerAscendPortalTile>(), mute: true);
        layout.HubAscendPortalTile = new Point(rightPortalX, innerBottom - 3);
    }
}
