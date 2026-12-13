#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Mechanics.Tower.Runtime;
using helluvia01.Content.Tiles.Tower;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.Generation;
using Terraria.ID;
using Terraria.IO;
using Terraria.ModLoader;
using Terraria.WorldBuilding;

namespace helluvia01.Content.Mechanics.Tower.Generation;

public sealed class TowerGenerator : ModSystem
{
    public const int TowerWidthTiles = 116;
    public const int TopMarginTiles = 48;
    public const int SolidLowerHeightTiles = 40; // Нижние ~40 тайлов от земли — твёрдые, всё выше — проходимые

    private readonly struct SpirePalette
    {
        public readonly int SolidBrick;
        public readonly int SolidCracked;
        public readonly int PassableBrick;
        public readonly int PassableCracked;
        public readonly int StainedGlass;
        public readonly int StoneWall;
        public readonly int GlassWall;
        public readonly int SolidCeilingY;

        public SpirePalette(int solidCeilingY)
        {
            SolidBrick = ModContent.TileType<TowerMonolithTile>();
            SolidCracked = ModContent.TileType<TowerSolidCrackedTile>();
            PassableBrick = ModContent.TileType<TowerSpireBrickTile>();
            PassableCracked = ModContent.TileType<TowerSpireCrackedTile>();
            StainedGlass = ModContent.TileType<TowerStainedGlassTile>();
            StoneWall = ModContent.WallType<TowerMonolithWall>();
            GlassWall = ModContent.WallType<TowerCrimsonGlassWall>();
            SolidCeilingY = solidCeilingY;
        }

        public int ResolveTile(int y, bool cracked = false) =>
            y >= SolidCeilingY
                ? (cracked ? SolidCracked : SolidBrick)
                : (cracked ? PassableCracked : PassableBrick);
    }

    public override void ModifyWorldGenTasks(List<GenPass> tasks, ref double totalWeight)
    {
        int cleanupIdx = tasks.FindIndex(t => t.Name.Equals("Final Cleanup", StringComparison.Ordinal));
        int insertIdx = cleanupIdx >= 0 ? cleanupIdx : tasks.Count;

        tasks.Insert(insertIdx, new PassLegacy("helluvia01: Crimson Spire Cathedral", GenerateTowerPass, 20f));
    }

    private static void GenerateTowerPass(GenerationProgress progress, GameConfiguration configuration)
    {
        progress.Message = "Raising the Crimson Spire Cathedral...";

        int centerX = FindSafeTowerCenterX();
        int groundY = FindMedianSurfaceY(centerX, 36);

        int availableHeight = groundY - TopMarginTiles - 26;
        int spireHeight = Math.Clamp(availableHeight, 195, 295);
        int summitY = groundY - spireHeight;
        int solidCeilingY = groundY - SolidLowerHeightTiles;

        var pal = new SpirePalette(solidCeilingY);

        // 1. Сглаживание ландшафта по краям двора
        BlendSurroundingTerrain(centerX, groundY, halfSpan: 68);

        // 2. Глубокий монолитный фундамент под всем комплексом
        BuildFoundation(centerX, groundY, halfWidth: 56, pal);

        // 3. Приподнятая терраса, глухие арки, парадная центральная лестница и горгульи
        int terraceY = groundY - 6;
        BuildForecourtAndGrandStairs(centerX, groundY, terraceY, pal, out Point entrancePortalTile);

        // 4. Ярус 1: Внешний фасад + роскошный проходимый соборный интерьер внутри
        int tier1TopY = terraceY - Math.Max(44, (int)(spireHeight * 0.23f));
        BuildTier1CathedralWithInterior(centerX, terraceY, tier1TopY, pal);

        // 5. Ярус 2: Верхние хоры с тремя высокими витражами, фронтонами, пинаклями и аркбутанами (проходимые блоки)
        int tier2TopY = tier1TopY - Math.Max(46, (int)(spireHeight * 0.23f));
        BuildTier2UpperNaveAndButtresses(centerX, tier1TopY, tier2TopY, pal);

        // 6. Ярус 3: Башня-колокольня с диагональной спиральной галереей и консольной левой башенкой (проходимые блоки)
        int tier3TopY = tier2TopY - Math.Max(48, (int)(spireHeight * 0.24f));
        BuildTier3SpiralBelfry(centerX, tier2TopY, tier3TopY, pal);

        // 7. Ярус 4: Венчающая колокольня, рогатая готическая корона и игла вершины (проходимые блоки)
        BuildTier4CrownAndSpire(centerX, tier3TopY, summitY, pal);

        // 8. Координаты крепления 4 парящих кристаллов на цепях и верховного кристалла над шпилем
        Point[] crystalAnchors =
        {
            new(centerX - 28, tier1TopY - (tier1TopY - tier2TopY) / 2),
            new(centerX + 28, tier1TopY - (tier1TopY - tier2TopY) / 2),
            new(centerX - 18, tier2TopY - (tier2TopY - tier3TopY) * 2 / 3),
            new(centerX + 18, tier2TopY - (tier2TopY - tier3TopY) / 3)
        };

        Rectangle monumentBounds = new(centerX - 58, summitY - 10, 116, (groundY + 18) - (summitY - 10));
        TowerRunSystem.RegisterGeneratedTower(monumentBounds, entrancePortalTile, new Point(centerX, summitY), crystalAnchors);
    }

