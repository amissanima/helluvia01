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
    /// Выравнивает существующие ярусы платформ (Y = tierLevels[i] + 1) в отдельные 9-тайловые секции:
    /// на ярусах с окнами — строго по центру окон (shiftX = 0),
    /// на промежуточных ярусах — со смещением ±3 тайла (ступенчатый паттерн).
    private static void AlignPlatformsToWindowBays(
        int leftX,
        int rightX,
        int floorCenterX,
        List<int> tierLevels,
        UnifiedRandom rng)
    {
        ushort platformTileType = TileID.Platforms;
        short platformFrameY = 0;
        bool foundSample = false;

        for (int i = 1; i < tierLevels.Count - 1 && !foundSample; i++)
        {
            int probeY = tierLevels[i] + 1;
            for (int x = leftX; x <= rightX; x++)
            {
                if (!WorldGen.InWorld(x, probeY, 5))
                    continue;

                Tile t = Main.tile[x, probeY];
                if (t.HasTile && Main.tileSolidTop[t.TileType] && !Main.tileSolid[t.TileType])
                {
                    platformTileType = t.TileType;
                    platformFrameY = t.TileFrameY;
                    foundSample = true;
                    break;
                }
            }
        }

        if (!foundSample)
            return;

        int maxBayIndex = Math.Max(floorCenterX - leftX, rightX - floorCenterX) / ArchitecturalGridStep;

        for (int i = 1; i < tierLevels.Count - 1; i++)
        {
            int platformY = tierLevels[i] + 1;
            bool isWindowTier = (i % 2 == 0);
            int shiftX = GetTierBayShiftX(i);

            // 1. Очищаем старые сплошные платформы на строке platformY
            for (int x = leftX; x <= rightX; x++)
            {
                if (!WorldGen.InWorld(x, platformY, 5))
                    continue;

                Tile t = Main.tile[x, platformY];
                if (t.HasTile && Main.tileSolidTop[t.TileType] && !Main.tileSolid[t.TileType])
                    t.ClearTile();
            }

            // 2. Укладываем отдельные 9-тайловые секции со смещением shiftX для яруса
            for (int m = -maxBayIndex; m <= maxBayIndex; m++)
            {
                int bayPlatformCenterX = floorCenterX + m * ArchitecturalGridStep + shiftX;
                int bayLeft = bayPlatformCenterX - 4;
                int bayRight = bayPlatformCenterX + 4;

                if (bayLeft < leftX + 1 || bayRight > rightX - 1)
                    continue;

                bool bayClear = true;
                for (int x = bayLeft; x <= bayRight; x++)
                {
                    if (IsSolidStoneTile(x, platformY) || IsSolidStoneTile(x, platformY - 1) || IsSolidStoneTile(x, platformY - 2))
                    {
                        bayClear = false;
                        break;
                    }
                }

                if (!bayClear)
                    continue;

                int normIdx = Math.Abs(m);
                bool shouldPlacePlatform = isWindowTier || ((normIdx + (i / 2)) % 2 == 0);
                if (!shouldPlacePlatform)
                    continue;

                for (int x = bayLeft; x <= bayRight; x++)
                {
                    Tile t = Main.tile[x, platformY];
                    t.HasTile = true;
                    t.TileType = platformTileType;
                    t.Slope = SlopeType.Solid;
                    t.IsHalfBlock = false;
                    t.TileFrameY = platformFrameY;
                }

                for (int x = bayLeft - 1; x <= bayRight + 1; x++)
                {
                    if (WorldGen.InWorld(x, platformY, 5))
                        WorldGen.TileFrame(x, platformY, resetFrame: true, noBreak: true);
                }
            }
        }
    }

    /// Ставит фоновые готические балюстрады (заборы) на выровненные 9-тайловые платформы с учётом смещения яруса.
    private static void BuildBackgroundPlatformBalustrades(
        int leftX,
        int rightX,
        int floorCenterX,
        List<int> tierLevels,
        List<BackgroundBalustradeSpec> targetList,
        TowerInteriorProfile preset,
        BalancedDecorSelector balancer,
        UnifiedRandom rng)
    {
        GothicDecorEntry[] railPool =
        {
            new(ModContent.TileType<GothicSet01ArchitectureBalustradeTile>(), 10, 3, GothicAnchor.Floor),
            new(ModContent.TileType<GothicSet02ArchitectureBalustrade01Tile>(), 4, 3, GothicAnchor.Floor),
            new(ModContent.TileType<GothicSet02ArchitectureBalustrade02Tile>(), 7, 3, GothicAnchor.Floor),
            new(ModContent.TileType<GothicSet02ArchitectureBalustrade03Tile>(), 5, 3, GothicAnchor.Floor),
        };

        int maxBayIndex = Math.Max(floorCenterX - leftX, rightX - floorCenterX) / ArchitecturalGridStep;

        for (int i = 1; i < tierLevels.Count - 1; i++)
        {
            int platformY = tierLevels[i] + 1;
            int shiftX = GetTierBayShiftX(i);

            GothicDecorEntry? tierRail = balancer.PickBalanced(railPool, rng, _ => true);
            if (tierRail == null)
                continue;

            int builtCount = 0;
            for (int m = -maxBayIndex; m <= maxBayIndex; m++)
            {
                int bayPlatformCenterX = floorCenterX + m * ArchitecturalGridStep + shiftX;
                int bayLeft = bayPlatformCenterX - 4;
                int bayRight = bayPlatformCenterX + 4;

                if (bayLeft < leftX + 1 || bayRight > rightX - 1)
                    continue;

                bool hasPlatform = true;
                for (int x = bayLeft; x <= bayRight; x++)
                {
                    if (!WorldGen.InWorld(x, platformY, 5))
                    {
                        hasPlatform = false;
                        break;
                    }

                    Tile t = Main.tile[x, platformY];
                    if (!t.HasTile || !Main.tileSolidTop[t.TileType] || Main.tileSolid[t.TileType])
                    {
                        hasPlatform = false;
                        break;
                    }
                }

                if (!hasPlatform || rng.NextFloat() > 0.94f)
                    continue;

                int bottomTileY = tierLevels[i];
                int topTileY = bottomTileY - (tierRail.Rows - 1);

                targetList.Add(new BackgroundBalustradeSpec(
                    LeftTileX: bayLeft,
                    RightTileX: bayRight,
                    TopTileY: topTileY,
                    BottomTileY: bottomTileY,
                    TileType: tierRail.TileType,
                    Columns: tierRail.Columns,
                    Rows: tierRail.Rows
                ));
                builtCount++;
            }

            if (builtCount > 0)
                balancer.RecordSpawn(tierRail.TileType, builtCount);
        }
    }

    /// Строит непрерывные фоновые колонны от каменного пола до каменного потолка
    /// по единой сетке floorCenterX ± (8 + 16*k) в просветах между 9-тайловыми платформами.
    private static void BuildBackgroundColumnStacks(
        int leftX,
        int rightX,
        int topY,
        int bottomY,
        int floorCenterX,
        List<BackgroundColumnSpec> targetList,
        TowerInteriorProfile preset,
        BalancedDecorSelector balancer,
        UnifiedRandom rng)
    {
        int maxOffset = Math.Max(floorCenterX - leftX, rightX - floorCenterX);

        for (int offset = HalfBayStep; offset <= maxOffset; offset += ArchitecturalGridStep)
        {
            int[] axes = { floorCenterX - offset, floorCenterX + offset };

            GothicDecorEntry? chosen = balancer.PickBalanced(preset.ColumnsOnly, rng, entry =>
                entry.Columns <= 3 && entry.Rows <= 8)
                ?? balancer.PickBalanced(preset.ColumnsOnly, rng, entry => entry.Columns <= 3);

            if (chosen == null)
                continue;

            int builtCount = 0;
            for (int a = 0; a < axes.Length; a++)
            {
                int axisX = axes[a];
                int leftCol = axisX - (chosen.Columns - 1) / 2;
                int rightCol = leftCol + chosen.Columns - 1;
                if (leftCol < leftX || rightCol > rightX)
                    continue;

                int y = bottomY;
                while (y >= topY + 4)
                {
                    if (IsSolidStoneTile(axisX, y))
                    {
                        y--;
                        continue;
                    }

                    int shaftBottomY = y;
                    while (shaftBottomY < bottomY && !IsSolidStoneTile(axisX, shaftBottomY + 1))
                    {
                        shaftBottomY++;
                    }

                    int shaftTopY = shaftBottomY;
                    while (shaftTopY > topY && !IsSolidStoneTile(axisX, shaftTopY - 1))
                    {
                        shaftTopY--;
                    }

                    int shaftHeight = shaftBottomY - shaftTopY + 1;
                    if (shaftHeight >= 5)
                    {
                        targetList.Add(new BackgroundColumnSpec(
                            CenterX: axisX,
                            TopTileY: shaftTopY,
                            BottomTileY: shaftBottomY,
                            TileType: chosen.TileType,
                            Columns: chosen.Columns,
                            Rows: chosen.Rows
                        ));
                        builtCount++;
                    }

                    y = shaftTopY - 1;
                }
            }

            if (builtCount > 0)
                balancer.RecordSpawn(chosen.TileType, builtCount);
        }
    }
}
