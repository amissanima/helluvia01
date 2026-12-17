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
    private const int PlatformStep = 4;

    internal static void Build()
    {
        int stone = ModContent.TileType<HolyMountainStone>();
        int azoth = ModContent.TileType<HolyMountainAzothTile>();
        int wall = ModContent.WallType<HolyMountainWall>();
        int shadow = WallID.ObsidianBrick;
        int floor = HolyMountainLayout.FloorY;
        Rectangle sanctuary = HolyMountainLayout.Sanctuary;
        Rectangle passage = HolyMountainLayout.Passage;
        Rectangle temple = HolyMountainLayout.Work;

        for (int x = 40; x < HolyMountainLayout.Width - 40; x++)
        for (int y = 50; y < HolyMountainLayout.Height - 48; y++)
        {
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
        Point anchor = HolyMountainLayout.AzothAnchor;
        int center = anchor.X;
        PaintVault(new Rectangle(temple.Left + 8, floor - 49, 24, 49), 15, 3, shadow, wall);
        PaintVault(new Rectangle(temple.Right - 32, floor - 49, 24, 49), 15, 3, shadow, wall);
        PaintVault(new Rectangle(center - 27, floor - 72, 55, 72), 24, 3, shadow, wall);
        PaintHalo(center, floor - 51, 13, wall);
        PaintHalo(center, floor - 51, 9, WallID.MarbleBlock);
        Fill(new Rectangle(center - 16, floor - 2, 33, 2), stone);
        Fill(new Rectangle(center - 11, floor - 4, 23, 2), stone);
        Fill(new Rectangle(center - 6, floor - 6, 13, 2), stone);
        Fill(new Rectangle(center - 3, anchor.Y + 1, 7, floor - 6 - (anchor.Y + 1)), stone);
        CarveTile(anchor.X, anchor.Y, wall);
        // Azoth is a single non-solid, frame-important tile.
        Tile azothTile = Main.tile[anchor.X, anchor.Y];
        azothTile.TileType = (ushort)azoth;
        azothTile.HasTile = true;
        azothTile.TileFrameX = 0;
        azothTile.TileFrameY = 0;
        WorldGen.SquareTileFrame(anchor.X, anchor.Y, true);

        // Small asymmetric broken plinths, outside the main bridge route.
        int dais = HolyMountainLayout.SanctuaryDaisCenter.X;
        Fill(new Rectangle(dais - 8, floor - 3, 17, 3), stone);
        Fill(new Rectangle(dais - 4, floor - 5, 9, 2), stone);
        Fill(new Rectangle(sanctuary.Right - 21, floor - 3, 6, 3), stone);
        Fill(new Rectangle(sanctuary.Right - 13, floor - 1, 4, 1), stone);

        // Reframe generated tiles after the layout is complete.
        for (int x = 40; x < temple.Right + 2; x++)
        for (int y = 50; y <= SecretBottom + 1; y++)
        {
            WorldGen.TileFrame(x, y);
            WorldGen.WallFrame(x, y);
        }

        Main.spawnTileX = HolyMountainLayout.Spawn.X;
        Main.spawnTileY = HolyMountainLayout.Spawn.Y;
    }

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
    }

    private static void Carve(Rectangle room, int wall)
    {
        for (int x = room.Left; x < room.Right; x++)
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
        }
    }
}
