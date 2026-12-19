using System;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.TinkerWands.Engine;

namespace helluvia01.Content.Mechanics.TinkerWands.Players;

public sealed class WandGearPlayer : ModPlayer
{
    internal bool Ordered, Fuse, Lens, Converter;

    public override void ResetEffects() => Ordered = Fuse = Lens = Converter = false;

    internal static WandGearStats Resolve(Player player)
    {
        var gear = player.GetModPlayer<WandGearPlayer>();
        return new(gear.Ordered, gear.Fuse, gear.Lens, gear.Converter,
            gear.Converter ? Math.Min(player.statMana, WandGearStats.ConversionCost) : 0);
    }

    // The cast owner calls this once after a committed compile. Do not ask the mana-flower
    // path to find or consume potions, and do not consult vanilla mana cost reductions.
    internal static void PayConversion(Player player, int cost)
    {
        if (cost <= 0 || player.whoAmI != Main.myPlayer || Main.netMode == NetmodeID.Server)
            return;
        player.statMana -= cost;
        player.manaRegenDelay = Math.Max(60, player.manaRegenDelay);
        if (Main.netMode == NetmodeID.MultiplayerClient)
            NetMessage.SendData(MessageID.PlayerMana, number: player.whoAmI);
    }
}
