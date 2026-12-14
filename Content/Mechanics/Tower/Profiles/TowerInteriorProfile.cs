#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Items.GothicDecor;
using helluvia01.Content.Mechanics.Tower.Archetypes;
using helluvia01.Content.Mechanics.Tower.Runtime;
using helluvia01.Content.Tiles.Tower;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Utilities;

namespace helluvia01.Content.Mechanics.Tower.Profiles;

public sealed record GothicDecorEntry(int TileType, int Columns, int Rows, GothicAnchor Anchor);

/// Профиль-пресет архитектурного заполнения и освещения боевых этажей башни.
public sealed record TowerInteriorProfile
{
    public required string Id { get; init; }
    public required string DisplayName { get; init; }
    public TowerMasonryPalette Masonry { get; init; } = new();

    public GothicDecorEntry[] FloorStatues { get; init; } = Array.Empty<GothicDecorEntry>();
    public GothicDecorEntry[] FloorPropsAndVases { get; init; } = Array.Empty<GothicDecorEntry>();
    public GothicDecorEntry[] FloorLighting { get; init; } = Array.Empty<GothicDecorEntry>();
    public GothicDecorEntry[] ColumnsOnly { get; init; } = Array.Empty<GothicDecorEntry>();
    public GothicDecorEntry[] ArchesAndBalustrades { get; init; } = Array.Empty<GothicDecorEntry>();

    public GothicDecorEntry[] CeilingChandeliers { get; init; } = Array.Empty<GothicDecorEntry>();
    public GothicDecorEntry[] CeilingLanternsAndChains { get; init; } = Array.Empty<GothicDecorEntry>();
    public GothicDecorEntry[] CeilingBanners { get; init; } = Array.Empty<GothicDecorEntry>();

    public GothicDecorEntry[] WallWindows { get; init; } = Array.Empty<GothicDecorEntry>();
    public GothicDecorEntry[] WallFrescoes { get; init; } = Array.Empty<GothicDecorEntry>();
    public GothicDecorEntry[] WallReliefsAndSigils { get; init; } = Array.Empty<GothicDecorEntry>();
    public GothicDecorEntry[] WallLighting { get; init; } = Array.Empty<GothicDecorEntry>();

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
    public float GodRayShaftIntensity { get; init; } = 0.24f;
    public Color AmbientGlowColor { get; init; } = new(235, 28, 58);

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
        Register(GothicTowerDecorCatalog.CreateFullGothicPreset(
            id: "OpulentCathedral",
            displayName: "SOVEREIGN CRIMSON CATHEDRAL",
            baseStoneWall: WallID.ObsidianBrick,
            panelAccentWall: WallID.TitanstoneBlock,
            trimFriezeWall: WallID.RedBrick,
            stainedGlassWall: WallID.RedStainedGlass,
            secondaryGlassWall: WallID.PurpleStainedGlass,
            traceryLatticeWall: WallID.IronFence,
            godRayIntensity: 0.24f,
            ambientGlow: new Color(240, 32, 62)
        ));

        Register(GothicTowerDecorCatalog.CreateFullGothicPreset(
            id: "AbyssalReliquary",
            displayName: "VAULT OF FORBIDDEN RELICS",
            baseStoneWall: WallID.ObsidianBrick,
            panelAccentWall: WallID.TitanstoneBlock,
            trimFriezeWall: WallID.GoldBrick,
            stainedGlassWall: WallID.PurpleStainedGlass,
            secondaryGlassWall: WallID.RedStainedGlass,
            traceryLatticeWall: WallID.MetalFence,
            godRayIntensity: 0.22f,
            ambientGlow: new Color(195, 45, 220)
        ));

        Register(GothicTowerDecorCatalog.CreateFullGothicPreset(
            id: "SeraphicApse",
            displayName: "GILDED SERAPHIC APSE",
            baseStoneWall: WallID.TitanstoneBlock,
            panelAccentWall: WallID.ObsidianBrick,
            trimFriezeWall: WallID.GoldBrick,
            stainedGlassWall: WallID.RainbowStainedGlass,
            secondaryGlassWall: WallID.YellowStainedGlass,
            traceryLatticeWall: WallID.IronFence,
            godRayIntensity: 0.24f,
            ambientGlow: new Color(255, 200, 75)
        ));

        Register(GothicTowerDecorCatalog.CreateFullGothicPreset(
            id: "AshenSanctuary",
            displayName: "ASHEN CLOISTER",
            baseStoneWall: WallID.ObsidianBrick,
            panelAccentWall: WallID.ObsidianBrick,
            trimFriezeWall: WallID.RedBrick,
            stainedGlassWall: WallID.RedStainedGlass,
            secondaryGlassWall: WallID.RedStainedGlass,
            traceryLatticeWall: WallID.IronFence,
            godRayIntensity: 0.20f,
            ambientGlow: new Color(210, 28, 48),
            densityScale: 0.78f
        ));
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

/// Балансировщик спавна декора: гарантирует равномерное появление всех подходящих по габаритам
/// предметов через Deficit Cap (C_i <= C_min + 1) и обратные веса W_i = 1 / (1 + C_i)^2.
public sealed class BalancedDecorSelector
{
    private readonly Dictionary<int, int> _spawnCounts = new();

    public int GetCount(int tileType) => _spawnCounts.TryGetValue(tileType, out int count) ? count : 0;

    public void RecordSpawn(int tileType, int amount = 1)
    {
        _spawnCounts[tileType] = GetCount(tileType) + amount;
    }

    public GothicDecorEntry? PickBalanced(
        GothicDecorEntry[] pool,
        UnifiedRandom rng,
        Func<GothicDecorEntry, bool> canPlace)
    {
        if (pool == null || pool.Length == 0)
            return null;

        List<GothicDecorEntry> valid = new(pool.Length);
        int minCount = int.MaxValue;

        for (int i = 0; i < pool.Length; i++)
        {
            GothicDecorEntry entry = pool[i];
            if (!canPlace(entry))
                continue;

            valid.Add(entry);
            int c = GetCount(entry.TileType);
            if (c < minCount)
                minCount = c;
        }

        if (valid.Count == 0)
            return null;

        List<GothicDecorEntry> balanced = new(valid.Count);
        float totalWeight = 0f;

        for (int i = 0; i < valid.Count; i++)
        {
            GothicDecorEntry entry = valid[i];
            int c = GetCount(entry.TileType);
            if (c > minCount + 1)
                continue;

            balanced.Add(entry);
            float denom = 1f + c;
            totalWeight += 1f / (denom * denom);
        }

        if (balanced.Count == 0)
            return valid[rng.Next(valid.Count)];

        float roll = rng.NextFloat() * totalWeight;
        float accum = 0f;

        for (int i = 0; i < balanced.Count; i++)
        {
            GothicDecorEntry entry = balanced[i];
            float denom = 1f + GetCount(entry.TileType);
            accum += 1f / (denom * denom);
            if (roll <= accum)
                return entry;
        }

        return balanced[^1];
    }
}

/// Контекстно-зависимый архитектурный декоратор этажей на базе GothicSet01 и GothicSet02.
public static class TowerInteriorDecorator
{
    // Единая архитектурная сетка:
    // Колонны стоят на floorCenterX ± (8 + 16 * k)
    // Симметричные окна стоят строго по центрам пролётов между колоннами: floorCenterX и floorCenterX ± 16 * k
    private const int ArchitecturalGridStep = 16;
    private const int HalfBayStep = 8;

