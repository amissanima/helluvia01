#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Mechanics.Tower.Archetypes;
using helluvia01.Content.Tiles.Tower;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Utilities;

namespace helluvia01.Content.Mechanics.Tower.Profiles;

/// Профиль-пресет архитектурного заполнения и освещения боевых этажей башни.
public sealed record TowerInteriorProfile
{
    public required string Id { get; init; }
    public required string DisplayName { get; init; }

    // --- Палитра фоновых стен ---
    public ushort BaseStoneWall { get; init; } = WallID.ObsidianBrick;
    public ushort PanelAccentWall { get; init; } = WallID.TitanstoneBlock;
    public ushort TrimFriezeWall { get; init; } = WallID.RedBrick;
    public ushort StainedGlassWall { get; init; } = WallID.RedStainedGlass;
    public ushort SecondaryGlassWall { get; init; } = WallID.PurpleStainedGlass;
    public ushort TraceryLatticeWall { get; init; } = WallID.IronFence;

    // --- Плотность декора и источников света ---
    public float StainedGlassDensity { get; init; } = 1.0f;
    public float FrescoMuralDensity { get; init; } = 1.0f;
    public float ChandelierDensity { get; init; } = 1.0f;
    public float FloorFurnitureDensity { get; init; } = 1.0f;
    public float NonSolidColumnDensity { get; init; } = 1.0f;
    public float GodRayShaftIntensity { get; init; } = 0.42f;
    public Color AmbientGlowColor { get; init; } = new(235, 28, 58);

    // --- Стили мебели и фурнитуры ---
    public int ChandelierStyle { get; init; } = 29;     // Obsidian Chandelier
    public int HangingLanternStyle { get; init; } = 14; // Diabolist Lamp
    public int BannerStyle { get; init; } = 14;         // Helltower Banner
    public int CandelabraStyle { get; init; } = 23;     // Obsidian Candelabra
    public int FloorLampStyle { get; init; } = 24;      // Obsidian Lamp
    public int UrnVaseStyle { get; init; } = 13;        // Obsidian Urn
    public int BookcaseStyle { get; init; } = 12;       // Obsidian Bookcase
    public float VfxAttachChance { get; init; } = 0.90f;
    public IReadOnlyList<string> CandidateVfxPresetIds { get; init; } = new[]
    {
        "CrystallineLightningConduits",
        "OccultHexSanctuaries",
        "CathedralWindowGodRays",
        "AbyssalRiftMirrors",
        "SovereignAstralConfluence"
    };
}

public static class TowerInteriorRegistry
{
    private static readonly Dictionary<string, TowerInteriorProfile> _byId = new(StringComparer.OrdinalIgnoreCase);
    private static readonly List<TowerInteriorProfile> _all = new();

    public static IReadOnlyList<TowerInteriorProfile> All => _all;

