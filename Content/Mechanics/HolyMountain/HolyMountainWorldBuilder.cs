using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.WorldBuilding;

namespace helluvia01.Content.Mechanics.HolyMountain;

internal static class HolyMountainWorldBuilder
{
    internal static void Build()
    {
        int stone = ModContent.TileType<HolyMountainStone>();
        int wall = ModContent.WallType<HolyMountainWall>();
        int azoth = ModContent.TileType<HolyMountainAzothTile>();

        // Общий монолит
        for (int x = 40; x < HolyMountainLayout.Width - 40; x++)
        {
            for (int y = 50; y < HolyMountainLayout.Height - 48; y++)
            {
                SetSolidTile(x, y, stone, wall);
            }
        }

        CarveSanctuary(wall, stone);
        CarvePassage(wall, stone);
        CarveWorkChamber(wall, stone);

        BuildSanctuaryDais(stone, wall);
        BuildAzothPedestal(stone, wall);

        PlaceAzoth(azoth);
        PlaceSmallDetails(stone, wall);

        Main.spawnTileX = HolyMountainLayout.Spawn.X;
        Main.spawnTileY = HolyMountainLayout.Spawn.Y;
    }

    private static void CarveSanctuary(int wall, int stone)
    {
        Rectangle room = HolyMountainLayout.Sanctuary;
        Carve(room, wall);

        // Ступенчатый верхний силуэт — ближе к знакомому holy mountain вайбу
        RestoreCornerSteps(room, left: true, steps: 5, stepWidth: 4, stepHeight: 3, stone, wall);
        RestoreCornerSteps(room, left: false, steps: 5, stepWidth: 4, stepHeight: 3, stone, wall);

        // Узкие боковые массивы/контрфорсы
        RestoreVerticalButtress(room.Left + 8, room.Top + 12, room.Bottom - 2, stone, wall);
        RestoreVerticalButtress(room.Right - 9, room.Top + 12, room.Bottom - 2, stone, wall);
    }

    private static void CarvePassage(int wall, int stone)
    {
        Rectangle room = HolyMountainLayout.Passage;
        Carve(room, wall);

        // Делаем проход камерным: немного "съедаем" верх по краям
        RestoreCornerSteps(room, left: true, steps: 2, stepWidth: 3, stepHeight: 2, stone, wall);
        RestoreCornerSteps(room, left: false, steps: 2, stepWidth: 3, stepHeight: 2, stone, wall);

        // Ритм арок/ребер
        for (int x = room.Left + 10; x < room.Right - 10; x += 14)
        {
            RestoreVerticalButtress(x, room.Top + 6, room.Bottom - 1, stone, wall, width: 1);
        }
    }

    private static void CarveWorkChamber(int wall, int stone)
    {
        Rectangle room = HolyMountainLayout.Work;
        Carve(room, wall);

        // Правая камера выше и величественнее
        RestoreCornerSteps(room, left: true, steps: 6, stepWidth: 4, stepHeight: 3, stone, wall);
        RestoreCornerSteps(room, left: false, steps: 6, stepWidth: 4, stepHeight: 3, stone, wall);

        // Боковые массивы
        RestoreVerticalButtress(room.Left + 10, room.Top + 10, room.Bottom - 2, stone, wall, width: 2);
        RestoreVerticalButtress(room.Right - 12, room.Top + 10, room.Bottom - 2, stone, wall, width: 2);

        // Небольшая верхняя ниша под визуальную доминанту
        Carve(new Rectangle(room.Center.X - 18, room.Top + 14, 36, 12), wall);
    }

    private static void BuildSanctuaryDais(int stone, int wall)
    {
        int centerX = HolyMountainLayout.SanctuaryDaisCenter.X;
        int floorY = HolyMountainLayout.FloorY;

        FillSolid(centerX - 8, floorY - 3, 17, 3, stone, wall);
        FillSolid(centerX - 4, floorY - 5, 9, 2, stone, wall);
    }

    private static void BuildAzothPedestal(int stone, int wall)
    {
        Point anchor = HolyMountainLayout.AzothAnchor;
        FillSolid(anchor.X - 10, anchor.Y + 3, 21, 4, stone, wall);
        FillSolid(anchor.X - 5, anchor.Y + 1, 11, 2, stone, wall);
    }

    private static void PlaceAzoth(int azothTileType)
    {
        Point p = HolyMountainLayout.AzothAnchor;
        SafeClearTile(p.X, p.Y);
        WorldGen.PlaceTile(p.X, p.Y, azothTileType, mute: true, forced: true);
        WorldGen.SquareTileFrame(p.X, p.Y, true);
    }

    private static void PlaceSmallDetails(int stone, int wall)
    {
        // Маленькие плинты / акценты по полу, чтобы стены не были совсем голыми
        PlacePlinth(HolyMountainLayout.Sanctuary.Left + 18, stone, wall);
        PlacePlinth(HolyMountainLayout.Sanctuary.Right - 20, stone, wall);

        PlacePlinth(HolyMountainLayout.Work.Left + 18, stone, wall);
        PlacePlinth(HolyMountainLayout.Work.Right - 20, stone, wall);
    }

    private static void PlacePlinth(int x, int stone, int wall)
    {
        int y = HolyMountainLayout.FloorY - 2;
        FillSolid(x - 1, y, 3, 2, stone, wall);
    }

    private static void Carve(Rectangle room, int wall)
    {
        for (int x = room.Left; x < room.Right; x++)
        {
            for (int y = room.Top; y < room.Bottom; y++)
            {
                SafeClearTile(x, y);
                Main.tile[x, y].WallType = (ushort)wall;
            }
        }
    }

    private static void RestoreCornerSteps(Rectangle room, bool left, int steps, int stepWidth, int stepHeight, int stone, int wall)
    {
        for (int s = 0; s < steps; s++)
        {
            int width = (steps - s) * stepWidth;
            int height = stepHeight;
            int y = room.Top + s * stepHeight;

            int x = left
                ? room.Left
                : room.Right - width;

            FillSolid(x, y, width, height, stone, wall);
        }
    }

    private static void RestoreVerticalButtress(int x, int topY, int bottomY, int stone, int wall, int width = 2)
    {
        FillSolid(x, topY, width, bottomY - topY + 1, stone, wall);
    }

    private static void FillSolid(int startX, int startY, int width, int height, int stone, int wall)
    {
        for (int x = startX; x < startX + width; x++)
        {
            for (int y = startY; y < startY + height; y++)
            {
                SetSolidTile(x, y, stone, wall);
            }
        }
    }

    private static void SetSolidTile(int x, int y, int tileType, int wallType)
    {
        if (!WorldGen.InWorld(x, y, 4))
            return;

        Tile tile = Main.tile[x, y];
        tile.ClearEverything();
        tile.HasTile = true;
        tile.TileType = (ushort)tileType;
        tile.WallType = (ushort)wallType;
    }

    private static void SafeClearTile(int x, int y)
    {
        if (!WorldGen.InWorld(x, y, 4))
            return;

        Tile tile = Main.tile[x, y];
        tile.ClearTile();
    }
}