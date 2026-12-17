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

/// Контекстно-зависимый архитектурный декоратор этажей на базе GothicSet01 и GothicSet02.
public static partial class TowerInteriorDecorator
{
    // Единая архитектурная сетка:
    // Колонны стоят на floorCenterX ± (8 + 16 * k)
    // Симметричные окна стоят строго по центрам пролётов между колоннами: floorCenterX и floorCenterX ± 16 * k
    private const int ArchitecturalGridStep = 16;
    internal const int HalfBayStep = ArchitecturalGridStep / 2;

    /// Возвращает горизонтальное смещение платформ на ярусе tierIndex:
    /// на ярусах с окнами (чётные) платформы стоят ровно по центру под окнами (0),
    /// на промежуточных ярусах (нечётные) платформы сдвигаются на -3 или +3 тайла (ступенчатый паттерн).
    private static int GetTierBayShiftX(int tierIndex)
    {
        if (tierIndex <= 0 || tierIndex % 2 == 0)
            return 0;

        return ((tierIndex / 2) % 2 == 0) ? -3 : 3;
    }

    private static void PrepareInterior(TowerFloorLayoutData layout, TowerInteriorProfile preset, UnifiedRandom rng)
    {
        layout.BackgroundColumns.Clear();
        layout.BackgroundBalustrades.Clear();
        layout.VfxChainAnchors.Clear();
        layout.WindowGlowPoints.Clear();
        layout.StainedGlassHighlights.Clear();
        TowerMasonryTransformer.ApplyGothicMasonry(layout, preset, rng);
    }

    private static void SelectFloorVfx(TowerFloorLayoutData layout, TowerInteriorProfile preset,
        UnifiedRandom rng, string? overrideVfxId)
    {
        if (!string.IsNullOrEmpty(overrideVfxId))
            layout.ActiveVfxPresetId = overrideVfxId;
        else if (preset.CandidateVfxPresetIds.Count > 0 && rng.NextFloat() <= preset.VfxAttachChance)
            layout.ActiveVfxPresetId = preset.CandidateVfxPresetIds[rng.Next(preset.CandidateVfxPresetIds.Count)];
    }

