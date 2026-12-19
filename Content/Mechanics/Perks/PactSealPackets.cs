#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks;

internal static class PactSealPackets
{
    private enum Kind : byte { Character, Stacks, Toggle, State, Selection, InkPool }

    internal const int MaxIdLength = 160;
    // Bounds worst-case UTF-8 payload comfortably below tML's packet size limit.
    private const int MaxPerks = 96;

    private static ModPacket Begin(Kind kind)
    {
        ModPacket packet = ModContent.GetInstance<global::helluvia01.helluvia01>().GetPacket();
        packet.Write((byte)ModPacketType.PactSeal);
        packet.Write((byte)kind);
        return packet;
    }

    internal static void SendCharacter(PactSealPlayer seal)
    {
        var packet = Begin(Kind.Character);
        WriteStacks(packet, seal);
        packet.Write(seal.SealedPactId);
        packet.Send();
    }

    internal static void SendUpdatedStacks(PactSealPlayer seal)
    {
        var packet = Begin(Kind.Stacks);
        WriteStacks(packet, seal);
        packet.Send();
    }

    internal static void SendToggle(string id)
    {
        var packet = Begin(Kind.Toggle);
        packet.Write(id);
        packet.Send();
    }

    internal static void SendInkPool()
    {
        var packet = Begin(Kind.InkPool);
        InkPoolState.WriteState(packet);
        packet.Send();
    }

    internal static void SendState(PactSealPlayer seal, int to = -1, int ignore = -1)
    {
        var packet = Begin(Kind.State);
        packet.Write((byte)seal.Player.whoAmI);
        WriteStacks(packet, seal);
        packet.Write(seal.SealedPactId);
        packet.Send(to, ignore);
    }

    private static void SendSelection(PactSealPlayer seal, int to = -1)
    {
        var packet = Begin(Kind.Selection);
        packet.Write((byte)seal.Player.whoAmI);
        packet.Write(seal.SealedPactId);
        packet.Send(to);
    }

    private static void WriteStacks(BinaryWriter writer, PactSealPlayer seal)
    {
        string selected = seal.SealedPactId;
        var entries = seal.Player.GetModPlayer<PerkPlayer>().ActiveStacks
            .Where(pair => pair.Key.Length is > 0 and <= MaxIdLength && pair.Value > 0 && PerkRegistry.TryGet(pair.Key, out _))
            .OrderBy(pair => pair.Key == selected ? 0 : 1)
            .ThenBy(pair => pair.Key, StringComparer.Ordinal)
            .Take(MaxPerks)
            .ToArray();
        writer.Write((byte)entries.Length);
        foreach (var pair in entries)
        {
            writer.Write(pair.Key);
            writer.Write(pair.Value);
        }
    }

    private static Dictionary<string, int> ReadStacks(BinaryReader reader)
    {
        int count = reader.ReadByte();
        if (count > MaxPerks)
            throw new InvalidDataException("Too many pact entries.");

        var entries = new Dictionary<string, int>(count, StringComparer.Ordinal);
        for (int i = 0; i < count; i++)
        {
            string id = ReadId(reader);
            int rank = reader.ReadInt32();
            if (rank > 0 && PerkRegistry.TryGet(id, out var perk) && perk is { MaxStacks: > 0 })
                entries.TryAdd(id, Math.Min(rank, perk.MaxStacks));
        }
        return entries;
    }

    private static string ReadId(BinaryReader reader)
    {
        string id = reader.ReadString();
        if (id.Length > MaxIdLength)
            throw new InvalidDataException("Pact ID exceeds the protocol length limit.");
        return id;
    }

    internal static void Receive(BinaryReader reader, int sender)
    {
        try
        {
            Kind kind = (Kind)reader.ReadByte();
            if (Main.netMode == NetmodeID.Server)
                ReceiveOnServer(kind, reader, sender);
            else if (Main.netMode == NetmodeID.MultiplayerClient)
                ReceiveOnClient(kind, reader);
        }
        catch (Exception ex) when (ex is IOException or FormatException or InvalidDataException)
        {
            // Ignore malformed payloads without partially applying their state.
        }
    }

    private static void ReceiveOnServer(Kind kind, BinaryReader reader, int sender)
    {
        if ((uint)sender >= Main.maxPlayers || Netplay.Clients[sender].State < 1)
            return;

        Player player = Main.player[sender]; // Client payloads never contain a target player index.
        var seal = player.GetModPlayer<PactSealPlayer>();
        var perks = player.GetModPlayer<PerkPlayer>();
        switch (kind)
        {
            case Kind.Character when !seal.ReceivedCharacter:
                var first = ReadStacks(reader);
                string savedSelection = ReadId(reader);
                perks.ApplySyncedStacks(first);
                seal.ApplySelection(savedSelection);
                seal.ReceivedCharacter = true;
                SendState(seal, ignore: sender);
                break;

            case Kind.Stacks when seal.ReceivedCharacter && player.active:
                perks.ApplySyncedStacks(ReadStacks(reader));
                seal.OnStacksChanged();
                break;

            case Kind.Toggle when seal.ReceivedCharacter && player.active:
                bool changed = seal.TryToggle(ReadId(reader));
                SendSelection(seal, changed ? -1 : sender);
                break;
        }
    }

    private static void ReceiveOnClient(Kind kind, BinaryReader reader)
    {
        if (kind == Kind.InkPool)
        {
            InkPoolState.ReadState(reader);
            return;
        }

        if (kind is not (Kind.State or Kind.Selection))
            return;

        int index = reader.ReadByte();
        if (index >= Main.maxPlayers)
            return;

        var seal = Main.player[index].GetModPlayer<PactSealPlayer>();
        if (kind == Kind.Selection)
        {
            seal.ApplySelection(ReadId(reader));
            return;
        }

        if (index == Main.myPlayer)
            return; // Do not overwrite a local character's saves with an echoed/server-default snapshot.

        var snapshot = ReadStacks(reader);
        string selection = ReadId(reader);
        seal.Player.GetModPlayer<PerkPlayer>().ApplySyncedStacks(snapshot);
        seal.ApplySelection(selection);
    }
}