    static TowerInteriorRegistry()
    {
        // ПРЕСЕТ 1 (Назначен всем этажам): Ультимативный готический собор
        Register(new TowerInteriorProfile
        {
            Id = "OpulentCathedral",
            DisplayName = "SOVEREIGN CRIMSON CATHEDRAL",
            BaseStoneWall = WallID.ObsidianBrick,
            PanelAccentWall = WallID.TitanstoneBlock,
            TrimFriezeWall = WallID.RedBrick,
            StainedGlassWall = WallID.RedStainedGlass,
            SecondaryGlassWall = WallID.PurpleStainedGlass,
            TraceryLatticeWall = WallID.IronFence,
            StainedGlassDensity = 1.0f,
            FrescoMuralDensity = 1.0f,
            ChandelierDensity = 1.0f,
            FloorFurnitureDensity = 1.0f,
            NonSolidColumnDensity = 1.0f,
            GodRayShaftIntensity = 0.44f,
            AmbientGlowColor = new Color(240, 32, 62),
            ChandelierStyle = 29,
            HangingLanternStyle = 14,
            BannerStyle = 14,
            CandelabraStyle = 23,
            FloorLampStyle = 24,
            UrnVaseStyle = 13,
            BookcaseStyle = 12
        });

        // ПРЕСЕТ 2: Запретный реликварий с книжными шкафами и золотой отделкой
        Register(new TowerInteriorProfile
        {
            Id = "AbyssalReliquary",
            DisplayName = "VAULT OF FORBIDDEN RELICS",
            BaseStoneWall = WallID.ObsidianBrick,
            PanelAccentWall = WallID.TitanstoneBlock,
            TrimFriezeWall = WallID.GoldBrick,
            StainedGlassWall = WallID.PurpleStainedGlass,
            SecondaryGlassWall = WallID.RedStainedGlass,
            TraceryLatticeWall = WallID.MetalFence,
            StainedGlassDensity = 0.80f,
            FrescoMuralDensity = 0.85f,
            ChandelierDensity = 0.85f,
            FloorFurnitureDensity = 0.95f,
            NonSolidColumnDensity = 0.85f,
            GodRayShaftIntensity = 0.34f,
            AmbientGlowColor = new Color(195, 45, 220),
            ChandelierStyle = 34,
            HangingLanternStyle = 16,
            BannerStyle = 16,
            CandelabraStyle = 27,
            FloorLampStyle = 28,
            UrnVaseStyle = 16,
            BookcaseStyle = 12
        });

        // ПРЕСЕТ 3: Серафическая апсида с многоцветными витражами
        Register(new TowerInteriorProfile
        {
            Id = "SeraphicApse",
            DisplayName = "GILDED SERAPHIC APSE",
            BaseStoneWall = WallID.TitanstoneBlock,
            PanelAccentWall = WallID.ObsidianBrick,
            TrimFriezeWall = WallID.GoldBrick,
            StainedGlassWall = WallID.RainbowStainedGlass,
            SecondaryGlassWall = WallID.YellowStainedGlass,
            TraceryLatticeWall = WallID.IronFence,
            StainedGlassDensity = 0.95f,
            FrescoMuralDensity = 0.90f,
            ChandelierDensity = 0.95f,
            FloorFurnitureDensity = 0.85f,
            NonSolidColumnDensity = 0.90f,
            GodRayShaftIntensity = 0.40f,
            AmbientGlowColor = new Color(255, 200, 75),
            ChandelierStyle = 34,
            HangingLanternStyle = 1,
            BannerStyle = 9,
            CandelabraStyle = 27,
            FloorLampStyle = 28,
            UrnVaseStyle = 16,
            BookcaseStyle = 12
        });

        // ПРЕСЕТ 4: Пепельный неф с редкими фонарями и узкими стрельчатыми окнами
        Register(new TowerInteriorProfile
        {
            Id = "AshenSanctuary",
            DisplayName = "ASHEN CLOISTER",
            BaseStoneWall = WallID.ObsidianBrick,
            PanelAccentWall = WallID.ObsidianBrick,
            TrimFriezeWall = WallID.RedBrick,
            StainedGlassWall = WallID.RedStainedGlass,
            SecondaryGlassWall = WallID.RedStainedGlass,
            TraceryLatticeWall = WallID.IronFence,
            StainedGlassDensity = 0.60f,
            FrescoMuralDensity = 0.55f,
            ChandelierDensity = 0.65f,
            FloorFurnitureDensity = 0.65f,
            NonSolidColumnDensity = 0.70f,
            GodRayShaftIntensity = 0.26f,
            AmbientGlowColor = new Color(210, 28, 48),
            ChandelierStyle = 29,
            HangingLanternStyle = 1,
            BannerStyle = 6,
            CandelabraStyle = 23,
            FloorLampStyle = 24,
            UrnVaseStyle = 4,
            BookcaseStyle = 12
        });
    }

    public static void Register(TowerInteriorProfile profile)
    {
        _byId[profile.Id] = profile;
        int idx = _all.FindIndex(p => string.Equals(p.Id, profile.Id, StringComparison.OrdinalIgnoreCase));
        if (idx >= 0)
            _all[idx] = profile;
        else
            _all.Add(profile);
    }

    public static TowerInteriorProfile GetOrDefault(string id) =>
        _byId.TryGetValue(id, out var profile) ? profile : _all[0];
}