    public static void DecorateFloor(
        TowerFloorLayoutData layout,
        TowerInteriorProfile preset,
        UnifiedRandom rng,
        string? overrideVfxId = null)
    {
        Rectangle b = layout.TileBounds;
        int topY = b.Top + 4;
        int bottomY = layout.WalkableFloorY;
        int leftX = b.Left + 10;
        int rightX = layout.HasCustomHub
            ? Math.Min(b.Right - 10, layout.CustomHubBounds.Left - 8)
            : b.Right - 10;

        int floorCenterX = (leftX + rightX) / 2;
        var balancer = new BalancedDecorSelector();

        PrepareInterior(layout, preset, rng);

        // 1. Находим все горизонтальные ярусы платформ на этаже
        //    (tierLevels[0] = WalkableFloorY каменного пола, tierLevels[1..Count-2] = воздушная строка над платформой, сама платформа на tierLevels[i] + 1)
        List<int> tierLevels = DetectPlatformLevels(leftX, rightX, topY, bottomY);

        // 1.2. Перестраиваем платформы в ровные 9-тайловые секции: под окнами строго по центру, на промежуточных рядах — со смещением ±3 тайла
        AlignPlatformsToWindowBays(leftX, rightX, floorCenterX, tierLevels, rng);

        // 2. Регистрируем сквозные фоновые колонны от каменного пола до каменного потолка на всю высоту зала
        if (preset.NonSolidColumnDensity > 0.1f)
        {
            BuildBackgroundColumnStacks(leftX, rightX, topY, bottomY, floorCenterX, layout.BackgroundColumns, preset, balancer, rng);
        }

        // 2.5. Ставим фоновые готические балюстрады (заборы) почти на каждую выровненную платформу с учётом её смещения
        BuildBackgroundPlatformBalustrades(leftX, rightX, floorCenterX, tierLevels, layout.BackgroundBalustrades, preset, balancer, rng);

        // 3. Оформляем каждый горизонтальный ярус (окна — через 1 ряд: на чётных ярусах)
        for (int i = 0; i < tierLevels.Count - 1; i++)
        {
            int tierFloorY = tierLevels[i];
            int tierCeilingY = tierLevels[i + 1];
            bool isGroundLobby = (i == 0);
            bool isTopmostTier = (i == tierLevels.Count - 2);
            bool hasWindowRow = (i % 2 == 0);
            int tierShiftX = GetTierBayShiftX(i);

            int propSurfaceY = tierFloorY;
            int bayOpenTopY = isTopmostTier ? tierCeilingY : tierCeilingY + 2;
            int bayHeight = propSurfaceY - bayOpenTopY + 1;
            if (bayHeight < 6)
                continue;

            int midY = (propSurfaceY + bayOpenTopY) / 2;
            List<(int left, int right)> spans = FindHorizontalSpans(leftX, rightX, midY);

            for (int s = 0; s < spans.Count; s++)
            {
                int spanLeft = spans[s].left;
                int spanRight = spans[s].right;
                int spanWidth = spanRight - spanLeft + 1;
                if (spanWidth < 14)
                    continue;

                // 3.1. Симметричные окна ставим только на чётных рядах (через 1 ярус)
                if (hasWindowRow && preset.StainedGlassDensity > 0.1f)
                {
                    PlaceAlignedBayWindows(
                        spanLeft,
                        spanRight,
                        floorCenterX,
                        bayOpenTopY,
                        propSurfaceY,
                        layout,
                        preset,
                        balancer,
                        rng
                    );
                }

                // 3.2. Потолочный декор (люстры, жаровни, фонари, цепи и баннеры по осям колонн ±(8 + 16*k))
                if (preset.ChandelierDensity > 0.1f)
                {
                    int ceilingSupportProbeY = isTopmostTier ? tierCeilingY - 1 : tierCeilingY + 1;
                    PlaceAlignedCeilingDecor(
                        spanLeft,
                        spanRight,
                        floorCenterX,
                        ceilingSupportProbeY,
                        preset,
                        balancer,
                        rng
                    );
                }

                // 3.3. Симметричные напольные композиции на фоне перил (с учётом горизонтального смещения платформы)
                if (preset.FloorFurnitureDensity > 0.1f)
                {
                    PlaceBalancedSymmetricFloorProps(
                        spanLeft,
                        spanRight,
                        floorCenterX,
                        bayOpenTopY,
                        propSurfaceY,
                        isGroundLobby,
                        hasWindowRow,
                        tierShiftX,
                        layout,
                        preset,
                        balancer,
                        rng
                    );
                }

                // 3.4. Периодические симметричные источники красного освещения
                PlacePeriodicSymmetricRedLighting(
                    spanLeft,
                    spanRight,
                    floorCenterX,
                    propSurfaceY,
                    bayOpenTopY,
                    isGroundLobby,
                    layout,
                    preset,
                    balancer,
                    rng
                );

                // 3.5. Частый настенный декор (фрески, оккультные сигилы и барельефы) в пустых пролётах без окон
                if (preset.FrescoMuralDensity > 0.1f)
                {
                    PlaceBayWallFrescoesAndSigils(
                        spanLeft,
                        spanRight,
                        floorCenterX,
                        bayOpenTopY,
                        propSurfaceY,
                        isGroundLobby,
                        hasWindowRow,
                        layout,
                        preset,
                        balancer,
                        rng
                    );
                }
            }
        }

        // 3.7. Каскадный паттерн подвесных фонарей вдоль каменного свода и уступов потолка
        PlaceSlopedCeilingLanternClusters(leftX, rightX, topY, bottomY, preset, balancer, rng);

        // 4. Короткие цепи под потолком
        PopulateFloorChainAnchors(leftX, rightX, topY, bottomY, layout);

        // 5. Подтягиваем шейдерный VFX-пресет
        SelectFloorVfx(layout, preset, rng, overrideVfxId);

        // 6. Якоря кристаллов, пентаграмм и разломов
        for (int i = 0; i < tierLevels.Count - 1; i++)
        {
            int tierFloorY = tierLevels[i];
            int tierCeilingY = tierLevels[i + 1];
            if (tierFloorY - tierCeilingY < 8)
                continue;

            int midY = (tierFloorY + tierCeilingY) / 2;
            List<(int left, int right)> spans = FindHorizontalSpans(leftX, rightX, midY);

            for (int s = 0; s < spans.Count; s++)
            {
                int spLeft = spans[s].left;
                int spRight = spans[s].right;
                int spWidth = spRight - spLeft + 1;
                if (spWidth < 18)
                    continue;

                int cx = (spLeft + spRight) / 2;
                int qLeft = spLeft + spWidth / 4;
                int qRight = spRight - spWidth / 4;

                layout.VfxCrystalAnchors.Add(new Point(cx, midY));
                layout.VfxPentagramAnchors.Add(new Point(cx, tierFloorY - 4));

                if (spWidth >= 34)
                {
                    layout.VfxCrystalAnchors.Add(new Point(qLeft, midY - 2));
                    layout.VfxCrystalAnchors.Add(new Point(qRight, midY - 2));
                    layout.VfxPentagramAnchors.Add(new Point(qLeft, tierFloorY - 4));
                    layout.VfxPentagramAnchors.Add(new Point(qRight, tierFloorY - 4));
                    layout.VfxRiftAnchors.Add(new Point(spLeft + 5, midY));
                    layout.VfxRiftAnchors.Add(new Point(spRight - 5, midY));
                }
            }
        }
    }