    /// Возвращает горизонтальное смещение платформ на ярусе tierIndex:
    /// на ярусах с окнами (чётные) платформы стоят ровно по центру под окнами (0),
    /// на промежуточных ярусах (нечётные) платформы сдвигаются на -3 или +3 тайла (ступенчатый паттерн).
    private static int GetTierBayShiftX(int tierIndex)
    {
        if (tierIndex <= 0 || tierIndex % 2 == 0)
            return 0;

        return ((tierIndex / 2) % 2 == 0) ? -3 : 3;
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
        int rightX = layout.HasCustomHub
            ? Math.Min(b.Right - 10, layout.CustomHubBounds.Left - 8)
            : b.Right - 10;

        int floorCenterX = (leftX + rightX) / 2;
        var balancer = new BalancedDecorSelector();

        layout.BackgroundColumns.Clear();
        layout.BackgroundBalustrades.Clear();
        layout.WindowGlowPoints.Clear();
        layout.StainedGlassHighlights.Clear();

        // 0. Облицовка дефолтных блоков башни и сетка фоновых стен
        TowerMasonryTransformer.ApplyGothicMasonry(layout, preset, rng);

        // 1. Находим все горизонтальные ярусы платформ на этаже
        //    (tierLevels[0] = WalkableFloorY каменного пола, tierLevels[1..Count-2] = воздушная строка над платформой, сама платформа на tierLevels[i] + 1)
        List<int> tierLevels = DetectPlatformLevels(leftX, rightX, topY, bottomY);

        // 1.2. Перестраиваем платформы в ровные 9-тайловые секции: под окнами строго по центру, на промежуточных рядах — со смещением ±3 тайла
        AlignPlatformsToWindowBays(leftX, rightX, floorCenterX, tierLevels, rng);

        // 2. Регистрируем сквозные фоновые колонны от каменного пола до каменного потолка на всю высоту зала
        if (preset.NonSolidColumnDensity > 0.1f)
        {
            BuildBackgroundColumnStacks(leftX, rightX, topY, bottomY, floorCenterX, layout.BackgroundColumns, preset, balancer, rng);
        }

        // 2.5. Ставим фоновые готические балюстрады (заборы) почти на каждую выровненную платформу с учётом её смещения
        BuildBackgroundPlatformBalustrades(leftX, rightX, floorCenterX, tierLevels, layout.BackgroundBalustrades, preset, balancer, rng);

        // 3. Оформляем каждый горизонтальный ярус (окна — через 1 ряд: на чётных ярусах)
        for (int i = 0; i < tierLevels.Count - 1; i++)
        {
            int tierFloorY = tierLevels[i];
            int tierCeilingY = tierLevels[i + 1];
            bool isGroundLobby = (i == 0);
            bool isTopmostTier = (i == tierLevels.Count - 2);
            bool hasWindowRow = (i % 2 == 0);
            int tierShiftX = GetTierBayShiftX(i);

            int propSurfaceY = tierFloorY;
            int bayOpenTopY = isTopmostTier ? tierCeilingY : tierCeilingY + 2;
            int bayHeight = propSurfaceY - bayOpenTopY + 1;
            if (bayHeight < 6)
                continue;

            int midY = (propSurfaceY + bayOpenTopY) / 2;
            List<(int left, int right)> spans = FindHorizontalSpans(leftX, rightX, midY);

            for (int s = 0; s < spans.Count; s++)
            {
                int spanLeft = spans[s].left;
                int spanRight = spans[s].right;
                int spanWidth = spanRight - spanLeft + 1;
                if (spanWidth < 14)
                    continue;

                // 3.1. Симметричные окна ставим только на чётных рядах (через 1 ярус)
                if (hasWindowRow && preset.StainedGlassDensity > 0.1f)
                {
                    PlaceAlignedBayWindows(
                        spanLeft,
                        spanRight,
                        floorCenterX,
                        bayOpenTopY,
                        propSurfaceY,
                        layout,
                        preset,
                        balancer,
                        rng
                    );
                }

                // 3.2. Потолочный декор (люстры, жаровни, фонари, цепи и баннеры по осям колонн ±(8 + 16*k))
                if (preset.ChandelierDensity > 0.1f)
                {
                    int ceilingSupportProbeY = isTopmostTier ? tierCeilingY - 1 : tierCeilingY + 1;
                    PlaceAlignedCeilingDecor(
                        spanLeft,
                        spanRight,
                        floorCenterX,
                        ceilingSupportProbeY,
                        preset,
                        balancer,
                        rng
                    );
                }

                // 3.3. Симметричные напольные композиции на фоне перил (с учётом горизонтального смещения платформы)
                if (preset.FloorFurnitureDensity > 0.1f)
                {
                    PlaceBalancedSymmetricFloorProps(
                        spanLeft,
                        spanRight,
                        floorCenterX,
                        bayOpenTopY,
                        propSurfaceY,
                        isGroundLobby,
                        hasWindowRow,
                        tierShiftX,
                        layout,
                        preset,
                        balancer,
                        rng
                    );
                }

                // 3.4. Периодические симметричные источники красного освещения
                PlacePeriodicSymmetricRedLighting(
                    spanLeft,
                    spanRight,
                    floorCenterX,
                    propSurfaceY,
                    bayOpenTopY,
                    isGroundLobby,
                    layout,
                    preset,
                    balancer,
                    rng
                );

                // 3.5. Частый настенный декор (фрески, оккультные сигилы и барельефы) в пустых пролётах без окон
                if (preset.FrescoMuralDensity > 0.1f)
                {
                    PlaceBayWallFrescoesAndSigils(
                        spanLeft,
                        spanRight,
                        floorCenterX,
                        bayOpenTopY,
                        propSurfaceY,
                        isGroundLobby,
                        hasWindowRow,
                        layout,
                        preset,
                        balancer,
                        rng
                    );
                }
            }
        }

        // 3.7. Каскадный паттерн подвесных фонарей вдоль каменного свода и уступов потолка
        PlaceSlopedCeilingLanternClusters(leftX, rightX, topY, bottomY, preset, balancer, rng);

        // 4. Мелкозвенные цепи по всему этажу
        PopulateFloorChainAnchors(leftX, rightX, topY, bottomY, layout, rng);

        // 5. Подтягиваем шейдерный VFX-пресет
        if (!string.IsNullOrEmpty(overrideVfxId))
        {
            layout.ActiveVfxPresetId = overrideVfxId;
        }
        else if (preset.CandidateVfxPresetIds.Count > 0 && rng.NextFloat() <= preset.VfxAttachChance)
        {
            layout.ActiveVfxPresetId = preset.CandidateVfxPresetIds[rng.Next(preset.CandidateVfxPresetIds.Count)];
        }

        // 6. Якоря кристаллов, пентаграмм и разломов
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

    /// Выравнивает существующие ярусы платформ (Y = tierLevels[i] + 1) в отдельные 9-тайловые секции:
    /// на ярусах с окнами — строго по центру окон (shiftX = 0),
    /// на промежуточных ярусах — со смещением ±3 тайла (ступенчатый паттерн).
    private static void AlignPlatformsToWindowBays(
        int leftX,
        int rightX,
        int floorCenterX,
        List<int> tierLevels,
        UnifiedRandom rng)
    {
        ushort platformTileType = TileID.Platforms;
        short platformFrameY = 0;
        bool foundSample = false;

        for (int i = 1; i < tierLevels.Count - 1 && !foundSample; i++)
        {
            int probeY = tierLevels[i] + 1;
            for (int x = leftX; x <= rightX; x++)
            {
                if (!WorldGen.InWorld(x, probeY, 5))
                    continue;

                Tile t = Main.tile[x, probeY];
                if (t.HasTile && Main.tileSolidTop[t.TileType] && !Main.tileSolid[t.TileType])
                {
                    platformTileType = t.TileType;
                    platformFrameY = t.TileFrameY;
                    foundSample = true;
                    break;
                }
            }
        }

        if (!foundSample)
            return;

        int maxBayIndex = Math.Max(floorCenterX - leftX, rightX - floorCenterX) / ArchitecturalGridStep;

        for (int i = 1; i < tierLevels.Count - 1; i++)
        {
            int platformY = tierLevels[i] + 1;
            bool isWindowTier = (i % 2 == 0);
            int shiftX = GetTierBayShiftX(i);

            // 1. Очищаем старые сплошные платформы на строке platformY
            for (int x = leftX; x <= rightX; x++)
            {
                if (!WorldGen.InWorld(x, platformY, 5))
                    continue;

                Tile t = Main.tile[x, platformY];
                if (t.HasTile && Main.tileSolidTop[t.TileType] && !Main.tileSolid[t.TileType])
                    t.ClearTile();
            }

            // 2. Укладываем отдельные 9-тайловые секции со смещением shiftX для яруса
            for (int m = -maxBayIndex; m <= maxBayIndex; m++)
            {
                int bayPlatformCenterX = floorCenterX + m * ArchitecturalGridStep + shiftX;
                int bayLeft = bayPlatformCenterX - 4;
                int bayRight = bayPlatformCenterX + 4;

                if (bayLeft < leftX + 1 || bayRight > rightX - 1)
                    continue;

                bool bayClear = true;
                for (int x = bayLeft; x <= bayRight; x++)
                {
                    if (IsSolidStoneTile(x, platformY) || IsSolidStoneTile(x, platformY - 1) || IsSolidStoneTile(x, platformY - 2))
                    {
                        bayClear = false;
                        break;
                    }
                }

                if (!bayClear)
                    continue;

                int normIdx = Math.Abs(m);
                bool shouldPlacePlatform = isWindowTier || ((normIdx + (i / 2)) % 2 == 0);
                if (!shouldPlacePlatform)
                    continue;

                for (int x = bayLeft; x <= bayRight; x++)
                {
                    Tile t = Main.tile[x, platformY];
                    t.HasTile = true;
                    t.TileType = platformTileType;
                    t.Slope = SlopeType.Solid;
                    t.IsHalfBlock = false;
                    t.TileFrameY = platformFrameY;
                }

                for (int x = bayLeft - 1; x <= bayRight + 1; x++)
                {
                    if (WorldGen.InWorld(x, platformY, 5))
                        WorldGen.TileFrame(x, platformY, resetFrame: true, noBreak: true);
                }
            }
        }
    }

    /// Ставит фоновые готические балюстрады (заборы) на выровненные 9-тайловые платформы с учётом смещения яруса.
    private static void BuildBackgroundPlatformBalustrades(
        int leftX,
        int rightX,
        int floorCenterX,
        List<int> tierLevels,
        List<BackgroundBalustradeSpec> targetList,
        TowerInteriorProfile preset,
        BalancedDecorSelector balancer,
        UnifiedRandom rng)
    {
        GothicDecorEntry[] railPool =
        {
            new(ModContent.TileType<GothicSet01ArchitectureBalustradeTile>(), 10, 3, GothicAnchor.Floor),
            new(ModContent.TileType<GothicSet02ArchitectureBalustrade01Tile>(), 4, 3, GothicAnchor.Floor),
            new(ModContent.TileType<GothicSet02ArchitectureBalustrade02Tile>(), 7, 3, GothicAnchor.Floor),
            new(ModContent.TileType<GothicSet02ArchitectureBalustrade03Tile>(), 5, 3, GothicAnchor.Floor),
        };

        int maxBayIndex = Math.Max(floorCenterX - leftX, rightX - floorCenterX) / ArchitecturalGridStep;

        for (int i = 1; i < tierLevels.Count - 1; i++)
        {
            int platformY = tierLevels[i] + 1;
            int shiftX = GetTierBayShiftX(i);

            GothicDecorEntry? tierRail = balancer.PickBalanced(railPool, rng, _ => true);
            if (tierRail == null)
                continue;

            int builtCount = 0;
            for (int m = -maxBayIndex; m <= maxBayIndex; m++)
            {
                int bayPlatformCenterX = floorCenterX + m * ArchitecturalGridStep + shiftX;
                int bayLeft = bayPlatformCenterX - 4;
                int bayRight = bayPlatformCenterX + 4;

                if (bayLeft < leftX + 1 || bayRight > rightX - 1)
                    continue;

                bool hasPlatform = true;
                for (int x = bayLeft; x <= bayRight; x++)
                {
                    if (!WorldGen.InWorld(x, platformY, 5))
                    {
                        hasPlatform = false;
                        break;
                    }

                    Tile t = Main.tile[x, platformY];
                    if (!t.HasTile || !Main.tileSolidTop[t.TileType] || Main.tileSolid[t.TileType])
                    {
                        hasPlatform = false;
                        break;
                    }
                }

                if (!hasPlatform || rng.NextFloat() > 0.94f)
                    continue;

                int bottomTileY = tierLevels[i];
                int topTileY = bottomTileY - (tierRail.Rows - 1);

                targetList.Add(new BackgroundBalustradeSpec(
                    LeftTileX: bayLeft,
                    RightTileX: bayRight,
                    TopTileY: topTileY,
                    BottomTileY: bottomTileY,
                    TileType: tierRail.TileType,
                    Columns: tierRail.Columns,
                    Rows: tierRail.Rows
                ));
                builtCount++;
            }

            if (builtCount > 0)
                balancer.RecordSpawn(tierRail.TileType, builtCount);
        }
    }

    private static void PlaceBalancedSymmetricFloorProps(
        int spanLeft,
        int spanRight,
        int floorCenterX,
        int topY,
        int propSurfaceY,
        bool isGroundLobby,
        TowerFloorLayoutData layout,
        TowerInteriorProfile preset,
        BalancedDecorSelector balancer,
        UnifiedRandom rng) =>
        PlaceBalancedSymmetricFloorProps(
            spanLeft,
            spanRight,
            floorCenterX,
            topY,
            propSurfaceY,
            isGroundLobby,
            hasWindowRow: false,
            tierShiftX: 0,
            layout,
            preset,
            balancer,
            rng
        );

    private static void PlaceBalancedSymmetricFloorProps(
        int spanLeft,
        int spanRight,
        int floorCenterX,
        int topY,
        int propSurfaceY,
        bool isGroundLobby,
        bool hasWindowRow,
        int tierShiftX,
        TowerFloorLayoutData layout,
        TowerInteriorProfile preset,
        BalancedDecorSelector balancer,
        UnifiedRandom rng)
    {
        GothicDecorEntry[] tableAndAltarPool =
        {
            new(ModContent.TileType<GothicSet01PropsLecternTile>(), 3, 3, GothicAnchor.Floor),
            new(ModContent.TileType<GothicSet02PropsLecternTile>(), 4, 4, GothicAnchor.Floor),
            new(ModContent.TileType<GothicSet02PropsSarcophagusTile>(), 4, 4, GothicAnchor.Floor),
            new(ModContent.TileType<GothicSet01PropsOrbShrineTile>(), 2, 5, GothicAnchor.Floor),
            new(ModContent.TileType<GothicSet01PropsAstrolabeTile>(), 3, 4, GothicAnchor.Floor),
        };

        GothicDecorEntry[] vaseAndRelicPool =
        {
            new(ModContent.TileType<GothicSet02PropsUrnTile>(), 2, 4, GothicAnchor.Floor),
            new(ModContent.TileType<GothicSet01PropsReliquarySmallTile>(), 2, 4, GothicAnchor.Floor),
            new(ModContent.TileType<GothicSet02PropsHourglassTile>(), 2, 4, GothicAnchor.Floor),
            new(ModContent.TileType<GothicSet02PropsCrystalOrbTile>(), 3, 4, GothicAnchor.Floor),
        };

        int maxOffset = Math.Max(floorCenterX - spanLeft, spanRight - floorCenterX);

        // 1. Центральный пролёт зала
        int centerPlatformX = floorCenterX + tierShiftX;
        bool centerNearEntry = isGroundLobby && Math.Abs(centerPlatformX - layout.EntryTile.X) <= 7;
        if (!centerNearEntry && centerPlatformX >= spanLeft + 4 && centerPlatformX <= spanRight - 4)
        {
            if (hasWindowRow && !isGroundLobby)
            {
                TryPlaceWindowFlankVasesInBay(centerPlatformX, spanLeft, spanRight, topY, propSurfaceY, vaseAndRelicPool, balancer, rng);
            }
            else
            {
                TryPlaceTableAndVasePairInBay(centerPlatformX, spanLeft, spanRight, topY, propSurfaceY, mirrorOrder: false, tableAndAltarPool, vaseAndRelicPool, balancer, rng);
            }
        }

        // 2. Симметричные боковые пролёты (с учётом горизонтального смещения платформы tierShiftX)
        for (int offset = ArchitecturalGridStep; offset <= maxOffset; offset += ArchitecturalGridStep)
        {
            int leftBayX = floorCenterX - offset + tierShiftX;
            int rightBayX = floorCenterX + offset + tierShiftX;

            bool nearEntry = isGroundLobby &&
                (Math.Abs(leftBayX - layout.EntryTile.X) <= 7 || Math.Abs(rightBayX - layout.EntryTile.X) <= 7);
            if (nearEntry)
                continue;

            if (hasWindowRow && !isGroundLobby)
            {
                TryPlaceWindowFlankVasesInBay(leftBayX, spanLeft, spanRight, topY, propSurfaceY, vaseAndRelicPool, balancer, rng);
                TryPlaceWindowFlankVasesInBay(rightBayX, spanLeft, spanRight, topY, propSurfaceY, vaseAndRelicPool, balancer, rng);
                continue;
            }

            int roll = rng.Next(10);
            if (roll < 7)
            {
                TryPlaceTableAndVasePairInBay(leftBayX, spanLeft, spanRight, topY, propSurfaceY, mirrorOrder: false, tableAndAltarPool, vaseAndRelicPool, balancer, rng);
                TryPlaceTableAndVasePairInBay(rightBayX, spanLeft, spanRight, topY, propSurfaceY, mirrorOrder: true, tableAndAltarPool, vaseAndRelicPool, balancer, rng);
                continue;
            }

            GothicDecorEntry[] bayPool = roll < 9 ? preset.FloorStatues : preset.ArchesAndBalustrades;
            GothicDecorEntry? chosen = balancer.PickBalanced(bayPool, rng, entry =>
                CanPlaceEntryAt(entry, leftBayX, spanLeft, spanRight, topY, propSurfaceY) ||
                CanPlaceEntryAt(entry, rightBayX, spanLeft, spanRight, topY, propSurfaceY));

            int placed = 0;
            if (chosen != null)
            {
                if (TryPlaceSingleEntryAt(chosen, leftBayX, spanLeft, spanRight, topY, propSurfaceY, layout, false))
                    placed++;
                if (TryPlaceSingleEntryAt(chosen, rightBayX, spanLeft, spanRight, topY, propSurfaceY, layout, false))
                    placed++;

                if (placed > 0)
                    balancer.RecordSpawn(chosen.TileType, placed);
            }

            if (placed == 0)
            {
                TryPlaceTableAndVasePairInBay(leftBayX, spanLeft, spanRight, topY, propSurfaceY, mirrorOrder: false, tableAndAltarPool, vaseAndRelicPool, balancer, rng);
                TryPlaceTableAndVasePairInBay(rightBayX, spanLeft, spanRight, topY, propSurfaceY, mirrorOrder: true, tableAndAltarPool, vaseAndRelicPool, balancer, rng);
            }
        }
    }

    private static void TryPlaceWindowFlankVasesInBay(
        int bayCenterX,
        int spanLeft,
        int spanRight,
        int topY,
        int propSurfaceY,
        GothicDecorEntry[] vasePool,
        BalancedDecorSelector balancer,
        UnifiedRandom rng)
    {
        int leftFlankX = bayCenterX - 4;
        int rightFlankX = bayCenterX + 3;

        GothicDecorEntry? vase = balancer.PickBalanced(vasePool, rng, entry =>
            entry.Columns <= 2 &&
            (CanPlaceEntryAt(entry, leftFlankX, spanLeft, spanRight, topY, propSurfaceY) ||
             CanPlaceEntryAt(entry, rightFlankX, spanLeft, spanRight, topY, propSurfaceY)));

        if (vase == null)
            return;

        int placed = 0;
        if (TryPlaceSingleEntryAt(vase, leftFlankX, spanLeft, spanRight, topY, propSurfaceY, null, false))
            placed++;
        if (TryPlaceSingleEntryAt(vase, rightFlankX, spanLeft, spanRight, topY, propSurfaceY, null, false))
            placed++;

        if (placed > 0)
            balancer.RecordSpawn(vase.TileType, placed);
    }

    private static void TryPlaceTableAndVasePairInBay(
        int bayCenterX,
        int spanLeft,
        int spanRight,
        int topY,
        int propSurfaceY,
        bool mirrorOrder,
        GothicDecorEntry[] tablePool,
        GothicDecorEntry[] vasePool,
        BalancedDecorSelector balancer,
        UnifiedRandom rng)
    {
        int tableX = mirrorOrder ? bayCenterX + 2 : bayCenterX - 2;
        int vaseX = mirrorOrder ? bayCenterX - 2 : bayCenterX + 2;

        GothicDecorEntry? table = balancer.PickBalanced(tablePool, rng, entry =>
            CanPlaceEntryAt(entry, tableX, spanLeft, spanRight, topY, propSurfaceY));

        if (table != null && TryPlaceSingleEntryAt(table, tableX, spanLeft, spanRight, topY, propSurfaceY, null, false))
            balancer.RecordSpawn(table.TileType, 1);

        GothicDecorEntry? vase = balancer.PickBalanced(vasePool, rng, entry =>
            CanPlaceEntryAt(entry, vaseX, spanLeft, spanRight, topY, propSurfaceY));

        if (vase != null && TryPlaceSingleEntryAt(vase, vaseX, spanLeft, spanRight, topY, propSurfaceY, null, false))
            balancer.RecordSpawn(vase.TileType, 1);
    }

    /// Ставит фрески, оккультные сигилы и каменные барельефы в пустых пролётах без окон (на промежуточных ярусах
    /// и в краевых пролётах), размещая их в верхней зоне стены над мебелью.
    private static void PlaceBayWallFrescoesAndSigils(
        int spanLeft,
        int spanRight,
        int floorCenterX,
        int topY,
        int propSurfaceY,
        bool isGroundLobby,
        bool hasWindowRow,
        TowerFloorLayoutData layout,
        TowerInteriorProfile preset,
        BalancedDecorSelector balancer,
        UnifiedRandom rng)
    {
        int maxBayIndex = Math.Max(floorCenterX - spanLeft, spanRight - floorCenterX) / ArchitecturalGridStep;
        float spawnChance = hasWindowRow
            ? Math.Clamp(0.42f * preset.FrescoMuralDensity, 0.15f, 0.65f)
            : Math.Clamp(0.84f * preset.FrescoMuralDensity, 0.35f, 0.94f);

        for (int m = -maxBayIndex; m <= maxBayIndex; m++)
        {
            int bayCenterX = floorCenterX + m * ArchitecturalGridStep;
            if (bayCenterX < spanLeft + 4 || bayCenterX > spanRight - 4)
                continue;

            if (isGroundLobby && Math.Abs(bayCenterX - layout.EntryTile.X) <= 7)
                continue;

            if (HasWindowInBay(layout, bayCenterX, topY, propSurfaceY))
                continue;

            if (rng.NextFloat() > spawnChance)
                continue;

            bool preferFresco = ((Math.Abs(m) + (hasWindowRow ? 1 : 0)) % 2 == 0) ? rng.NextFloat() < 0.65f : rng.NextFloat() < 0.35f;
            GothicDecorEntry[] primaryPool = preferFresco ? preset.WallFrescoes : preset.WallReliefsAndSigils;
            GothicDecorEntry[] fallbackPool = preferFresco ? preset.WallReliefsAndSigils : preset.WallFrescoes;

            GothicDecorEntry? chosen = balancer.PickBalanced(primaryPool, rng, entry =>
                CanPlaceEntryAt(entry, bayCenterX, spanLeft, spanRight, topY, propSurfaceY))
                ?? balancer.PickBalanced(fallbackPool, rng, entry =>
                CanPlaceEntryAt(entry, bayCenterX, spanLeft, spanRight, topY, propSurfaceY));

            if (chosen != null && TryPlaceSingleEntryAt(chosen, bayCenterX, spanLeft, spanRight, topY, propSurfaceY, layout, markHighlight: false))
            {
                balancer.RecordSpawn(chosen.TileType, 1);
            }
        }
    }

    private static bool HasWindowInBay(TowerFloorLayoutData layout, int bayCenterX, int topY, int bottomY)
    {
        for (int w = 0; w < layout.WindowGlowPoints.Count; w++)
        {
            Point win = layout.WindowGlowPoints[w];
            if (Math.Abs(win.X - bayCenterX) <= 6 && win.Y >= topY && win.Y <= bottomY)
                return true;
        }
        return false;
    }

    /// Находит оптимальную верхнюю строку для настенного объекта (окна центрируются по высоте яруса,
    /// а фрески/сигилы/рельефы прижимаются к верхней части стены над мебелью и перилами).
    private static int ResolveWallPlacementTopRow(
        GothicDecorEntry entry,
        int leftCol,
        int topY,
        int bottomY,
        bool centerVertically)
    {
        int availableH = bottomY - topY + 1;
        if (entry.Rows > availableH)
            return -1;

        int centeredTop = topY + Math.Max(0, (availableH - entry.Rows) / 2);
        if (centerVertically)
        {
            return HasWallBehind(leftCol, centeredTop, entry.Columns, entry.Rows)
                   && IsRectOpen(leftCol, centeredTop, entry.Columns, entry.Rows)
                ? centeredTop
                : -1;
        }

        int minTop = topY + 1;
        int maxTop = bottomY - entry.Rows + 1;
        if (minTop > maxTop)
            minTop = topY;

        // Ищем сверху вниз от minTop (верхняя свободная зона стены над столами/вазами)
        for (int r = minTop; r <= maxTop; r++)
        {
            if (HasWallBehind(leftCol, r, entry.Columns, entry.Rows)
                && IsRectOpen(leftCol, r, entry.Columns, entry.Rows))
            {
                return r;
            }
        }

        if (minTop > topY
            && HasWallBehind(leftCol, topY, entry.Columns, entry.Rows)
            && IsRectOpen(leftCol, topY, entry.Columns, entry.Rows))
        {
            return topY;
        }

        return -1;
    }

    /// Развешивает вдоль каменного потолка и диагональных сводов коридора каскадный паттерн
    /// из подвесных фонарей GothicSet02 (01, 03, 04): чередует одиночные фонари и парные связки разной высоты.
    private static void PlaceSlopedCeilingLanternClusters(
        int leftX,
        int rightX,
        int topY,
        int bottomY,
        TowerInteriorProfile preset,
        BalancedDecorSelector balancer,
        UnifiedRandom rng)
    {
        var lantern01 = new GothicDecorEntry(ModContent.TileType<GothicSet02LightingHangingLantern01Tile>(), 2, 6, GothicAnchor.Ceiling);
        var lantern03 = new GothicDecorEntry(ModContent.TileType<GothicSet02LightingHangingLantern03Tile>(), 2, 5, GothicAnchor.Ceiling);
        var lantern04 = new GothicDecorEntry(ModContent.TileType<GothicSet02LightingHangingLantern04Tile>(), 2, 5, GothicAnchor.Ceiling);

        (GothicDecorEntry primary, GothicDecorEntry? secondary)[] patternCycle =
        {
            (lantern01, null),
            (lantern01, lantern03),
            (lantern04, null),
            (lantern03, lantern01),
            (lantern03, null),
            (lantern04, lantern01)
        };

        int patternStep = rng.Next(patternCycle.Length);
        int x = leftX + 4;

        while (x <= rightX - 6)
        {
            int ceilStoneY = -1;
            for (int y = topY - 2; y <= bottomY - 12; y++)
            {
                if (IsSolidStoneTile(x, y) && !IsSolidStoneTile(x, y + 1))
                {
                    ceilStoneY = y;
                    break;
                }
            }

            if (ceilStoneY < 0)
            {
                x += 4;
                continue;
            }

            var (first, second) = patternCycle[patternStep % patternCycle.Length];
            bool placedAny = false;

            if (TryHangLanternUnderStoneCeiling(x, ceilStoneY, first))
            {
                balancer.RecordSpawn(first.TileType, 1);
                placedAny = true;
            }

            if (placedAny && second != null)
            {
                int secondX = x + 3;
                int secondCeilY = FindLocalStoneCeilingY(secondX, ceilStoneY, searchRadius: 3);
                if (secondCeilY >= 0 && TryHangLanternUnderStoneCeiling(secondX, secondCeilY, second))
                {
                    balancer.RecordSpawn(second.TileType, 1);
                }
            }

            if (placedAny)
            {
                patternStep++;
                x += second != null ? rng.Next(10, 14) : rng.Next(7, 11);
            }
            else
            {
                x += 3;
            }
        }
    }

    private static int FindLocalStoneCeilingY(int x, int approxCeilY, int searchRadius)
    {
        for (int dy = 0; dy <= searchRadius; dy++)
        {
            int[] candidates = dy == 0 ? new[] { approxCeilY } : new[] { approxCeilY + dy, approxCeilY - dy };
            for (int i = 0; i < candidates.Length; i++)
            {
                int cy = candidates[i];
                if (IsSolidStoneTile(x, cy) && !IsSolidStoneTile(x, cy + 1))
                    return cy;
            }
        }
        return -1;
    }

    private static bool TryHangLanternUnderStoneCeiling(int leftCol, int ceilStoneY, GothicDecorEntry lantern)
    {
        bool leftAnchored = IsSolidStoneTile(leftCol, ceilStoneY);
        bool rightAnchored = IsSolidStoneTile(leftCol + 1, ceilStoneY);
        if (!leftAnchored && !rightAnchored)
            return false;

        int hangTopY = ceilStoneY + 1;
        if (!IsRectOpen(leftCol, hangTopY, lantern.Columns, lantern.Rows))
            return false;

        if (!rightAnchored && IsCellOpen(leftCol + 1, ceilStoneY))
        {
            Tile bracket = Main.tile[leftCol + 1, ceilStoneY];
            bracket.HasTile = true;
            bracket.TileType = (ushort)ModContent.TileType<TowerSpireBrickTile>();
        }

        WorldGen.PlaceObject(leftCol, hangTopY, lantern.TileType, mute: true);
        return WorldGen.InWorld(leftCol, hangTopY, 5) && Main.tile[leftCol, hangTopY].HasTile;
    }

    /// Ставит симметричные и ровные окна строго в центры пустых пролётов (floorCenterX и floorCenterX ± 16*k).
    private static void PlaceAlignedBayWindows(
        int spanLeft,
        int spanRight,
        int floorCenterX,
        int topY,
        int bottomY,
        TowerFloorLayoutData layout,
        TowerInteriorProfile preset,
        BalancedDecorSelector balancer,
        UnifiedRandom rng)
    {
        int availableH = bottomY - topY + 1;
        if (availableH < 7)
            return;

        // 1. Центральный пролёт
        if (IsFullBayOpenForWindow(floorCenterX, spanLeft, spanRight, topY, bottomY))
        {
            GothicDecorEntry? centerWin = balancer.PickBalanced(preset.WallWindows, rng, entry =>
                CanPlaceEntryAt(entry, floorCenterX, spanLeft, spanRight, topY, bottomY));

            if (centerWin != null && TryPlaceSingleEntryAt(centerWin, floorCenterX, spanLeft, spanRight, topY, bottomY, layout, markHighlight: true))
                balancer.RecordSpawn(centerWin.TileType, 1);
        }

        // 2. Симметричные парные окна в пролётах (floorCenterX ± 16, ±32, ±48...)
        int maxOffset = Math.Max(floorCenterX - spanLeft, spanRight - floorCenterX);
        for (int offset = ArchitecturalGridStep; offset <= maxOffset; offset += ArchitecturalGridStep)
        {
            int leftBayX = floorCenterX - offset;
            int rightBayX = floorCenterX + offset;

            bool leftBayReady = IsFullBayOpenForWindow(leftBayX, spanLeft, spanRight, topY, bottomY);
            bool rightBayReady = IsFullBayOpenForWindow(rightBayX, spanLeft, spanRight, topY, bottomY);
            if (!leftBayReady && !rightBayReady)
                continue;

            GothicDecorEntry? pairWin = balancer.PickBalanced(preset.WallWindows, rng, entry =>
                (leftBayReady && CanPlaceEntryAt(entry, leftBayX, spanLeft, spanRight, topY, bottomY)) ||
                (rightBayReady && CanPlaceEntryAt(entry, rightBayX, spanLeft, spanRight, topY, bottomY)));

            if (pairWin == null)
                continue;

            int count = 0;
            if (leftBayReady && TryPlaceSingleEntryAt(pairWin, leftBayX, spanLeft, spanRight, topY, bottomY, layout, markHighlight: true))
                count++;
            if (rightBayReady && TryPlaceSingleEntryAt(pairWin, rightBayX, spanLeft, spanRight, topY, bottomY, layout, markHighlight: true))
                count++;

            if (count > 0)
                balancer.RecordSpawn(pairWin.TileType, count);
        }
    }

    /// Проверяет, что весь пролёт шириной 7 тайлов вокруг центра окна свободен от чёрной породы (окно не обрежется стеной).
    private static bool IsFullBayOpenForWindow(int bayCenterX, int spanLeft, int spanRight, int topY, int bottomY)
    {
        if (bayCenterX - 3 < spanLeft + 1 || bayCenterX + 3 > spanRight - 1)
            return false;

        for (int y = topY; y <= bottomY; y++)
        {
            for (int x = bayCenterX - 2; x <= bayCenterX + 2; x++)
            {
                if (IsSolidStoneTile(x, y))
                    return false;
            }
        }
        return true;
    }

    /// Периодически и симметрично расставляет источники красного освещения (бра на ±5 без перекрытия окон, напольные жаровни на ±12).
    private static void PlacePeriodicSymmetricRedLighting(
        int spanLeft,
        int spanRight,
        int floorCenterX,
        int tierFloorY,
        int topY,
        bool isGroundLobby,
        TowerFloorLayoutData layout,
        TowerInteriorProfile preset,
        BalancedDecorSelector balancer,
        UnifiedRandom rng)
    {
        int maxOffset = Math.Max(floorCenterX - spanLeft, spanRight - floorCenterX);

        // Настенные бра ставятся на ±5 от центра пролёта (между окном ±2 и колонной ±7 — ноль наложений)
        for (int offset = 5; offset <= maxOffset; offset += ArchitecturalGridStep)
        {
            int leftX = floorCenterX - offset;
            int rightX = floorCenterX + offset;

            GothicDecorEntry? wallLamp = balancer.PickBalanced(preset.WallLighting, rng, entry =>
                CanPlaceEntryAt(entry, leftX, spanLeft, spanRight, topY + 1, tierFloorY - 2) ||
                CanPlaceEntryAt(entry, rightX, spanLeft, spanRight, topY + 1, tierFloorY - 2));

            if (wallLamp != null)
            {
                int placed = 0;
                if (TryPlaceSingleEntryAt(wallLamp, leftX, spanLeft, spanRight, topY + 1, tierFloorY - 2, layout, false))
                    placed++;
                if (TryPlaceSingleEntryAt(wallLamp, rightX, spanLeft, spanRight, topY + 1, tierFloorY - 2, layout, false))
                    placed++;

                if (placed > 0)
                    balancer.RecordSpawn(wallLamp.TileType, placed);
            }
        }

        // Напольные красные светильники (стоячие жаровни и свечи) на ±12 от центра
        for (int offset = 12; offset <= maxOffset; offset += ArchitecturalGridStep)
        {
            int leftX = floorCenterX - offset;
            int rightX = floorCenterX + offset;

            bool nearEntry = isGroundLobby &&
                (Math.Abs(leftX - layout.EntryTile.X) <= 6 || Math.Abs(rightX - layout.EntryTile.X) <= 6);
            if (nearEntry)
                continue;

            GothicDecorEntry? floorLamp = balancer.PickBalanced(preset.FloorLighting, rng, entry =>
                CanPlaceEntryAt(entry, leftX, spanLeft, spanRight, topY, tierFloorY) ||
                CanPlaceEntryAt(entry, rightX, spanLeft, spanRight, topY, tierFloorY));

            if (floorLamp != null)
            {
                int placed = 0;
                if (TryPlaceSingleEntryAt(floorLamp, leftX, spanLeft, spanRight, topY, tierFloorY, layout, false))
                    placed++;
                if (TryPlaceSingleEntryAt(floorLamp, rightX, spanLeft, spanRight, topY, tierFloorY, layout, false))
                    placed++;

                if (placed > 0)
                    balancer.RecordSpawn(floorLamp.TileType, placed);
            }
        }
    }

    /// Вешает люстры, жаровни, фонари, цепи и баннеры на осях колонн floorCenterX ± (8 + 16*k),
    /// чтобы они не перекрывали окна в центрах пролётов.
    private static void PlaceAlignedCeilingDecor(
        int spanLeft,
        int spanRight,
        int floorCenterX,
        int ceilingSupportProbeY,
        TowerInteriorProfile preset,
        BalancedDecorSelector balancer,
        UnifiedRandom rng)
    {
        int ceilingSupportY = ResolveCeilingSupportY((spanLeft + spanRight) / 2, ceilingSupportProbeY);
        if (ceilingSupportY < 0)
            return;

        int hangTopY = ceilingSupportY + 1;
        int hangBottomY = hangTopY + 7;
        int maxOffset = Math.Max(floorCenterX - spanLeft, spanRight - floorCenterX);

        int idx = 0;
        for (int offset = HalfBayStep; offset <= maxOffset; offset += ArchitecturalGridStep, idx++)
        {
            int leftX = floorCenterX - offset;
            int rightX = floorCenterX + offset;

            GothicDecorEntry[] hangPool = (idx % 3) switch
            {
                0 => preset.CeilingChandeliers,
                1 => preset.CeilingLanternsAndChains,
                _ => preset.CeilingBanners
            };

            GothicDecorEntry? hangEntry = balancer.PickBalanced(hangPool, rng, entry =>
                CanPlaceEntryAt(entry, leftX, spanLeft, spanRight, hangTopY, hangBottomY) ||
                CanPlaceEntryAt(entry, rightX, spanLeft, spanRight, hangTopY, hangBottomY));

            if (hangEntry != null)
            {
                int placed = 0;
                if (TryPlaceSingleEntryAt(hangEntry, leftX, spanLeft, spanRight, hangTopY, hangBottomY, null, false))
                    placed++;
                if (TryPlaceSingleEntryAt(hangEntry, rightX, spanLeft, spanRight, hangTopY, hangBottomY, null, false))
                    placed++;

                if (placed > 0)
                    balancer.RecordSpawn(hangEntry.TileType, placed);
            }
        }
    }

    /// Генерирует мелкозвенные цепи по всему этажу:
    /// игнорирует платформы и мебель, крепится исключительно в сплошные каменные блоки (потолок, стены, пол).
    private static void PopulateFloorChainAnchors(
        int leftX,
        int rightX,
        int topY,
        int bottomY,
        TowerFloorLayoutData layout,
        UnifiedRandom rng)
    {
        layout.VfxChainAnchors.Clear();
        List<Vector2> placedMidpoints = new();

        for (int bandY = topY + 6; bandY <= bottomY - 8; bandY += 14)
        {
            List<(int left, int right)> spans = FindNonStoneSpans(leftX, rightX, bandY);
            for (int s = 0; s < spans.Count; s++)
            {
                int spLeft = spans[s].left;
                int spRight = spans[s].right;
                int spWidth = spRight - spLeft + 1;
                if (spWidth < 18)
                    continue;

                int attemptsInSpan = spWidth >= 56 ? 3 : 2;
                for (int a = 0; a < attemptsInSpan; a++)
                {
                    bool fromLeft = (a % 2 == 0) ? rng.NextBool() : !rng.NextBool();
                    int wallSolidX = fromLeft ? spLeft - 1 : spRight + 1;

                    Point startSolidTile;
                    int wallY = FindSolidBorderY(wallSolidX, bandY - rng.Next(2, 9), topY - 4, bottomY);
                    if (wallY >= 0)
                    {
                        startSolidTile = new Point(wallSolidX, wallY);
                    }
                    else
                    {
                        int probeX = rng.Next(spLeft + 4, spRight - 3);
                        int ceilY = FindSolidCeilingAbove(probeX, bandY, topY - 4);
                        if (ceilY < 0)
                            continue;
                        startSolidTile = new Point(probeX, ceilY);
                    }

                    int dirX = fromLeft ? 1 : -1;
                    int targetX = Math.Clamp(startSolidTile.X + dirX * rng.Next(22, 62), leftX - 1, rightX + 1);
                    int targetY = Math.Clamp(startSolidTile.Y + rng.Next(16, 48), topY, bottomY + 1);

                    Point endSolidTile = FindNearestSolidAnchor(targetX, targetY, topY - 4, bottomY + 1, searchRadius: 9);
                    if (endSolidTile.X < 0)
                        continue;

                    float distTiles = Vector2.Distance(startSolidTile.ToVector2(), endSolidTile.ToVector2());
                    if (distTiles < 16f || distTiles > 78f)
                        continue;

                    float sagPx = rng.NextFloat(20f, 38f);
                    if (!IsChainInteriorClear(startSolidTile, endSolidTile, sagPx))
                        continue;

                    Vector2 mid = (startSolidTile.ToVector2() + endSolidTile.ToVector2()) * 0.5f;
                    if (IsTooCloseToExistingChains(mid, placedMidpoints, minTileDist: 10f))
                        continue;

                    layout.VfxChainAnchors.Add((startSolidTile, endSolidTile, sagPx));
                    placedMidpoints.Add(mid);
                }
            }
        }

        for (int x = leftX + 6; x <= rightX - 6; x += 11)
        {
            int y = topY - 2;
            while (y < bottomY - 16)
            {
                if (!IsSolidStoneTile(x, y) || IsSolidStoneTile(x, y + 1))
                {
                    y++;
                    continue;
                }

                int solidCeilingY = y;
                int floorAirY = y + 1;
                while (floorAirY < bottomY && !IsSolidStoneTile(x, floorAirY + 1))
                {
                    floorAirY++;
                }

                y = floorAirY + 2;
                if (!IsSolidStoneTile(x, floorAirY + 1) || rng.NextFloat() > 0.65f)
                    continue;

                Point startSolidTile = new(x, solidCeilingY);
                float sagPx = rng.NextFloat(26f, 44f);
                int shiftX = rng.NextBool() ? rng.Next(4, 14) : -rng.Next(4, 14);
                int endX = Math.Clamp(x + shiftX, leftX, rightX);

                Point endSolidTile = FindNearestSolidAnchor(endX, floorAirY + 1, topY, bottomY + 1, searchRadius: 7);
                if (endSolidTile.X < 0)
                    continue;

                float distTiles = Vector2.Distance(startSolidTile.ToVector2(), endSolidTile.ToVector2());
                if (distTiles < 18f || distTiles > 85f)
                    continue;

                if (!IsChainInteriorClear(startSolidTile, endSolidTile, sagPx))
                    continue;

                Vector2 mid = (startSolidTile.ToVector2() + endSolidTile.ToVector2()) * 0.5f;
                if (IsTooCloseToExistingChains(mid, placedMidpoints, minTileDist: 10f))
                    continue;

                layout.VfxChainAnchors.Add((startSolidTile, endSolidTile, sagPx));
                placedMidpoints.Add(mid);
            }
        }

        while (layout.VfxChainAnchors.Count > 28)
        {
            layout.VfxChainAnchors.RemoveAt(rng.Next(layout.VfxChainAnchors.Count));
        }
    }

    private static int FindSolidCeilingAbove(int x, int startY, int minY)
    {
        for (int y = startY; y >= minY; y--)
        {
            if (IsSolidStoneTile(x, y) && !IsSolidStoneTile(x, y + 1))
                return y;
        }
        return -1;
    }

    private static Point FindNearestSolidAnchor(int targetX, int targetY, int minY, int maxY, int searchRadius)
    {
        for (int r = 0; r <= searchRadius; r++)
        {
            for (int dy = -r; dy <= r; dy++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    if (Math.Abs(dx) != r && Math.Abs(dy) != r)
                        continue;

                    int cx = targetX + dx;
                    int cy = targetY + dy;
                    if (cy < minY || cy > maxY)
                        continue;

                    if (IsSolidStoneTile(cx, cy) &&
                        (!IsSolidStoneTile(cx - 1, cy) || !IsSolidStoneTile(cx + 1, cy) || !IsSolidStoneTile(cx, cy - 1) || !IsSolidStoneTile(cx, cy + 1)))
                    {
                        return new Point(cx, cy);
                    }
                }
            }
        }
        return new Point(-1, -1);
    }