/// Контекстно-зависимый архитектурный декоратор этажей:
/// строит симметричные соборные триптихи внутри реальных ярусов платформ,
/// крепит люстры строго под платформы и расставляет лампы по краям пролётов.
public static class TowerInteriorDecorator
{
    // Только мрачные готические / данжевые / оккультные полотна (0 шкур животных и 0 трофеев)
    private static readonly int[] GothicMural6x4Styles = { 0, 2, 5, 8 }; // Something Evil is Watching You, The Screamer, Impact, The Persistency of Eyes
    private static readonly int[] GothicIcon3x3Styles = { 24, 74 };      // The Guardian's Gaze, Catacomb
    private static readonly int[] GothicStatueStyles = { 44, 30, 42 };   // Gargoyle, Armor, Reaper

    private enum BayComposition
    {
        LancetSanctuary = 0,
        RoseMedallionChoir = 1,
        GothicMuralAltar = 2,
        ReliquaryColonnade = 3
    }

    public static void DecorateFloor(
    TowerFloorLayoutData layout,
    TowerInteriorProfile preset,
    UnifiedRandom rng,
    string? overrideVfxId = null)
    {
        Rectangle b = layout.TileBounds;
        int topY = b.Top + 4;
        int bottomY = layout.WalkableFloorY;
        int leftX = b.Left + 10;
        int rightX = b.Right - 10;

        int passableBrick = ModContent.TileType<TowerSpireBrickTile>();
        int passableCracked = ModContent.TileType<TowerSpireCrackedTile>();
        int stainedGlassTile = ModContent.TileType<TowerStainedGlassTile>();

        // 1. Находим все горизонтальные ярусы платформ на этаже (от пола до потолка)
        List<int> tierLevels = DetectPlatformLevels(leftX, rightX, topY, bottomY);

        // 2. Благородная каменная основа стен с поясными карнизами строго на уровне платформ
        HashSet<int> levelSet = new(tierLevels);
        for (int y = topY; y <= bottomY; y++)
        {
            bool isPlatformCornice = levelSet.Contains(y) || levelSet.Contains(y + 1);
            bool isBaseWainscot = (bottomY - y) is >= 0 and <= 3;

            for (int x = leftX; x <= rightX; x++)
            {
                if (!WorldGen.InWorld(x, y, 5))
                    continue;

                Tile t = Main.tile[x, y];
                if (t.HasTile)
                    continue;

                if (isPlatformCornice)
                    t.WallType = preset.TrimFriezeWall;
                else if (isBaseWainscot)
                    t.WallType = preset.PanelAccentWall;
                else
                    t.WallType = preset.BaseStoneWall;
            }
        }

        // 3. Оформляем каждый архитектурный пролёт (между соседними ярусами платформ)
        BayComposition lastComposition = (BayComposition)(-1);

        for (int i = 0; i < tierLevels.Count - 1; i++)
        {
            int tierFloorY = tierLevels[i];       // Пол текущего яруса (платформа или главный пол)
            int tierCeilingY = tierLevels[i + 1]; // Потолок текущего яруса (верхняя платформа)
            int bayHeight = tierFloorY - tierCeilingY;
            if (bayHeight < 8)
                continue;

            int midY = (tierFloorY + tierCeilingY) / 2;

            // Находим все горизонтальные пролёты (комнаты/секции) на этой высоте
            List<(int left, int right)> spans = FindHorizontalSpans(leftX, rightX, midY);

            for (int s = 0; s < spans.Count; s++)
            {
                int spanLeft = spans[s].left;
                int spanRight = spans[s].right;
                int spanWidth = spanRight - spanLeft + 1;
                if (spanWidth < 14)
                    continue;

                int spanCenter = (spanLeft + spanRight) / 2;
                bool isGroundLobby = (i == 0);
                bool isTopSanctuary = (i == tierLevels.Count - 2);

                // Выбираем композицию пролёта (без повторения двух одинаковых ярусов подряд)
                BayComposition comp;
                if (isGroundLobby || isTopSanctuary)
                {
                    comp = BayComposition.LancetSanctuary;
                }
                else
                {
                    int pick = rng.Next(4);
                    comp = (BayComposition)pick;
                    if (comp == lastComposition)
                        comp = (BayComposition)((pick + 1) % 4);
                }
                lastComposition = comp;

                // 3.1. Вертикальные готические пилястры по границам триптиха (0 коллизии)
                if (preset.NonSolidColumnDensity > 0.1f && spanWidth >= 28)
                {
                    int wingOffset = Math.Clamp(spanWidth / 3, 10, 26);
                    BuildNonSolidPilaster(spanCenter - wingOffset, tierCeilingY + 1, tierFloorY, passableBrick, passableCracked);
                    BuildNonSolidPilaster(spanCenter + wingOffset, tierCeilingY + 1, tierFloorY, passableBrick, passableCracked);

                    // Знамёна башни крепятся логично на верхнюю часть пилястр
                    if (IsRectOpen(spanCenter - wingOffset - 1, tierCeilingY + 1, 1, 3))
                        WorldGen.PlaceObject(spanCenter - wingOffset - 1, tierCeilingY + 1, TileID.Banners, mute: true, style: preset.BannerStyle);
                    if (IsRectOpen(spanCenter + wingOffset + 2, tierCeilingY + 1, 1, 3))
                        WorldGen.PlaceObject(spanCenter + wingOffset + 2, tierCeilingY + 1, TileID.Banners, mute: true, style: preset.BannerStyle);
                }

                // 3.2. Центральная и фланговые архитектурные композиции яруса
                DecorateSpanComposition(
                    comp,
                    spanLeft,
                    spanRight,
                    spanCenter,
                    tierFloorY,
                    tierCeilingY,
                    isGroundLobby,
                    layout,
                    preset,
                    stainedGlassTile,
                    rng
                );

                // 3.3. Люстры и подвесные фонари — ТОЛЬКО снизу под реальной верхней платформой!
                if (preset.ChandelierDensity > 0.1f)
                {
                    PlaceCeilingLightsUnderPlatform(spanLeft, spanRight, spanCenter, tierCeilingY, preset);
                }

                // 3.4. Напольные торшеры на краях платформ (чёткая навигация краёв платформ)
                if (!isGroundLobby && preset.FloorFurnitureDensity > 0.1f)
                {
                    PlacePlatformEdgeLamps(spanLeft, spanRight, tierFloorY, preset);
                }
            }
        }
        // 4. Подтягиваем шейдерный VFX-пресет (из явного переопределения этажа или с шансом от пресета интерьера)
        if (!string.IsNullOrEmpty(overrideVfxId))
        {
            layout.ActiveVfxPresetId = overrideVfxId;
        }
        else if (preset.CandidateVfxPresetIds.Count > 0 && rng.NextFloat() <= preset.VfxAttachChance)
        {
            layout.ActiveVfxPresetId = preset.CandidateVfxPresetIds[rng.Next(preset.CandidateVfxPresetIds.Count)];
        }

        // Равномерно разбрасываем якоря кристаллов, пентаграмм и разломов по всем ярусам и ширине этажа
        for (int i = 0; i < tierLevels.Count - 1; i++)
        {
            int tierFloorY = tierLevels[i];
            int tierCeilingY = tierLevels[i + 1];
            if (tierFloorY - tierCeilingY < 8)
                continue;

            int midY = (tierFloorY + tierCeilingY) / 2;
            List<(int left, int right)> spans = FindHorizontalSpans(leftX, rightX, midY);

            for (int s = 0; s < spans.Count; s++)
            {
                int spLeft = spans[s].left;
                int spRight = spans[s].right;
                int spWidth = spRight - spLeft + 1;
                if (spWidth < 18)
                    continue;

                int cx = (spLeft + spRight) / 2;
                int qLeft = spLeft + spWidth / 4;
                int qRight = spRight - spWidth / 4;

                layout.VfxCrystalAnchors.Add(new Point(cx, midY));
                layout.VfxPentagramAnchors.Add(new Point(cx, tierFloorY - 4));

                if (spWidth >= 34)
                {
                    layout.VfxCrystalAnchors.Add(new Point(qLeft, midY - 2));
                    layout.VfxCrystalAnchors.Add(new Point(qRight, midY - 2));
                    layout.VfxPentagramAnchors.Add(new Point(qLeft, tierFloorY - 4));
                    layout.VfxPentagramAnchors.Add(new Point(qRight, tierFloorY - 4));
                    layout.VfxRiftAnchors.Add(new Point(spLeft + 5, midY));
                    layout.VfxRiftAnchors.Add(new Point(spRight - 5, midY));
                }
            }
        }
    }

