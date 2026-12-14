#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Items.GothicDecor;
using helluvia01.Content.Mechanics.Tower.Archetypes;
using helluvia01.Content.Tiles.Tower;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Utilities;

namespace helluvia01.Content.Mechanics.Tower.Profiles;

public static partial class TowerInteriorDecorator
{
    private static bool IsSolidStoneTile(int x, int y)
    {
        if (!WorldGen.InWorld(x, y, 5))
            return true;

        Tile t = Main.tile[x, y];
        return t.HasTile && Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType];
    }

    private static List<(int left, int right)> FindNonStoneSpans(int minX, int maxX, int y)
    {
        List<(int left, int right)> spans = new();
        int start = -1;

        for (int x = minX; x <= maxX; x++)
        {
            bool open = !IsSolidStoneTile(x, y);
            if (open && start < 0)
            {
                start = x;
            }
            else if (!open && start >= 0)
            {
                spans.Add((start, x - 1));
                start = -1;
            }
        }

        if (start >= 0)
            spans.Add((start, maxX));

        return spans;
    }

    private static bool CanPlaceEntryAt(
        GothicDecorEntry entry,
        int originX,
        int minX,
        int maxX,
        int topY,
        int bottomY,
        bool centerWallVertically = false)
    {
        int centerOffsetX = (entry.Columns - 1) / 2;
        int leftCol = originX - centerOffsetX;
        int rightCol = leftCol + entry.Columns - 1;

        if (leftCol < minX || rightCol > maxX)
            return false;

        int availableH = bottomY - topY + 1;
        if (entry.Rows > availableH)
            return false;

        switch (entry.Anchor)
        {
            case GothicAnchor.Floor:
            {
                int topRow = bottomY - entry.Rows + 1;
                return HasFloorSupportBelow(leftCol, bottomY, entry.Columns)
                       && IsRectOpen(leftCol, topRow, entry.Columns, entry.Rows);
            }

            case GothicAnchor.Ceiling:
            {
                int supportY = ResolveCeilingSupportY(originX, topY - 1);
                if (supportY < 0)
                    return false;
                int hangTopRow = supportY + 1;
                return HasCeilingSupportAbove(leftCol, supportY, entry.Columns)
                       && IsRectOpen(leftCol, hangTopRow, entry.Columns, entry.Rows);
            }

            case GothicAnchor.Wall:
            default:
                return ResolveWallPlacementTopRow(entry, leftCol, topY, bottomY, centerWallVertically) >= 0;
        }
    }

    private static bool TryPlaceSingleEntryAt(
        GothicDecorEntry entry,
        int originX,
        int minX,
        int maxX,
        int topY,
        int bottomY,
        TowerFloorLayoutData? layout,
        bool markHighlight)
    {
        if (!CanPlaceEntryAt(entry, originX, minX, maxX, topY, bottomY, centerWallVertically: markHighlight))
            return false;

        int centerOffsetX = (entry.Columns - 1) / 2;
        int leftCol = originX - centerOffsetX;

        switch (entry.Anchor)
        {
            case GothicAnchor.Floor:
            {
                int topRow = bottomY - entry.Rows + 1;
                WorldGen.PlaceObject(originX, bottomY, entry.TileType, mute: true);
                if (WorldGen.InWorld(originX, bottomY, 5) && Main.tile[originX, bottomY].HasTile)
                {
                    if (markHighlight && layout != null)
                        layout.WindowGlowPoints.Add(new Point(originX, topRow + entry.Rows / 2));
                    return true;
                }
                return false;
            }

            case GothicAnchor.Ceiling:
            {
                int supportY = ResolveCeilingSupportY(originX, topY - 1);
                if (supportY < 0)
                    return false;

                int hangTopRow = supportY + 1;
                WorldGen.PlaceObject(originX, hangTopRow, entry.TileType, mute: true);
                return WorldGen.InWorld(originX, hangTopRow, 5) && Main.tile[originX, hangTopRow].HasTile;
            }

            case GothicAnchor.Wall:
            default:
            {
                int topRow = ResolveWallPlacementTopRow(entry, leftCol, topY, bottomY, centerVertically: markHighlight);
                if (topRow < 0)
                    return false;

                int originY = topRow + (entry.Rows - 1) / 2;
                WorldGen.PlaceObject(originX, originY, entry.TileType, mute: true);
                if (WorldGen.InWorld(originX, originY, 5) && Main.tile[originX, originY].HasTile)
                {
                    if (markHighlight && layout != null)
                        layout.WindowGlowPoints.Add(new Point(originX, originY));
                    return true;
                }
                return false;
            }
        }
    }

    private static int ResolveCeilingSupportY(int probeX, int nearY)
    {
        int[] candidateYs = { nearY, nearY + 1, nearY - 1, nearY - 2 };
        for (int i = 0; i < candidateYs.Length; i++)
        {
            int cy = candidateYs[i];
            if (!WorldGen.InWorld(probeX, cy, 5))
                continue;

            Tile t = Main.tile[probeX, cy];
            if (t.HasUnactuatedTile && (Main.tileSolid[t.TileType] || Main.tileSolidTop[t.TileType]))
                return cy;
        }
        return -1;
    }

    private static bool HasFloorSupportBelow(int startX, int floorY, int width)
    {
        for (int dx = 0; dx < width; dx++)
        {
            int x = startX + dx;
            if (!WorldGen.InWorld(x, floorY + 1, 5))
                return false;

            Tile t = Main.tile[x, floorY + 1];
            if (!t.HasUnactuatedTile || (!Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType]))
                return false;
        }
        return true;
    }

    private static bool HasCeilingSupportAbove(int startX, int ceilingSupportY, int width)
    {
        for (int dx = 0; dx < width; dx++)
        {
            int x = startX + dx;
            if (!WorldGen.InWorld(x, ceilingSupportY, 5))
                return false;

            Tile t = Main.tile[x, ceilingSupportY];
            if (!t.HasUnactuatedTile || (!Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType]))
                return false;
        }
        return true;
    }

    private static bool HasWallBehind(int startX, int topY, int width, int height)
    {
        for (int y = topY; y < topY + height; y++)
        {
            for (int x = startX; x < startX + width; x++)
            {
                if (!WorldGen.InWorld(x, y, 5) || Main.tile[x, y].WallType == 0)
                    return false;
            }
        }
        return true;
    }

    private static List<int> DetectPlatformLevels(int leftX, int rightX, int topY, int bottomY)
    {
        List<int> levels = new() { bottomY };

        for (int y = bottomY - 4; y >= topY + 6; y--)
        {
            int platformCount = 0;
            for (int x = leftX; x <= rightX; x++)
            {
                if (!WorldGen.InWorld(x, y, 5))
                    continue;

                Tile t = Main.tile[x, y];
                if (t.HasUnactuatedTile && Main.tileSolidTop[t.TileType])
                    platformCount++;
            }

            if (platformCount >= 12)
                levels.Add(y - 1);
        }

        levels.Add(topY);
        return levels;
    }

    private static List<(int left, int right)> FindHorizontalSpans(int minX, int maxX, int y)
    {
        List<(int left, int right)> spans = new();
        int start = -1;

        for (int x = minX; x <= maxX; x++)
        {
            bool open = WorldGen.InWorld(x, y, 5) && !Main.tile[x, y].HasTile;
            if (open && start < 0)
            {
                start = x;
            }
            else if (!open && start >= 0)
            {
                spans.Add((start, x - 1));
                start = -1;
            }
        }

        if (start >= 0)
            spans.Add((start, maxX));

        return spans;
    }

    private static bool IsCellOpen(int x, int y)
    {
        if (!WorldGen.InWorld(x, y, 5))
            return false;

        Tile t = Main.tile[x, y];
        return !t.HasTile && t.LiquidAmount == 0;
    }

    private static bool IsRectOpen(int leftX, int topY, int width, int height)
    {
        for (int y = topY; y < topY + height; y++)
        {
            for (int x = leftX; x < leftX + width; x++)
            {
                if (!IsCellOpen(x, y))
                    return false;
            }
        }
        return true;
    }
}
