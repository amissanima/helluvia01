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
    private const int SanctuaryRoofJitter = 3;
    private const int PassageShaftOffset = 32;
    private const int PassageShaftHalfWidth = 12;
    private const int PassageShaftTop = 91;
    private const int GateDepth = 7;
    private const int GateClearance = 16;

    // Hand-shaped silhouette, relative to the sanctuary's left edge.
    // Broad irregular masses rather than per-tile noise.
    private static readonly (int X, int Y)[] SanctuaryRoof =
    {
        (0, 138), (5, 129), (12, 113), (21, 106),
        (29, 111), (38, 91), (47, 87), (55, 95),
        (64, 99), (74, 82), (85, 89), (94, 107),
        (103, 101), (112, 119), (121, 135), (129, 145)
    };
    private const int TempleCrown = 39;
    private const int BridgeDeckThickness = 4;
    private const int BridgeArchRise = 16;
    private const int BridgePierHalfWidth = 2;
    private const int BridgeUndercroftHeight = 56;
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

        // The left chamber is a broken sanctuary, not a regular vault.
        CarveRuinedSanctuary(sanctuary, wall, shadow);
        CarveVault(temple, TempleCrown, wall);
        Carve(passage, shadow);
        CarvePassageShaft(passage, wall, shadow);
        BuildGateThreshold(passage, temple, stone, wall, shadow);

        // Only two remnants of the former arcade survive. Keep them behind the walkable route.
        PaintVault(new Rectangle(sanctuary.Left + 15, floor - 32, 20, 32), 10, 2, shadow, wall);
        PaintVault(new Rectangle(sanctuary.Right - 39, floor - 34, 25, 34), 11, 3, shadow, wall);

        // Long fractured masonry seams and fallen stone against the rear wall.
        PaintRuinSeam(sanctuary.Left + 45, 105, 4, 30, shadow);
        PaintRuinSeam(sanctuary.Left + 88, 111, -5, 32, shadow);
        PaintRuinSeam(sanctuary.Right - 19, 146, -7, 24, shadow);

        // Continuous four-tile deck over three pointed masonry arches.
        BuildBridgeUndercroft(passage, floor, stone, shadow);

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

        // Dry debris replaces the regular plinths. Never fill the spawn or
        // secret descent, and keep the walking surface at most two tiles high.
        int dais = HolyMountainLayout.SanctuaryDaisCenter.X;
        BuildRubble(sanctuary.Left + 21, floor, stone, new[] { 1, 2, 1, 1, 0, 1 });
        BuildRubble(dais - 10, floor, stone, new[] { 0, 1, 2, 2, 1, 1, 0 });
        BuildRubble(dais + 8, floor, stone, new[] { 1, 1, 2, 1, 0, 1 });
        BuildRubble(sanctuary.Right - 24, floor, stone, new[] { 0, 1, 2, 2, 1, 0, 1, 1 });
        BuildRubble(passage.Left + 7, floor, stone, new[] { 1, 0, 1, 1, 0 });
        BuildRubble(passage.Right - 15, floor, stone, new[] { 0, 1, 1, 0 });

        // The finishing pass changes materials only; collision and room geometry stay intact.
        HolyMountainMasonryPass.Apply();
        HolyMountainBackgroundPass.Apply();
        BuildLibraryGalleries();

        // Reframe generated tiles after the layout is complete.
        for (int x = 40; x < temple.Right + 2; x++)
        for (int y = 50; y <= SecretBottom + 1; y++)
        {
            WorldGen.TileFrame(x, y);
            WorldGen.SquareWallFrame(x, y, true);
        }

        Main.spawnTileX = HolyMountainLayout.Spawn.X;
        Main.spawnTileY = HolyMountainLayout.Spawn.Y;
    }

    private static void BuildBridgeUndercroft(Rectangle passage, int floor, int stone, int shadow)
    {
        int top = floor + BridgeDeckThickness;
        Rectangle undercroft = new(passage.Left, top, passage.Width, BridgeUndercroftHeight);
        Carve(undercroft, shadow);
        // Unequal spans give the bridge a deliberate, non-repeating silhouette.
        int[] piers = { passage.Left, passage.Left+19, passage.Left+43, passage.Right-1 };
        for (int span = 0; span < piers.Length-1; span++)
        {
            int left = piers[span], right = piers[span+1];
            float center = (left+right)*0.5f;
            float half = (right-left)*0.5f;
            for (int x = left; x <= right; x++)
            {
                int distance = Math.Min(x-left,right-x);
                if (distance <= BridgePierHalfWidth)
                {
                    Fill(new Rectangle(x,top,1,undercroft.Height),stone);
                    continue;
                }
                float u = Math.Abs(x-center)/half;
                int depth = 2+(int)Math.Round(BridgeArchRise*Math.Pow(u,1.4));
                Fill(new Rectangle(x,top,1,depth),stone);
                // Stepped feet tie the pier masses to the foundation.
                if (distance <= BridgePierHalfWidth+2)
                    Fill(new Rectangle(x,undercroft.Bottom-6,1,6),stone);
            }
        }
    }

    private static void BuildLibraryGalleries()
    {
        int y = HolyMountainLayout.GalleryY;
        int cornice = ModContent.TileType<HolyMountainCornice>();
        int relief = ModContent.TileType<HolyMountainReliefStone>();
        int left = HolyMountainLayout.GalleryLeftStart;
        int right = HolyMountainLayout.GalleryRightStart;
        int leftEnd = HolyMountainLayout.GalleryLeftEnd;
        int rightEnd = HolyMountainLayout.GalleryRightEnd;
        // The central bay is deliberately open. Stone decks have a carved
        // underside, but neither support columns nor stairs block the ground.
        Fill(new Rectangle(left,y,leftEnd-left,1),cornice);
        Fill(new Rectangle(left+1,y+1,leftEnd-left-2,1),relief);
        Fill(new Rectangle(right,y,rightEnd-right,1),cornice);
        Fill(new Rectangle(right+1,y+1,rightEnd-right-2,1),relief);
        // One-way steps allow access even without wings or a hook. Alternate
        // the steps slightly and keep the secret shaft (x53..64) unobstructed.
        for(int step=0;step<6;step++)
        {
            int sy=HolyMountainLayout.FloorY-4-step*4;
            int lx=65+(step%2);
            int rx=161+(step%2);
            for(int dx=0;dx<3;dx++)
            {
                PlaceLibraryStep(lx+dx,sy);
                PlaceLibraryStep(rx+dx,sy);
            }
        }
    }

    private static void PlaceLibraryStep(int x,int y)
    {
        Tile t=Main.tile[x,y];
        if(t.HasTile) return;
        t.TileType=TileID.Platforms;
        t.HasTile=true;
        t.TileFrameX=0;
        t.TileFrameY=0;
    }

    private static void CarveRuinedSanctuary(Rectangle room, int wall, int shadow)
    {
        int segment = 0;
        for (int x = room.Left; x < room.Right; x++)
        {
            int local = x - room.Left;
            while (segment + 1 < SanctuaryRoof.Length - 1 && local > SanctuaryRoof[segment + 1].X)
                segment++;

            var a = SanctuaryRoof[segment];
            var b = SanctuaryRoof[segment + 1];
            float t = MathHelper.Clamp((local - a.X) / (float)(b.X - a.X), 0f, 1f);
            int jitter = ((local * 13 + local / 3 * 7) % (SanctuaryRoofJitter + 1)) - 1;
            int top = (int)Math.Round(MathHelper.Lerp(a.Y, b.Y, t)) + jitter;
            for (int y = top; y < room.Bottom; y++)
            {
                // Dark eroded edges and a lighter, broken stone interior.
                int rim = 3 + (local / 5 % 4);
                bool dark = y < top + rim || local < 3;
                CarveTile(x, y, dark ? shadow : wall);
            }
        }
    }

    private static void CarvePassageShaft(Rectangle passage, int wall, int shadow)
    {
        int center = passage.Left + PassageShaftOffset;
        for (int dx = -PassageShaftHalfWidth; dx <= PassageShaftHalfWidth; dx++)
        {
            int x = center + dx;
            int top = PassageShaftTop + (int)(Math.Abs(dx) * 2.3f) + (x % 4);
            int bottom = passage.Top + 1;
            for (int y = top; y < bottom; y++)
            {
                // The tall central break is blind: no route out of the room.
                bool edge = Math.Abs(dx) >= PassageShaftHalfWidth - 2 || y < top + 4;
                CarveTile(x, y, edge ? shadow : wall);
            }
        }

        // An interrupted vertical column is background only.
        PaintRuinSeam(center - 4, PassageShaftTop + 17, 2, 39, shadow);
        PaintRuinSeam(center + 5, PassageShaftTop + 25, -2, 24, shadow);
    }

    private static void BuildGateThreshold(Rectangle passage, Rectangle temple, int stone, int wall, int shadow)
    {
        int gate = temple.Left;
        int floor = passage.Bottom;
        // Solid lintel above a guaranteed 16-tile-high opening. Stepped shoulders
        // connect the low passage to the high Azoth chamber without blocking it.
        for (int x = gate - GateDepth; x < gate + GateDepth; x++)
        {
            int distance = Math.Abs(x - gate);
            int lower = floor - GateClearance - distance / 2;
            Fill(new Rectangle(x, lower - 4, 1, 4), stone);
            for (int y = lower; y < floor; y++)
            {
                Tile tile = Main.tile[x, y];
                if (!tile.HasTile)
                    tile.WallType = (ushort)(distance >= GateDepth - 2 ? shadow : wall);
            }
        }
        // Recessed gate frame in the back wall, without foreground pillars.
        PaintVault(new Rectangle(gate - GateDepth, floor - GateClearance,
            GateDepth * 2, GateClearance), 5, 2, shadow, wall);
    }

    private static void PaintRuinSeam(int x, int y, int drift, int length, int wall)
    {
        for (int step = 0; step < length; step++)
        {
            int sx = x + drift * step / Math.Max(1, length - 1) + (step / 4 % 3) - 1;
            int sy = y + step;
            for (int w = 0; w < (step % 7 < 3 ? 2 : 1); w++)
            {
                Tile tile = Main.tile[sx + w, sy];
                if (!tile.HasTile)
                    tile.WallType = (ushort)wall;
            }
        }
    }

    private static void BuildRubble(int startX, int floor, int stone, int[] heights)
    {
        for (int i = 0; i < heights.Length; i++)
            if (heights[i] > 0)
                Fill(new Rectangle(startX + i, floor - heights[i], 1, heights[i]), stone);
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
