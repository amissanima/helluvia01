#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Mechanics.Tower.Archetypes;
using helluvia01.Content.Particles;
using helluvia01.Content.Tiles.Tower;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Utilities;

namespace helluvia01.Content.Mechanics.Tower.Profiles;

/// Набор строительных тайлов для облицовки полов, сводов, поясов и массива стен этажа.
public sealed record TowerMasonryPalette
{
    public int[] CoreBrickTiles { get; init; } = Array.Empty<int>();
    public int[] PatternBandTiles { get; init; } = Array.Empty<int>();
    public int[] WeatheredStoneTiles { get; init; } = Array.Empty<int>();
    public int[] ArcaneGlowTiles { get; init; } = Array.Empty<int>();

    public int[] FloorTopTiles { get; init; } = Array.Empty<int>();
    public int[] FloorTopGlowTiles { get; init; } = Array.Empty<int>();

    public int[] CeilingBottomTiles { get; init; } = Array.Empty<int>();
    public int[] CeilingBottomGlowTiles { get; init; } = Array.Empty<int>();

    public float GlowVeinChance { get; init; } = 0.09f;
}

/// Модульный преобразователь геометрии этажа: заменяет дефолтные блоки башни
/// на стратифицированную готическую кладку и формирует ритмичный рельеф фона.
public static class TowerMasonryTransformer
{
    public static void ApplyGothicMasonry(
        TowerFloorLayoutData layout,
        TowerInteriorProfile preset,
        UnifiedRandom rng)
    {
        int excludedHubLeftX = layout.HasCustomHub ? layout.CustomHubBounds.Left - 8 : int.MaxValue;
        ApplyGothicMasonry(layout.TileBounds, layout.WalkableFloorY, excludedHubLeftX, preset, rng,
            useFloorGrid: !layout.UsesBayGrid);
        EnrichSolidMarginMonolith(layout, preset, rng);
    }

