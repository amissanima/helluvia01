#nullable enable
using System.Collections.Generic;
using System.IO;
using helluvia01.Content.Mechanics.Tower.Sanctum;
using Microsoft.Xna.Framework;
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
        RequestTriggerSanctum = 6
    }

    private static ModPacket Begin(Kind kind)
    {
        ModPacket packet = ModContent.GetInstance<global::helluvia01.helluvia01>().GetPacket();
        packet.Write((byte)ModPacketType.Tower);
        packet.Write((byte)kind);
        return packet;
    }

    public static void SyncTowerState()
    {
        if (Main.netMode != NetmodeID.Server)
            return;

        ModPacket packet = Begin(Kind.SyncRunState);
        packet.Write(TowerRunSystem.IsRunActive);
        packet.Write(TowerRunSystem.CurrentFloorIndex);
        packet.Write(TowerRunSystem.RemainingFloorTicks);
        packet.Write(TowerRunSystem.MaxFloorTicks);
        packet.Write(TowerRunSystem.CurrentWave);
        packet.Write(TowerRunSystem.IsFloorCleared);

        IReadOnlyList<string> mods = TowerRunSystem.ActiveSanctumModifiers;
        packet.Write((byte)mods.Count);
        for (int i = 0; i < mods.Count; i++)
            packet.Write(mods[i]);

        packet.Send();
    }

    public static void RequestEnterTower(int whoAmI)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            TowerRunSystem.EnterTowerFromEntrance(Main.player[whoAmI]);
            return;
        }

        Begin(Kind.RequestEnterTower).Send();
    }

    public static void RequestAdvanceNextFloor(int whoAmI)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            TowerRunSystem.AdvanceToNextFloor(Main.player[whoAmI]);
            return;
        }

        Begin(Kind.RequestAdvanceNextFloor).Send();
    }

    public static void RequestEvacuateTower(int whoAmI)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            TowerRunSystem.EvacuatePlayerToEntrance(Main.player[whoAmI]);
            return;
        }

        Begin(Kind.RequestEvacuateTower).Send();
    }

    public static void RequestOpenTowerChest(int tileX, int tileY, int whoAmI)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            TowerRunSystem.TryOpenChestServer(tileX, tileY, whoAmI);
            return;
        }

        ModPacket packet = Begin(Kind.RequestOpenChest);
        packet.Write(tileX);
        packet.Write(tileY);
        packet.Send();
    }

    public static void RequestTriggerSanctum(int tileX, int tileY, int whoAmI)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            TowerRunSystem.TryTriggerSanctumServer(tileX, tileY, whoAmI);
            return;
        }

        ModPacket packet = Begin(Kind.RequestTriggerSanctum);
        packet.Write(tileX);
        packet.Write(tileY);
        packet.Send();
    }

    internal static void Receive(BinaryReader reader, int sender)
    {
        Kind kind = (Kind)reader.ReadByte();

        if (Main.netMode == NetmodeID.Server)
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
                {
                    int cx = reader.ReadInt32();
                    int cy = reader.ReadInt32();
                    TowerRunSystem.TryOpenChestServer(cx, cy, sender);
                    break;
                }

                case Kind.RequestTriggerSanctum:
                {
                    int sx = reader.ReadInt32();
                    int sy = reader.ReadInt32();
                    TowerRunSystem.TryTriggerSanctumServer(sx, sy, sender);
                    break;
                }
            }
            return;
        }

        if (Main.netMode != NetmodeID.MultiplayerClient)
            return;

        if (kind == Kind.SyncRunState)
        {
            bool active = reader.ReadBoolean();
            int floorIdx = reader.ReadInt32();
            int remTicks = reader.ReadInt32();
            int maxTicks = reader.ReadInt32();
            int wave = reader.ReadInt32();
            bool cleared = reader.ReadBoolean();

            byte modCount = reader.ReadByte();
            var syncedMods = new List<string>(modCount);
            for (int i = 0; i < modCount; i++)
                syncedMods.Add(reader.ReadString());

            TowerRunSystem.ApplyClientSyncState(active, floorIdx, remTicks, maxTicks, wave, cleared, syncedMods);
        }
    }
}