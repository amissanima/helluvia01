#nullable enable
using System;
using helluvia01.Content.Mechanics.Tower.Profiles;
using helluvia01.Content.Tiles.Tower;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Utilities;

namespace helluvia01.Content.Mechanics.Tower.Archetypes;

/// Архетип 3 (по эскизу): Прямой горизонтальный коридор вправо с 3 симметричными купольными сводами,
/// 3 витражными окнами под каждым куполом (с выпирающей окантовкой) и прямоугольным двухъярусным хабом справа.
public sealed class DomedGalleryEastArchetype : TowerFloorArchetype
{
    public override void CarveFloorGeometry(TowerFloorLayoutData layout, TowerFloorProfile profile, UnifiedRandom rng)
    {
        Rectangle b = layout.TileBounds;
        int crackedTile = ModContent.TileType<TowerSolidCrackedTile>();
        int wallType = ModContent.WallType<TowerMonolithWall>();
        int chestTile = ModContent.TileType<TowerRelicChestTile>();
        int sanctumTile = ModContent.TileType<TowerSanctumAltarTile>();
        int gateTile = ModContent.TileType<TowerGateSealTile>();

        const int outerWall = 12;
        int hubWidth = 54;
        int hubWallDivider = 6;

        int corridorLeft = b.Left + outerWall;
        int corridorRight = b.Right - outerWall - hubWidth - hubWallDivider;
        int corridorWidth = corridorRight - corridorLeft + 1;

        // Вертикально размещаем галерею по центру доступной высоты этажа
        int floorY = b.Top + Math.Max(78, (b.Height / 2) + 22);
        int flatCeilingY = floorY - 24;
        int maxDomeRise = 14;

        layout.WalkableFloorY = floorY;
        layout.MinSpawnTileY = flatCeilingY - maxDomeRise + 3;
        layout.MaxSpawnTileY = floorY - 3;

        // 1. Делим длину коридора на 3 симметричных купольных пролёта и 2 прямых перешейка между ними
        // Структура: [короткий вход 14] + [купол 1] + [прямой перешеек] + [купол 2] + [прямой перешеек] + [купол 3] + [выход к печати 14]
        int entryMargin = 14;
        int exitMargin = 14;
        int usableSpan = Math.Max(150, corridorWidth - entryMargin - exitMargin);
        int bridgeWidth = Math.Max(18, usableSpan / 8);
        int domeWidth = (usableSpan - bridgeWidth * 2) / 3;

        int[] domeStartXs =
        {
            corridorLeft + entryMargin,
            corridorLeft + entryMargin + domeWidth + bridgeWidth,
            corridorLeft + entryMargin + (domeWidth + bridgeWidth) * 2
        };

        // 2. Вырезаем сам коридор с 3 плавными симметричными куполами вверх
        for (int x = corridorLeft; x <= corridorRight; x++)
        {
            int curCeilingY = flatCeilingY;

            for (int d = 0; d < 3; d++)
            {
                int dStart = domeStartXs[d];
                int dEnd = dStart + domeWidth - 1;
                if (x >= dStart && x <= dEnd)
                {
                    float t = (x - dStart) / (float)Math.Max(1, domeWidth - 1); // 0..1
                    float arch = MathF.Sin(t * MathHelper.Pi);
                    int rise = (int)MathF.Round(arch * maxDomeRise);
                    curCeilingY = flatCeilingY - rise;
                    break;
                }
            }

            for (int y = curCeilingY; y <= floorY; y++)
            {
                ClearTileKeepWall(x, y, wallType);
            }

            // Декоративная багровая окантовка пола
            if ((x - corridorLeft) % 4 == 0)
                PlaceSolidMonolith(x, floorY + 1, crackedTile, wallType);
        }

        // Сглаживаем дуги всех 3 куполов скосами
        SmoothCorridorEdges(corridorLeft - 1, corridorRight + 1, flatCeilingY - maxDomeRise - 1, floorY + 1);

        // 3. Ось каждого купола задаёт разрыв платформы и центр орнамента.
        var domes = new InteriorBay[domeStartXs.Length];
        int spawnOffset = Math.Max(14, domeWidth / 3);
        for (int d = 0; d < domes.Length; d++)
        {
            int domeCenter = domeStartXs[d] + domeWidth / 2;

            // Ярус платформ внутри купола на высоте floorY - 11 для динамичного боя и люстр
            int platLeft = domeStartXs[d] + 4;
            int platRight = domeStartXs[d] + domeWidth - 5;
            int platY = floorY - 11;
            domes[d] = new InteriorBay(domeStartXs[d], domeStartXs[d] + domeWidth - 1,
                domeCenter, flatCeilingY - maxDomeRise, floorY, platY);
            for (int px = platLeft; px <= platRight; px++)
            {
                if (Math.Abs(px - domeCenter) <= 3)
                    continue;

                WorldGen.PlaceTile(px, platY, TileID.Platforms, mute: true, forced: true, style: 13);
            }

            layout.SpawnAnchors.Add(new Point(domeCenter - spawnOffset, floorY));
            layout.SpawnAnchors.Add(new Point(domeCenter, floorY));
            layout.SpawnAnchors.Add(new Point(domeCenter + spawnOffset, floorY));
            layout.SpawnAnchors.Add(new Point(domeCenter - spawnOffset, platY - 1));
            layout.SpawnAnchors.Add(new Point(domeCenter + spawnOffset, platY - 1));
        }

        // Дополнительные якоря спавна на прямых перешейках между куполами
        for (int bIdx = 0; bIdx < 2; bIdx++)
        {
            int bridgeCenter = domeStartXs[bIdx] + domeWidth + bridgeWidth / 2;
            layout.SpawnAnchors.Add(new Point(bridgeCenter - 4, floorY));
            layout.SpawnAnchors.Add(new Point(bridgeCenter + 4, floorY));

            // Карман с сундуком или алтарём Sanctum в перешейке (ниша в полу или потолке)
            if (bIdx == 0 && rng.NextFloat() <= profile.ChestSpawnChance)
            {
                WorldGen.PlaceTile(bridgeCenter, floorY, chestTile, mute: true, forced: true);
                layout.ChestTiles.Add(new Point(bridgeCenter, floorY));
            }
            else if (bIdx == 1 && profile.HasSanctumAltar)
            {
                WorldGen.PlaceTile(bridgeCenter, floorY, sanctumTile, mute: true, forced: true);
                layout.SanctumAltarTile = new Point(bridgeCenter, floorY);
            }
        }

        // 4. Точка спавна игрока слева (красная точка на эскизе)
        layout.EntryTile = new Point(corridorLeft + 5, floorY);

        // 5. Прямоугольный двухъярусный хаб справа от коридора с выходом на 2-м этаже хаба
        int hubLeft = corridorRight + hubWallDivider + 1;
        int hubRight = hubLeft + hubWidth - 1;
        int hubBottomY = floorY;
        int hubSecondFloorY = floorY - 14; // 2-й этаж хаба
        int hubTopY = hubSecondFloorY - 16;

        layout.HasCustomHub = true;
        layout.IsVerticalGateSeal = true;
        layout.CustomHubBounds = new Rectangle(hubLeft, hubTopY, hubWidth, hubBottomY - hubTopY + 1);
        layout.ExitGateTile = new Point(corridorRight + 3, floorY - 5);

        // Вертикальная печать-барьер в проходе между коридором и хабом
        for (int gy = floorY - 11; gy <= floorY; gy++)
        {
            for (int gx = corridorRight + 1; gx <= corridorRight + hubWallDivider; gx++)
            {
                ClearTileKeepWall(gx, gy, wallType);
                if (gx == corridorRight + 3 || gx == corridorRight + 4)
                    WorldGen.PlaceTile(gx, gy, gateTile, mute: true, forced: true);
            }
        }

        // Вырезаем прямоугольный хаб (1-й этаж: вход из коридора и подъём, 2-й этаж: порталы выхода)
        for (int y = hubTopY; y <= hubBottomY; y++)
        {
            for (int x = hubLeft; x <= hubRight; x++)
            {
                ClearTileKeepWall(x, y, wallType);
            }
        }

        // Перекрытие 2-го этажа хаба с проёмом-лестницей слева для подъёма с 1-го этажа на 2-й
        for (int x = hubLeft; x <= hubRight; x++)
        {
            if (x <= hubLeft + 9)
            {
                // Проём с платформами для подъёма на 2-й этаж хаба
                WorldGen.PlaceTile(x, hubSecondFloorY, TileID.Platforms, mute: true, forced: true, style: 13);
            }
            else
            {
                PlaceSolidMonolith(x, hubSecondFloorY, crackedTile, wallType);
            }
        }

        // Промежуточная платформа-ступень для лёгкого запрыгивания на 2-й этаж хаба
        for (int x = hubLeft + 2; x <= hubLeft + 8; x++)
        {
            WorldGen.PlaceTile(x, floorY - 7, TileID.Platforms, mute: true, forced: true, style: 13);
        }

        // Декор прямоугольного хаба и порталы выхода на 2-м этаже хаба
        int hubMidX = (hubLeft + hubRight) / 2;
        WorldGen.PlaceObject(hubMidX, hubTopY, TileID.Chandeliers, mute: true, style: 29);
        WorldGen.PlaceObject(hubMidX - 12, hubTopY, TileID.HangingLanterns, mute: true, style: 14);
        WorldGen.PlaceObject(hubMidX + 12, hubTopY, TileID.HangingLanterns, mute: true, style: 14);

        // Портал эвакуации (слева на 2-м этаже хаба) и портал подъёма на следующий этаж (справа на 2-м этаже хаба)
        int evacuateX = hubLeft + 18;
        int ascendX = hubRight - 10;

        WorldGen.PlaceObject(evacuateX, hubSecondFloorY - 1, ModContent.TileType<TowerEvacuatePortalTile>(), mute: true);
        layout.HubEvacuatePortalTile = new Point(evacuateX, hubSecondFloorY - 2);

        WorldGen.PlaceObject(ascendX, hubSecondFloorY - 1, ModContent.TileType<TowerAscendPortalTile>(), mute: true);
        layout.HubAscendPortalTile = new Point(ascendX, hubSecondFloorY - 2);
        layout.HubSpawnTile = new Point(hubMidX, hubSecondFloorY - 1);

        // Применяем богатый интерьер к боевому коридору
        TowerInteriorProfile interior = TowerInteriorRegistry.GetOrDefault(profile.InteriorProfileId);
        TowerInteriorDecorator.DecorateGallery(layout, interior, rng, profile.OverrideVfxPresetId,
            domes, corridorLeft, corridorRight, flatCeilingY);
    }
}