    /// Переоформляет входной вестибюль и верхний балкон внешней башни (Overworld) с ровной симметричной сеткой.
    public static void DecorateOverworldLobby(
        int centerX,
        int terraceY,
        int hallCeilingSolidY,
        int galleryCeilingY,
        TowerInteriorProfile preset,
        UnifiedRandom rng)
    {
        int groundY = terraceY + 6;
        int portalTile = ModContent.TileType<TowerEntrancePortalTile>();
        int spireBrick = ModContent.TileType<TowerSpireBrickTile>();
        int spireCracked = ModContent.TileType<TowerSpireCrackedTile>();
        int oldGlass = ModContent.TileType<TowerStainedGlassTile>();
        var balancer = new BalancedDecorSelector();

        for (int y = galleryCeilingY + 1; y <= groundY - 1; y++)
        {
            for (int x = centerX - 60; x <= centerX + 60; x++)
            {
                if (!WorldGen.InWorld(x, y, 5))
                    continue;

                Tile t = Main.tile[x, y];
                if (!t.HasTile || t.TileType == portalTile)
                    continue;

                bool isVanillaFurniture = t.TileType < TileID.Count && !Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType];
                bool isOldHallOrnament = (y > hallCeilingSolidY && (t.TileType == spireBrick || t.TileType == spireCracked))
                                         || t.TileType == oldGlass;

                if (isVanillaFurniture || isOldHallOrnament)
                    t.ClearTile();
            }
        }

        Rectangle lowerMasonryBounds = new(centerX - 64, hallCeilingSolidY - 14, 128, (groundY + 22) - (hallCeilingSolidY - 14));
        TowerMasonryTransformer.ApplyGothicMasonry(
            lowerMasonryBounds,
            terraceY - 1,
            excludedHubLeftX: int.MaxValue,
            preset,
            rng
        );

        int hallTopY = hallCeilingSolidY + 1;
        int hallFloorY = terraceY - 1;

        TowerBackgroundColumnWallRenderer.OverworldLobbyColumns.Clear();
        BuildBackgroundColumnStacks(
            centerX - 44,
            centerX + 44,
            hallTopY,
            hallFloorY,
            centerX,
            TowerBackgroundColumnWallRenderer.OverworldLobbyColumns,
            preset,
            balancer,
            rng
        );
        PlaceAlignedBayWindows(centerX - 44, centerX + 44, centerX, hallTopY, hallFloorY - 1, new TowerFloorLayoutData(), preset, balancer, rng);
        PlaceBalancedSymmetricFloorProps(centerX - 44, centerX + 44, centerX, hallTopY, hallFloorY, isGroundLobby: true, new TowerFloorLayoutData { EntryTile = new Point(centerX, hallFloorY) }, preset, balancer, rng);
        PlacePeriodicSymmetricRedLighting(centerX - 44, centerX + 44, centerX, hallFloorY, hallTopY, isGroundLobby: true, new TowerFloorLayoutData { EntryTile = new Point(centerX, hallFloorY) }, preset, balancer, rng);
        PlaceAlignedCeilingDecor(centerX - 44, centerX + 44, centerX, hallCeilingSolidY, preset, balancer, rng);

        GothicDecorEntry? outerStatue = balancer.PickBalanced(preset.FloorStatues, rng, e =>
            CanPlaceEntryAt(e, centerX - 56, centerX - 60, centerX + 60, groundY - 10, groundY - 2));
        if (outerStatue != null)
        {
            TryPlaceSingleEntryAt(outerStatue, centerX - 56, centerX - 60, centerX + 60, groundY - 10, groundY - 2, null, false);
            TryPlaceSingleEntryAt(outerStatue, centerX + 56, centerX - 60, centerX + 60, groundY - 10, groundY - 2, null, false);
        }

        int balcTopY = galleryCeilingY + 1;
        int balcFloorY = hallCeilingSolidY - 1;
        PlaceAlignedBayWindows(centerX - 40, centerX + 40, centerX, balcTopY, balcFloorY, new TowerFloorLayoutData(), preset, balancer, rng);
        PlacePeriodicSymmetricRedLighting(centerX - 40, centerX + 40, centerX, balcFloorY, balcTopY, isGroundLobby: false, new TowerFloorLayoutData(), preset, balancer, rng);
        PlaceAlignedCeilingDecor(centerX - 40, centerX + 40, centerX, galleryCeilingY, preset, balancer, rng);
    }
}
