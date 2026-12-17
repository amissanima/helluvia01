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
    /// Развешивает вдоль каменного потолка и диагональных сводов коридора каскадный паттерн
    /// из подвесных фонарей GothicSet02 (01, 03, 04): чередует одиночные фонари и парные связки разной высоты.
    private static void PlaceSlopedCeilingLanternClusters(
        int leftX,
        int rightX,
        int topY,
        int bottomY,
        TowerInteriorProfile preset,
        BalancedDecorSelector balancer,
        UnifiedRandom rng)
    {
        var lantern01 = new GothicDecorEntry(ModContent.TileType<GothicSet02LightingHangingLantern01Tile>(), 2, 6, GothicAnchor.Ceiling);
        var lantern03 = new GothicDecorEntry(ModContent.TileType<GothicSet02LightingHangingLantern03Tile>(), 2, 5, GothicAnchor.Ceiling);
        var lantern04 = new GothicDecorEntry(ModContent.TileType<GothicSet02LightingHangingLantern04Tile>(), 2, 5, GothicAnchor.Ceiling);

        (GothicDecorEntry primary, GothicDecorEntry? secondary)[] patternCycle =
        {
            (lantern01, null),
            (lantern01, lantern03),
            (lantern04, null),
            (lantern03, lantern01),
            (lantern03, null),
            (lantern04, lantern01)
        };

        int patternStep = rng.Next(patternCycle.Length);
        int x = leftX + 4;

        while (x <= rightX - 6)
        {
            int ceilStoneY = -1;
            for (int y = topY - 2; y <= bottomY - 12; y++)
            {
                if (IsSolidStoneTile(x, y) && !IsSolidStoneTile(x, y + 1))
                {
                    ceilStoneY = y;
                    break;
                }
            }

            if (ceilStoneY < 0)
            {
                x += 4;
                continue;
            }

            var (first, second) = patternCycle[patternStep % patternCycle.Length];
            bool placedAny = false;

            if (TryHangLanternUnderStoneCeiling(x, ceilStoneY, first))
            {
                balancer.RecordSpawn(first.TileType, 1);
                placedAny = true;
            }

            if (placedAny && second != null)
            {
                int secondX = x + 3;
                int secondCeilY = FindLocalStoneCeilingY(secondX, ceilStoneY, searchRadius: 3);
                if (secondCeilY >= 0 && TryHangLanternUnderStoneCeiling(secondX, secondCeilY, second))
                {
                    balancer.RecordSpawn(second.TileType, 1);
                }
            }

            if (placedAny)
            {
                patternStep++;
                x += second != null ? rng.Next(10, 14) : rng.Next(7, 11);
            }
            else
            {
                x += 3;
            }
        }
    }

    private static int FindLocalStoneCeilingY(int x, int approxCeilY, int searchRadius)
    {
        for (int dy = 0; dy <= searchRadius; dy++)
        {
            int[] candidates = dy == 0 ? new[] { approxCeilY } : new[] { approxCeilY + dy, approxCeilY - dy };
            for (int i = 0; i < candidates.Length; i++)
            {
                int cy = candidates[i];
                if (IsSolidStoneTile(x, cy) && !IsSolidStoneTile(x, cy + 1))
                    return cy;
            }
        }
        return -1;
    }

    private static bool TryHangLanternUnderStoneCeiling(int leftCol, int ceilStoneY, GothicDecorEntry lantern)
    {
        bool leftAnchored = IsSolidStoneTile(leftCol, ceilStoneY);
        bool rightAnchored = IsSolidStoneTile(leftCol + 1, ceilStoneY);
        if (!leftAnchored && !rightAnchored)
            return false;

        int hangTopY = ceilStoneY + 1;
        if (!IsRectOpen(leftCol, hangTopY, lantern.Columns, lantern.Rows))
            return false;

        if (!rightAnchored && IsCellOpen(leftCol + 1, ceilStoneY))
        {
            Tile bracket = Main.tile[leftCol + 1, ceilStoneY];
            bracket.HasTile = true;
            bracket.TileType = (ushort)ModContent.TileType<TowerSpireBrickTile>();
        }

        WorldGen.PlaceObject(leftCol, hangTopY, lantern.TileType, mute: true);
        return WorldGen.InWorld(leftCol, hangTopY, 5) && Main.tile[leftCol, hangTopY].HasTile;
    }

    /// Ставит симметричные и ровные окна строго в центры пустых пролётов (floorCenterX и floorCenterX ± 16*k).
    private static void PlaceAlignedBayWindows(
        int spanLeft,
        int spanRight,
        int floorCenterX,
        int topY,
        int bottomY,
        TowerFloorLayoutData layout,
        TowerInteriorProfile preset,
        BalancedDecorSelector balancer,
        UnifiedRandom rng)
    {
        int availableH = bottomY - topY + 1;
        if (availableH < 7)
            return;

        // 1. Центральный пролёт
        if (IsFullBayOpenForWindow(floorCenterX, spanLeft, spanRight, topY, bottomY))
        {
            GothicDecorEntry? centerWin = balancer.PickBalanced(preset.WallWindows, rng, entry =>
                CanPlaceEntryAt(entry, floorCenterX, spanLeft, spanRight, topY, bottomY));

            if (centerWin != null && TryPlaceSingleEntryAt(centerWin, floorCenterX, spanLeft, spanRight, topY, bottomY, layout, markHighlight: true))
                balancer.RecordSpawn(centerWin.TileType, 1);
        }

        // 2. Симметричные парные окна в пролётах (floorCenterX ± 16, ±32, ±48...)
        int maxOffset = Math.Max(floorCenterX - spanLeft, spanRight - floorCenterX);
        for (int offset = ArchitecturalGridStep; offset <= maxOffset; offset += ArchitecturalGridStep)
        {
            int leftBayX = floorCenterX - offset;
            int rightBayX = floorCenterX + offset;

            bool leftBayReady = IsFullBayOpenForWindow(leftBayX, spanLeft, spanRight, topY, bottomY);
            bool rightBayReady = IsFullBayOpenForWindow(rightBayX, spanLeft, spanRight, topY, bottomY);
            if (!leftBayReady && !rightBayReady)
                continue;

            GothicDecorEntry? pairWin = balancer.PickBalanced(preset.WallWindows, rng, entry =>
                (leftBayReady && CanPlaceEntryAt(entry, leftBayX, spanLeft, spanRight, topY, bottomY)) ||
                (rightBayReady && CanPlaceEntryAt(entry, rightBayX, spanLeft, spanRight, topY, bottomY)));

            if (pairWin == null)
                continue;

            int count = 0;
            if (leftBayReady && TryPlaceSingleEntryAt(pairWin, leftBayX, spanLeft, spanRight, topY, bottomY, layout, markHighlight: true))
                count++;
            if (rightBayReady && TryPlaceSingleEntryAt(pairWin, rightBayX, spanLeft, spanRight, topY, bottomY, layout, markHighlight: true))
                count++;

            if (count > 0)
                balancer.RecordSpawn(pairWin.TileType, count);
        }
    }

    /// Проверяет, что весь пролёт шириной 7 тайлов вокруг центра окна свободен от чёрной породы (окно не обрежется стеной).
    private static bool IsFullBayOpenForWindow(int bayCenterX, int spanLeft, int spanRight, int topY, int bottomY)
    {
        if (bayCenterX - 3 < spanLeft + 1 || bayCenterX + 3 > spanRight - 1)
            return false;

        for (int y = topY; y <= bottomY; y++)
        {
            for (int x = bayCenterX - 2; x <= bayCenterX + 2; x++)
            {
                if (IsSolidStoneTile(x, y))
                    return false;
            }
        }
        return true;
    }

    /// Периодически и симметрично расставляет источники красного освещения (бра на ±5 без перекрытия окон, напольные жаровни на ±12).
    private static void PlacePeriodicSymmetricRedLighting(
        int spanLeft,
        int spanRight,
        int floorCenterX,
        int tierFloorY,
        int topY,
        bool isGroundLobby,
        TowerFloorLayoutData layout,
        TowerInteriorProfile preset,
        BalancedDecorSelector balancer,
        UnifiedRandom rng)
    {
        int maxOffset = Math.Max(floorCenterX - spanLeft, spanRight - floorCenterX);

        // Настенные бра ставятся на ±5 от центра пролёта (между окном ±2 и колонной ±7 — ноль наложений)
        for (int offset = 5; offset <= maxOffset; offset += ArchitecturalGridStep)
        {
            int leftX = floorCenterX - offset;
            int rightX = floorCenterX + offset;

            GothicDecorEntry? wallLamp = balancer.PickBalanced(preset.WallLighting, rng, entry =>
                CanPlaceEntryAt(entry, leftX, spanLeft, spanRight, topY + 1, tierFloorY - 2) ||
                CanPlaceEntryAt(entry, rightX, spanLeft, spanRight, topY + 1, tierFloorY - 2));

            if (wallLamp != null)
            {
                int placed = 0;
                if (TryPlaceSingleEntryAt(wallLamp, leftX, spanLeft, spanRight, topY + 1, tierFloorY - 2, layout, false))
                    placed++;
                if (TryPlaceSingleEntryAt(wallLamp, rightX, spanLeft, spanRight, topY + 1, tierFloorY - 2, layout, false))
                    placed++;

                if (placed > 0)
                    balancer.RecordSpawn(wallLamp.TileType, placed);
            }
        }

        // Напольные красные светильники (стоячие жаровни и свечи) на ±12 от центра
        for (int offset = 12; offset <= maxOffset; offset += ArchitecturalGridStep)
        {
            int leftX = floorCenterX - offset;
            int rightX = floorCenterX + offset;

            bool nearEntry = isGroundLobby &&
                (Math.Abs(leftX - layout.EntryTile.X) <= 6 || Math.Abs(rightX - layout.EntryTile.X) <= 6);
            if (nearEntry)
                continue;

            GothicDecorEntry? floorLamp = balancer.PickBalanced(preset.FloorLighting, rng, entry =>
                CanPlaceEntryAt(entry, leftX, spanLeft, spanRight, topY, tierFloorY) ||
                CanPlaceEntryAt(entry, rightX, spanLeft, spanRight, topY, tierFloorY));

            if (floorLamp != null)
            {
                int placed = 0;
                if (TryPlaceSingleEntryAt(floorLamp, leftX, spanLeft, spanRight, topY, tierFloorY, layout, false))
                    placed++;
                if (TryPlaceSingleEntryAt(floorLamp, rightX, spanLeft, spanRight, topY, tierFloorY, layout, false))
                    placed++;

                if (placed > 0)
                    balancer.RecordSpawn(floorLamp.TileType, placed);
            }
        }
    }

    /// Вешает люстры, жаровни, фонари, цепи и баннеры на осях колонн floorCenterX ± (8 + 16*k),
    /// чтобы они не перекрывали окна в центрах пролётов.
    private static void PlaceAlignedCeilingDecor(
        int spanLeft,
        int spanRight,
        int floorCenterX,
        int ceilingSupportProbeY,
        TowerInteriorProfile preset,
        BalancedDecorSelector balancer,
        UnifiedRandom rng)
    {
        int ceilingSupportY = ResolveCeilingSupportY((spanLeft + spanRight) / 2, ceilingSupportProbeY);
        if (ceilingSupportY < 0)
            return;

        int hangTopY = ceilingSupportY + 1;
        int hangBottomY = hangTopY + 7;
        int maxOffset = Math.Max(floorCenterX - spanLeft, spanRight - floorCenterX);

        int idx = 0;
        for (int offset = HalfBayStep; offset <= maxOffset; offset += ArchitecturalGridStep, idx++)
        {
            int leftX = floorCenterX - offset;
            int rightX = floorCenterX + offset;

            GothicDecorEntry[] hangPool = (idx % 3) switch
            {
                0 => preset.CeilingChandeliers,
                1 => preset.CeilingLanternsAndChains,
                _ => preset.CeilingBanners
            };

            GothicDecorEntry? hangEntry = balancer.PickBalanced(hangPool, rng, entry =>
                CanPlaceEntryAt(entry, leftX, spanLeft, spanRight, hangTopY, hangBottomY) ||
                CanPlaceEntryAt(entry, rightX, spanLeft, spanRight, hangTopY, hangBottomY));

            if (hangEntry != null)
            {
                int placed = 0;
                if (TryPlaceSingleEntryAt(hangEntry, leftX, spanLeft, spanRight, hangTopY, hangBottomY, null, false))
                    placed++;
                if (TryPlaceSingleEntryAt(hangEntry, rightX, spanLeft, spanRight, hangTopY, hangBottomY, null, false))
                    placed++;

                if (placed > 0)
                    balancer.RecordSpawn(hangEntry.TileType, placed);
            }
        }
    }
}