    private static int FindSolidBorderY(int solidX, int targetY, int minY, int maxY)
    {
        int clampedY = Math.Clamp(targetY, minY, maxY);
        for (int dy = 0; dy <= 7; dy++)
        {
            int[] candidates = dy == 0 ? new[] { clampedY } : new[] { clampedY + dy, clampedY - dy };
            for (int i = 0; i < candidates.Length; i++)
            {
                int cy = candidates[i];
                if (cy < minY || cy > maxY)
                    continue;

                if (IsSolidStoneTile(solidX, cy) &&
                    (!IsSolidStoneTile(solidX - 1, cy) || !IsSolidStoneTile(solidX + 1, cy) || !IsSolidStoneTile(solidX, cy + 1) || !IsSolidStoneTile(solidX, cy - 1)))
                {
                    return cy;
                }
            }
        }
        return -1;
    }

    private static bool IsChainInteriorClear(Point startSolidTile, Point endSolidTile, float sagPx)
    {
        if (!IsSolidStoneTile(startSolidTile.X, startSolidTile.Y) || !IsSolidStoneTile(endSolidTile.X, endSolidTile.Y))
            return false;

        Vector2 startPx = startSolidTile.ToWorldCoordinates(8f, 8f);
        Vector2 endPx = endSolidTile.ToWorldCoordinates(8f, 8f);

        const int samples = 30;
        for (int i = 2; i <= samples - 2; i++)
        {
            float t = i / (float)samples;
            float arch = 4f * sagPx * t * (1f - t);
            Vector2 pos = Vector2.Lerp(startPx, endPx, t) + new Vector2(0f, arch);

            int tx = (int)(pos.X / 16f);
            int ty = (int)(pos.Y / 16f);
            if (IsSolidStoneTile(tx, ty))
                return false;
        }

        return true;
    }

