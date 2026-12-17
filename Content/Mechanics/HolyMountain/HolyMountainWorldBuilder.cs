using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.WorldBuilding;

namespace helluvia01.Content.Mechanics.HolyMountain;

internal static class HolyMountainWorldBuilder
{
    // Keep the existing 64-tile passage and both chamber envelopes.
    private const int SanctuaryCrown = 23;
    private const int TempleCrown = 39;
    private const int BridgeDeckThickness = 4;
    private const int SecretShaftLeft = 53;
    private const int SecretShaftWidth = 12;
    private const int SecretBottom = 236;
    private const int PlatformStep = 5;
    private const int AltarCenterOffset = 90;

    internal static void Build()
    {
        int stone = ModContent.TileType<HolyMountainStone>();
        int wall = ModContent.WallType<HolyMountainWall>();
<<<<<<< HEAD
        int azoth = ModContent.TileType<HolyMountainAzothTile>();

        // Общий монолит
=======
        int shadow = WallID.ObsidianBrick;
        int floor = HolyMountainLayout.FloorY;
        Rectangle sanctuary = HolyMountainLayout.Sanctuary;
        Rectangle passage = HolyMountainLayout.Passage;
        Rectangle temple = HolyMountainLayout.Work;

>>>>>>> origin/main
        for (int x = 40; x < HolyMountainLayout.Width - 40; x++)
        {
<<<<<<< HEAD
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
=======
            Tile tile = Main.tile[x, y];
            tile.ClearEverything();
            tile.TileType = (ushort)stone;
            tile.HasTile = true;
            tile.WallType = (ushort)shadow;
        }

        // Physical pointed vaults: the entire lower section remains walkable.
        CarveVault(sanctuary, SanctuaryCrown, wall);
        CarveVault(temple, TempleCrown, wall);
        Carve(passage, shadow);

        // A recessed arcade behind the walking surface, not solid obstacles.
        for (int x = passage.Left + 3; x + 16 <= passage.Right; x += 20)
            PaintVault(new Rectangle(x, passage.Top + 1, 16, passage.Height - 1), 8, 2, wall, shadow);

        for (int x = sanctuary.Left + 9; x + 22 < sanctuary.Right; x += 29)
            PaintVault(new Rectangle(x, floor - 38, 22, 38), 12, 2, shadow, wall);

        // Bridge spans over an actual open undercroft. Preserve the whole deck.
        Rectangle undercroft = new(passage.Left, floor + BridgeDeckThickness,
            passage.Width, 56);
        Carve(undercroft, shadow);
        for (int x = passage.Left + 2; x < passage.Right; x += 20)
        {
            int width = Math.Min(5, passage.Right - x);
            Fill(new Rectangle(x, undercroft.Top, width, undercroft.Height), stone);
            Fill(new Rectangle(x, undercroft.Top, Math.Min(width + 3, passage.Right - x), 5), stone);
        }

        // A side descent to an optional reward chamber. Platforms allow return
        // without wings or a grappling hook; rewards are not implemented yet.
        Rectangle secret = new(48, 205, 106, SecretBottom - 205);
        CarveVault(secret, 12, wall);
        Rectangle shaft = new(SecretShaftLeft, floor - 1, SecretShaftWidth,
            SecretBottom - floor + 1);
        Carve(shaft, shadow);
        for (int y = floor + 3; y < SecretBottom; y += PlatformStep)
        {
            for (int x = shaft.Left; x < shaft.Right; x++)
            {
                Tile tile = Main.tile[x, y];
                tile.ClearTile();
                tile.TileType = TileID.Platforms;
                tile.HasTile = true;
                tile.TileFrameX = 0;
                tile.TileFrameY = 0;
            }
        }
        for (int x = 83; x <= 137; x += 27)
        {
            Fill(new Rectangle(x - 5, SecretBottom - 2, 11, 2), stone);
            Fill(new Rectangle(x - 3, SecretBottom - 4, 7, 2), stone);
            PaintVault(new Rectangle(x - 9, SecretBottom - 24, 19, 20), 8, 2, shadow, wall);
        }

        // Temple: side niches and a large axial reliquary motif.
        int center = temple.Left + AltarCenterOffset;
        PaintVault(new Rectangle(temple.Left + 8, floor - 49, 24, 49), 15, 3, shadow, wall);
        PaintVault(new Rectangle(temple.Right - 32, floor - 49, 24, 49), 15, 3, shadow, wall);
        PaintVault(new Rectangle(center - 27, floor - 72, 55, 72), 24, 3, shadow, wall);
        PaintHalo(center, floor - 51, 13, wall);
        PaintHalo(center, floor - 51, 9, WallID.MarbleBlock);
        Fill(new Rectangle(center - 16, floor - 2, 33, 2), stone);
        Fill(new Rectangle(center - 11, floor - 4, 23, 2), stone);
        Fill(new Rectangle(center - 6, floor - 6, 13, 2), stone);

        // Small asymmetric broken plinths, outside the main bridge route.
        Fill(new Rectangle(sanctuary.Left + 35, floor - 2, 9, 2), stone);
        Fill(new Rectangle(sanctuary.Right - 21, floor - 3, 6, 3), stone);
        Fill(new Rectangle(sanctuary.Right - 13, floor - 1, 4, 1), stone);
>>>>>>> origin/main

        Main.spawnTileX = HolyMountainLayout.Spawn.X;
        Main.spawnTileY = HolyMountainLayout.Spawn.Y;
    }

<<<<<<< HEAD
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
=======
    private static int VaultTop(Rectangle room, int crown, int x)
    {
        float half = (room.Width - 1) * 0.5f;
        float center = room.Left + half;
        float t = Math.Abs(x - center) / Math.Max(1f, half);
        return room.Top + (int)Math.Round(crown * t * t);
    }

