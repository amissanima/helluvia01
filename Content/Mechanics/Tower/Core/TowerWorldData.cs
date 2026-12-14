#nullable enable
using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria.ModLoader.IO;

namespace helluvia01.Content.Mechanics.Tower.Runtime;

internal sealed record TowerWorldData(
    Rectangle Bounds, Point Entrance, Point Summit, Point[] CrystalAnchors)
{
    internal static readonly TowerWorldData Empty = new(Rectangle.Empty, Point.Zero, Point.Zero, Array.Empty<Point>());

    internal void Save(TagCompound tag)
    {
        tag["HasTower"] = !Bounds.IsEmpty;
        if (Bounds.IsEmpty)
            return;

        tag["Monument"] = new[] { Bounds.X, Bounds.Y, Bounds.Width, Bounds.Height };
        tag["Entrance"] = new[] { Entrance.X, Entrance.Y };
        tag["Summit"] = new[] { Summit.X, Summit.Y };

        int[] flatAnchors = new int[CrystalAnchors.Length * 2];
        for (int i = 0; i < CrystalAnchors.Length; i++)
        {
            flatAnchors[i * 2] = CrystalAnchors[i].X;
            flatAnchors[i * 2 + 1] = CrystalAnchors[i].Y;
        }
        tag["CrystalAnchors"] = flatAnchors;
    }

    internal static TowerWorldData Load(TagCompound tag)
    {
        if (!tag.GetBool("HasTower"))
            return Empty;

        int[] m = tag.GetIntArray("Monument");
        int[] entrance = tag.GetIntArray("Entrance");
        if (m.Length < 4 || entrance.Length < 2)
            return Empty;

        int[] summit = tag.ContainsKey("Summit") ? tag.GetIntArray("Summit") : Array.Empty<int>();
        int[] flat = tag.ContainsKey("CrystalAnchors") ? tag.GetIntArray("CrystalAnchors") : Array.Empty<int>();
        Point[] anchors = new Point[flat.Length / 2];
        for (int i = 0; i < anchors.Length; i++)
            anchors[i] = new Point(flat[i * 2], flat[i * 2 + 1]);

        return new TowerWorldData(
            new Rectangle(m[0], m[1], m[2], m[3]),
            new Point(entrance[0], entrance[1]),
            summit.Length >= 2 ? new Point(summit[0], summit[1]) : Point.Zero,
            anchors);
    }

    internal void Write(BinaryWriter writer)
    {
        writer.Write(!Bounds.IsEmpty);
        if (!Bounds.IsEmpty)
        {
            writer.Write(Bounds.X);
            writer.Write(Bounds.Y);
            writer.Write(Bounds.Width);
            writer.Write(Bounds.Height);
            writer.Write(Entrance.X);
            writer.Write(Entrance.Y);
            writer.Write(Summit.X);
            writer.Write(Summit.Y);
            writer.Write(CrystalAnchors.Length);
            for (int i = 0; i < CrystalAnchors.Length; i++)
            {
                writer.Write(CrystalAnchors[i].X);
                writer.Write(CrystalAnchors[i].Y);
            }
        }
    }

    internal static TowerWorldData Read(BinaryReader reader)
    {
        if (!reader.ReadBoolean())
            return Empty;

        Rectangle bounds = new(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
        Point entrance = new(reader.ReadInt32(), reader.ReadInt32());
        Point summit = new(reader.ReadInt32(), reader.ReadInt32());
        Point[] anchors = new Point[reader.ReadInt32()];
        for (int i = 0; i < anchors.Length; i++)
            anchors[i] = new Point(reader.ReadInt32(), reader.ReadInt32());

        return new TowerWorldData(bounds, entrance, summit, anchors);
    }
}
