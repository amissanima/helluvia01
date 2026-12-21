using System.IO;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

public sealed class MinaRefugeHitPlayer : ModPlayer
{
    // All releases share the server's ordered connection, even with multiple wards.
    private static ulong _nextRelease;
    private ulong _lastRelease;

    internal static ulong NewRelease() => ++_nextRelease;
    public override void OnEnterWorld() => _lastRelease = 0;

    internal static void Receive(BinaryReader reader)
    {
        ulong release = reader.ReadUInt64();
        int boss = reader.ReadInt16();
        int damage = reader.ReadInt32();
        int direction = reader.ReadSByte();
        if (Main.netMode != NetmodeID.MultiplayerClient || (uint)boss >= Main.maxNPCs || damage <= 0 || direction is < -1 or > 1) return;
        Main.LocalPlayer.GetModPlayer<MinaRefugeHitPlayer>().Apply(release, boss, damage, direction);
    }

    internal void Apply(ulong release, int boss, int damage, int direction)
    {
        if (release <= _lastRelease) return;
        _lastRelease = release;
        if (Player.active && !Player.dead && !Player.creativeGodMode)
            Player.Hurt(PlayerDeathReason.ByNPC(boss), damage, direction, dodgeable: false);
    }
}
