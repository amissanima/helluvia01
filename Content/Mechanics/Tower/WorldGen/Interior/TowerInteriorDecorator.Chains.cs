#nullable enable
using System;
using helluvia01.Content.Mechanics.Tower.Archetypes;
using Microsoft.Xna.Framework;

namespace helluvia01.Content.Mechanics.Tower.Profiles;

public static partial class TowerInteriorDecorator
{
    // Оба крепления находятся под одним сводом. Оставляем запас на провисание
    // и колебание звеньев, чтобы они не проходили сквозь окна и подвесы.
    private static (Point Start, Point End, float Sag)? CeilingChain(int left, int right, int top, int drop = 0)
    {
        if (right - left is < 6 or > 14)
            return null;

        int Ceiling(int x)
        {
            for (int y = top; y <= top + drop; y++)
                if (IsSolidStoneTile(x, y - 1) && IsCellOpen(x, y))
                    return y - 1;
            return -1;
        }

        int start = Ceiling(left);
        int end = Ceiling(right);
        if (start < 0 || end < 0)
            return null;

        for (int x = left; x <= right; x++)
        {
            float t = (x - left) / (float)(right - left);
            float line = MathHelper.Lerp(start, end, t);
            int y = (int)MathF.Ceiling(line) + 1;
            if (!IsRectOpen(x, y, 1, 4))
                return null;
        }

        return (new Point(left, start), new Point(right, end), 40f);
    }

    private static void HangChain(TowerFloorLayoutData layout, int left, int right, int top)
    {
        if (layout.VfxChainAnchors.Count < 28 && CeilingChain(left, right, top) is { } chain)
            layout.VfxChainAnchors.Add(chain);
    }

    // У чётного свода две центральные клетки. Ищем рядом с осями орнамента
    // зеркальные пары точек с одинаковой высотой камня с обеих сторон.
    private static void HangDomeChains(TowerFloorLayoutData layout, InteriorBay dome)
    {
        for (int inset = 0; inset <= 3; inset++)
        {
            int inner = HalfBayStep - inset;
            int outer = ArchitecturalGridStep - inset;
            if (CeilingChain(dome.Axis - outer, dome.Axis - inner, dome.Top, drop: 8) is not { } left ||
                CeilingChain(dome.Axis + inner, dome.Axis + outer, dome.Top, drop: 8) is not { } right ||
                left.Start.Y != right.End.Y || left.End.Y != right.Start.Y)
                continue;

            layout.VfxChainAnchors.Add(left);
            layout.VfxChainAnchors.Add(right);
            return;
        }
    }

    // В вертикальных залах ищем короткие свободные участки потолка между подвесами.
    private static void PopulateFloorChainAnchors(int leftX, int rightX, int topY, int bottomY,
        TowerFloorLayoutData layout)
    {
        for (int y = topY; y <= bottomY - 4 && layout.VfxChainAnchors.Count < 28; y++)
        {
            int start = leftX;
            for (int x = leftX; x <= rightX + 1; x++)
            {
                if (x <= rightX && IsSolidStoneTile(x, y - 1) && IsRectOpen(x, y, 1, 4))
                    continue;

                for (int a = start; a + 8 < x; a += 20)
                    HangChain(layout, a, Math.Min(a + 12, x - 1), y);
                start = x + 1;
            }
        }
    }
}
