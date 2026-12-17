#nullable enable
using System.Collections.Generic;
using helluvia01.Content.Mechanics.Tower.Profiles;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;

namespace helluvia01.Content.Mechanics.Tower.Archetypes;

public readonly record struct BackgroundColumnSpec(
    int CenterX,
    int TopTileY,
    int BottomTileY,
    int TileType,
    int Columns,
    int Rows);

public readonly record struct BackgroundBalustradeSpec(
    int LeftTileX,
    int RightTileX,
    int TopTileY,
    int BottomTileY,
    int TileType,
    int Columns,
    int Rows);

public sealed class TowerFloorLayoutData
{
    public readonly List<EffectDrawing.OccultGlyphAnchor> SolidMarginGlyphs = new();
    public readonly List<BackgroundColumnSpec> BackgroundColumns = new();
    public readonly List<BackgroundBalustradeSpec> BackgroundBalustrades = new();
    public readonly List<Point> WindowGlowPoints = new();
    public readonly List<(Point StartTile, Point EndTile, float SagPx)> VfxChainAnchors = new();
    public bool HasCustomHub { get; set; }
    public bool IsVerticalGateSeal { get; set; }
    public Rectangle CustomHubBounds { get; set; }
    public Point HubEvacuatePortalTile { get; set; }
    public Point HubAscendPortalTile { get; set; }
    public string ActiveVfxPresetId { get; set; } = string.Empty;
    public List<Point> VfxCrystalAnchors { get; } = new();
    public List<Point> VfxPentagramAnchors { get; } = new();
    public List<Point> VfxRiftAnchors { get; } = new();
    public int FloorIndex { get; set; }
    // На клиенте профиль доступен по тому же индексу, отдельный пакет не нужен.
    internal bool UsesBayGrid => TowerFloorRegistry.GetOrDefault(FloorIndex).ArchetypeId
        is "DomedGalleryEast" or "GrandTerracedNave";
    public Rectangle TileBounds { get; set; }
    public int WalkableFloorY { get; set; }
    public int MinSpawnTileY { get; set; }
    public int MaxSpawnTileY { get; set; }
    public Point EntryTile { get; set; }
    public Point ExitGateTile { get; set; }
    public Point HubSpawnTile { get; set; }
    public Point? SanctumAltarTile { get; set; }
    public List<Point> ChestTiles { get; } = new();
    public List<Point> SpawnAnchors { get; } = new();
    public List<Point> HazardObelisks { get; } = new();
    public List<Point> StainedGlassHighlights { get; } = new();
}
