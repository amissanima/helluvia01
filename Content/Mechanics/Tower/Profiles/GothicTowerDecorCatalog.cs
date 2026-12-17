#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Items.GothicDecor;
using Microsoft.Xna.Framework;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Tower.Profiles;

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
