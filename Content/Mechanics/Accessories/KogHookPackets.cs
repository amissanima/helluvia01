#nullable enable
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Accessories;

internal static class KogHookPackets
{
    internal static void SendState(int playerWhoAmI, KogHookState state, Vector2 hookPos, Vector2 hookDir, int ignoreClient = -1)
    {
        ModPacket packet = ModContent.GetInstance<global::helluvia01.helluvia01>().GetPacket();
        packet.Write((byte)ModPacketType.KogHook);
        packet.Write((byte)playerWhoAmI);
        packet.Write((byte)state);
        packet.WriteVector2(hookPos);
        packet.WriteVector2(hookDir);
        packet.Send(toClient: -1, ignoreClient: ignoreClient);
    }

    internal static void Receive(BinaryReader reader, int sender)
    {
        byte playerIdx = reader.ReadByte();
        KogHookState state = (KogHookState)reader.ReadByte();
        Vector2 hookPos = reader.ReadVector2();
        Vector2 hookDir = reader.ReadVector2();

        if (Main.netMode == NetmodeID.Server)
        {
            if ((uint)sender >= Main.maxPlayers)
                return;

            // Сервер доверяет только индексу отправителя и ретранслирует остальным клиентам.
            SendState(sender, state, hookPos, hookDir, ignoreClient: sender);
            return;
        }

        if (playerIdx >= Main.maxPlayers || playerIdx == Main.myPlayer)
            return;

        Player target = Main.player[playerIdx];
        if (!target.active)
            return;

        target.GetModPlayer<KogHookPlayer>().ApplyRemoteState(state, hookPos, hookDir);
    }
}