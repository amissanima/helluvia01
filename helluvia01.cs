using Microsoft.Xna.Framework;
using System.IO;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria;
using helluvia01.Content.Items;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Mechanics.Perks;
using helluvia01.Content.Mechanics.Tower.Runtime;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles;
using helluvia01.Content.Mechanics.Righteousness;
using helluvia01.Content.Mechanics.Accessories;

namespace helluvia01
{
    internal enum ModPacketType : byte
    {
        MeleeHit = 1,
        Shot = 2,
        Deadeye = 3,
        Witness = 4,
        Tower = 5,
        PactSeal = 6,
        MinaDash = 7,
        MinaRefugeHit = 8,
        MinaCommittedPalm = 9,
        MinaPalmLaunch = 10,
        Righteousness = 11,
        AzureAmbush = 12,
        KogHook = 13
    }

    public class helluvia01 : Mod
    {
        // Optional bridge for movement mods without an observable dash state.
        public override object Call(params object[] args)
        {
            if (args.Length == 2 && args[0] is "MinaDashStarted" && args[1] is Player p)
            {
                if (!Main.dedServ && p.whoAmI == Main.myPlayer)
                    p.GetModPlayer<global::helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss.MinaDashPlayer>().ReportDash();
                return true;
            }
            return base.Call(args);
        }

        public override void Unload() => PerkStatPipeline.ClearProviders();

        public override ReLogic.Content.Sources.IContentSource CreateDefaultContentSource()
        {
            var source = base.CreateDefaultContentSource();
            return Main.dedServ ? source : new PremultipliedContentSource(source);
        }

        public override void HandlePacket(BinaryReader reader, int whoAmI)
        {
            ModPacketType packetType = (ModPacketType)reader.ReadByte();
            switch (packetType)
            {
                case ModPacketType.MinaDash:
                    global::helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss.MinaDashPlayer.Receive(reader, whoAmI);
                    break;
                case ModPacketType.MinaRefugeHit:
                    global::helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss.MinaRefugeHitPlayer.Receive(reader);
                    break;
                case ModPacketType.MinaCommittedPalm:
                    global::helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss.MinaCommittedPalmPlayer.Receive(reader, launch: false);
                    break;
                case ModPacketType.MinaPalmLaunch:
                    global::helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss.MinaCommittedPalmPlayer.Receive(reader, launch: true);
                    break;
                case ModPacketType.Witness:
                    if (Main.netMode == NetmodeID.Server)
                    {
                        var owner = Main.player[whoAmI];
                        bool earned = reader.ReadBoolean();
                        var state = owner.GetModPlayer<WitnessPlayer>();
                        if (owner.active && !owner.dead && owner.HeldItem.ModItem is TheLastWitness && state.CanToggle)
                            state.Toggle(earned);
                        state.SyncPlayer(-1, -1, false);
                    }
                    else
                    {
                        Main.player[reader.ReadByte()].GetModPlayer<WitnessPlayer>().ReadState(reader);
                    }
                    break;

                case ModPacketType.MeleeHit:
                    byte meleeKind = reader.ReadByte();
                    MeleeHitEffects.Receive(meleeKind, reader, whoAmI);
                    break;

                case ModPacketType.Shot:
                    byte shotKind = reader.ReadByte();
                    ShotPackets.Receive(shotKind, reader, whoAmI);
                    break;

                case ModPacketType.Deadeye:
                    DeadeyeNetHandler.HandlePacket(reader);
                    break;

                case ModPacketType.Tower:   
                    TowerNetHandler.Receive(reader, whoAmI);
                    break;

                case ModPacketType.PactSeal:
                    PactSealPackets.Receive(reader, whoAmI);
                    break;
                    
                case ModPacketType.Righteousness:
                    RighteousnessPackets.Receive(reader, whoAmI);
                    break;
                    
                case ModPacketType.AzureAmbush:
                    AzureAmbushPackets.Receive(reader);
                    break;

                case ModPacketType.KogHook:
                    KogHookPackets.Receive(reader, whoAmI);
                    break;
            }
        }
    }

    internal static class ShotPackets
    {
        private enum Kind : byte { Query, Request, State, Shot, Ready }

        private static ModPacket Begin(Kind kind)
        {
            ModPacket packet = ModContent.GetInstance<global::helluvia01.helluvia01>().GetPacket();
            packet.Write((byte)ModPacketType.Shot);
            packet.Write((byte)kind);
            return packet;
        }

        internal static void Query() => Begin(Kind.Query).Send();

        internal static void Request(ulong sequence, Vector2 direction)
        {
            ModPacket packet = Begin(Kind.Request);
            packet.Write(sequence);
            packet.WriteVector2(direction);
            packet.Send();
        }

        private static void SendState(Player player)
        {
            ModPacket packet = Begin(Kind.State);
            packet.Write((ushort)ShotSession.Remaining(player));
            packet.Send(player.whoAmI);
        }

        internal static void BroadcastShot(int shooter, Vector2 muzzle, Vector2 direction)
        {
            ModPacket packet = Begin(Kind.Shot);
            packet.Write((byte)shooter);
            packet.WriteVector2(muzzle);
            packet.WriteVector2(direction);
            packet.Send();
        }

        internal static void SendReady(int target) => Begin(Kind.Ready).Send(target);

        internal static void Receive(byte message, BinaryReader reader, int sender)
        {
            Kind kind = (Kind)message;
            if (Main.netMode == NetmodeID.Server)
            {
                if ((uint)sender >= Main.maxPlayers)
                    return;

                Player player = Main.player[sender];
                if (kind == Kind.Query)
                    SendState(player);
                else if (kind == Kind.Request)
                {
                    ulong sequence = reader.ReadUInt64();
                    Vector2 aim = reader.ReadVector2();
                    if (!player.GetModPlayer<ShotPlayer>().AcceptSequence(sequence))
                        return;

                    if (!ShotSession.TryNormalize(aim, out Vector2 direction) ||
                        !ShotSession.TryFire(player, direction, 0, 0f))
                        SendState(player);
                }
                return;
            }

            if (Main.netMode != NetmodeID.MultiplayerClient)
                return;

            ShotPlayer local = Main.LocalPlayer.GetModPlayer<ShotPlayer>();
            switch (kind)
            {
                case Kind.State:
                    local.Waiting = reader.ReadUInt16() != 0;
                    break;
                case Kind.Shot:
                    int shooter = reader.ReadByte();
                    Vector2 muzzle = reader.ReadVector2();
                    Vector2 direction = reader.ReadVector2();
                    if (shooter >= Main.maxPlayers)
                        return;
                    if (shooter == Main.myPlayer)
                        local.Waiting = true;
                    ShotEffects.OnShot(Main.player[shooter], muzzle, direction);
                    break;
                case Kind.Ready:
                    local.Waiting = false;
                    ShotEffects.OnReady(Main.LocalPlayer);
                    break;
            }
        }
    }
}