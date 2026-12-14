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

/// Архетип 4: Ступенчатый соборный неф (горизонтальный подъём террасами слева направо к верхнему порталу).
public sealed class GrandTerracedNaveArchetype : TowerFloorArchetype
{
    public override void CarveFloorGeometry(TowerFloorLayoutData layout, TowerFloorProfile profile, UnifiedRandom rng)
    {
        Rectangle b = layout.TileBounds;
        int solidTile = ModContent.TileType<TowerMonolithTile>();
        int crackedTile = ModContent.TileType<TowerSolidCrackedTile>();
        int wallType = ModContent.WallType<TowerMonolithWall>();
        int chestTile = ModContent.TileType<TowerRelicChestTile>();
        int sanctumTile = ModContent.TileType<TowerSanctumAltarTile>();
        int gateTile = ModContent.TileType<TowerGateSealTile>();

        const int outerWall = 12;
        int leftX = b.Left + outerWall;
        int rightX = b.Right - outerWall;
        int totalWidth = rightX - leftX + 1;

        int baseFloorY = b.Bottom - FloorBottomOffset;
        int terraceCount = 4;
        int terraceStepHeight = 14;
        int terraceWidth = totalWidth / terraceCount;
        var terraces = new InteriorBay[terraceCount];

        layout.WalkableFloorY = baseFloorY;
        layout.MinSpawnTileY = baseFloorY - terraceCount * terraceStepHeight - 24;
        layout.MaxSpawnTileY = baseFloorY - 2;

        for (int tIdx = 0; tIdx < terraceCount; tIdx++)
        {
            int segLeft = leftX + tIdx * terraceWidth;
            int segRight = (tIdx == terraceCount - 1) ? rightX : (segLeft + terraceWidth - 1);
            int segFloorY = baseFloorY - tIdx * terraceStepHeight;
            int segCeilingY = segFloorY - 28;

            for (int x = segLeft; x <= segRight; x++)
            {
                for (int y = segCeilingY; y <= segFloorY; y++)
                {
                    ClearTileKeepWall(x, y, wallType);
                }

                // Соединяем террасы ступеньками в левой части каждого нового яруса
                if (tIdx > 0 && x < segLeft + terraceStepHeight)
                {
                    int stepOffset = x - segLeft;
                    int stairTopY = segFloorY + terraceStepHeight - stepOffset;
                    for (int sy = stairTopY; sy <= segFloorY + terraceStepHeight; sy++)
                    {
                        PlaceSolidMonolith(x, sy, crackedTile, wallType);
                    }
                    WorldGen.SlopeTile(x, stairTopY, (int)SlopeType.SlopeDownLeft);
                }
            }

            // Боевая платформа посередине каждой террасы
            int platY = segFloorY - 12;
            int segCenter = (segLeft + segRight) / 2;
            terraces[tIdx] = new InteriorBay(segLeft, segRight, segCenter, segCeilingY, segFloorY, platY);
            for (int px = segLeft + 8; px <= segRight - 8; px++)
            {
                if (Math.Abs(px - segCenter) <= 3)
                    continue;

                WorldGen.PlaceTile(px, platY, TileID.Platforms, mute: true, forced: true, style: 13);
            }

            layout.SpawnAnchors.Add(new Point(segCenter - 10, segFloorY));
            layout.SpawnAnchors.Add(new Point(segCenter + 10, segFloorY));
            layout.SpawnAnchors.Add(new Point(segCenter, platY - 1));

            if (tIdx == 1 && rng.NextFloat() <= profile.ChestSpawnChance)
            {
                WorldGen.PlaceTile(segCenter, segFloorY, chestTile, mute: true, forced: true);
                layout.ChestTiles.Add(new Point(segCenter, segFloorY));
            }
            if (tIdx == 2 && profile.HasSanctumAltar)
            {
                WorldGen.PlaceTile(segCenter, segFloorY, sanctumTile, mute: true, forced: true);
                layout.SanctumAltarTile = new Point(segCenter, segFloorY);
            }
        }

        SmoothCorridorEdges(leftX - 1, rightX + 1, layout.MinSpawnTileY - 2, baseFloorY + 1);

        layout.EntryTile = new Point(leftX + 6, baseFloorY);
        int topTerraceFloorY = baseFloorY - (terraceCount - 1) * terraceStepHeight;
        int exitGateX = rightX - 16;
        layout.ExitGateTile = new Point(exitGateX, topTerraceFloorY - 26);

        // Шахта выхода вверх на самой верхней террасе к стандартному хабу
        for (int y = b.Top + 1; y <= topTerraceFloorY - 24; y++)
        {
            for (int gx = exitGateX - 7; gx <= exitGateX + 7; gx++)
            {
                ClearTileKeepWall(gx, y, wallType);
                if (y == b.Top + 1 || y == b.Top + 2)
                    WorldGen.PlaceTile(gx, y, gateTile, mute: true, forced: true);
            }
        }

        TowerInteriorProfile interior = TowerInteriorRegistry.GetOrDefault(profile.InteriorProfileId);
        TowerInteriorDecorator.DecorateTerraces(layout, interior, rng, profile.OverrideVfxPresetId, terraces, terraceStepHeight);
    }
}
