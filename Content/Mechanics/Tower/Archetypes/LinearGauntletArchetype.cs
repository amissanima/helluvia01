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

/// Архетип 1: S-образный вертикальный коридор с ярусами платформ, боковыми карманами и богатым интерьером.
public sealed class LinearGauntletArchetype : TowerFloorArchetype
{

    public override void CarveFloorGeometry(TowerFloorLayoutData layout, TowerFloorProfile profile, UnifiedRandom rng)
    {
        Rectangle b = layout.TileBounds;
        int wallType = ModContent.WallType<TowerMonolithWall>();
        int chestTile = ModContent.TileType<TowerRelicChestTile>();
        int sanctumTile = ModContent.TileType<TowerSanctumAltarTile>();
        int gateTile = ModContent.TileType<TowerGateSealTile>();

        const int outerWallThickness = 12;
        int innerLeft = b.Left + outerWallThickness;
        int innerRight = b.Right - outerWallThickness;
        int centerX = (innerLeft + innerRight) / 2;

        int walkableFloorY = b.Bottom - FloorBottomOffset;
        layout.WalkableFloorY = walkableFloorY;
        layout.MinSpawnTileY = b.Top + 14;
        layout.MaxSpawnTileY = walkableFloorY - MinSpawnClearanceAboveFloor;

        int corridorHalfWidth = 44;
        int maxSway = Math.Max(24, (innerRight - innerLeft) / 2 - corridorHalfWidth - 34);

        float phase = rng.NextFloat(0f, MathHelper.TwoPi);
        int floorHeight = walkableFloorY - (b.Top + 2);
        int entryCenterX = centerX;
        int exitCenterX = centerX;

        for (int y = walkableFloorY; y >= b.Top + 2; y--)
        {
            float progress = (walkableFloorY - y) / (float)Math.Max(1, floorHeight);
            int sway = (int)MathF.Round(MathF.Sin(progress * MathHelper.Pi * 2.2f + phase) * maxSway);
            int curCenter = Math.Clamp(centerX + sway, innerLeft + corridorHalfWidth, innerRight - corridorHalfWidth);

            if (y == walkableFloorY)
                entryCenterX = curCenter;
            if (y == b.Top + 2)
                exitCenterX = curCenter;

            int carveMinX = Math.Max(innerLeft, curCenter - corridorHalfWidth);
            int carveMaxX = Math.Min(innerRight, curCenter + corridorHalfWidth);

            for (int x = carveMinX; x <= carveMaxX; x++)
            {
                ClearTileKeepWall(x, y, wallType);
            }

            int heightFromFloor = walkableFloorY - y;
            if (heightFromFloor >= MinSpawnClearanceAboveFloor && heightFromFloor % 11 == 0 && y > b.Top + 12)
            {
                int platLeft = carveMinX + 4;
                int platRight = carveMaxX - 4;
                for (int px = platLeft; px <= platRight; px++)
                {
                    if (Math.Abs(px - curCenter) <= 4 || Math.Abs(px - (curCenter - 22)) <= 3 || Math.Abs(px - (curCenter + 22)) <= 3)
                        continue;

                    WorldGen.PlaceTile(px, y, TileID.Platforms, mute: true, forced: true, style: 13);
                }

                layout.SpawnAnchors.Add(new Point(curCenter - 28, y - 1));
                layout.SpawnAnchors.Add(new Point(curCenter - 12, y - 1));
                layout.SpawnAnchors.Add(new Point(curCenter + 12, y - 1));
                layout.SpawnAnchors.Add(new Point(curCenter + 28, y - 1));
            }
        }

        int lowerPocketY = b.Top + (int)(floorHeight * 0.66f);
        int upperPocketY = b.Top + (int)(floorHeight * 0.34f);
        bool leftPocket = rng.NextBool();

        if (rng.NextFloat() <= profile.ChestSpawnChance)
        {
            Point chestPos = CarveSidePocket(b, outerWallThickness, lowerPocketY, leftSide: leftPocket, wallType);
            WorldGen.PlaceTile(chestPos.X, chestPos.Y, chestTile, mute: true, forced: true);
            layout.ChestTiles.Add(chestPos);
        }

        if (profile.HasSanctumAltar)
        {
            Point altarPos = CarveSidePocket(b, outerWallThickness, upperPocketY, leftSide: !leftPocket, wallType);
            WorldGen.PlaceTile(altarPos.X, altarPos.Y, sanctumTile, mute: true, forced: true);
            layout.SanctumAltarTile = altarPos;
        }

        layout.EntryTile = new Point(entryCenterX, walkableFloorY);
        layout.ExitGateTile = new Point(exitCenterX, b.Top + 2);

        for (int gx = exitCenterX - 7; gx <= exitCenterX + 7; gx++)
        {
            ClearTileKeepWall(gx, b.Top + 1, wallType);
            ClearTileKeepWall(gx, b.Top + 2, wallType);
            WorldGen.PlaceTile(gx, b.Top + 1, gateTile, mute: true, forced: true);
        }

        // Применяем выбранный пресет оформления интерьера этажа
        TowerInteriorProfile interior = TowerInteriorRegistry.GetOrDefault(profile.InteriorProfileId);
        SmoothCorridorEdges(innerLeft - 1, innerRight + 1, b.Top + 2, walkableFloorY);
        TowerInteriorDecorator.DecorateFloor(layout, interior, rng);
    }
}
