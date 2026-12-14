#nullable enable
using System;
using helluvia01.Content.Mechanics.Tower.Archetypes;
using helluvia01.Content.Mechanics.Tower.Profiles;
using helluvia01.Content.Tiles.Tower;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Tower.Generation;

internal static class TowerFloorBuilder
{
    internal static TowerFloorLayoutData Build(int width, int height, int floorIndex, TowerFloorProfile profile)
    {
        int brickTile = ModContent.TileType<TowerMonolithTile>();
        int brickWall = ModContent.WallType<TowerMonolithWall>();

        // Опускаем верх башни до Y = 50 (ниже границы мира Y ~ 42), чтобы в хабе игрок никогда не упирался головой в потолок мира
        int left = 12;
        int right = width - 13;
        int top = 50;
        int bottom = Math.Max(top + 160, height - 48);

        for (int y = top; y <= bottom; y++)
        {
            for (int x = left; x <= right; x++)
            {
                if (!WorldGen.InWorld(x, y, 4))
                    continue;

                Tile t = Main.tile[x, y];
                t.ClearEverything();
                t.TileType = (ushort)brickTile;
                t.HasTile = true;
                t.WallType = (ushort)brickWall;
            }
        }

        // Хаб расположен на Y = 56..82, а боевой этаж начинается на 6 тайлов ниже (Y = 88)
        int hubTop = top + 6;
        int hubBottom = hubTop + 26;
        int combatTop = hubBottom + 6;
        Rectangle combatBounds = new(left, combatTop, right - left + 1, bottom - combatTop + 1);

        var layout = new TowerFloorLayoutData
        {
            FloorIndex = floorIndex,
            TileBounds = combatBounds
        };

        TowerFloorArchetype archetype = TowerArchetypeRegistry.GetOrDefault(profile.ArchetypeId);
        archetype.CarveFloorGeometry(layout, profile, Main.rand);

        if (!layout.HasCustomHub)
        {
            // Пробиваем 15-тайловую шахту подъёма из боевого зала сквозь перекрытие до пола верхнего хаба
            for (int y = hubBottom; y <= combatTop + 2; y++)
            {
                for (int gx = layout.ExitGateTile.X - 7; gx <= layout.ExitGateTile.X + 7; gx++)
                {
                    if (!WorldGen.InWorld(gx, y, 4))
                        continue;

                    Tile t = Main.tile[gx, y];
                    if (t.HasTile && t.TileType == ModContent.TileType<TowerGateSealTile>())
                        continue;

                    t.ClearTile();
                    t.WallType = (ushort)brickWall;
                }
            }

            TowerHubBuilder.Carve(left, hubTop, right - left + 1, 26, brickWall, layout.ExitGateTile.X, layout);

            // Preserve the second masonry pass and its RNG calls after carving the standard hub.
            TowerInteriorProfile hubInterior = TowerInteriorRegistry.GetOrDefault(profile.InteriorProfileId);
            TowerMasonryTransformer.ApplyGothicMasonry(layout, hubInterior, Main.rand);
        }

        return layout;
    }
}