    private static void DecorateSpanComposition(
        BayComposition comp,
        int spanLeft,
        int spanRight,
        int spanCenter,
        int tierFloorY,
        int tierCeilingY,
        bool isGroundLobby,
        TowerFloorLayoutData layout,
        TowerInteriorProfile preset,
        int stainedGlassTile,
        UnifiedRandom rng)
    {
        int spanWidth = spanRight - spanLeft + 1;
        int bayHeight = tierFloorY - tierCeilingY;

        // Не перекрываем точку входа и выходной барьер
        bool nearEntry = isGroundLobby && Math.Abs(spanCenter - layout.EntryTile.X) <= 6;

        switch (comp)
        {
            case BayComposition.LancetSanctuary:
            {
                // Центральный высокий стрельчатый витраж (или боковые парные на первом этаже над входом)
                int winBottom = tierFloorY - 2;
                int winHeight = Math.Clamp(bayHeight - 4, 6, 9);

                if (preset.StainedGlassDensity > 0.1f && IsRectOpen(spanCenter - 2, winBottom - winHeight, 5, winHeight + 1))
                {
                    BuildChurchLancetWindow(spanCenter, winBottom, width: 5, height: winHeight, stainedGlassTile, preset.StainedGlassWall, preset.TraceryLatticeWall);
                    layout.StainedGlassHighlights.Add(new Point(spanCenter, winBottom - winHeight / 2));
                }

                // На широких пролётах добавляем два симметричных малых витража по флангам
                if (spanWidth >= 56 && preset.StainedGlassDensity > 0.4f)
                {
                    int sideOffset = spanWidth / 3 + 4;
                    if (IsRectOpen(spanCenter - sideOffset - 1, winBottom - (winHeight - 2), 3, winHeight - 1))
                    {
                        BuildChurchLancetWindow(spanCenter - sideOffset, winBottom, width: 3, height: winHeight - 2, stainedGlassTile, preset.SecondaryGlassWall, preset.TraceryLatticeWall);
                        layout.StainedGlassHighlights.Add(new Point(spanCenter - sideOffset, winBottom - winHeight / 2));
                    }
                    if (IsRectOpen(spanCenter + sideOffset - 1, winBottom - (winHeight - 2), 3, winHeight - 1))
                    {
                        BuildChurchLancetWindow(spanCenter + sideOffset, winBottom, width: 3, height: winHeight - 2, stainedGlassTile, preset.SecondaryGlassWall, preset.TraceryLatticeWall);
                        layout.StainedGlassHighlights.Add(new Point(spanCenter + sideOffset, winBottom - winHeight / 2));
                    }
                }

                // На полу под витражом — пара канделябров (если это не место спавна игрока)
                if (!nearEntry && preset.FloorFurnitureDensity > 0.2f)
                {
                    TryPlaceFloorFurniture(spanCenter - 5, tierFloorY, TileID.Candelabras, preset.CandelabraStyle, 2, 2);
                    TryPlaceFloorFurniture(spanCenter + 4, tierFloorY, TileID.Candelabras, preset.CandelabraStyle, 2, 2);
                }
                break;
            }

            case BayComposition.RoseMedallionChoir:
            {
                // Круглое рубиново-золотое Окно-Роза в центре пролёта
                int roseY = tierCeilingY + Math.Max(4, bayHeight / 2);
                if (preset.StainedGlassDensity > 0.1f && IsRectOpen(spanCenter - 3, roseY - 3, 7, 7))
                {
                    BuildRoseWindowMedallion(spanCenter, roseY, stainedGlassTile, preset.StainedGlassWall, preset.SecondaryGlassWall);
                    layout.StainedGlassHighlights.Add(new Point(spanCenter, roseY));
                }

                // Готические книжные шкафы на платформе по бокам от оси пролёта
                if (!nearEntry && preset.FloorFurnitureDensity > 0.3f && spanWidth >= 32)
                {
                    int shelfOffset = Math.Min(14, spanWidth / 4);
                    TryPlaceFloorFurniture(spanCenter - shelfOffset - 1, tierFloorY, TileID.Bookcases, preset.BookcaseStyle, 3, 4);
                    TryPlaceFloorFurniture(spanCenter + shelfOffset - 1, tierFloorY, TileID.Bookcases, preset.BookcaseStyle, 3, 4);
                }
                break;
            }

            case BayComposition.GothicMuralAltar:
            {
                // Крупная мрачная фреска (6x4) в каменной раме по центру пролёта
                int muralBottomY = tierFloorY - 2;
                if (preset.FrescoMuralDensity > 0.1f && IsRectOpen(spanCenter - 3, muralBottomY - 3, 6, 4))
                {
                    for (int wy = muralBottomY - 4; wy <= muralBottomY + 1; wy++)
                    {
                        for (int wx = spanCenter - 4; wx <= spanCenter + 3; wx++)
                        {
                            if (WorldGen.InWorld(wx, wy, 5))
                                Main.tile[wx, wy].WallType = preset.TrimFriezeWall;
                        }
                    }

                    int style = GothicMural6x4Styles[rng.Next(GothicMural6x4Styles.Length)];
                    WorldGen.PlaceObject(spanCenter, muralBottomY, TileID.Painting6X4, mute: true, style: style);
                }

                // Статуи горгулий или рыцарей на страже по бокам от фрески
                if (!nearEntry && preset.FloorFurnitureDensity > 0.2f)
                {
                    int statueStyle = GothicStatueStyles[rng.Next(GothicStatueStyles.Length)];
                    TryPlaceFloorFurniture(spanCenter - 6, tierFloorY, TileID.Statues, statueStyle, 2, 3);
                    TryPlaceFloorFurniture(spanCenter + 5, tierFloorY, TileID.Statues, statueStyle, 2, 3);
                }
                break;
            }

            case BayComposition.ReliquaryColonnade:
            {
                // Икона 3x3 в центре + парные узкие витражи по краям + обсидиановые урны
                int iconBottomY = tierFloorY - 3;
                if (preset.FrescoMuralDensity > 0.2f && IsRectOpen(spanCenter - 1, iconBottomY - 2, 3, 3))
                {
                    int iconStyle = GothicIcon3x3Styles[rng.Next(GothicIcon3x3Styles.Length)];
                    WorldGen.PlaceObject(spanCenter, iconBottomY, TileID.Painting3X3, mute: true, style: iconStyle);
                }

                int winBottom = tierFloorY - 2;
                int winHeight = Math.Clamp(bayHeight - 4, 5, 8);
                if (preset.StainedGlassDensity > 0.2f && spanWidth >= 34)
                {
                    if (IsRectOpen(spanCenter - 10, winBottom - winHeight, 3, winHeight + 1))
                    {
                        BuildChurchLancetWindow(spanCenter - 9, winBottom, width: 3, height: winHeight, stainedGlassTile, preset.StainedGlassWall, preset.TraceryLatticeWall);
                        layout.StainedGlassHighlights.Add(new Point(spanCenter - 9, winBottom - winHeight / 2));
                    }
                    if (IsRectOpen(spanCenter + 8, winBottom - winHeight, 3, winHeight + 1))
                    {
                        BuildChurchLancetWindow(spanCenter + 9, winBottom, width: 3, height: winHeight, stainedGlassTile, preset.StainedGlassWall, preset.TraceryLatticeWall);
                        layout.StainedGlassHighlights.Add(new Point(spanCenter + 9, winBottom - winHeight / 2));
                    }
                }

                if (!nearEntry && preset.FloorFurnitureDensity > 0.2f)
                {
                    TryPlaceFloorFurniture(spanCenter - 5, tierFloorY, TileID.Pots, preset.UrnVaseStyle, 2, 2);
                    TryPlaceFloorFurniture(spanCenter + 4, tierFloorY, TileID.Pots, preset.UrnVaseStyle, 2, 2);
                }
                break;
            }
        }
    }

