#nullable enable
using System.Collections.Generic;
using System.IO;
using helluvia01.Content.Mechanics.Tower.Archetypes;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;

namespace helluvia01.Content.Mechanics.Tower.Runtime;

// Tile sections don't carry the generated anchors used by portals and renderers.
// Send these only on floor changes and when a client joins. Never reroll geometry on clients.
internal static class TowerLayoutSync
{
    internal static void Write(BinaryWriter writer, TowerFloorLayoutData layout)
    {
        void PointAt(Point p)
        {
            writer.Write((short)p.X);
            writer.Write((short)p.Y);
        }
        void Bounds(Rectangle b)
        {
            PointAt(b.Location);
            PointAt(new Point(b.Width, b.Height));
        }
        void Points(List<Point> list)
        {
            writer.Write(checked((ushort)list.Count));
            foreach (var p in list)
                PointAt(p);
        }

        Bounds(layout.TileBounds);
        Bounds(layout.CustomHubBounds);
        writer.Write(layout.HasCustomHub);
        writer.Write(layout.IsVerticalGateSeal);
        writer.Write(layout.WalkableFloorY);
        writer.Write(layout.MinSpawnTileY);
        writer.Write(layout.MaxSpawnTileY);
        writer.Write(layout.ActiveVfxPresetId);
        PointAt(layout.EntryTile);
        PointAt(layout.ExitGateTile);
        PointAt(layout.HubSpawnTile);
        PointAt(layout.HubEvacuatePortalTile);
        PointAt(layout.HubAscendPortalTile);
        PointAt(layout.SanctumAltarTile ?? Point.Zero);
        Points(layout.HazardObelisks);
        Points(layout.ChestTiles);
        Points(layout.StainedGlassHighlights);
        Points(layout.WindowGlowPoints);
        Points(layout.VfxCrystalAnchors);
        Points(layout.VfxPentagramAnchors);
        Points(layout.VfxRiftAnchors);

        writer.Write(checked((ushort)layout.BackgroundColumns.Count));
        foreach (var c in layout.BackgroundColumns)
        {
            writer.Write(c.CenterX);
            writer.Write(c.TopTileY);
            writer.Write(c.BottomTileY);
            writer.Write(c.TileType);
            writer.Write(c.Columns);
            writer.Write(c.Rows);
        }
        writer.Write(checked((ushort)layout.BackgroundBalustrades.Count));
        foreach (var b in layout.BackgroundBalustrades)
        {
            writer.Write(b.LeftTileX);
            writer.Write(b.RightTileX);
            writer.Write(b.TopTileY);
            writer.Write(b.BottomTileY);
            writer.Write(b.TileType);
            writer.Write(b.Columns);
            writer.Write(b.Rows);
        }
        writer.Write(checked((ushort)layout.VfxChainAnchors.Count));
        foreach (var chain in layout.VfxChainAnchors)
        {
            PointAt(chain.StartTile);
            PointAt(chain.EndTile);
            writer.Write(chain.SagPx);
        }
        writer.Write(checked((ushort)layout.SolidMarginGlyphs.Count));
        foreach (var glyph in layout.SolidMarginGlyphs)
        {
            PointAt(glyph.TilePos);
            writer.Write(glyph.Variant);
            writer.Write(glyph.Scale);
            writer.Write(glyph.BaseRotation);
        }
    }

    internal static TowerFloorLayoutData Read(BinaryReader reader, int index)
    {
        Point PointAt() => new(reader.ReadInt16(), reader.ReadInt16());
        Rectangle Bounds() => new(reader.ReadInt16(), reader.ReadInt16(), reader.ReadInt16(), reader.ReadInt16());
        void Points(List<Point> list)
        {
            int count = reader.ReadUInt16();
            for (int i = 0; i < count; i++)
                list.Add(PointAt());
        }

        var layout = new TowerFloorLayoutData
        {
            FloorIndex = index,
            TileBounds = Bounds(),
            CustomHubBounds = Bounds(),
            HasCustomHub = reader.ReadBoolean(),
            IsVerticalGateSeal = reader.ReadBoolean(),
            WalkableFloorY = reader.ReadInt32(),
            MinSpawnTileY = reader.ReadInt32(),
            MaxSpawnTileY = reader.ReadInt32(),
            ActiveVfxPresetId = reader.ReadString(),
            EntryTile = PointAt(),
            ExitGateTile = PointAt(),
            HubSpawnTile = PointAt(),
            HubEvacuatePortalTile = PointAt(),
            HubAscendPortalTile = PointAt(),
        };
        Point altar = PointAt();
        if (altar != Point.Zero)
            layout.SanctumAltarTile = altar;
        Points(layout.HazardObelisks);
        Points(layout.ChestTiles);
        Points(layout.StainedGlassHighlights);
        Points(layout.WindowGlowPoints);
        Points(layout.VfxCrystalAnchors);
        Points(layout.VfxPentagramAnchors);
        Points(layout.VfxRiftAnchors);

        int columns = reader.ReadUInt16();
        for (int i = 0; i < columns; i++)
            layout.BackgroundColumns.Add(new BackgroundColumnSpec(reader.ReadInt32(), reader.ReadInt32(),
                reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32()));
        int rails = reader.ReadUInt16();
        for (int i = 0; i < rails; i++)
            layout.BackgroundBalustrades.Add(new BackgroundBalustradeSpec(reader.ReadInt32(), reader.ReadInt32(),
                reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32()));
        int chains = reader.ReadUInt16();
        for (int i = 0; i < chains; i++)
            layout.VfxChainAnchors.Add((PointAt(), PointAt(), reader.ReadSingle()));
        int glyphs = reader.ReadUInt16();
        for (int i = 0; i < glyphs; i++)
            layout.SolidMarginGlyphs.Add(new EffectDrawing.OccultGlyphAnchor(
                PointAt(), reader.ReadInt32(), reader.ReadSingle(), reader.ReadSingle()));
        return layout;
    }
}
