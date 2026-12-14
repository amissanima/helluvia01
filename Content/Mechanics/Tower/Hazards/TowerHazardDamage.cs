#nullable enable
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;

namespace helluvia01.Content.Mechanics.Tower.Runtime;

internal static class TowerHazardDamage
{
    internal static void Apply(Player player, int damage, string message)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !player.active || player.dead || player.immune)
            return;

        var reason = PlayerDeathReason.ByCustomReason(NetworkText.FromLiteral(message));
        double dealt = player.Hurt(reason, damage, 0, out Player.HurtInfo info);
        if (Main.netMode == NetmodeID.Server && dealt > 0)
            NetMessage.SendPlayerHurt(player.whoAmI, info, -1);
    }
}