    /// Вешает люстры и фонари ТОЛЬКО под реальными платформами (ни одного блока в воздухе).
    private static void PlaceCeilingLightsUnderPlatform(
        int spanLeft,
        int spanRight,
        int spanCenter,
        int ceilingPlatformY,
        TowerInteriorProfile preset)
    {
        // Центральная люстра, если прямо над центром есть платформа
        if (HasPlatformSupportAbove(spanCenter - 1, ceilingPlatformY, 3) && IsRectOpen(spanCenter - 1, ceilingPlatformY + 1, 3, 3))
        {
            WorldGen.PlaceObject(spanCenter, ceilingPlatformY + 1, TileID.Chandeliers, mute: true, style: preset.ChandelierStyle);
        }

        // Симметричные подвесные фонари под боковыми участками платформы
        int spanWidth = spanRight - spanLeft + 1;
        if (spanWidth >= 30)
        {
            int lanternOffset = spanWidth / 4;
            int leftLanternX = spanCenter - lanternOffset;
            int rightLanternX = spanCenter + lanternOffset;

            if (HasPlatformSupportAbove(leftLanternX, ceilingPlatformY, 1) && IsRectOpen(leftLanternX, ceilingPlatformY + 1, 1, 2))
                WorldGen.PlaceObject(leftLanternX, ceilingPlatformY + 1, TileID.HangingLanterns, mute: true, style: preset.HangingLanternStyle);

            if (HasPlatformSupportAbove(rightLanternX, ceilingPlatformY, 1) && IsRectOpen(rightLanternX, ceilingPlatformY + 1, 1, 2))
                WorldGen.PlaceObject(rightLanternX, ceilingPlatformY + 1, TileID.HangingLanterns, mute: true, style: preset.HangingLanternStyle);
        }
    }