    private static bool IsTooCloseToExistingChains(Vector2 candidateMid, List<Vector2> existing, float minTileDist)
    {
        float minDistSq = minTileDist * minTileDist;
        for (int i = 0; i < existing.Count; i++)
        {
            if (Vector2.DistanceSquared(candidateMid, existing[i]) < minDistSq)
                return true;
        }
        return false;
    }

    private static bool IsSolidStoneTile(int x, int y)
    {
        if (!WorldGen.InWorld(x, y, 5))
            return true;

        Tile t = Main.tile[x, y];
        return t.HasTile && Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType];
    }

    private static List<(int left, int right)> FindNonStoneSpans(int minX, int maxX, int y)
    {
        List<(int left, int right)> spans = new();
        int start = -1;

        for (int x = minX; x <= maxX; x++)
        {
            bool open = !IsSolidStoneTile(x, y);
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

    private static bool CanPlaceEntryAt(
        GothicDecorEntry entry,
        int originX,
        int minX,
        int maxX,
        int topY,
        int bottomY,
        bool centerWallVertically = false)
    {
        int centerOffsetX = (entry.Columns - 1) / 2;
        int leftCol = originX - centerOffsetX;
        int rightCol = leftCol + entry.Columns - 1;

        if (leftCol < minX || rightCol > maxX)
            return false;

        int availableH = bottomY - topY + 1;
        if (entry.Rows > availableH)
            return false;

        switch (entry.Anchor)
        {
            case GothicAnchor.Floor:
            {
                int topRow = bottomY - entry.Rows + 1;
                return HasFloorSupportBelow(leftCol, bottomY, entry.Columns)
                       && IsRectOpen(leftCol, topRow, entry.Columns, entry.Rows);
            }

            case GothicAnchor.Ceiling:
            {
                int supportY = ResolveCeilingSupportY(originX, topY - 1);
                if (supportY < 0)
                    return false;
                int hangTopRow = supportY + 1;
                return HasCeilingSupportAbove(leftCol, supportY, entry.Columns)
                       && IsRectOpen(leftCol, hangTopRow, entry.Columns, entry.Rows);
            }

            case GothicAnchor.Wall:
            default:
                return ResolveWallPlacementTopRow(entry, leftCol, topY, bottomY, centerWallVertically) >= 0;
        }
    }

    private static bool TryPlaceSingleEntryAt(
        GothicDecorEntry entry,
        int originX,
        int minX,
        int maxX,
        int topY,
        int bottomY,
        TowerFloorLayoutData? layout,
        bool markHighlight)
    {
        if (!CanPlaceEntryAt(entry, originX, minX, maxX, topY, bottomY, centerWallVertically: markHighlight))
            return false;

        int centerOffsetX = (entry.Columns - 1) / 2;
        int leftCol = originX - centerOffsetX;

        switch (entry.Anchor)
        {
            case GothicAnchor.Floor:
            {
                int topRow = bottomY - entry.Rows + 1;
                WorldGen.PlaceObject(originX, bottomY, entry.TileType, mute: true);
                if (WorldGen.InWorld(originX, bottomY, 5) && Main.tile[originX, bottomY].HasTile)
                {
                    if (markHighlight && layout != null)
                        layout.WindowGlowPoints.Add(new Point(originX, topRow + entry.Rows / 2));
                    return true;
                }
                return false;
            }

            case GothicAnchor.Ceiling:
            {
                int supportY = ResolveCeilingSupportY(originX, topY - 1);
                if (supportY < 0)
                    return false;

                int hangTopRow = supportY + 1;
                WorldGen.PlaceObject(originX, hangTopRow, entry.TileType, mute: true);
                return WorldGen.InWorld(originX, hangTopRow, 5) && Main.tile[originX, hangTopRow].HasTile;
            }

            case GothicAnchor.Wall:
            default:
            {
                int topRow = ResolveWallPlacementTopRow(entry, leftCol, topY, bottomY, centerVertically: markHighlight);
                if (topRow < 0)
                    return false;

                int originY = topRow + (entry.Rows - 1) / 2;
                WorldGen.PlaceObject(originX, originY, entry.TileType, mute: true);
                if (WorldGen.InWorld(originX, originY, 5) && Main.tile[originX, originY].HasTile)
                {
                    if (markHighlight && layout != null)
                        layout.WindowGlowPoints.Add(new Point(originX, originY));
                    return true;
                }
                return false;
            }
        }
    }

    /// Переоформляет входной вестибюль и верхний балкон внешней башни (Overworld) с ровной симметричной сеткой.
    public static void DecorateOverworldLobby(
        int centerX,
        int terraceY,
        int hallCeilingSolidY,
        int galleryCeilingY,
        TowerInteriorProfile preset,
        UnifiedRandom rng)
    {
        int groundY = terraceY + 6;
        int portalTile = ModContent.TileType<TowerEntrancePortalTile>();
        int spireBrick = ModContent.TileType<TowerSpireBrickTile>();
        int spireCracked = ModContent.TileType<TowerSpireCrackedTile>();
        int oldGlass = ModContent.TileType<TowerStainedGlassTile>();
        var balancer = new BalancedDecorSelector();

        for (int y = galleryCeilingY + 1; y <= groundY - 1; y++)
        {
            for (int x = centerX - 60; x <= centerX + 60; x++)
            {
                if (!WorldGen.InWorld(x, y, 5))
                    continue;

                Tile t = Main.tile[x, y];
                if (!t.HasTile || t.TileType == portalTile)
                    continue;

                bool isVanillaFurniture = t.TileType < TileID.Count && !Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType];
                bool isOldHallOrnament = (y > hallCeilingSolidY && (t.TileType == spireBrick || t.TileType == spireCracked))
                                         || t.TileType == oldGlass;

                if (isVanillaFurniture || isOldHallOrnament)
                    t.ClearTile();
            }
        }

        Rectangle lowerMasonryBounds = new(centerX - 64, hallCeilingSolidY - 14, 128, (groundY + 22) - (hallCeilingSolidY - 14));
        TowerMasonryTransformer.ApplyGothicMasonry(
            lowerMasonryBounds,
            terraceY - 1,
            excludedHubLeftX: int.MaxValue,
            preset,
            rng
        );

        int hallTopY = hallCeilingSolidY + 1;
        int hallFloorY = terraceY - 1;

        TowerBackgroundColumnWallRenderer.OverworldLobbyColumns.Clear();
        BuildBackgroundColumnStacks(
            centerX - 44,
            centerX + 44,
            hallTopY,
            hallFloorY,
            centerX,
            TowerBackgroundColumnWallRenderer.OverworldLobbyColumns,
            preset,
            balancer,
            rng
        );
        PlaceAlignedBayWindows(centerX - 44, centerX + 44, centerX, hallTopY, hallFloorY - 1, new TowerFloorLayoutData(), preset, balancer, rng);
        PlaceBalancedSymmetricFloorProps(centerX - 44, centerX + 44, centerX, hallTopY, hallFloorY, isGroundLobby: true, new TowerFloorLayoutData { EntryTile = new Point(centerX, hallFloorY) }, preset, balancer, rng);
        PlacePeriodicSymmetricRedLighting(centerX - 44, centerX + 44, centerX, hallFloorY, hallTopY, isGroundLobby: true, new TowerFloorLayoutData { EntryTile = new Point(centerX, hallFloorY) }, preset, balancer, rng);
        PlaceAlignedCeilingDecor(centerX - 44, centerX + 44, centerX, hallCeilingSolidY, preset, balancer, rng);

        GothicDecorEntry? outerStatue = balancer.PickBalanced(preset.FloorStatues, rng, e =>
            CanPlaceEntryAt(e, centerX - 56, centerX - 60, centerX + 60, groundY - 10, groundY - 2));
        if (outerStatue != null)
        {
            TryPlaceSingleEntryAt(outerStatue, centerX - 56, centerX - 60, centerX + 60, groundY - 10, groundY - 2, null, false);
            TryPlaceSingleEntryAt(outerStatue, centerX + 56, centerX - 60, centerX + 60, groundY - 10, groundY - 2, null, false);
        }

        int balcTopY = galleryCeilingY + 1;
        int balcFloorY = hallCeilingSolidY - 1;
        PlaceAlignedBayWindows(centerX - 40, centerX + 40, centerX, balcTopY, balcFloorY, new TowerFloorLayoutData(), preset, balancer, rng);
        PlacePeriodicSymmetricRedLighting(centerX - 40, centerX + 40, centerX, balcFloorY, balcTopY, isGroundLobby: false, new TowerFloorLayoutData(), preset, balancer, rng);
        PlaceAlignedCeilingDecor(centerX - 40, centerX + 40, centerX, galleryCeilingY, preset, balancer, rng);
    }

    /// Строит непрерывные фоновые колонны от каменного пола до каменного потолка
    /// по единой сетке floorCenterX ± (8 + 16*k) в просветах между 9-тайловыми платформами.
    private static void BuildBackgroundColumnStacks(
        int leftX,
        int rightX,
        int topY,
        int bottomY,
        int floorCenterX,
        List<BackgroundColumnSpec> targetList,
        TowerInteriorProfile preset,
        BalancedDecorSelector balancer,
        UnifiedRandom rng)
    {
        int maxOffset = Math.Max(floorCenterX - leftX, rightX - floorCenterX);

        for (int offset = HalfBayStep; offset <= maxOffset; offset += ArchitecturalGridStep)
        {
            int[] axes = { floorCenterX - offset, floorCenterX + offset };

            GothicDecorEntry? chosen = balancer.PickBalanced(preset.ColumnsOnly, rng, entry =>
                entry.Columns <= 3 && entry.Rows <= 8)
                ?? balancer.PickBalanced(preset.ColumnsOnly, rng, entry => entry.Columns <= 3);

            if (chosen == null)
                continue;

            int builtCount = 0;
            for (int a = 0; a < axes.Length; a++)
            {
                int axisX = axes[a];
                int leftCol = axisX - (chosen.Columns - 1) / 2;
                int rightCol = leftCol + chosen.Columns - 1;
                if (leftCol < leftX || rightCol > rightX)
                    continue;

                int y = bottomY;
                while (y >= topY + 4)
                {
                    if (IsSolidStoneTile(axisX, y))
                    {
                        y--;
                        continue;
                    }

                    int shaftBottomY = y;
                    while (shaftBottomY < bottomY && !IsSolidStoneTile(axisX, shaftBottomY + 1))
                    {
                        shaftBottomY++;
                    }

                    int shaftTopY = shaftBottomY;
                    while (shaftTopY > topY && !IsSolidStoneTile(axisX, shaftTopY - 1))
                    {
                        shaftTopY--;
                    }

                    int shaftHeight = shaftBottomY - shaftTopY + 1;
                    if (shaftHeight >= 5)
                    {
                        targetList.Add(new BackgroundColumnSpec(
                            CenterX: axisX,
                            TopTileY: shaftTopY,
                            BottomTileY: shaftBottomY,
                            TileType: chosen.TileType,
                            Columns: chosen.Columns,
                            Rows: chosen.Rows
                        ));
                        builtCount++;
                    }

                    y = shaftTopY - 1;
                }
            }

            if (builtCount > 0)
                balancer.RecordSpawn(chosen.TileType, builtCount);
        }
    }

    private static int ResolveCeilingSupportY(int probeX, int nearY)
    {
        int[] candidateYs = { nearY, nearY + 1, nearY - 1, nearY - 2 };
        for (int i = 0; i < candidateYs.Length; i++)
        {
            int cy = candidateYs[i];
            if (!WorldGen.InWorld(probeX, cy, 5))
                continue;

            Tile t = Main.tile[probeX, cy];
            if (t.HasUnactuatedTile && (Main.tileSolid[t.TileType] || Main.tileSolidTop[t.TileType]))
                return cy;
        }
        return -1;
    }

    private static bool HasFloorSupportBelow(int startX, int floorY, int width)
    {
        for (int dx = 0; dx < width; dx++)
        {
            int x = startX + dx;
            if (!WorldGen.InWorld(x, floorY + 1, 5))
                return false;

            Tile t = Main.tile[x, floorY + 1];
            if (!t.HasUnactuatedTile || (!Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType]))
                return false;
        }
        return true;
    }

