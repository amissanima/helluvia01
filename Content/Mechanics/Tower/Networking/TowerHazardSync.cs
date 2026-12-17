#nullable enable
using System.IO;
using helluvia01.Content.Mechanics.Tower.Profiles;
using Microsoft.Xna.Framework;

namespace helluvia01.Content.Mechanics.Tower.Runtime;

// Clients interpolate these instances for rendering only. All rolls and damage stay on the server.
internal static class TowerHazardSync
{
    internal static void Write(BinaryWriter writer, TowerHazardState state)
    {
        writer.Write(checked((byte)state.Profiles.Count));
        foreach (var profile in state.Profiles)
            writer.Write(profile.Id);
        if (state.Profiles.Count == 0)
            return;

        writer.Write(state.FogIntensity);
        writer.Write(state.FogTierName);
        writer.Write(state.FogPrimaryColor.PackedValue);
        writer.Write(checked((byte)state.Seals.Count));
        foreach (var item in state.Seals)
        {
            writer.Write(item.WorldCenter.X);
            writer.Write(item.WorldCenter.Y);
            writer.Write(item.RemainingTicks);
            writer.Write(item.MaxTicks);
            writer.Write(item.RadiusPx);
            writer.Write(item.DamagePercent);
            writer.Write(item.PrimaryColor.PackedValue);
            writer.Write(item.AccentColor.PackedValue);
            writer.Write(item.CoreColor.PackedValue);
        }
        writer.Write(checked((byte)state.Blades.Count));
        foreach (var item in state.Blades)
        {
            writer.Write(item.WorldPos.X);
            writer.Write(item.WorldPos.Y);
            writer.Write(item.Velocity.X);
            writer.Write(item.Velocity.Y);
            writer.Write(item.OrbitAngle);
            writer.Write(item.BladeRotation);
            writer.Write((byte)item.State);
            writer.Write(item.StateTimer);
            writer.Write(item.TelegraphTicks);
            writer.Write(item.RadiusPx);
            writer.Write(item.DashDir.X);
            writer.Write(item.DashDir.Y);
            writer.Write(item.DamagePercent);
            writer.Write(item.PrimaryColor.PackedValue);
            writer.Write(item.AccentColor.PackedValue);
            writer.Write(item.CoreColor.PackedValue);
        }
        writer.Write(checked((byte)state.Rays.Count));
        foreach (var item in state.Rays)
        {
            writer.Write(item.OriginWorld.X);
            writer.Write(item.OriginWorld.Y);
            writer.Write(item.EndWorld.X);
            writer.Write(item.EndWorld.Y);
            writer.Write(item.RemainingTicks);
            writer.Write(item.TelegraphTicks);
            writer.Write(item.FireTicks);
            writer.Write(item.HalfWidthPx);
            writer.Write(item.DamagePercent);
            writer.Write(item.PrimaryColor.PackedValue);
            writer.Write(item.AccentColor.PackedValue);
            writer.Write(item.CoreColor.PackedValue);
        }
        writer.Write(checked((byte)state.Wells.Count));
        foreach (var item in state.Wells)
        {
            writer.Write(item.WorldCenter.X);
            writer.Write(item.WorldCenter.Y);
            writer.Write(item.RemainingTicks);
            writer.Write(item.RadiusPx);
            writer.Write(item.DamagePercent);
            writer.Write(item.PrimaryColor.PackedValue);
            writer.Write(item.AccentColor.PackedValue);
        }
    }

    internal static void Read(BinaryReader reader, TowerHazardState state)
    {
        state.Reset();
        int count = reader.ReadByte();
        if (count == 0)
            return;
        for (int i = 0; i < count; i++)
        {
            if (TowerHazardRegistry.TryGet(reader.ReadString(), out var profile) && profile != null)
                state.Profiles.Add(profile);
        }

        state.FogIntensity = reader.ReadSingle();
        state.FogTierName = reader.ReadString();
        state.FogPrimaryColor = new Color { PackedValue = reader.ReadUInt32() };
        count = reader.ReadByte();
        for (int i = 0; i < count; i++)
        {
            state.Seals.Add(new DetonatingSealHazard
            {
                WorldCenter = new Vector2(reader.ReadSingle(), reader.ReadSingle()),
                RemainingTicks = reader.ReadInt32(),
                MaxTicks = reader.ReadInt32(),
                RadiusPx = reader.ReadSingle(),
                DamagePercent = reader.ReadSingle(),
                PrimaryColor = new Color { PackedValue = reader.ReadUInt32() },
                AccentColor = new Color { PackedValue = reader.ReadUInt32() },
                CoreColor = new Color { PackedValue = reader.ReadUInt32() },
            });
        }
        count = reader.ReadByte();
        for (int i = 0; i < count; i++)
        {
            state.Blades.Add(new PhantomBladeHazard
            {
                WorldPos = new Vector2(reader.ReadSingle(), reader.ReadSingle()),
                Velocity = new Vector2(reader.ReadSingle(), reader.ReadSingle()),
                OrbitAngle = reader.ReadSingle(),
                BladeRotation = reader.ReadSingle(),
                State = (BladePhase)reader.ReadByte(),
                StateTimer = reader.ReadInt32(),
                TelegraphTicks = reader.ReadInt32(),
                RadiusPx = reader.ReadSingle(),
                DashDir = new Vector2(reader.ReadSingle(), reader.ReadSingle()),
                DamagePercent = reader.ReadSingle(),
                PrimaryColor = new Color { PackedValue = reader.ReadUInt32() },
                AccentColor = new Color { PackedValue = reader.ReadUInt32() },
                CoreColor = new Color { PackedValue = reader.ReadUInt32() },
            });
        }
        count = reader.ReadByte();
        for (int i = 0; i < count; i++)
        {
            state.Rays.Add(new JudgementRayHazard
            {
                OriginWorld = new Vector2(reader.ReadSingle(), reader.ReadSingle()),
                EndWorld = new Vector2(reader.ReadSingle(), reader.ReadSingle()),
                RemainingTicks = reader.ReadInt32(),
                TelegraphTicks = reader.ReadInt32(),
                FireTicks = reader.ReadInt32(),
                HalfWidthPx = reader.ReadSingle(),
                DamagePercent = reader.ReadSingle(),
                PrimaryColor = new Color { PackedValue = reader.ReadUInt32() },
                AccentColor = new Color { PackedValue = reader.ReadUInt32() },
                CoreColor = new Color { PackedValue = reader.ReadUInt32() },
            });
        }
        count = reader.ReadByte();
        for (int i = 0; i < count; i++)
        {
            state.Wells.Add(new GravityWellHazard
            {
                WorldCenter = new Vector2(reader.ReadSingle(), reader.ReadSingle()),
                RemainingTicks = reader.ReadInt32(),
                RadiusPx = reader.ReadSingle(),
                DamagePercent = reader.ReadSingle(),
                PrimaryColor = new Color { PackedValue = reader.ReadUInt32() },
                AccentColor = new Color { PackedValue = reader.ReadUInt32() },
            });
        }
    }
}
