using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.HolyMountain;

// A deterministic, wall-only architectural finish. No tile placement, collision,
// random state, or rendering hook is involved. The masonry atlas remains the
// single source of material textures.
internal static class HolyMountainBackgroundPass
{
    private const int PlinthHeight = 5;
    private const int ArchBorder = 2;
    private const int SanctuaryNicheHeight = 34;
    private const int TempleNicheHeight = 52;
    private const int CentralPanelHalfWidth = 31;
    private const int CentralPanelHeight = 85;
    private const int CentralHaloHeight = 54;
    private const int CentralHaloRadiusX = 18;
    private const int CentralHaloRadiusY = 23;
    private const int PassageShaftTop = 91;

    private readonly struct Palette
    {
        internal readonly ushort Dark, Warm, Cool, Relief;
        public Palette()
        {
            Dark = (ushort)ModContent.WallType<HolyMountainRecessWall>();
            Warm = (ushort)ModContent.WallType<HolyMountainWall>();
            Cool = (ushort)ModContent.WallType<HolyMountainTempleWall>();
            Relief = (ushort)ModContent.WallType<HolyMountainReliefWall>();
        }

        internal bool Contains(ushort wall) =>
            wall == Dark || wall == Warm || wall == Cool || wall == Relief;
    }

    internal static void Apply()
    {
        var p = new Palette();
        Rectangle sanctuary = HolyMountainLayout.Sanctuary;
        Rectangle passage = HolyMountainLayout.Passage;
        Rectangle temple = HolyMountainLayout.Work;
        int floor = HolyMountainLayout.FloorY;
        int axis = HolyMountainLayout.AzothAnchor.X;

        // The old sanctuary: two unequal surviving bays, with the third
        // reduced to its springing stones. Keep the upper rock silhouette.
        BaseCourse(sanctuary, floor, p);
        Niche(sanctuary.Left + 28, floor - 6, 10, SanctuaryNicheHeight, 11, p, true, 0);
        Niche(sanctuary.Right - 28, floor - 6, 12, SanctuaryNicheHeight + 5, 14, p, true, 1);
        Pilaster(sanctuary.Left + 52, floor - 44, floor - 6, 2, p, true);
        Pilaster(sanctuary.Right - 49, floor - 39, floor - 6, 2, p, true);
        // Fragments of a former lintel; intentional gaps tell the ruin story.
        Course(sanctuary.Left + 18, sanctuary.Left + 41, floor - 48, 2, p.Relief, p);
        Course(sanctuary.Right - 37, sanctuary.Right - 17, floor - 46, 1, p.Relief, p);

        // Compressed passage: low horizontal courses guide the eye toward
        // the chamber, while the central blind shaft becomes a tall recess.
        BaseCourse(passage, floor, p);
        Course(passage.Left + 3, passage.Right - 4, passage.Top + 2, 2, p.Relief, p);
        int shaft = HolyMountainLayout.PassageCenter.X;
        Niche(shaft, passage.Top + 1, 8, passage.Top - PassageShaftTop - 5, 17, p, true, 2);
        Pilaster(passage.Left + 12, passage.Top + 4, floor - 6, 2, p, false);
        Pilaster(passage.Right - 13, passage.Top + 4, floor - 6, 2, p, false);

        // The Work: a dominant recessed axial panel, balanced by two
        // secondary niches and pilasters. The shrine is not wallpaper.
        BaseCourse(temple, floor, p);
        Niche(axis, floor - 5, CentralPanelHalfWidth, CentralPanelHeight, 26, p, false, -1);
        foreach (int side in new[] { -1, 1 })
        {
            Niche(axis + side * 51, floor - 6, 12, TempleNicheHeight, 17, p, false, -1);
            Pilaster(axis + side * 35, floor - 72, floor - 5, 2, p, false);
            Pilaster(axis + side * 68, floor - 45, floor - 5, 2, p, false);
            // Quiet vertical reliefs in the side niches, not luminous glyphs.
            int x = axis + side * 51;
            Course(x - 4, x + 5, floor - 13, 2, p.Relief, p);
            Course(x - 2, x + 3, floor - 15, 2, p.Warm, p);
            Course(x - 1, x + 2, floor - 27, 12, p.Warm, p);
        }

        // Nested stone mandorla and axial inlay. All accents are actual
        // background materials; the existing animated Azoth remains the light.
        int cy = floor - CentralHaloHeight;
        Mandorla(axis, cy, CentralHaloRadiusX, CentralHaloRadiusY, p.Relief, p);
        Mandorla(axis, cy, CentralHaloRadiusX - 5, CentralHaloRadiusY - 6, p.Warm, p);
        Course(axis, axis + 1, cy - 10, 20, p.Relief, p);
        Course(axis - 6, axis + 7, cy, 1, p.Relief, p);
        Course(axis - 2, axis + 3, cy - CentralHaloRadiusY - 4, 3, p.Relief, p);
        // Two tapering tracks link the high relief to the pedestal.
        for (int y = cy + CentralHaloRadiusY + 2; y < floor - 11; y++)
        {
            int offset = Math.Max(3, 9 - (y - cy - CentralHaloRadiusY) / 4);
            Paint(axis - offset, y, p.Warm, p);
            Paint(axis + offset, y, p.Warm, p);
        }
    }

