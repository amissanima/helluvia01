using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Mechanics;

// Combat messages only reproduce visual events on peers.
internal static class MeleeHitEffects
{
    internal const byte Hotbar = 32, Critical = 33, Defeat = 34, Hit = 35;

    private static ModPacket Begin(byte kind, int player)
    {
        ModPacket packet = ModContent.GetInstance<global::helluvia01.helluvia01>().GetPacket();
        packet.Write(kind);
        packet.Write((byte)player);
        return packet;
    }

    internal static void SendHotbar(int player, int value, int to, int except)
    {
        ModPacket packet = Begin(Hotbar, player);
        packet.Write(value);
        packet.Send(to, except);
    }

    private static void SendEffect(byte kind, int owner, Vector2 position, int bladeType, int except = -1)
    {
        ModPacket packet = Begin(kind, owner);
        packet.Write(bladeType);
        packet.WriteVector2(position);
        packet.Send(-1, except);
    }

    internal static void OnHit(Projectile projectile, NPC target, NPC.HitInfo hit, int bladeType)
    {
        Main.player[projectile.owner].GetModPlayer<MeleeComboPlayer>().RegisterAwakeningHit(bladeType);
        if (projectile.owner != Main.myPlayer || Main.dedServ)
            return;
        var profile = MeleeWeaponProfile.For(bladeType);
        if (profile == null) return;
        using var style = BladeParticles.Use(profile.Particles);
        Vector2 point = Vector2.Clamp(projectile.Center, target.Hitbox.TopLeft(), target.Hitbox.BottomRight());
        bool crit = hit.Crit && profile.Critical != null &&
            Main.player[projectile.owner].GetModPlayer<MeleeVisualPlayer>().TryShowCritical(bladeType, profile);
        var effect = crit ? profile.Critical : profile.Hit;
        effect?.Invoke(point);
        bool broadcast = profile.BroadcastHits == true && Main.netMode == NetmodeID.MultiplayerClient;
        if (effect != null && broadcast)
            SendEffect(crit ? Critical : Hit, projectile.owner, point, bladeType);
        NPC victim = target.realLife >= 0 ? Main.npc[target.realLife] : target;
        if (profile.Defeat != null && victim.life <= 0 && !victim.friendly && victim.lifeMax > 1)
        {
            profile.Defeat(victim.Center);
            if (broadcast) SendEffect(Defeat, projectile.owner, victim.Center, bladeType);
        }
    }

    internal static void Receive(byte kind, BinaryReader reader, int from)
    {
        int index = reader.ReadByte();
        bool server = Main.netMode == NetmodeID.Server;
        if (index >= Main.maxPlayers || (server && index != from))
            return;
        MeleeVisualPlayer player = Main.player[index].GetModPlayer<MeleeVisualPlayer>();
        if (kind == Hotbar)
        {
            int type = reader.ReadInt32();
            if (type != 0 && MeleeWeaponProfile.For(type) == null) return;
            player.HotbarBlade = type;
            if (server)
                SendHotbar(index, player.HotbarBlade, -1, from);
            return;
        }

        int bladeType = reader.ReadInt32();
        var profile = MeleeWeaponProfile.For(bladeType);
        if (profile?.BroadcastHits != true) return;
        var effect = kind == Defeat ? profile.Defeat : kind == Critical ? profile.Critical : profile.Hit;
        if (effect == null) return;
        Vector2 point = reader.ReadVector2();
        if (!float.IsFinite(point.X) || !float.IsFinite(point.Y) ||
            !WorldGen.InWorld((int)(point.X / 16f), (int)(point.Y / 16f)) || !Main.player[index].active)
            return;
        if (server)
        {
            if (kind != Critical || player.TryShowCritical(bladeType, profile))
                SendEffect(kind, index, point, bladeType, from);
        }
        else
        {
            using var style = BladeParticles.Use(profile.Particles);
            effect(point);
        }
    }
}