    private static bool HasCeilingSupportAbove(int startX, int ceilingSupportY, int width)
    {
        for (int dx = 0; dx < width; dx++)
        {
            int x = startX + dx;
            if (!WorldGen.InWorld(x, ceilingSupportY, 5))
                return false;

            Tile t = Main.tile[x, ceilingSupportY];
            if (!t.HasUnactuatedTile || (!Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType]))
                return false;
        }
        return true;
    }

    private static bool HasWallBehind(int startX, int topY, int width, int height)
    {
        for (int y = topY; y < topY + height; y++)
        {
            for (int x = startX; x < startX + width; x++)
            {
                if (!WorldGen.InWorld(x, y, 5) || Main.tile[x, y].WallType == 0)
                    return false;
            }
        }
        return true;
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
                levels.Add(y - 1);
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
}

/// Отрисовывает непрерывные вертикальные колонны и балюстрады/перила платформ из GothicSet01/02
/// в слое задних стен (строго позади мебели, столов, ваз, ламп и игрока).
public sealed class TowerBackgroundColumnWallRenderer : GlobalWall
{
    public static readonly List<BackgroundColumnSpec> OverworldLobbyColumns = new();

    public override void PostDraw(int i, int j, int type, SpriteBatch spriteBatch)
    {
        if (TowerRunSystem.IsRunActive && TowerRunSystem.ActiveFloorLayout is { } layout)
        {
            if (layout.BackgroundColumns.Count > 0)
                DrawColumnSliceAt(i, j, spriteBatch, layout.BackgroundColumns);

            if (layout.BackgroundBalustrades.Count > 0)
                DrawBalustradeSliceAt(i, j, spriteBatch, layout.BackgroundBalustrades);

            return;
        }

        if (OverworldLobbyColumns.Count > 0)
        {
            DrawColumnSliceAt(i, j, spriteBatch, OverworldLobbyColumns);
        }
    }

