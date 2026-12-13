#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Mechanics.Tower.Runtime;
using helluvia01.Content.Tiles.Tower;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.Generation;
using Terraria.ID;
using Terraria.IO;
using Terraria.ModLoader;
using Terraria.WorldBuilding;

namespace helluvia01.Content.Mechanics.Tower.Generation;

public sealed class TowerGenerator : ModSystem
{
    public const int TowerWidthTiles = 68;     // ~1088 px (половина экрана FullHD)
    public const int TopMarginTiles = 48;      // Уходит в самый верх до кромки мира

    public override void ModifyWorldGenTasks(List<GenPass> tasks, ref double totalWeight)
    {
        int cleanupIdx = tasks.FindIndex(t => t.Name.Equals("Final Cleanup", StringComparison.Ordinal));
        int insertIdx = cleanupIdx >= 0 ? cleanupIdx : tasks.Count;

        tasks.Insert(insertIdx, new PassLegacy("helluvia01: Crimson Spire Monument", GenerateTowerPass, 20f));
    }

    private static void GenerateTowerPass(GenerationProgress progress, GameConfiguration configuration)
    {
        progress.Message = "Raising the Crimson Spire...";

        int centerX = FindSafeTowerCenterX();
        int leftX = centerX - TowerWidthTiles / 2;

        int entranceSurfaceY = FindGroundSurfaceY(leftX - 5);
        int centerSurfaceY = FindGroundSurfaceY(centerX);
        int baseGroundY = Math.Max(entranceSurfaceY, centerSurfaceY);

        int topY = TopMarginTiles;
        int bottomY = Math.Min(Main.maxTilesY - 120, baseGroundY + 24);
        int totalHeight = bottomY - topY;

        if (totalHeight < 250)
            return;

        Rectangle monumentBounds = new(leftX, topY, TowerWidthTiles, totalHeight);
        int brickTile = ModContent.TileType<TowerMonolithTile>();
        int brickWall = ModContent.WallType<TowerMonolithWall>();

        // 1. Сплошной неразрушимый монолит башни без комнат внутри
        for (int y = monumentBounds.Top; y <= monumentBounds.Bottom; y++)
        {
            for (int x = monumentBounds.Left; x <= monumentBounds.Right; x++)
            {
                if (!WorldGen.InWorld(x, y, 5))
                    continue;

                Tile t = Main.tile[x, y];
                t.ClearEverything();
                t.TileType = (ushort)brickTile;
                t.HasTile = true;
                t.WallType = (ushort)brickWall;
            }
        }

        // 2. Сухой ритуальный постамент и портал входа у основания башни
        int platformY = entranceSurfaceY;
        for (int y = platformY - 10; y <= platformY - 1; y++)
        {
            for (int x = leftX - 9; x <= leftX - 1; x++)
            {
                if (!WorldGen.InWorld(x, y, 5))
                    continue;

                Tile t = Main.tile[x, y];
                t.ClearTile();
                t.LiquidAmount = 0;

                if (x >= leftX - 6 && y >= platformY - 6)
                    t.WallType = (ushort)brickWall;
            }
        }

        for (int y = platformY; y <= platformY + 2; y++)
        {
            for (int x = leftX - 9; x <= leftX - 1; x++)
            {
                if (!WorldGen.InWorld(x, y, 5))
                    continue;

                Tile floor = Main.tile[x, y];
                floor.ClearEverything();
                floor.TileType = (ushort)brickTile;
                floor.HasTile = true;
            }
        }

        WorldGen.PlaceObject(leftX - 4, platformY - 1, ModContent.TileType<TowerEntrancePortalTile>(), mute: true);
        Point outsideEntrance = new(leftX - 4, platformY - 2);

        TowerRunSystem.RegisterGeneratedTower(monumentBounds, outsideEntrance);
    }

    private static int FindSafeTowerCenterX()
    {
        bool dungeonOnLeft = Main.dungeonX < Main.maxTilesX / 2;
        int startX = dungeonOnLeft ? (int)(Main.maxTilesX * 0.72f) : (int)(Main.maxTilesX * 0.28f);
        int minX = 360;
        int maxX = Main.maxTilesX - 360;

        for (int offset = 0; offset < 450; offset += 16)
        {
            for (int sign = -1; sign <= 1; sign += 2)
            {
                int candidateX = Math.Clamp(startX + offset * sign, minX, maxX);
                if (IsColumnFreeOfStructures(candidateX, TowerWidthTiles + 36))
                    return candidateX;
            }
        }

        return Math.Clamp(startX, minX, maxX);
    }

    private static bool IsColumnFreeOfStructures(int centerX, int checkWidth)
    {
        int half = checkWidth / 2;
        int scanBottom = (int)Main.worldSurface + 30;

        for (int x = centerX - half; x <= centerX + half; x += 2)
        {
            for (int y = TopMarginTiles; y <= scanBottom; y += 2)
            {
                if (!WorldGen.InWorld(x, y, 10))
                    return false;

                Tile t = Main.tile[x, y];
                if (!t.HasTile)
                    continue;

                ushort type = t.TileType;
                if (type is TileID.BlueDungeonBrick or TileID.GreenDungeonBrick or TileID.PinkDungeonBrick
                    or TileID.LihzahrdBrick or TileID.Cloud or TileID.RainCloud or TileID.Containers or TileID.Containers2)
                    return false;

                if (TileLoader.GetTile(type) != null)
                    return false;
            }
        }

        return true;
    }

    private static int FindGroundSurfaceY(int tileX)
    {
        int clampedX = Math.Clamp(tileX, 50, Main.maxTilesX - 50);
        for (int y = TopMarginTiles + 60; y < Main.maxTilesY - 200; y++)
        {
            Tile t = Main.tile[clampedX, y];
            if (t.HasTile && Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType])
                return y;
        }
        return (int)Main.worldSurface;
    }
}