    private static void CarveVault(Rectangle room, int crown, int wall)
    {
        for (int x = room.Left; x < room.Right; x++)
        for (int y = VaultTop(room, crown, x); y < room.Bottom; y++)
            CarveTile(x, y, wall);
    }

    private static void PaintVault(Rectangle room, int crown, int border, int edge, int interior)
    {
        for (int x = room.Left; x < room.Right; x++)
        {
            int top = VaultTop(room, crown, x);
            for (int y = top; y < room.Bottom; y++)
            {
                Tile tile = Main.tile[x, y];
                if (tile.HasTile)
                    continue;
                bool rim = x - room.Left < border || room.Right - 1 - x < border || y - top < border;
                tile.WallType = (ushort)(rim ? edge : interior);
            }
        }
    }

    private static void PaintHalo(int centerX, int centerY, int radius, int wall)
    {
        for (int x = centerX - radius - 1; x <= centerX + radius + 1; x++)
        for (int y = centerY - radius - 1; y <= centerY + radius + 1; y++)
        {
            int dx = x - centerX;
            int dy = y - centerY;
            float distance = MathF.Sqrt(dx * dx + dy * dy);
            Tile tile = Main.tile[x, y];
            if (!tile.HasTile && Math.Abs(distance - radius) <= 1f)
                tile.WallType = (ushort)wall;
        }
>>>>>>> origin/main
    }

    private static void Carve(Rectangle room, int wall)
    {
        for (int x = room.Left; x < room.Right; x++)
<<<<<<< HEAD
        {
            for (int y = room.Top; y < room.Bottom; y++)
            {
                SafeClearTile(x, y);
                Main.tile[x, y].WallType = (ushort)wall;
            }
=======
        for (int y = room.Top; y < room.Bottom; y++)
            CarveTile(x, y, wall);
    }

    private static void CarveTile(int x, int y, int wall)
    {
        Tile tile = Main.tile[x, y];
        tile.ClearTile();
        tile.WallType = (ushort)wall;
    }

    private static void Fill(Rectangle room, int stone)
    {
        for (int x = room.Left; x < room.Right; x++)
        for (int y = room.Top; y < room.Bottom; y++)
        {
            Tile tile = Main.tile[x, y];
            tile.ClearTile();
            tile.TileType = (ushort)stone;
            tile.HasTile = true;
>>>>>>> origin/main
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