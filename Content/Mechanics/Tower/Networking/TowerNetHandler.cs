#nullable enable
using System;
using System.IO;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Tower.Runtime;

public static class TowerNetHandler
{
    private enum Kind : byte
    {
        SyncRunState = 1,
        RequestEnterTower = 2,
        RequestAdvanceNextFloor = 3,
        RequestEvacuateTower = 4,
        RequestOpenChest = 5,
        RequestTriggerSanctum = 6,
        ExitTower = 7
    }

    private static ModPacket Begin(Kind kind)
    {
        ModPacket packet = ModContent.GetInstance<global::helluvia01.helluvia01>().GetPacket();
        packet.Write((byte)ModPacketType.Tower);
        packet.Write((byte)kind);
        return packet;
    }

    public static void SyncTowerState(bool includeLayout = false)
    {
        if (Main.netMode != NetmodeID.Server)
            return;

        ModPacket packet = Begin(Kind.SyncRunState);
        var run = TowerRunSystem.Run;
        TowerStateSnapshot.Write(packet, run, includeLayout);
        packet.Send();
        run.Floor.LastSentCount = run.Floor.Enemies.Count;
        run.Floor.Hazards.Dirty = false;
    }

    internal static void SendExit(bool overdue)
    {
        ModPacket packet = Begin(Kind.ExitTower);
        packet.Write(overdue);
        packet.Send();
    }

    internal static void SyncSubworldTilesToClients()
    {
        if (Main.netMode != NetmodeID.Server)
            return;

        const int chunk = 32;
        for (int y = 10; y < Main.maxTilesY - 10; y += chunk)
        {
            for (int x = 10; x < Main.maxTilesX - 10; x += chunk)
            {
                int w = Math.Min(chunk, Main.maxTilesX - 10 - x);
                int h = Math.Min(chunk, Main.maxTilesY - 10 - y);
                NetMessage.SendTileSquare(-1, x, y, w, h);
            }
        }
    }

    public static void RequestEnterTower(int whoAmI) => Request(Kind.RequestEnterTower, whoAmI);
    public static void RequestAdvanceNextFloor(int whoAmI) => Request(Kind.RequestAdvanceNextFloor, whoAmI);
    public static void RequestEvacuateTower(int whoAmI) => Request(Kind.RequestEvacuateTower, whoAmI);

    public static void RequestOpenTowerChest(int tileX, int tileY, int whoAmI) =>
        Request(Kind.RequestOpenChest, whoAmI, tileX, tileY);

    public static void RequestTriggerSanctum(int tileX, int tileY, int whoAmI) =>
        Request(Kind.RequestTriggerSanctum, whoAmI, tileX, tileY);

    private static bool HasCoordinates(Kind kind) =>
        kind is Kind.RequestOpenChest or Kind.RequestTriggerSanctum;

    private static void Request(Kind kind, int whoAmI, int x = 0, int y = 0)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            Dispatch(kind, whoAmI, x, y);
            return;
        }

        ModPacket packet = Begin(kind);
        if (kind != Kind.RequestEnterTower)
            packet.Write(TowerRunSystem.Run.Floor.Revision);
        if (HasCoordinates(kind))
        {
            packet.Write(x);
            packet.Write(y);
        }
        packet.Send();
    }

    private static void Dispatch(Kind kind, int sender, int x, int y)
    {
        if ((uint)sender >= Main.maxPlayers)
            return;

        Player player = Main.player[sender];
        if (!player.active || player.dead)
            return;

        switch (kind)
        {
            case Kind.RequestEnterTower:
                TowerRunSystem.EnterTowerFromEntrance(player);
                break;
            case Kind.RequestAdvanceNextFloor:
                TowerRunSystem.AdvanceToNextFloor(player);
                break;
            case Kind.RequestEvacuateTower:
                TowerRunSystem.EvacuatePlayerToEntrance(player);
                break;
            case Kind.RequestOpenChest:
                TowerRunSystem.TryOpenChestServer(x, y, sender);
                break;
            case Kind.RequestTriggerSanctum:
                TowerRunSystem.TryTriggerSanctumServer(x, y, sender);
                break;
        }
    }

    internal static void Receive(BinaryReader reader, int sender)
    {
        if (reader.BaseStream.Position >= reader.BaseStream.Length)
            return;

        Kind kind = (Kind)reader.ReadByte();
        if (Main.netMode == NetmodeID.Server)
        {
            if (kind < Kind.RequestEnterTower || kind > Kind.RequestTriggerSanctum)
                return;
            // MessageBuffer may wrap the entire receive buffer, not just this packet.
            // Consume coordinate fields even when rejecting a delayed request.
            bool hasTile = HasCoordinates(kind);
            int expected = kind == Kind.RequestEnterTower ? 0 : hasTile ? 12 : 4;
            if (reader.BaseStream.Length - reader.BaseStream.Position < expected)
                return;
            int revision = expected > 0 ? reader.ReadInt32() : 0;
            int x = hasTile ? reader.ReadInt32() : 0;
            int y = hasTile ? reader.ReadInt32() : 0;
            if (expected == 0 || revision == TowerRunSystem.Run.Floor.Revision)
                Dispatch(kind, sender, x, y);
            return;
        }

        if (Main.netMode != NetmodeID.MultiplayerClient)
            return;

        if (kind == Kind.ExitTower)
        {
            TowerTransitionController.ExitLocal(reader.ReadBoolean());
            return;
        }

        if (kind == Kind.SyncRunState)
        {
            TowerRunState run = TowerRunSystem.Run;
            TowerStateSnapshot.Read(reader, run);
            TowerRunSystem.UpdateGate();
        }
    }
}