    private static void BlendSurroundingTerrain(int centerX, int groundY, int halfSpan)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            for (int step = 0; step < 14; step++)
            {
                int x = centerX + side * (halfSpan - 10 + step);
                int targetY = groundY + (step / 2);
                for (int y = groundY - 45; y < targetY; y++)
                {
                    if (WorldGen.InWorld(x, y, 5))
                        Main.tile[x, y].ClearEverything();
                }

                for (int y = targetY; y <= targetY + 12; y++)
                {
                    if (!WorldGen.InWorld(x, y, 5))
                        continue;

                    Tile t = Main.tile[x, y];
                    if (t.HasTile && Main.tileSolid[t.TileType] && t.LiquidAmount == 0)
                        break;

                    t.ClearEverything();
                    t.TileType = y == targetY ? TileID.Grass : TileID.Dirt;
                    t.HasTile = true;
                }
            }
        }
    }

    private static void BuildFoundation(int centerX, int groundY, int halfWidth, SpirePalette pal)
    {
        for (int x = centerX - halfWidth; x <= centerX + halfWidth; x++)
        {
            for (int y = groundY; y <= groundY + 20; y++)
            {
                if (!WorldGen.InWorld(x, y, 5))
                    continue;

                Tile existing = Main.tile[x, y];
                if (y > groundY + 8 && existing.HasTile && Main.tileSolid[existing.TileType] && existing.LiquidAmount == 0)
                    break;

                SetBlock(x, y, pal.SolidBrick, pal.StoneWall);
            }
        }
    }

    private static void BuildForecourtAndGrandStairs(
        int centerX,
        int groundY,
        int terraceY,
        SpirePalette pal,
        out Point entrancePortalTile)
    {
        for (int y = terraceY - 180; y <= groundY - 1; y++)
        {
            for (int x = centerX - 62; x <= centerX + 62; x++)
            {
                if (WorldGen.InWorld(x, y, 5))
                    Main.tile[x, y].ClearEverything();
            }
        }

        // Твёрдая платформа террасы (groundY - 6 .. groundY - 1) с декоративной багровой окантовкой пола
        for (int x = centerX - 56; x <= centerX + 56; x++)
        {
            for (int y = terraceY; y <= groundY - 1; y++)
            {
                bool isArchRecess = Math.Abs(x - centerX) > 13 &&
                                    (Math.Abs(x - centerX) % 6 is 2 or 3) &&
                                    y >= terraceY + 2;

                if (isArchRecess)
                {
                    ClearToWall(x, y, pal.StoneWall);
                }
                else
                {
                    bool trim = y == terraceY && (Math.Abs(x - centerX) % 3 == 0);
                    SetBlock(x, y, trim ? pal.SolidCracked : pal.SolidBrick, pal.StoneWall);
                }
            }
        }

        // Горгульи у подножия лестницы (снаружи перед входом)
        for (int side = -1; side <= 1; side += 2)
        {
            int footX = centerX + side * 56;
            SetBlock(footX, groundY - 1, pal.SolidCracked, 0);
            WorldGen.PlaceObject(footX, groundY - 2, TileID.Statues, mute: true, style: 44);
        }

        // Боковые ступенчатые сходы с террасы на уровень земли (слева и справа от башни)
        for (int step = 0; step < 6; step++)
        {
            int leftStepX = centerX - 57 - step;
            int rightStepX = centerX + 57 + step;
            int stepTopY = terraceY + step;

            for (int y = stepTopY; y <= groundY - 1; y++)
            {
                SetBlock(leftStepX, y, pal.SolidBrick, pal.StoneWall);
                SetBlock(rightStepX, y, pal.SolidBrick, pal.StoneWall);
            }
            WorldGen.SlopeTile(leftStepX, stepTopY, (int)SlopeType.SlopeDownLeft);
            WorldGen.SlopeTile(rightStepX, stepTopY, (int)SlopeType.SlopeDownRight);
        }

        entrancePortalTile = new Point(centerX, terraceY - 3);
    }

    private static void BuildTier1CathedralWithInterior(int centerX, int terraceY, int tier1TopY, SpirePalette pal)
    {
        int halfWidth = 52;

        // 1. Внешний силуэт Яруса 1 (ниже solidCeilingY — твёрдый, выше — проходимый)
        for (int y = tier1TopY; y <= terraceY - 1; y++)
        {
            for (int x = centerX - halfWidth; x <= centerX + halfWidth; x++)
            {
                bool cracked = ((x + y) % 7 == 0) || (Math.Abs(x - centerX) % 14 == 0);
                SetBlock(x, y, pal.ResolveTile(y, cracked), pal.StoneWall);
            }
        }

        // 2. Зубчатый карниз по верху Яруса 1
        for (int x = centerX - halfWidth - 1; x <= centerX + halfWidth + 1; x++)
        {
            SetBlock(x, tier1TopY - 1, pal.ResolveTile(tier1TopY - 1, true), pal.StoneWall);
            if (Math.Abs(x - centerX) % 3 == 0)
                SetBlock(x, tier1TopY - 2, pal.ResolveTile(tier1TopY - 2), 0);
        }

        // 3. Угловые и фланговые башни над крышей Яруса 1 (проходимые, чтобы не перекрывать нижний зал)
        for (int side = -1; side <= 1; side += 2)
        {
            BuildPointedSpireTower(centerX + side * 49, baseY: tier1TopY - 1, roofBaseY: tier1TopY - 8, spireTipY: tier1TopY - 24, halfW: 4, windowHeight: 6, pal);
            BuildPointedSpireTower(centerX + side * 35, baseY: tier1TopY - 1, roofBaseY: tier1TopY - 14, spireTipY: tier1TopY - 34, halfW: 5, windowHeight: 10, pal);

            int winCenter = centerX + side * 22;
            BuildPointedGable(winCenter, baseY: tier1TopY - 1, peakY: tier1TopY - 12, halfW: 6, pal);
        }

        // Высокий треугольный готический вимперг (фронтон) по центру Яруса 1
        BuildPointedGable(centerX, baseY: tier1TopY - 1, peakY: tier1TopY - 18, halfW: 13, pal);

        // =========================================================================
        // 4. ПРОХОДИМЫЙ СОБОРНЫЙ ИНТЕРЬЕР НИЖНЕГО ЯРУСА (ВЕСТИБЮЛЬ + ГАЛЕРЕЯ)
        // =========================================================================
        int hallCeilingSolidY = terraceY - 24; // Потолок главного зала (твёрдый блок для крепления люстр)
        int hallHalfW = 48;

        // 4.1. Вырезаем просторный сводчатый зал по всей ширине башни (от centerX - 48 до centerX + 48)
        for (int y = hallCeilingSolidY + 1; y <= terraceY - 1; y++)
        {
            for (int x = centerX - hallHalfW; x <= centerX + hallHalfW; x++)
            {
                ClearToWall(x, y, pal.StoneWall);
            }
        }

        // 4.2. Сквозные парадные входные арки в левой и правой стенах башни (высота 9 тайлов, 100% проходимы)
        for (int side = -1; side <= 1; side += 2)
        {
            int gateStartX = side < 0 ? centerX - halfWidth - 1 : centerX + hallHalfW + 1;
            int gateEndX = side < 0 ? centerX - hallHalfW - 1 : centerX + halfWidth + 1;

            for (int y = terraceY - 9; y <= terraceY - 1; y++)
            {
                for (int x = gateStartX; x <= gateEndX; x++)
                {
                    ClearToWall(x, y, pal.StoneWall);
                    if (y <= terraceY - 7)
                        WorldGen.PlaceWall(x, y, WallID.IronFence, mute: true);
                }
            }

            // Багровая арочная окантовка над входными вратами
            for (int x = gateStartX - 1; x <= gateEndX + 1; x++)
            {
                SetBlock(x, terraceY - 10, pal.SolidCracked, pal.StoneWall);
            }
        }

        // 4.3. Окантовка потолка зала (багровый карниз) + верхний балкон-трифорий (terraceY - 34 .. terraceY - 25)
        for (int x = centerX - hallHalfW; x <= centerX + hallHalfW; x++)
        {
            SetBlock(x, hallCeilingSolidY, pal.SolidCracked, pal.StoneWall);
        }

        int galleryCeilingY = terraceY - 35;
        for (int y = galleryCeilingY + 1; y <= hallCeilingSolidY - 1; y++)
        {
            for (int x = centerX - 42; x <= centerX + 42; x++)
            {
                ClearToWall(x, y, pal.StoneWall);
            }
        }
        // Платформы-переходы между главным залом и верхним балконом у краёв зала (centerX ± 45)
        for (int side = -1; side <= 1; side += 2)
        {
            for (int dx = 0; dx < 4; dx++)
            {
                int px = centerX + side * (44 + dx);
                ClearToWall(px, hallCeilingSolidY, pal.StoneWall);
                WorldGen.PlaceTile(px, hallCeilingSolidY, TileID.Platforms, mute: true, forced: true, style: 13);
            }
        }

        // 4.4. Декоративная background-архитектура: пилястры, витражные окна, фрески и окантовка
        int[] columnCenters =
        {
            centerX - 42, centerX - 29, centerX - 16,
            centerX + 16, centerX + 29, centerX + 42
        };

        for (int c = 0; c < columnCenters.Length; c++)
        {
            int cx = columnCenters[c];
            // Проходимые готические столбы с багровой окантовкой от пола до потолка
            for (int y = hallCeilingSolidY + 1; y <= terraceY - 1; y++)
            {
                bool isJoint = (terraceY - y) % 5 == 0;
                SetBlock(cx, y, isJoint ? pal.PassableCracked : pal.PassableBrick, pal.StoneWall);
                SetBlock(cx + 1, y, isJoint ? pal.PassableCracked : pal.PassableBrick, pal.StoneWall);
            }

            // Капители-кронштейны вверху колонны
            SetBlock(cx - 1, hallCeilingSolidY + 1, pal.PassableCracked, pal.StoneWall);
            SetBlock(cx + 2, hallCeilingSolidY + 1, pal.PassableCracked, pal.StoneWall);
            WorldGen.SlopeTile(cx - 1, hallCeilingSolidY + 1, (int)SlopeType.SlopeUpLeft);
            WorldGen.SlopeTile(cx + 2, hallCeilingSolidY + 1, (int)SlopeType.SlopeUpRight);

            // База колонны у пола
            SetBlock(cx - 1, terraceY - 1, pal.PassableCracked, pal.StoneWall);
            SetBlock(cx + 2, terraceY - 1, pal.PassableCracked, pal.StoneWall);
            WorldGen.SlopeTile(cx - 1, terraceY - 1, (int)SlopeType.SlopeDownLeft);
            WorldGen.SlopeTile(cx + 2, terraceY - 1, (int)SlopeType.SlopeDownRight);
        }

        // Высокие стрельчатые витражи в пролётах (centerX ± 35 и centerX ± 22)
        int[] windowCenters = { centerX - 35, centerX - 22, centerX + 22, centerX + 35 };
        for (int w = 0; w < windowCenters.Length; w++)
        {
            int wx = windowCenters[w];
            CarveGothicLancetWindow(wx, bottomY: terraceY - 9, width: 5, height: 12, pal);

            // Фрески / готические полотна под витражами (y = terraceY - 5)
            WorldGen.PlaceObject(wx, terraceY - 5, TileID.Painting6X4, mute: true, style: 12);
        }

        // Окно-роза и витражные пилястры на верхнем балконе-трифории
        int roseCenterY = galleryCeilingY + 5;
        for (int dy = -2; dy <= 2; dy++)
        {
            for (int dx = -2; dx <= 2; dx++)
            {
                if (dx * dx + dy * dy <= 5)
                    SetBlock(centerX + dx, roseCenterY + dy, pal.StainedGlass, pal.GlassWall);
            }
        }
        CarveGothicLancetWindow(centerX - 22, bottomY: hallCeilingSolidY - 2, width: 5, height: 6, pal);
        CarveGothicLancetWindow(centerX + 22, bottomY: hallCeilingSolidY - 2, width: 5, height: 6, pal);

        // 4.5. Центральный священный алтарь-подиум и портал-разлом в сердце собора
        for (int x = centerX - 6; x <= centerX + 6; x++)
        {
            SetBlock(x, terraceY - 1, pal.SolidCracked, pal.StoneWall);
        }
        WorldGen.SlopeTile(centerX - 6, terraceY - 1, (int)SlopeType.SlopeDownLeft);
        WorldGen.SlopeTile(centerX + 6, terraceY - 1, (int)SlopeType.SlopeDownRight);

        // Декоративная витражная апсида за главным порталом
        for (int y = terraceY - 18; y <= terraceY - 2; y++)
        {
            for (int x = centerX - 4; x <= centerX + 4; x++)
            {
                if (Math.Abs(x - centerX) == 4 || y == terraceY - 18)
                    ClearToWall(x, y, pal.GlassWall);
            }
        }

        WorldGen.PlaceObject(centerX, terraceY - 2, ModContent.TileType<TowerEntrancePortalTile>(), mute: true);

        // =========================================================================
        // 5. ДЕКОР ИНТЕРЬЕРА: ЛЮСТРЫ, ФОНАРИ, КАНДЕЛЯБРЫ, ВАЗЫ, СТАТУИ И ЗНАМЁНА
        // =========================================================================
        // Люстры (Obsidian Chandeliers, style 29) под сводами каждого пролёта
        int[] chandelierXs = { centerX - 35, centerX - 22, centerX - 8, centerX + 8, centerX + 22, centerX + 35 };
        for (int i = 0; i < chandelierXs.Length; i++)
        {
            WorldGen.PlaceObject(chandelierXs[i], hallCeilingSolidY + 1, TileID.Chandeliers, mute: true, style: 29);
        }

        // Подвесные фонари (Hanging Lanterns) и багровые знамёна (Banners) вдоль зала и балкона
        int[] lanternXs = { centerX - 45, centerX - 13, centerX + 13, centerX + 45 };
        for (int i = 0; i < lanternXs.Length; i++)
        {
            WorldGen.PlaceObject(lanternXs[i], hallCeilingSolidY + 1, TileID.HangingLanterns, mute: true, style: 1);
            WorldGen.PlaceObject(lanternXs[i], galleryCeilingY + 1, TileID.HangingLanterns, mute: true, style: 1);
        }

        int[] bannerXs = { centerX - 39, centerX - 31, centerX - 26, centerX - 18, centerX - 11, centerX + 11, centerX + 18, centerX + 26, centerX + 31, centerX + 39 };
        for (int i = 0; i < bannerXs.Length; i++)
        {
            WorldGen.PlaceObject(bannerXs[i], hallCeilingSolidY + 1, TileID.Banners, mute: true, style: 6);
        }

        // Статуи горгулий и рыцарей на постаментах у входов и вокруг центрального портала
        int[] statueXs = { centerX - 46, centerX - 12, centerX + 11, centerX + 45 };
        for (int i = 0; i < statueXs.Length; i++)
        {
            int style = (i == 1 || i == 2) ? 44 : 30; // Горгульи у портала, доспехи у входов
            WorldGen.PlaceObject(statueXs[i], terraceY - 1, TileID.Statues, mute: true, style: style);
        }

        // Обсидиановые канделябры и напольные лампы рядом с колоннами и подиумом
        WorldGen.PlaceObject(centerX - 5, terraceY - 2, TileID.Candelabras, mute: true, style: 23);
        WorldGen.PlaceObject(centerX + 4, terraceY - 2, TileID.Candelabras, mute: true, style: 23);
        WorldGen.PlaceObject(centerX - 31, terraceY - 1, TileID.Lamps, mute: true, style: 24);
        WorldGen.PlaceObject(centerX + 32, terraceY - 1, TileID.Lamps, mute: true, style: 24);
        WorldGen.PlaceObject(centerX - 18, terraceY - 1, TileID.Lamps, mute: true, style: 24);
        WorldGen.PlaceObject(centerX + 19, terraceY - 1, TileID.Lamps, mute: true, style: 24);

        // Тёмные готические вазы / урны (Obsidian Pots, style 13) вдоль стен зала
        int[] vaseXs = { centerX - 38, centerX - 33, centerX - 25, centerX - 20, centerX + 19, centerX + 24, centerX + 32, centerX + 37 };
        for (int i = 0; i < vaseXs.Length; i++)
        {
            WorldGen.PlaceObject(vaseXs[i], terraceY - 1, TileID.Pots, mute: true, style: 13);
        }
    }

    private static void BuildTier2UpperNaveAndButtresses(int centerX, int tier1TopY, int tier2TopY, SpirePalette pal)
    {
        int halfWidth = 28;

        for (int y = tier2TopY; y <= tier1TopY - 1; y++)
        {
            for (int x = centerX - halfWidth; x <= centerX + halfWidth; x++)
            {
                bool cracked = ((x * 3 + y) % 9 == 0);
                SetBlock(x, y, pal.ResolveTile(y, cracked), pal.StoneWall);
            }
        }

        // Диагональные аркбутаны
        for (int side = -1; side <= 1; side += 2)
        {
            for (int step = 0; step <= 11; step++)
            {
                int bx = centerX + side * (halfWidth + step);
                int by = tier1TopY - 22 + step;
                SetBlock(bx, by, pal.PassableCracked, 0);
                SetBlock(bx, by + 1, pal.PassableBrick, 0);
                SetBlock(bx, by + 2, pal.PassableBrick, 0);
                WorldGen.SlopeTile(bx, by, side < 0 ? (int)SlopeType.SlopeDownLeft : (int)SlopeType.SlopeDownRight);
            }
        }

        int naveHeight = tier1TopY - tier2TopY;
        int winBottomY = tier1TopY - 6;

        CarveGothicLancetWindow(centerX, winBottomY, width: 7, height: Math.Max(18, naveHeight - 14), pal);
        CarveGothicLancetWindow(centerX - 15, winBottomY, width: 5, height: Math.Max(14, naveHeight - 18), pal);
        CarveGothicLancetWindow(centerX + 15, winBottomY, width: 5, height: Math.Max(14, naveHeight - 18), pal);

        BuildPointedGable(centerX, baseY: tier2TopY, peakY: tier2TopY - 16, halfW: 11, pal);
        BuildPointedGable(centerX - 15, baseY: tier2TopY, peakY: tier2TopY - 11, halfW: 7, pal);
        BuildPointedGable(centerX + 15, baseY: tier2TopY, peakY: tier2TopY - 11, halfW: 7, pal);

        int[] pinnacleXs = { centerX - 27, centerX - 9, centerX + 9, centerX + 27 };
        for (int i = 0; i < pinnacleXs.Length; i++)
        {
            BuildSlenderPinnacle(pinnacleXs[i], baseY: tier2TopY, tipY: tier2TopY - 18, pal);
        }
    }

    private static void BuildTier3SpiralBelfry(int centerX, int tier2TopY, int tier3TopY, SpirePalette pal)
    {
        int halfWidth = 18;
        int shaftHeight = tier2TopY - tier3TopY;

        for (int y = tier3TopY; y <= tier2TopY - 1; y++)
        {
            for (int x = centerX - halfWidth; x <= centerX + halfWidth; x++)
            {
                bool cracked = ((x + y * 2) % 6 == 0);
                SetBlock(x, y, pal.ResolveTile(y, cracked), pal.StoneWall);
            }
        }

        int lowerWinBottom = tier2TopY - 5;
        int lowerWinH = Math.Max(10, shaftHeight / 3);
        CarveGothicLancetWindow(centerX - 7, lowerWinBottom, width: 4, height: lowerWinH, pal);
        CarveGothicLancetWindow(centerX + 7, lowerWinBottom, width: 4, height: lowerWinH, pal);

        int upperWinBottom = tier3TopY + Math.Max(14, shaftHeight / 3);
        CarveGothicLancetWindow(centerX - 8, upperWinBottom, width: 5, height: Math.Max(11, shaftHeight / 4), pal);
        CarveGothicLancetWindow(centerX + 8, upperWinBottom, width: 5, height: Math.Max(11, shaftHeight / 4), pal);

        // Диагональная галерея вокруг башни
        int galleryStartY = tier2TopY - (int)(shaftHeight * 0.36f);
        for (int dx = -24; dx <= 21; dx++)
        {
            int gx = centerX + dx;
            int gy = galleryStartY - ((dx + 24) / 3);
            SetBlock(gx, gy, pal.PassableCracked, pal.StoneWall);
            SetBlock(gx, gy + 1, pal.PassableBrick, pal.StoneWall);
            SetBlock(gx, gy + 2, pal.PassableBrick, 0);
            WorldGen.PlaceWall(gx, gy - 1, WallID.IronFence, mute: true);
            WorldGen.PlaceWall(gx, gy - 2, WallID.IronFence, mute: true);
        }

        // Консольная башенка на левом краю диагональной галереи
        BuildPointedSpireTower(
            centerX - 23,
            baseY: galleryStartY + 1,
            roofBaseY: galleryStartY - 13,
            spireTipY: galleryStartY - 25,
            halfW: 3,
            windowHeight: 7,
            pal
        );
    }

    private static void BuildTier4CrownAndSpire(int centerX, int tier3TopY, int summitY, SpirePalette pal)
    {
        int topSectionHeight = Math.Max(36, tier3TopY - summitY);
        int belfryBaseY = tier3TopY;
        int belfryTopY = tier3TopY - (int)(topSectionHeight * 0.55f);
        int halfWidth = 12;

        for (int y = belfryTopY; y <= belfryBaseY - 1; y++)
        {
            for (int x = centerX - halfWidth; x <= centerX + halfWidth; x++)
            {
                bool cracked = ((x + y) % 5 == 0);
                SetBlock(x, y, pal.ResolveTile(y, cracked), pal.StoneWall);
            }
        }

        CarveGothicLancetWindow(centerX, belfryBaseY - 4, width: 4, height: Math.Max(10, (belfryBaseY - belfryTopY) - 8), pal);
        CarveGothicLancetWindow(centerX - 7, belfryBaseY - 4, width: 3, height: Math.Max(8, (belfryBaseY - belfryTopY) - 10), pal);
        CarveGothicLancetWindow(centerX + 7, belfryBaseY - 4, width: 3, height: Math.Max(8, (belfryBaseY - belfryTopY) - 10), pal);

        BuildSlenderPinnacle(centerX - 12, baseY: belfryTopY, tipY: belfryTopY - 16, pal);
        BuildSlenderPinnacle(centerX + 12, baseY: belfryTopY, tipY: belfryTopY - 16, pal);

        int crownBaseY = belfryTopY;
        for (int y = summitY; y <= crownBaseY; y++)
        {
            float t = (crownBaseY - y) / (float)Math.Max(1, crownBaseY - summitY);
            int curHalfW = Math.Max(1, (int)MathF.Round(MathHelper.Lerp(8f, 1f, t)));
            for (int x = centerX - curHalfW; x <= centerX + curHalfW; x++)
            {
                SetBlock(x, y, pal.PassableCracked, pal.StoneWall);
            }
            if (curHalfW >= 2)
            {
                WorldGen.SlopeTile(centerX - curHalfW, y, (int)SlopeType.SlopeDownLeft);
                WorldGen.SlopeTile(centerX + curHalfW, y, (int)SlopeType.SlopeDownRight);
            }
        }

        BuildSlenderPinnacle(centerX - 6, baseY: crownBaseY - 4, tipY: summitY - 4, pal);
        BuildSlenderPinnacle(centerX + 6, baseY: crownBaseY - 4, tipY: summitY - 4, pal);
    }

    private static void BuildPointedSpireTower(
        int towerCenterX,
        int baseY,
        int roofBaseY,
        int spireTipY,
        int halfW,
        int windowHeight,
        SpirePalette pal)
    {
        for (int y = roofBaseY; y <= baseY; y++)
        {
            for (int x = towerCenterX - halfW; x <= towerCenterX + halfW; x++)
            {
                bool cracked = (x == towerCenterX - halfW || x == towerCenterX + halfW) && (y % 4 == 0);
                SetBlock(x, y, pal.ResolveTile(y, cracked), pal.StoneWall);
            }
        }

        CarveGothicLancetWindow(towerCenterX, bottomY: baseY - 2, width: Math.Max(3, halfW - 1), height: windowHeight, pal);

        int roofHeight = Math.Max(8, roofBaseY - spireTipY);
        for (int y = spireTipY; y <= roofBaseY; y++)
        {
            float progress = (roofBaseY - y) / (float)roofHeight;
            int curHalfW = Math.Max(0, (int)MathF.Round((halfW + 1) * (1f - progress)));
            for (int x = towerCenterX - curHalfW; x <= towerCenterX + curHalfW; x++)
            {
                SetBlock(x, y, pal.ResolveTile(y, progress > 0.7f), pal.StoneWall);
            }
            if (curHalfW >= 1)
            {
                WorldGen.SlopeTile(towerCenterX - curHalfW, y, (int)SlopeType.SlopeDownLeft);
                WorldGen.SlopeTile(towerCenterX + curHalfW, y, (int)SlopeType.SlopeDownRight);
            }
        }
    }

    private static void BuildPointedGable(int peakX, int baseY, int peakY, int halfW, SpirePalette pal)
    {
        int height = Math.Max(4, baseY - peakY);
        for (int y = peakY; y <= baseY; y++)
        {
            float progress = (baseY - y) / (float)height;
            int curHalfW = Math.Max(0, (int)MathF.Round(halfW * (1f - progress)));
            for (int x = peakX - curHalfW; x <= peakX + curHalfW; x++)
            {
                bool isRim = Math.Abs(x - peakX) >= curHalfW - 1;
                SetBlock(x, y, pal.ResolveTile(y, isRim), pal.StoneWall);
            }
            if (curHalfW >= 1)
            {
                WorldGen.SlopeTile(peakX - curHalfW, y, (int)SlopeType.SlopeDownLeft);
                WorldGen.SlopeTile(peakX + curHalfW, y, (int)SlopeType.SlopeDownRight);
            }
        }
    }

    private static void BuildSlenderPinnacle(int x, int baseY, int tipY, SpirePalette pal)
    {
        for (int y = tipY; y <= baseY; y++)
        {
            int distFromTip = y - tipY;
            if (distFromTip >= 5)
            {
                SetBlock(x - 1, y, pal.ResolveTile(y), pal.StoneWall);
                SetBlock(x, y, pal.ResolveTile(y, true), pal.StoneWall);
                SetBlock(x + 1, y, pal.ResolveTile(y), pal.StoneWall);
            }
            else
            {
                SetBlock(x, y, pal.ResolveTile(y, true), 0);
            }
        }
    }

    private static void CarveGothicLancetWindow(int centerX, int bottomY, int width, int height, SpirePalette pal)
    {
        int halfW = width / 2;
        int topY = bottomY - height;

        for (int y = topY; y <= bottomY; y++)
        {
            int dy = y - topY;
            int curHalfW = dy < 3 ? Math.Max(0, halfW - (3 - dy)) : halfW;

            for (int x = centerX - curHalfW; x <= centerX + curHalfW; x++)
            {
                bool isMullion = (x == centerX && width >= 4) || (dy % 5 == 0);
                if (isMullion)
                    SetBlock(x, y, pal.StainedGlass, pal.GlassWall);
                else
                    ClearToWall(x, y, pal.GlassWall);
            }
        }
    }

    private static void SetBlock(int x, int y, int tileType, int wallType)
    {
        if (!WorldGen.InWorld(x, y, 5))
            return;

        Tile t = Main.tile[x, y];
        t.ClearEverything();
        t.TileType = (ushort)tileType;
        t.HasTile = true;
        if (wallType > 0)
            t.WallType = (ushort)wallType;
    }

    private static void ClearToWall(int x, int y, int wallType)
    {
        if (!WorldGen.InWorld(x, y, 5))
            return;

        Tile t = Main.tile[x, y];
        t.ClearTile();
        t.WallType = (ushort)wallType;
    }

    private static int FindSafeTowerCenterX()
    {
        bool dungeonOnLeft = Main.dungeonX < Main.maxTilesX / 2;
        int startX = dungeonOnLeft ? (int)(Main.maxTilesX * 0.72f) : (int)(Main.maxTilesX * 0.28f);
        int minX = 360;
        int maxX = Main.maxTilesX - 360;

        for (int offset = 0; offset < 450; offset += 16)
        {
            for (int sign = -1; sign <= 1; sign += 2)
            {
                int candidateX = Math.Clamp(startX + offset * sign, minX, maxX);
                if (IsColumnFreeOfStructures(candidateX, TowerWidthTiles + 36))
                    return candidateX;
            }
        }

        return Math.Clamp(startX, minX, maxX);
    }

    private static bool IsColumnFreeOfStructures(int centerX, int checkWidth)
    {
        int half = checkWidth / 2;
        int scanBottom = (int)Main.worldSurface + 30;

        for (int x = centerX - half; x <= centerX + half; x += 2)
        {
            for (int y = TopMarginTiles; y <= scanBottom; y += 2)
            {
                if (!WorldGen.InWorld(x, y, 10))
                    return false;

                Tile t = Main.tile[x, y];
                if (!t.HasTile)
                    continue;

                ushort type = t.TileType;
                if (type is TileID.BlueDungeonBrick or TileID.GreenDungeonBrick or TileID.PinkDungeonBrick
                    or TileID.LihzahrdBrick or TileID.Cloud or TileID.RainCloud or TileID.Containers or TileID.Containers2)
                    return false;

                if (TileLoader.GetTile(type) != null)
                    return false;
            }
        }

        return true;
    }

    private static int FindMedianSurfaceY(int centerX, int halfSampleWidth)
    {
        List<int> samples = new(halfSampleWidth * 2 + 1);
        for (int x = centerX - halfSampleWidth; x <= centerX + halfSampleWidth; x += 2)
        {
            int clampedX = Math.Clamp(x, 60, Main.maxTilesX - 60);
            for (int y = TopMarginTiles + 60; y < Main.maxTilesY - 200; y++)
            {
                Tile t = Main.tile[clampedX, y];
                if (t.HasTile && Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType])
                {
                    samples.Add(y);
                    break;
                }
            }
        }

        if (samples.Count == 0)
            return (int)Main.worldSurface;

        samples.Sort();
        return samples[samples.Count / 2];
    }
}