    private static void DrawColumnSliceAt(int i, int j, SpriteBatch spriteBatch, List<BackgroundColumnSpec> columns)
    {
        for (int c = 0; c < columns.Count; c++)
        {
            BackgroundColumnSpec col = columns[c];
            int leftCol = col.CenterX - (col.Columns - 1) / 2;
            if (i < leftCol || i >= leftCol + col.Columns || j < col.TopTileY || j > col.BottomTileY)
                continue;

            if (!TextureAssets.Tile[col.TileType].IsLoaded)
                Main.instance.LoadTiles(col.TileType);

            int distFromBottom = col.BottomTileY - j;
            int rowInSegment = (col.Rows - 1) - (distFromBottom % col.Rows);
            int colInSegment = i - leftCol;

            Texture2D tex = TextureAssets.Tile[col.TileType].Value;
            Rectangle src = new(colInSegment * 18, rowInSegment * 18, 16, 16);

            Vector2 zero = Main.drawToScreen ? Vector2.Zero : new Vector2(Main.offScreenRange);
            Vector2 drawPos = new Vector2(i * 16f, j * 16f) - Main.screenPosition + zero;
            Color light = Lighting.GetColor(i, j);

            spriteBatch.Draw(tex, drawPos, src, light, 0f, Vector2.Zero, 1f, SpriteEffects.None, 0f);
            return;
        }
    }