    private static void BaseCourse(Rectangle room, int floor, Palette p)
    {
        Course(room.Left, room.Right, floor - PlinthHeight, 1, p.Warm, p);
        Course(room.Left, room.Right, floor - PlinthHeight + 1, 1, p.Relief, p);
        Course(room.Left, room.Right, floor - 2, 2, p.Dark, p);
    }

    private static void Niche(int cx, int bottom, int half, int height,
        int crown, Palette p, bool broken, int variant)
    {
        int top = bottom - height;
        for (int dx = -half; dx <= half; dx++)
        {
            // Pointed profile rather than an ordinary rectangular panel.
            int rise = (int)Math.Round(crown * Math.Pow(Math.Abs(dx) / (double)half, 1.35));
            int archTop = top + rise;
            for (int y = archTop; y < bottom; y++)
            {
                int edgeDistance = Math.Min(half - Math.Abs(dx), y - archTop);
                bool damaged = broken && ((variant == 0 && dx < -half / 3 && y < top + crown + 6) ||
                    (variant == 1 && dx > half / 3 && y < top + crown + 3) ||
                    (variant == 2 && dx < 0 && y < top + 9));
                if (damaged)
                    continue;
                ushort material = edgeDistance == 0 ? p.Dark :
                    edgeDistance <= ArchBorder ? p.Relief :
                    edgeDistance == ArchBorder + 1 ? p.Warm : p.Dark;
                Paint(cx + dx, y, material, p);
            }
        }
        // Recess base, sill and bedding course.
        Course(cx - half + 2, cx + half - 1, bottom - 2, 1, p.Warm, p);
        Course(cx - half, cx + half + 1, bottom - 1, 1, p.Relief, p);
    }

    private static void Pilaster(int x, int top, int bottom, int half, Palette p, bool broken)
    {
        for (int y = top; y < bottom; y++)
        {
            if (broken && y < top + 5 && (y - top) % 3 != 0)
                continue;
            int width = y < top + 3 || y >= bottom - 3 ? half + 1 : half;
            for (int dx = -width; dx <= width; dx++)
                Paint(x + dx, y, dx == -width || dx == width ? p.Dark :
                    dx == 0 ? p.Relief : p.Warm, p);
        }
    }

    private static void Mandorla(int cx, int cy, int rx, int ry, ushort wall, Palette p)
    {
        for (int dx = -rx; dx <= rx; dx++)
        for (int dy = -ry; dy <= ry; dy++)
        {
            // Two intersecting pointed arcs, with a controlled one-tile rim.
            double u = Math.Abs(dx) / (double)rx;
            double v = Math.Abs(dy) / (double)ry;
            double distance = u * u + v;
            if (Math.Abs(distance - 1.0) < 0.065)
                Paint(cx + dx, cy + dy, wall, p);
        }
    }

    private static void Course(int left, int right, int top, int height, ushort wall, Palette p)
    {
        for (int x = left; x < right; x++)
        for (int y = top; y < top + height; y++)
            Paint(x, y, wall, p);
    }

    private static void Paint(int x, int y, ushort wall, Palette p)
    {
        if (!WorldGen.InWorld(x, y, 4))
            return;
        Tile tile = Main.tile[x, y];
        // Never create a wall in exterior air, overwrite platforms/Azoth,
        // or change a single foreground tile.
        if (!tile.HasTile && p.Contains(tile.WallType))
            tile.WallType = wall;
    }
}
