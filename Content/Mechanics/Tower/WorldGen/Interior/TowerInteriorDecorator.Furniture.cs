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
    private static void PlaceBalancedSymmetricFloorProps(
        int spanLeft,
        int spanRight,
        int floorCenterX,
        int topY,
        int propSurfaceY,
        bool isGroundLobby,
        TowerFloorLayoutData layout,
        TowerInteriorProfile preset,
        BalancedDecorSelector balancer,
        UnifiedRandom rng) =>
        PlaceBalancedSymmetricFloorProps(
            spanLeft,
            spanRight,
            floorCenterX,
            topY,
            propSurfaceY,
            isGroundLobby,
            hasWindowRow: false,
            tierShiftX: 0,
            layout,
            preset,
            balancer,
            rng
        );

    private static void PlaceBalancedSymmetricFloorProps(
        int spanLeft,
        int spanRight,
        int floorCenterX,
        int topY,
        int propSurfaceY,
        bool isGroundLobby,
        bool hasWindowRow,
        int tierShiftX,
        TowerFloorLayoutData layout,
        TowerInteriorProfile preset,
        BalancedDecorSelector balancer,
        UnifiedRandom rng)
    {
        GothicDecorEntry[] tableAndAltarPool =
        {
            new(ModContent.TileType<GothicSet01PropsLecternTile>(), 3, 3, GothicAnchor.Floor),
            new(ModContent.TileType<GothicSet02PropsLecternTile>(), 4, 4, GothicAnchor.Floor),
            new(ModContent.TileType<GothicSet02PropsSarcophagusTile>(), 4, 4, GothicAnchor.Floor),
            new(ModContent.TileType<GothicSet01PropsOrbShrineTile>(), 2, 5, GothicAnchor.Floor),
            new(ModContent.TileType<GothicSet01PropsAstrolabeTile>(), 3, 4, GothicAnchor.Floor),
        };

        GothicDecorEntry[] vaseAndRelicPool =
        {
            new(ModContent.TileType<GothicSet02PropsUrnTile>(), 2, 4, GothicAnchor.Floor),
            new(ModContent.TileType<GothicSet01PropsReliquarySmallTile>(), 2, 4, GothicAnchor.Floor),
            new(ModContent.TileType<GothicSet02PropsHourglassTile>(), 2, 4, GothicAnchor.Floor),
            new(ModContent.TileType<GothicSet02PropsCrystalOrbTile>(), 3, 4, GothicAnchor.Floor),
        };

        int maxOffset = Math.Max(floorCenterX - spanLeft, spanRight - floorCenterX);

        // 1. Центральный пролёт зала
        int centerPlatformX = floorCenterX + tierShiftX;
        bool centerNearEntry = isGroundLobby && Math.Abs(centerPlatformX - layout.EntryTile.X) <= 7;
        if (!centerNearEntry && centerPlatformX >= spanLeft + 4 && centerPlatformX <= spanRight - 4)
        {
            if (hasWindowRow && !isGroundLobby)
            {
                TryPlaceWindowFlankVasesInBay(centerPlatformX, spanLeft, spanRight, topY, propSurfaceY, vaseAndRelicPool, balancer, rng);
            }
            else
            {
                TryPlaceTableAndVasePairInBay(centerPlatformX, spanLeft, spanRight, topY, propSurfaceY, mirrorOrder: false, tableAndAltarPool, vaseAndRelicPool, balancer, rng);
            }
        }

        // 2. Симметричные боковые пролёты (с учётом горизонтального смещения платформы tierShiftX)
        for (int offset = ArchitecturalGridStep; offset <= maxOffset; offset += ArchitecturalGridStep)
        {
            int leftBayX = floorCenterX - offset + tierShiftX;
            int rightBayX = floorCenterX + offset + tierShiftX;

            bool nearEntry = isGroundLobby &&
                (Math.Abs(leftBayX - layout.EntryTile.X) <= 7 || Math.Abs(rightBayX - layout.EntryTile.X) <= 7);
            if (nearEntry)
                continue;

            if (hasWindowRow && !isGroundLobby)
            {
                TryPlaceWindowFlankVasesInBay(leftBayX, spanLeft, spanRight, topY, propSurfaceY, vaseAndRelicPool, balancer, rng);
                TryPlaceWindowFlankVasesInBay(rightBayX, spanLeft, spanRight, topY, propSurfaceY, vaseAndRelicPool, balancer, rng);
                continue;
            }

            int roll = rng.Next(10);
            if (roll < 7)
            {
                TryPlaceTableAndVasePairInBay(leftBayX, spanLeft, spanRight, topY, propSurfaceY, mirrorOrder: false, tableAndAltarPool, vaseAndRelicPool, balancer, rng);
                TryPlaceTableAndVasePairInBay(rightBayX, spanLeft, spanRight, topY, propSurfaceY, mirrorOrder: true, tableAndAltarPool, vaseAndRelicPool, balancer, rng);
                continue;
            }

            GothicDecorEntry[] bayPool = roll < 9 ? preset.FloorStatues : preset.ArchesAndBalustrades;
            GothicDecorEntry? chosen = balancer.PickBalanced(bayPool, rng, entry =>
                CanPlaceEntryAt(entry, leftBayX, spanLeft, spanRight, topY, propSurfaceY) ||
                CanPlaceEntryAt(entry, rightBayX, spanLeft, spanRight, topY, propSurfaceY));

            int placed = 0;
            if (chosen != null)
            {
                if (TryPlaceSingleEntryAt(chosen, leftBayX, spanLeft, spanRight, topY, propSurfaceY, layout, false))
                    placed++;
                if (TryPlaceSingleEntryAt(chosen, rightBayX, spanLeft, spanRight, topY, propSurfaceY, layout, false))
                    placed++;

                if (placed > 0)
                    balancer.RecordSpawn(chosen.TileType, placed);
            }

            if (placed == 0)
            {
                TryPlaceTableAndVasePairInBay(leftBayX, spanLeft, spanRight, topY, propSurfaceY, mirrorOrder: false, tableAndAltarPool, vaseAndRelicPool, balancer, rng);
                TryPlaceTableAndVasePairInBay(rightBayX, spanLeft, spanRight, topY, propSurfaceY, mirrorOrder: true, tableAndAltarPool, vaseAndRelicPool, balancer, rng);
            }
        }
    }

    private static void TryPlaceWindowFlankVasesInBay(
        int bayCenterX,
        int spanLeft,
        int spanRight,
        int topY,
        int propSurfaceY,
        GothicDecorEntry[] vasePool,
        BalancedDecorSelector balancer,
        UnifiedRandom rng)
    {
        int leftFlankX = bayCenterX - 4;
        int rightFlankX = bayCenterX + 3;

        GothicDecorEntry? vase = balancer.PickBalanced(vasePool, rng, entry =>
            entry.Columns <= 2 &&
            (CanPlaceEntryAt(entry, leftFlankX, spanLeft, spanRight, topY, propSurfaceY) ||
             CanPlaceEntryAt(entry, rightFlankX, spanLeft, spanRight, topY, propSurfaceY)));

        if (vase == null)
            return;

        int placed = 0;
        if (TryPlaceSingleEntryAt(vase, leftFlankX, spanLeft, spanRight, topY, propSurfaceY, null, false))
            placed++;
        if (TryPlaceSingleEntryAt(vase, rightFlankX, spanLeft, spanRight, topY, propSurfaceY, null, false))
            placed++;

        if (placed > 0)
            balancer.RecordSpawn(vase.TileType, placed);
    }

    private static void TryPlaceTableAndVasePairInBay(
        int bayCenterX,
        int spanLeft,
        int spanRight,
        int topY,
        int propSurfaceY,
        bool mirrorOrder,
        GothicDecorEntry[] tablePool,
        GothicDecorEntry[] vasePool,
        BalancedDecorSelector balancer,
        UnifiedRandom rng)
    {
        int tableX = mirrorOrder ? bayCenterX + 2 : bayCenterX - 2;
        int vaseX = mirrorOrder ? bayCenterX - 2 : bayCenterX + 2;

        GothicDecorEntry? table = balancer.PickBalanced(tablePool, rng, entry =>
            CanPlaceEntryAt(entry, tableX, spanLeft, spanRight, topY, propSurfaceY));

        if (table != null && TryPlaceSingleEntryAt(table, tableX, spanLeft, spanRight, topY, propSurfaceY, null, false))
            balancer.RecordSpawn(table.TileType, 1);

        GothicDecorEntry? vase = balancer.PickBalanced(vasePool, rng, entry =>
            CanPlaceEntryAt(entry, vaseX, spanLeft, spanRight, topY, propSurfaceY));

        if (vase != null && TryPlaceSingleEntryAt(vase, vaseX, spanLeft, spanRight, topY, propSurfaceY, null, false))
            balancer.RecordSpawn(vase.TileType, 1);
    }

    /// Ставит фрески, оккультные сигилы и каменные барельефы в пустых пролётах без окон (на промежуточных ярусах
    /// и в краевых пролётах), размещая их в верхней зоне стены над мебелью.
    private static void PlaceBayWallFrescoesAndSigils(
        int spanLeft,
        int spanRight,
        int floorCenterX,
        int topY,
        int propSurfaceY,
        bool isGroundLobby,
        bool hasWindowRow,
        TowerFloorLayoutData layout,
        TowerInteriorProfile preset,
        BalancedDecorSelector balancer,
        UnifiedRandom rng)
    {
        int maxBayIndex = Math.Max(floorCenterX - spanLeft, spanRight - floorCenterX) / ArchitecturalGridStep;
        float spawnChance = hasWindowRow
            ? Math.Clamp(0.42f * preset.FrescoMuralDensity, 0.15f, 0.65f)
            : Math.Clamp(0.84f * preset.FrescoMuralDensity, 0.35f, 0.94f);

        for (int m = -maxBayIndex; m <= maxBayIndex; m++)
        {
            int bayCenterX = floorCenterX + m * ArchitecturalGridStep;
            if (bayCenterX < spanLeft + 4 || bayCenterX > spanRight - 4)
                continue;

            if (isGroundLobby && Math.Abs(bayCenterX - layout.EntryTile.X) <= 7)
                continue;

            if (HasWindowInBay(layout, bayCenterX, topY, propSurfaceY))
                continue;

            if (rng.NextFloat() > spawnChance)
                continue;

            bool preferFresco = ((Math.Abs(m) + (hasWindowRow ? 1 : 0)) % 2 == 0) ? rng.NextFloat() < 0.65f : rng.NextFloat() < 0.35f;
            GothicDecorEntry[] primaryPool = preferFresco ? preset.WallFrescoes : preset.WallReliefsAndSigils;
            GothicDecorEntry[] fallbackPool = preferFresco ? preset.WallReliefsAndSigils : preset.WallFrescoes;

            GothicDecorEntry? chosen = balancer.PickBalanced(primaryPool, rng, entry =>
                CanPlaceEntryAt(entry, bayCenterX, spanLeft, spanRight, topY, propSurfaceY))
                ?? balancer.PickBalanced(fallbackPool, rng, entry =>
                CanPlaceEntryAt(entry, bayCenterX, spanLeft, spanRight, topY, propSurfaceY));

            if (chosen != null && TryPlaceSingleEntryAt(chosen, bayCenterX, spanLeft, spanRight, topY, propSurfaceY, layout, markHighlight: false))
            {
                balancer.RecordSpawn(chosen.TileType, 1);
            }
        }
    }

    private static bool HasWindowInBay(TowerFloorLayoutData layout, int bayCenterX, int topY, int bottomY)
    {
        for (int w = 0; w < layout.WindowGlowPoints.Count; w++)
        {
            Point win = layout.WindowGlowPoints[w];
            if (Math.Abs(win.X - bayCenterX) <= 6 && win.Y >= topY && win.Y <= bottomY)
                return true;
        }
        return false;
    }

    /// Находит оптимальную верхнюю строку для настенного объекта (окна центрируются по высоте яруса,
    /// а фрески/сигилы/рельефы прижимаются к верхней части стены над мебелью и перилами).
    private static int ResolveWallPlacementTopRow(
        GothicDecorEntry entry,
        int leftCol,
        int topY,
        int bottomY,
        bool centerVertically)
    {
        int availableH = bottomY - topY + 1;
        if (entry.Rows > availableH)
            return -1;

        int centeredTop = topY + Math.Max(0, (availableH - entry.Rows) / 2);
        if (centerVertically)
        {
            return HasWallBehind(leftCol, centeredTop, entry.Columns, entry.Rows)
                   && IsRectOpen(leftCol, centeredTop, entry.Columns, entry.Rows)
                ? centeredTop
                : -1;
        }

        int minTop = topY + 1;
        int maxTop = bottomY - entry.Rows + 1;
        if (minTop > maxTop)
            minTop = topY;

        // Ищем сверху вниз от minTop (верхняя свободная зона стены над столами/вазами)
        for (int r = minTop; r <= maxTop; r++)
        {
            if (HasWallBehind(leftCol, r, entry.Columns, entry.Rows)
                && IsRectOpen(leftCol, r, entry.Columns, entry.Rows))
            {
                return r;
            }
        }

        if (minTop > topY
            && HasWallBehind(leftCol, topY, entry.Columns, entry.Rows)
            && IsRectOpen(leftCol, topY, entry.Columns, entry.Rows))
        {
            return topY;
        }

        return -1;
    }
}