    public static void ApplyGothicMasonry(
        Rectangle b,
        int walkableFloorY,
        int excludedHubLeftX,
        TowerInteriorProfile preset,
        UnifiedRandom rng,
        bool useFloorGrid = true)
    {
        TowerMasonryPalette palette = preset.Masonry;
        if (palette.CoreBrickTiles.Length == 0)
            return;

        int monolithType = ModContent.TileType<TowerMonolithTile>();
        int crackedType = ModContent.TileType<TowerSolidCrackedTile>();

        int minX = Math.Max(6, b.Left);
        int maxX = Math.Min(Main.maxTilesX - 7, b.Right);
        int minY = Math.Max(6, b.Top);
        int maxY = Math.Min(Main.maxTilesY - 7, b.Bottom);

        int width = maxX - minX + 1;
        int height = maxY - minY + 1;
        if (width <= 0 || height <= 0)
            return;

        bool[,] wasReplaceable = new bool[width, height];

        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                if (!WorldGen.InWorld(x, y, 5))
                    continue;

                Tile t = Main.tile[x, y];
                if (t.HasTile && (t.TileType == monolithType || t.TileType == crackedType))
                    wasReplaceable[x - minX, y - minY] = true;
            }
        }

        for (int y = minY; y <= maxY; y++)
        {
            bool isPatternRow = ((y - minY) % 5 == 2);
            int rowPrimaryBrick = palette.CoreBrickTiles[Math.Abs(y / 4) % palette.CoreBrickTiles.Length];

            for (int x = minX; x <= maxX; x++)
            {
                int lx = x - minX;
                int ly = y - minY;
                if (!wasReplaceable[lx, ly])
                    continue;

                Tile t = Main.tile[x, y];
                bool isSloped = t.Slope != SlopeType.Solid || t.IsHalfBlock;

                bool airAbove = !HasSolidOrSlopeAt(x, y - 1);
                bool airBelow = !HasSolidOrSlopeAt(x, y + 1);
                bool airLeft = !HasSolidOrSlopeAt(x - 1, y);
                bool airRight = !HasSolidOrSlopeAt(x + 1, y);

                int chosenTile;

                if (airAbove && !airBelow && !isSloped && palette.FloorTopTiles.Length > 0)
                {
                    if (palette.FloorTopGlowTiles.Length > 0 && rng.NextFloat() < palette.GlowVeinChance)
                        chosenTile = palette.FloorTopGlowTiles[rng.Next(palette.FloorTopGlowTiles.Length)];
                    else
                        chosenTile = PickSegmentedTile(palette.FloorTopTiles, x, sectionWidth: 10, rng);
                }
                else if (airBelow && !airAbove && !isSloped && palette.CeilingBottomTiles.Length > 0)
                {
                    if (palette.CeilingBottomGlowTiles.Length > 0 && rng.NextFloat() < palette.GlowVeinChance)
                        chosenTile = palette.CeilingBottomGlowTiles[rng.Next(palette.CeilingBottomGlowTiles.Length)];
                    else
                        chosenTile = PickSegmentedTile(palette.CeilingBottomTiles, x, sectionWidth: 10, rng);
                }
                else if ((airLeft || airRight) && palette.PatternBandTiles.Length > 0)
                {
                    chosenTile = ((y & 1) == 0)
                        ? palette.PatternBandTiles[Math.Abs(y / 2) % palette.PatternBandTiles.Length]
                        : rowPrimaryBrick;
                }
                else
                {
                    int clusterHash = Hash2D(x >> 1, y >> 1);
                    float roll = (clusterHash & 0xFF) / 255f;

                    if (!isSloped && palette.ArcaneGlowTiles.Length > 0 && roll < palette.GlowVeinChance)
                    {
                        chosenTile = palette.ArcaneGlowTiles[clusterHash % palette.ArcaneGlowTiles.Length];
                    }
                    else if (!isSloped && isPatternRow && palette.PatternBandTiles.Length > 0 && (x % 6 != 0))
                    {
                        chosenTile = palette.PatternBandTiles[Math.Abs(x / 12 + y / 5) % palette.PatternBandTiles.Length];
                    }
                    else if (palette.WeatheredStoneTiles.Length > 0 && roll > 0.78f)
                    {
                        chosenTile = palette.WeatheredStoneTiles[(clusterHash >> 3) % palette.WeatheredStoneTiles.Length];
                    }
                    else
                    {
                        int segIndex = Math.Abs(x / 16 + y / 6) % palette.CoreBrickTiles.Length;
                        chosenTile = rng.NextBool(4) ? rowPrimaryBrick : palette.CoreBrickTiles[segIndex];
                    }
                }

                t.TileType = (ushort)chosenTile;
                t.TileFrameX = (short)((x & 1) * 18);
                t.TileFrameY = (short)((y & 1) * 18);
                if (!useFloorGrid || t.WallType == 0)
                    t.WallType = preset.BaseStoneWall;
            }
        }

        // Повторная облицовка после постройки хаба не должна сбить разметку пролётов.
        if (useFloorGrid)
            EnrichBackgroundRelief(b, walkableFloorY, excludedHubLeftX, preset, rng);
    }

    // Орнамент привязан к тем же осям, что и колонны. Промежутки между ними
    // оставляем под витражи, а горизонтальные пояса ограничиваем своей площадкой.
    internal static void ApplyBayRelief(InteriorBay bay, TowerInteriorProfile preset, int columnOffset,
        bool hasBalcony = true)
    {
        int border = columnOffset < TowerInteriorDecorator.HalfBayStep ? 1 : 2;
        for (int x = bay.Left; x <= bay.Right; x++)
        {
            int distance = Math.Abs(x - bay.Axis);
            int fromColumn = Math.Abs(distance - columnOffset);
            if (hasBalcony)
                fromColumn = Math.Min(fromColumn, Math.Abs(distance - 3 * TowerInteriorDecorator.HalfBayStep));

            bool cornice = hasBalcony && bay.HasBalconyAt(x);
            for (int y = bay.Top; y <= bay.Floor; y++)
            {
                if (y != bay.Platform && HasSolidOrSlopeAt(x, y))
                    continue;

                Tile tile = Main.tile[x, y];
                if (cornice && Math.Abs(y - bay.Platform) <= 1)
                    tile.WallType = preset.TrimFriezeWall;
                else if (bay.Floor - y <= 3)
                    tile.WallType = fromColumn == 0 ? preset.TrimFriezeWall : preset.PanelAccentWall;
                else if (fromColumn == border)
                    tile.WallType = preset.TraceryLatticeWall;
                else
                    tile.WallType = fromColumn < border ? preset.PanelAccentWall : preset.BaseStoneWall;
            }
        }
    }

    private static void EnrichBackgroundRelief(
        Rectangle b,
        int walkableFloorY,
        int excludedHubLeftX,
        TowerInteriorProfile preset,
        UnifiedRandom rng)
    {
        int leftX = b.Left + 10;
        int rightX = Math.Min(b.Right - 10, excludedHubLeftX);
        int topY = b.Top + 4;
        int bottomY = walkableFloorY;
        int centerX = (leftX + rightX) / 2;

        HashSet<int> platformRows = new();
        for (int y = topY; y <= bottomY; y++)
        {
            int count = 0;
            for (int x = leftX; x <= rightX; x++)
            {
                if (WorldGen.InWorld(x, y, 5) && Main.tile[x, y].HasUnactuatedTile && Main.tileSolidTop[Main.tile[x, y].TileType])
                    count++;
            }
            if (count >= 10)
                platformRows.Add(y);
        }

        for (int y = topY; y <= bottomY; y++)
        {
            bool isCornice = platformRows.Contains(y) || platformRows.Contains(y + 1) || platformRows.Contains(y - 1);
            bool isFloorWainscot = (bottomY - y) is >= 0 and <= 3;

            for (int x = leftX; x <= rightX; x++)
            {
                if (!WorldGen.InWorld(x, y, 5))
                    continue;

                Tile t = Main.tile[x, y];
                if (t.WallType == preset.StainedGlassWall || t.WallType == preset.SecondaryGlassWall)
                    continue;

                if (isCornice)
                {
                    t.WallType = preset.TrimFriezeWall;
                    continue;
                }

                if (isFloorWainscot)
                {
                    t.WallType = (Math.Abs(x - centerX) % 8 == 0) ? preset.TrimFriezeWall : preset.PanelAccentWall;
                    continue;
                }

                // Сетка 16 тайлов от центра зала:
                // mod == 7, 8, 9 -> оси вертикальных колонн (centerX ± 8, ±24, ±40...)
                // mod == 15, 0, 1 -> центры оконных пролётов (centerX, centerX ± 16, ±32...)
                int mod16 = ((x - centerX) % 16 + 16) % 16;
                if (mod16 is 7 or 8 or 9)
                {
                    t.WallType = preset.PanelAccentWall;
                }
                else if (mod16 is 6 or 10)
                {
                    t.WallType = preset.TraceryLatticeWall;
                }
                else
                {
                    t.WallType = preset.BaseStoneWall;
                }
            }
        }
    }

    private static int PickSegmentedTile(int[] pool, int x, int sectionWidth, UnifiedRandom rng)
    {
        if (pool.Length == 1)
            return pool[0];

        int baseIdx = Math.Abs(x / sectionWidth) % pool.Length;
        if (rng.NextBool(5))
            return pool[(baseIdx + 1) % pool.Length];

        return pool[baseIdx];
    }

    private static bool HasSolidOrSlopeAt(int x, int y)
    {
        if (!WorldGen.InWorld(x, y, 5))
            return true;

        Tile t = Main.tile[x, y];
        return t.HasTile && Main.tileSolid[t.TileType];
    }

    private static int Hash2D(int x, int y)
    {
        unchecked
        {
            int h = x * 374761393 + y * 668265263;
            h = (h ^ (h >> 13)) * 1274126177;
            return (h ^ (h >> 16)) & 0x7FFFFFFF;
        }
    }
    /// Выкладывает внутри сплошных неигровых массивов породы крупные оккультные схемы из блоков
    /// (пентаграммы в круге, гексаграммы, готические кресты) и расставляет редкие якоря глифов.
    private static void EnrichSolidMarginMonolith(
        TowerFloorLayoutData layout,
        TowerInteriorProfile preset,
        UnifiedRandom rng)
    {
        layout.SolidMarginGlyphs.Clear();

        Rectangle b = layout.TileBounds;
        int minX = b.Left + 14;
        int maxX = b.Right - 14;
        int minY = b.Top + 14;
        int maxY = b.Bottom - 14;

        // 1. Крупные оккультные схемы из блоков (пентаграммы, гексаграммы, готические сигилы)
        List<Vector2> placedSchemes = new();
        int schemeIndex = rng.Next(3);

        for (int cy = minY; cy <= maxY; cy += 14)
        {
            for (int cx = minX; cx <= maxX; cx += 14)
            {
                if (layout.HasCustomHub && layout.CustomHubBounds.Contains(cx, cy))
                    continue;

                // Требуем минимум 15 тайлов сплошной каменной породы во все стороны,
                // чтобы рисунок гарантированно не задел стены игрового коридора
                if (!IsDeepSolidMonolith(cx, cy, clearanceRadius: 15))
                    continue;

                Vector2 candidate = new(cx, cy);
                if (IsTooCloseToPoints(candidate, placedSchemes, minTileDist: 30f))
                    continue;

                if (rng.NextFloat() > 0.72f)
                    continue;

                int pattern = schemeIndex % 3;
                schemeIndex++;

                switch (pattern)
                {
                    case 0:
                        InlayBlockPentagram(cx, cy, radius: 10.5f, inverted: rng.NextBool(), preset, rng);
                        break;
                    case 1:
                        InlayBlockHexagramSeal(cx, cy, radius: 10.2f, preset, rng);
                        break;
                    default:
                        InlayBlockGothicCrossReliquary(cx, cy, halfSpan: 10, preset, rng);
                        break;
                }

                placedSchemes.Add(candidate);
            }
        }

        // 2. Не слишком частые оккультные глифы (EffectDrawing.GetOccultGlyph) в сплошной породе
        List<Vector2> placedGlyphs = new();
        for (int gy = b.Top + 8; gy <= b.Bottom - 8; gy += 11)
        {
            for (int gx = b.Left + 8; gx <= b.Right - 8; gx += 11)
            {
                if (layout.HasCustomHub && layout.CustomHubBounds.Contains(gx, gy))
                    continue;

                // Глиф ставится только внутри сплошной каменной заливки (минимум 5 тайлов до воздуха)
                if (!IsDeepSolidMonolith(gx, gy, clearanceRadius: 5))
                    continue;

                Vector2 pos = new(gx, gy);
                // Не накладываем глиф прямо поверх центра блочной пентаграммы
                if (IsTooCloseToPoints(pos, placedSchemes, minTileDist: 12f))
                    continue;

                if (IsTooCloseToPoints(pos, placedGlyphs, minTileDist: 19f))
                    continue;

                if (rng.NextFloat() > 0.42f)
                    continue;

                int variant = rng.Next(4);
                float scale = rng.NextFloat(0.75f, 1.05f);
                float rot = rng.NextFloat(-0.22f, 0.22f);

                layout.SolidMarginGlyphs.Add(new EffectDrawing.OccultGlyphAnchor(
                    TilePos: new Point(gx, gy),
                    Variant: variant,
                    Scale: scale,
                    BaseRotation: rot
                ));
                placedGlyphs.Add(pos);
            }
        }
    }

    /// Рисует пентаграмму в двойном круге из светящихся треснувших блоков и узорчатой готической кладки.
    private static void InlayBlockPentagram(
        int cx,
        int cy,
        float radius,
        bool inverted,
        TowerInteriorProfile preset,
        UnifiedRandom rng)
    {
        int rInt = (int)MathF.Ceiling(radius) + 1;
        ushort glowTile = PickFrom(preset.Masonry.ArcaneGlowTiles, rng);
        ushort patternTile = PickFrom(preset.Masonry.PatternBandTiles, rng);
        ushort darkCoreTile = PickFrom(preset.Masonry.CoreBrickTiles, rng);

        // Внутренний фон круга из контрастной тёмно-узорной кладки + внешнее и внутреннее кольца
        for (int dy = -rInt; dy <= rInt; dy++)
        {
            for (int dx = -rInt; dx <= rInt; dx++)
            {
                float dist = MathF.Sqrt(dx * dx + dy * dy);
                if (dist > radius + 0.6f)
                    continue;

                int tx = cx + dx;
                int ty = cy + dy;

                if (MathF.Abs(dist - radius) <= 0.72f)
                {
                    SetSolidPatternBlock(tx, ty, glowTile, preset.TrimFriezeWall);
                }
                else if (MathF.Abs(dist - (radius - 2.1f)) <= 0.58f)
                {
                    SetSolidPatternBlock(tx, ty, patternTile, preset.PanelAccentWall);
                }
                else if (dist < radius - 2.1f)
                {
                    SetSolidPatternBlock(tx, ty, darkCoreTile, preset.BaseStoneWall);
                }
            }
        }

        // 5 вершин пентаграммы и соединение через одну (0 -> 2 -> 4 -> 1 -> 3 -> 0)
        Span<Vector2> verts = stackalloc Vector2[5];
        float startAngle = inverted ? MathHelper.PiOver2 : -MathHelper.PiOver2;
        float starR = radius - 0.6f;

        for (int i = 0; i < 5; i++)
        {
            float ang = startAngle + i * (MathHelper.TwoPi / 5f);
            verts[i] = new Vector2(cx + MathF.Cos(ang) * starR, cy + MathF.Sin(ang) * starR);
        }

        int[] order = { 0, 2, 4, 1, 3, 0 };
        for (int s = 0; s < 5; s++)
        {
            DrawBlockLine(verts[order[s]], verts[order[s + 1]], thickness: 0.78f, glowTile, preset.StainedGlassWall);
        }
    }

    /// Рисует гексаграммную печать из двух пересекающихся треугольников и оккультной окантовки.
    private static void InlayBlockHexagramSeal(
        int cx,
        int cy,
        float radius,
        TowerInteriorProfile preset,
        UnifiedRandom rng)
    {
        int rInt = (int)MathF.Ceiling(radius) + 1;
        ushort glowTile = PickFrom(preset.Masonry.ArcaneGlowTiles, rng);
        ushort patternTile = PickFrom(preset.Masonry.PatternBandTiles, rng);
        ushort darkCoreTile = PickFrom(preset.Masonry.CoreBrickTiles, rng);

        for (int dy = -rInt; dy <= rInt; dy++)
        {
            for (int dx = -rInt; dx <= rInt; dx++)
            {
                float dist = MathF.Sqrt(dx * dx + dy * dy);
                if (dist > radius + 0.5f)
                    continue;

                int tx = cx + dx;
                int ty = cy + dy;

                if (MathF.Abs(dist - radius) <= 0.72f)
                    SetSolidPatternBlock(tx, ty, patternTile, preset.TrimFriezeWall);
                else if (dist < radius)
                    SetSolidPatternBlock(tx, ty, darkCoreTile, preset.BaseStoneWall);
            }
        }

        Span<Vector2> verts = stackalloc Vector2[6];
        float starR = radius - 0.9f;
        for (int i = 0; i < 6; i++)
        {
            float ang = -MathHelper.PiOver2 + i * (MathHelper.TwoPi / 6f);
            verts[i] = new Vector2(cx + MathF.Cos(ang) * starR, cy + MathF.Sin(ang) * starR);
        }

        for (int i = 0; i < 6; i++)
        {
            DrawBlockLine(verts[i], verts[(i + 2) % 6], thickness: 0.74f, glowTile, preset.SecondaryGlassWall);
        }

        // Светящееся ядро в центре печати
        SetSolidPatternBlock(cx, cy, glowTile, preset.StainedGlassWall);
    }

    /// Рисует ромбовидный готический сигил с перевёрнутым крестом из светящихся блоков.
    private static void InlayBlockGothicCrossReliquary(
        int cx,
        int cy,
        int halfSpan,
        TowerInteriorProfile preset,
        UnifiedRandom rng)
    {
        ushort glowTile = PickFrom(preset.Masonry.ArcaneGlowTiles, rng);
        ushort patternTile = PickFrom(preset.Masonry.PatternBandTiles, rng);
        ushort darkCoreTile = PickFrom(preset.Masonry.CoreBrickTiles, rng);

        for (int dy = -halfSpan; dy <= halfSpan; dy++)
        {
            for (int dx = -halfSpan; dx <= halfSpan; dx++)
            {
                int manhattan = Math.Abs(dx) + Math.Abs(dy);
                if (manhattan > halfSpan)
                    continue;

                int tx = cx + dx;
                int ty = cy + dy;

                if (manhattan == halfSpan)
                    SetSolidPatternBlock(tx, ty, glowTile, preset.TrimFriezeWall);
                else if (manhattan == halfSpan - 1)
                    SetSolidPatternBlock(tx, ty, patternTile, preset.PanelAccentWall);
                else
                    SetSolidPatternBlock(tx, ty, darkCoreTile, preset.BaseStoneWall);
            }
        }

        // Вертикальный ствол и нижняя перекладина перевёрнутого креста
        for (int dy = -6; dy <= 6; dy++)
            SetSolidPatternBlock(cx, cy + dy, glowTile, preset.StainedGlassWall);

        for (int dx = -4; dx <= 4; dx++)
            SetSolidPatternBlock(cx + dx, cy + 2, glowTile, preset.StainedGlassWall);
    }

    private static void DrawBlockLine(Vector2 a, Vector2 b, float thickness, ushort tileType, ushort wallType)
    {
        float dist = Vector2.Distance(a, b);
        int steps = Math.Max(1, (int)MathF.Ceiling(dist * 2.5f));
        float rSq = thickness * thickness;
        int rad = (int)MathF.Ceiling(thickness);

        for (int s = 0; s <= steps; s++)
        {
            Vector2 p = Vector2.Lerp(a, b, s / (float)steps);
            int px = (int)MathF.Round(p.X);
            int py = (int)MathF.Round(p.Y);

            for (int dy = -rad; dy <= rad; dy++)
            {
                for (int dx = -rad; dx <= rad; dx++)
                {
                    if (dx * dx + dy * dy <= rSq)
                        SetSolidPatternBlock(px + dx, py + dy, tileType, wallType);
                }
            }
        }
    }

    private static void SetSolidPatternBlock(int x, int y, ushort tileType, ushort wallType)
    {
        if (!WorldGen.InWorld(x, y, 5))
            return;

        Tile t = Main.tile[x, y];
        if (!t.HasTile || !Main.tileSolid[t.TileType] || Main.tileSolidTop[t.TileType])
            return;

        t.TileType = tileType;
        t.WallType = wallType;
    }

    private static bool IsDeepSolidMonolith(int cx, int cy, int clearanceRadius)
    {
        for (int y = cy - clearanceRadius; y <= cy + clearanceRadius; y++)
        {
            for (int x = cx - clearanceRadius; x <= cx + clearanceRadius; x++)
            {
                if (!WorldGen.InWorld(x, y, 5))
                    return false;

                Tile t = Main.tile[x, y];
                if (!t.HasTile || !Main.tileSolid[t.TileType] || Main.tileSolidTop[t.TileType])
                    return false;
            }
        }
        return true;
    }

    private static bool IsTooCloseToPoints(Vector2 candidate, List<Vector2> existing, float minTileDist)
    {
        float minDistSq = minTileDist * minTileDist;
        for (int i = 0; i < existing.Count; i++)
        {
            if (Vector2.DistanceSquared(candidate, existing[i]) < minDistSq)
                return true;
        }
        return false;
    }

    private static ushort PickFrom(int[] pool, UnifiedRandom rng)
    {
        if (pool == null || pool.Length == 0)
            return TileID.ObsidianBrick;
        return (ushort)pool[rng.Next(pool.Length)];
    }
}