    /// Ставит высокие готические торшеры на края платформ (маркируя проёмы для спуска/подъёма).
    private static void PlacePlatformEdgeLamps(int spanLeft, int spanRight, int floorPlatformY, TowerInteriorProfile preset)
    {
        for (int x = spanLeft + 1; x <= spanRight - 1; x++)
        {
            if (!WorldGen.InWorld(x, floorPlatformY + 1, 5))
                continue;

            Tile curSupport = Main.tile[x, floorPlatformY + 1];
            if (!curSupport.HasUnactuatedTile || !Main.tileSolidTop[curSupport.TileType])
                continue;

            bool leftIsEdge = !Main.tile[x - 1, floorPlatformY + 1].HasUnactuatedTile;
            bool rightIsEdge = !Main.tile[x + 1, floorPlatformY + 1].HasUnactuatedTile;

            if ((leftIsEdge || rightIsEdge) && IsRectOpen(x, floorPlatformY - 2, 1, 3))
            {
                WorldGen.PlaceObject(x, floorPlatformY, TileID.Lamps, mute: true, style: preset.FloorLampStyle);
                x += 3;
            }
        }
    }

    private static List<int> DetectPlatformLevels(int leftX, int rightX, int topY, int bottomY)
    {
        List<int> levels = new() { bottomY };

        for (int y = bottomY - 4; y >= topY + 6; y--)
        {
            int platformCount = 0;
            for (int x = leftX; x <= rightX; x++)
            {
                if (!WorldGen.InWorld(x, y, 5))
                    continue;

                Tile t = Main.tile[x, y];
                if (t.HasUnactuatedTile && Main.tileSolidTop[t.TileType])
                    platformCount++;
            }

            if (platformCount >= 12)
                levels.Add(y - 1); // y - 1 — клетка непосредственно над платформой
        }

        levels.Add(topY);
        return levels;
    }

