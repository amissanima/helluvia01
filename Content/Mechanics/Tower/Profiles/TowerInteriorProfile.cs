#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Items.GothicDecor;
using Microsoft.Xna.Framework;
using Terraria.ID;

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