    private static void DrawBalustradeSliceAt(int i, int j, SpriteBatch spriteBatch, List<BackgroundBalustradeSpec> balustrades)
    {
        for (int b = 0; b < balustrades.Count; b++)
        {
            BackgroundBalustradeSpec rail = balustrades[b];
            if (i < rail.LeftTileX || i > rail.RightTileX || j < rail.TopTileY || j > rail.BottomTileY)
                continue;

            if (!TextureAssets.Tile[rail.TileType].IsLoaded)
                Main.instance.LoadTiles(rail.TileType);

            int rowInSegment = (rail.Rows - 1) - (rail.BottomTileY - j);

            int distFromLeft = i - rail.LeftTileX;
            int distFromRight = rail.RightTileX - i;
            int edgeDist = Math.Min(distFromLeft, distFromRight);
            int halfCols = (rail.Columns - 1) / 2;
            int colInSegment;

            if (edgeDist == 0)
            {
                colInSegment = distFromLeft == 0 ? 0 : rail.Columns - 1;
            }
            else if (rail.Columns <= 4)
            {
                colInSegment = 1 + ((edgeDist - 1) % Math.Max(1, rail.Columns - 2));
                if (distFromRight < distFromLeft)
                    colInSegment = (rail.Columns - 1) - colInSegment;
            }
            else
            {
                int innerSpan = Math.Max(1, halfCols);
                int innerIdx = 1 + ((edgeDist - 1) % innerSpan);
                colInSegment = distFromLeft <= distFromRight
                    ? Math.Min(innerIdx, rail.Columns - 2)
                    : Math.Max(1, (rail.Columns - 1) - innerIdx);
            }

            Texture2D tex = TextureAssets.Tile[rail.TileType].Value;
            Rectangle src = new(colInSegment * 18, rowInSegment * 18, 16, 16);

            Vector2 zero = Main.drawToScreen ? Vector2.Zero : new Vector2(Main.offScreenRange);
            Vector2 drawPos = new Vector2(i * 16f, j * 16f) - Main.screenPosition + zero;
            Color light = Lighting.GetColor(i, j);

            spriteBatch.Draw(tex, drawPos, src, light, 0f, Vector2.Zero, 1f, SpriteEffects.None, 0f);
            return;
        }
    }
}

public static class GothicTowerDecorCatalog
{
    private static GothicDecorEntry Entry<TTile>(int cols, int rows, GothicAnchor anchor) where TTile : ModTile
        => new(ModContent.TileType<TTile>(), cols, rows, anchor);

    private static int TileId<TTile>() where TTile : ModTile => ModContent.TileType<TTile>();