    private static List<(int left, int right)> FindHorizontalSpans(int minX, int maxX, int y)
    {
        List<(int left, int right)> spans = new();
        int start = -1;

        for (int x = minX; x <= maxX; x++)
        {
            bool open = WorldGen.InWorld(x, y, 5) && !Main.tile[x, y].HasTile;
            if (open && start < 0)
            {
                start = x;
            }
            else if (!open && start >= 0)
            {
                spans.Add((start, x - 1));
                start = -1;
            }
        }

        if (start >= 0)
            spans.Add((start, maxX));

        return spans;
    }

    private static void BuildNonSolidPilaster(int leftX, int topY, int bottomY, int brickTile, int crackedTile)
    {
        for (int y = topY; y <= bottomY; y++)
        {
            if (!IsCellOpen(leftX, y) || !IsCellOpen(leftX + 1, y))
                continue;

            bool isTrim = (y == topY) || (y == bottomY) || ((bottomY - y) % 6 == 0);
            int type = isTrim ? crackedTile : brickTile;

            PlaceNonSolidTile(leftX, y, type);
            PlaceNonSolidTile(leftX + 1, y, type);
        }
    }

    private static void BuildChurchLancetWindow(
        int centerX,
        int bottomY,
        int width,
        int height,
        int glassTile,
        ushort primaryGlassWall,
        ushort latticeWall)
    {
        int halfW = width / 2;
        int topY = bottomY - height;

        for (int y = topY; y <= bottomY; y++)
        {
            int dy = y - topY;
            int curHalfW = dy < 3 ? Math.Max(0, halfW - (3 - dy)) : halfW;

            for (int x = centerX - curHalfW; x <= centerX + curHalfW; x++)
            {
                if (!WorldGen.InWorld(x, y, 5))
                    continue;

                bool isVerticalMullion = (x == centerX && width >= 4);
                bool isHorizontalTransom = (dy == height / 2) || (dy == 3);

                if (isVerticalMullion || isHorizontalTransom)
                {
                    PlaceNonSolidTile(x, y, glassTile);
                    Main.tile[x, y].WallType = primaryGlassWall;
                }
                else
                {
                    Main.tile[x, y].WallType = (dy % 2 == 0) ? primaryGlassWall : latticeWall;
                }
            }
        }
    }

