#nullable enable
using System.IO;

namespace helluvia01.Content.Mechanics.Tower.Runtime;

// Both the initial world sync and incremental updates carry the authoritative run state.
internal static class TowerStateSnapshot
{
    internal static void Write(BinaryWriter writer, TowerRunState run, bool includeLayout)
    {
        TowerFloorState floor = run.Floor;
        writer.Write(floor.Index);
        writer.Write(floor.Revision);
        writer.Write((byte)floor.Phase);
        writer.Write(floor.RemainingTicks);
        writer.Write(floor.MaxTicks);
        writer.Write(floor.ElapsedTicks);
        writer.Write(floor.Wave);
        writer.Write(floor.TotalWaves);
        writer.Write(floor.Enemies.Count);
        writer.Write(run.DifficultyId);
        writer.Write((ushort)run.Modifiers.Count);
        foreach (string modifier in run.Modifiers)
            writer.Write(modifier);
        TowerHazardSync.Write(writer, floor.Hazards);
        writer.Write(includeLayout && floor.Layout != null);
        if (includeLayout && floor.Layout != null)
            TowerLayoutSync.Write(writer, floor.Layout);
    }

    internal static void Read(BinaryReader reader, TowerRunState run)
    {
        int index = reader.ReadInt32();
        int revision = reader.ReadInt32();
        if (run.Floor.Index != index || run.Floor.Revision != revision)
            run.Floor = new TowerFloorState(index) { Revision = revision };

        TowerFloorState floor = run.Floor;
        floor.Phase = (TowerFloorPhase)reader.ReadByte();
        floor.RemainingTicks = reader.ReadInt32();
        floor.MaxTicks = reader.ReadInt32();
        floor.ElapsedTicks = reader.ReadInt32();
        floor.Wave = reader.ReadInt32();
        floor.SyncedTotalWaves = reader.ReadInt32();
        floor.SyncedEnemyCount = reader.ReadInt32();
        run.DifficultyId = reader.ReadString();
        run.Modifiers.Clear();
        int count = reader.ReadUInt16();
        for (int i = 0; i < count; i++)
            run.GrantModifier(reader.ReadString());
        TowerHazardSync.Read(reader, floor.Hazards);
        if (reader.ReadBoolean())
            floor.Layout = TowerLayoutSync.Read(reader, index);
    }
}