    public static TowerInteriorProfile CreateFullGothicPreset(
        string id = "OpulentCathedral",
        string displayName = "SOVEREIGN CRIMSON CATHEDRAL",
        ushort baseStoneWall = WallID.ObsidianBrick,
        ushort panelAccentWall = WallID.TitanstoneBlock,
        ushort trimFriezeWall = WallID.RedBrick,
        ushort stainedGlassWall = WallID.RedStainedGlass,
        ushort secondaryGlassWall = WallID.PurpleStainedGlass,
        ushort traceryLatticeWall = WallID.IronFence,
        float godRayIntensity = 0.24f,
        Color? ambientGlow = null,
        float densityScale = 1.0f)
    {
        return new TowerInteriorProfile
        {
            Id = id,
            DisplayName = displayName,
            Masonry = CreateFullGothicMasonryPalette(),
            BaseStoneWall = baseStoneWall,
            PanelAccentWall = panelAccentWall,
            TrimFriezeWall = trimFriezeWall,
            StainedGlassWall = stainedGlassWall,
            SecondaryGlassWall = secondaryGlassWall,
            TraceryLatticeWall = traceryLatticeWall,
            StainedGlassDensity = 1.0f * densityScale,
            FrescoMuralDensity = 1.0f * densityScale,
            ChandelierDensity = 1.0f * densityScale,
            FloorFurnitureDensity = 1.0f * densityScale,
            NonSolidColumnDensity = 1.0f * densityScale,
            GodRayShaftIntensity = godRayIntensity,
            AmbientGlowColor = ambientGlow ?? new Color(240, 32, 62),

            FloorStatues = new[]
            {
                Entry<GothicSet01StatuesStatueHaloTile>(4, 8, GothicAnchor.Floor),
                Entry<GothicSet01StatuesStatueHornedDeityTile>(4, 8, GothicAnchor.Floor),
                Entry<GothicSet01StatuesStatueVeiledAngelTile>(4, 8, GothicAnchor.Floor),
                Entry<GothicSet02StatuesGargoyleTile>(5, 5, GothicAnchor.Floor),
                Entry<GothicSet02StatuesStatueVeiledAngelTile>(6, 6, GothicAnchor.Floor),
            },
            FloorPropsAndVases = new[]
            {
                Entry<GothicSet02PropsUrnTile>(2, 4, GothicAnchor.Floor),
                Entry<GothicSet01PropsReliquarySmallTile>(2, 4, GothicAnchor.Floor),
                Entry<GothicSet02PropsHourglassTile>(2, 4, GothicAnchor.Floor),
                Entry<GothicSet01PropsOrbShrineTile>(2, 5, GothicAnchor.Floor),
                Entry<GothicSet01PropsLecternTile>(3, 3, GothicAnchor.Floor),
                Entry<GothicSet02PropsLecternTile>(4, 4, GothicAnchor.Floor),
                Entry<GothicSet01PropsAstrolabeTile>(3, 4, GothicAnchor.Floor),
                Entry<GothicSet02PropsAstrolabeTile>(3, 5, GothicAnchor.Floor),
                Entry<GothicSet02PropsCrystalOrbTile>(3, 4, GothicAnchor.Floor),
                Entry<GothicSet02PropsPortalMirrorTile>(3, 6, GothicAnchor.Floor),
                Entry<GothicSet02PropsSarcophagusTile>(4, 4, GothicAnchor.Floor),
                Entry<GothicSet02PropsRitualAltarTile>(8, 6, GothicAnchor.Floor),
            },
            FloorLighting = new[]
            {
                Entry<GothicSet01LightingCandleClusterTile>(5, 4, GothicAnchor.Floor),
                Entry<GothicSet02LightingStandingBrazierTile>(2, 6, GothicAnchor.Floor),
                Entry<GothicSet02LightingWallSconce02Tile>(3, 5, GothicAnchor.Floor),
                Entry<GothicSet01PropsBrazierTile>(3, 5, GothicAnchor.Floor),
                Entry<GothicSet02PropsBrazierTile>(3, 5, GothicAnchor.Floor),
                Entry<GothicSet02PropsCandleClusterTile>(4, 5, GothicAnchor.Floor),
                Entry<GothicSet02PropsCandleSkullTile>(3, 5, GothicAnchor.Floor),
            },
            ColumnsOnly = new[]
            {
                Entry<GothicSet01ColumnsColumnCrimsonTile>(3, 8, GothicAnchor.Floor),
                Entry<GothicSet01ColumnsColumnDemonOrnateTile>(3, 8, GothicAnchor.Floor),
                Entry<GothicSet01ColumnsColumnDemonVioletTile>(3, 8, GothicAnchor.Floor),
                Entry<GothicSet01ColumnsColumnSpiralTile>(3, 8, GothicAnchor.Floor),
                Entry<GothicSet01ColumnsColumnSpiral02Tile>(3, 8, GothicAnchor.Floor),
                Entry<GothicSet02ColumnsColumnCrimsonTile>(2, 6, GothicAnchor.Floor),
                Entry<GothicSet02ColumnsColumnDemonSigilTile>(3, 7, GothicAnchor.Floor),
                Entry<GothicSet02ColumnsColumnDemonVioletTile>(3, 6, GothicAnchor.Floor),
                Entry<GothicSet02ColumnsColumnFlutedTile>(3, 6, GothicAnchor.Floor),
                Entry<GothicSet02ColumnsColumnPentagramTile>(3, 6, GothicAnchor.Floor),
                Entry<GothicSet02ColumnsColumnSigilVinesTile>(3, 6, GothicAnchor.Floor),
                Entry<GothicSet02ColumnsColumnSpiralTile>(3, 6, GothicAnchor.Floor),
                Entry<GothicSet02ColumnsColumnVinesTile>(3, 6, GothicAnchor.Floor),
            },
            ArchesAndBalustrades = new[]
            {
                Entry<GothicSet01ArchitectureArch02Tile>(7, 7, GothicAnchor.Floor),
                Entry<GothicSet01ArchitectureArchCurtainTile>(6, 7, GothicAnchor.Floor),
                Entry<GothicSet01ArchitectureRuinedArchTile>(9, 7, GothicAnchor.Floor),
                Entry<GothicSet02ArchitectureArchBannerTile>(5, 8, GothicAnchor.Floor),
                Entry<GothicSet02ArchitectureArchBrokenTile>(6, 8, GothicAnchor.Floor),
                Entry<GothicSet02ArchitectureArchCurtainsTile>(7, 8, GothicAnchor.Floor),
                Entry<GothicSet02ArchitectureArchSpireTile>(6, 7, GothicAnchor.Floor),
                Entry<GothicSet02ArchitectureRuinedArchTile>(8, 7, GothicAnchor.Floor),
                Entry<GothicSet01ArchitectureBalustradeTile>(10, 3, GothicAnchor.Floor),
                Entry<GothicSet02ArchitectureBalustrade01Tile>(4, 3, GothicAnchor.Floor),
                Entry<GothicSet02ArchitectureBalustrade02Tile>(7, 3, GothicAnchor.Floor),
                Entry<GothicSet02ArchitectureBalustrade03Tile>(5, 3, GothicAnchor.Floor),
                Entry<GothicSet02ArchitectureHangingFriezeTile>(6, 2, GothicAnchor.Floor),
            },
            CeilingChandeliers = new[]
            {
                Entry<GothicSet01LightingChandelierLargeTile>(5, 6, GothicAnchor.Ceiling),
                Entry<GothicSet01LightingChandelierRingTile>(5, 6, GothicAnchor.Ceiling),
                Entry<GothicSet02LightingChandelierLargeTile>(7, 5, GothicAnchor.Ceiling),
                Entry<GothicSet02LightingChandelierRingTile>(5, 6, GothicAnchor.Ceiling),
            },
            CeilingLanternsAndChains = new[]
            {
                Entry<GothicSet01LightingHangingBrazier01Tile>(3, 5, GothicAnchor.Ceiling),
                Entry<GothicSet01LightingHangingCrescentTile>(2, 6, GothicAnchor.Ceiling),
                Entry<GothicSet01LightingHangingLantern01Tile>(2, 6, GothicAnchor.Ceiling),
                Entry<GothicSet01LightingHangingLantern02Tile>(2, 6, GothicAnchor.Ceiling),
                Entry<GothicSet02LightingHangingBrazier01Tile>(2, 6, GothicAnchor.Ceiling),
                Entry<GothicSet02LightingHangingLantern01Tile>(2, 6, GothicAnchor.Ceiling),
                Entry<GothicSet02LightingHangingLantern02Tile>(2, 5, GothicAnchor.Ceiling),
                Entry<GothicSet02LightingHangingLantern03Tile>(2, 5, GothicAnchor.Ceiling),
                Entry<GothicSet02LightingHangingLantern04Tile>(2, 5, GothicAnchor.Ceiling),
                Entry<GothicSet02ChainsChainDrapedTile>(5, 5, GothicAnchor.Ceiling),
                Entry<GothicSet02ChainsChainMoonTile>(2, 4, GothicAnchor.Ceiling),
                Entry<GothicSet02ChainsChainPlainTile>(1, 5, GothicAnchor.Ceiling),
                Entry<GothicSet02ChainsChainSpike01Tile>(1, 6, GothicAnchor.Ceiling),
                Entry<GothicSet02ChainsChainSpike02Tile>(1, 5, GothicAnchor.Ceiling),
                Entry<GothicSet02ChainsChainSpike03Tile>(1, 5, GothicAnchor.Ceiling),
                Entry<GothicSet02ChainsChainStarTile>(1, 4, GothicAnchor.Ceiling),
            },
            CeilingBanners = new[]
            {
                Entry<GothicSet01BannersBannerMoonTile>(3, 7, GothicAnchor.Ceiling),
                Entry<GothicSet01BannersBannerPentagramTile>(3, 7, GothicAnchor.Ceiling),
                Entry<GothicSet01BannersBannerSerpentTile>(3, 7, GothicAnchor.Ceiling),
                Entry<GothicSet01BannersBannerStarTile>(3, 7, GothicAnchor.Ceiling),
                Entry<GothicSet01BannersBannerStarTallTile>(3, 6, GothicAnchor.Ceiling),
                Entry<GothicSet02BannersBannerCrossTile>(3, 6, GothicAnchor.Ceiling),
                Entry<GothicSet02BannersBannerSerpentTile>(3, 6, GothicAnchor.Ceiling),
                Entry<GothicSet02BannersBannerStarTile>(3, 6, GothicAnchor.Ceiling),
                Entry<GothicSet02BannersBannerTripleMoonTile>(3, 6, GothicAnchor.Ceiling),
            },
            WallWindows = new[]
            {
                Entry<GothicSet01ArchitectureWindowNarrow01Tile>(3, 7, GothicAnchor.Wall),
                Entry<GothicSet01ArchitectureWindowNarrow02Tile>(3, 7, GothicAnchor.Wall),
                Entry<GothicSet01ArchitectureWindowRoseTile>(5, 7, GothicAnchor.Wall),
                Entry<GothicSet02ArchitectureWindowEmptyTile>(4, 8, GothicAnchor.Wall),
                Entry<GothicSet02ArchitectureWindowNarrowTile>(4, 7, GothicAnchor.Wall),
                Entry<GothicSet02ArchitectureWindowOrnateTile>(4, 7, GothicAnchor.Wall),
                Entry<GothicSet02ArchitectureWindowRoseTile>(4, 7, GothicAnchor.Wall),
            },
            WallFrescoes = new[]
            {
                Entry<GothicSet01FrescoesFrescoAngelTile>(6, 8, GothicAnchor.Wall),
                Entry<GothicSet01FrescoesFrescoEclipseTile>(7, 8, GothicAnchor.Wall),
                Entry<GothicSet01FrescoesFrescoFallenAngelTile>(6, 8, GothicAnchor.Wall),
                Entry<GothicSet01FrescoesFrescoHornedDeityTile>(7, 8, GothicAnchor.Wall),
                Entry<GothicSet01FrescoesFrescoSerpentTile>(6, 8, GothicAnchor.Wall),
                Entry<GothicSet02FrescoesFrescoEclipseTile>(7, 6, GothicAnchor.Wall),
                Entry<GothicSet02FrescoesFrescoGoatTile>(6, 6, GothicAnchor.Wall),
                Entry<GothicSet02FrescoesFrescoMoonAngelTile>(6, 6, GothicAnchor.Wall),
                Entry<GothicSet02FrescoesFrescoSerpentTile>(6, 6, GothicAnchor.Wall),
                Entry<GothicSet02FrescoesFrescoTripleMoonTile>(6, 6, GothicAnchor.Wall),
                Entry<GothicSet02FrescoesFrescoVeiledFigureTile>(6, 6, GothicAnchor.Wall),
            },
            WallReliefsAndSigils = new[]
            {
                Entry<GothicSet01ReliefsFriezeLargeTile>(5, 3, GothicAnchor.Wall),
                Entry<GothicSet01ReliefsReliefDemonTile>(6, 4, GothicAnchor.Wall),
                Entry<GothicSet01ReliefsReliefWingedSkullTile>(6, 3, GothicAnchor.Wall),
                Entry<GothicSet01SigilsSigilPentagramTile>(5, 5, GothicAnchor.Wall),
                Entry<GothicSet01SigilsSigilStar02Tile>(5, 5, GothicAnchor.Wall),
                Entry<GothicSet01SigilsSigilStar03Tile>(5, 5, GothicAnchor.Wall),
                Entry<GothicSet01SigilsSigilTripleMoonTile>(5, 5, GothicAnchor.Wall),
                Entry<GothicSet01ArchitectureCorbel01Tile>(3, 3, GothicAnchor.Wall),
                Entry<GothicSet01ArchitectureCorbelDoubleTile>(2, 2, GothicAnchor.Wall),
                Entry<GothicSet01ArchitectureCorbelMediumTile>(3, 3, GothicAnchor.Wall),
                Entry<GothicSet01ArchitectureCorbelSmallTile>(2, 2, GothicAnchor.Wall),
                Entry<GothicSet02ArchitectureCorbel01Tile>(3, 3, GothicAnchor.Wall),
                Entry<GothicSet02ArchitectureCorbel02Tile>(3, 3, GothicAnchor.Wall),
                Entry<GothicSet02ArchitectureCorbel03Tile>(4, 3, GothicAnchor.Wall),
            },
            WallLighting = new[]
            {
                Entry<GothicSet01LightingWallBrazierTile>(2, 4, GothicAnchor.Wall),
                Entry<GothicSet01LightingWallSconce01Tile>(3, 4, GothicAnchor.Wall),
                Entry<GothicSet01LightingWallSconce02Tile>(3, 4, GothicAnchor.Wall),
                Entry<GothicSet02LightingWallSconce01Tile>(4, 4, GothicAnchor.Wall),
            }
        };
    }

    public static TowerMasonryPalette CreateFullGothicMasonryPalette()
    {
        return new TowerMasonryPalette
        {
            CoreBrickTiles = new[]
            {
                TileId<GothicSet01TilesBrickTile>(),
                TileId<GothicSet02TilesGothicBrickTile>(),
                TileId<GothicSet02TilesBrickTile>(),
                TileId<GothicSet01TilesSlabTile>()
            },
            PatternBandTiles = new[]
            {
                TileId<GothicSet01TilesGothicPattern01Tile>(),
                TileId<GothicSet01TilesGothicPattern02Tile>(),
                TileId<GothicSet02TilesGothicPatternTile>(),
                TileId<GothicSet01TilesDiamondTile>()
            },
            WeatheredStoneTiles = new[]
            {
                TileId<GothicSet01TilesRoughStoneTile>(),
                TileId<GothicSet02TilesRoughStoneTile>(),
                TileId<GothicSet02TilesCrackedTile>(),
                TileId<GothicSet01TilesRubbleTile>()
            },
            ArcaneGlowTiles = new[]
            {
                TileId<GothicSet01TilesCrackedGlowTile>(),
                TileId<GothicSet02TilesCrackedVioletTile>()
            },
            FloorTopTiles = new[]
            {
                TileId<GothicSet01TilesSlabTopTile>(),
                TileId<GothicSet01TilesBrickTopTile>(),
                TileId<GothicSet01TilesGothicPattern01TopTile>(),
                TileId<GothicSet01TilesGothicPattern02TopTile>(),
                TileId<GothicSet01TilesBorderedDiamondTopTile>(),
                TileId<GothicSet01TilesSquareTopTile>(),
                TileId<GothicSet01TilesDiamondTopTile>(),
                TileId<GothicSet01TilesRoughStoneTopTile>(),
                TileId<GothicSet01TilesRubbleTopTile>()
            },
            FloorTopGlowTiles = new[]
            {
                TileId<GothicSet01TilesCrackedGlowTopTile>()
            },
            CeilingBottomTiles = new[]
            {
                TileId<GothicSet01TilesBrickBottomTile>(),
                TileId<GothicSet01TilesSlabBottomTile>(),
                TileId<GothicSet01TilesBorderedDiamondBottomTile>(),
                TileId<GothicSet01TilesGothicPattern01BottomTile>(),
                TileId<GothicSet01TilesGothicPattern02BottomTile>(),
                TileId<GothicSet01TilesSquareBottomTile>(),
                TileId<GothicSet01TilesDiamondBottomTile>(),
                TileId<GothicSet01TilesRoughStoneBottomTile>(),
                TileId<GothicSet01TilesRubbleBottomTile>()
            },
            CeilingBottomGlowTiles = new[]
            {
                TileId<GothicSet01TilesCrackedGlowBottomTile>()
            },
            GlowVeinChance = 0.09f
        };
    }
}