    private static void BuildRoseWindowMedallion(
        int centerX,
        int centerY,
        int glassTile,
        ushort primaryGlassWall,
        ushort secondaryGlassWall)
    {
        for (int dy = -3; dy <= 3; dy++)
        {
            for (int dx = -3; dx <= 3; dx++)
            {
                int distSq = dx * dx + dy * dy;
                if (distSq > 10)
                    continue;

                int wx = centerX + dx;
                int wy = centerY + dy;
                if (!WorldGen.InWorld(wx, wy, 5))
                    continue;

                bool isCrossSpoke = (dx == 0 || dy == 0) && distSq <= 6;
                if (isCrossSpoke)
                {
                    PlaceNonSolidTile(wx, wy, glassTile);
                    Main.tile[wx, wy].WallType = primaryGlassWall;
                }
                else
                {
                    Main.tile[wx, wy].WallType = (distSq <= 4) ? primaryGlassWall : secondaryGlassWall;
                }
            }
        }
    }

    private static bool HasPlatformSupportAbove(int startX, int ceilingY, int width)
    {
        for (int dx = 0; dx < width; dx++)
        {
            int x = startX + dx;
            if (!WorldGen.InWorld(x, ceilingY, 5))
                return false;

            Tile t = Main.tile[x, ceilingY];
            if (!t.HasUnactuatedTile || !Main.tileSolidTop[t.TileType])
                return false;
        }
        return true;
    }

    private static void TryPlaceFloorFurniture(int x, int floorY, int tileType, int style, int width, int height)
    {
        for (int dx = 0; dx < width; dx++)
        {
            int cx = x + dx;
            if (!WorldGen.InWorld(cx, floorY + 1, 5))
                return;

            Tile support = Main.tile[cx, floorY + 1];
            if (!support.HasUnactuatedTile || (!Main.tileSolid[support.TileType] && !Main.tileSolidTop[support.TileType]))
                return;
        }

        if (!IsRectOpen(x, floorY - height + 1, width, height))
            return;

        WorldGen.PlaceObject(x, floorY, tileType, mute: true, style: style);
    }

    private static bool IsCellOpen(int x, int y)
    {
        if (!WorldGen.InWorld(x, y, 5))
            return false;

        Tile t = Main.tile[x, y];
        return !t.HasTile && t.LiquidAmount == 0;
    }

    private static bool IsRectOpen(int leftX, int topY, int width, int height)
    {
        for (int y = topY; y < topY + height; y++)
        {
            for (int x = leftX; x < leftX + width; x++)
            {
                if (!IsCellOpen(x, y))
                    return false;
            }
        }
        return true;
    }

    private static void PlaceNonSolidTile(int x, int y, int tileType)
    {
        if (!WorldGen.InWorld(x, y, 5))
            return;

        Tile t = Main.tile[x, y];
        t.HasTile = true;
        t.TileType = (ushort)tileType;
    }
}