#nullable enable
using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using helluvia01.Content.Items;
using helluvia01.Content.Mechanics.Righteousness;

namespace helluvia01.Content.Mechanics.Sanctuary;

// Explicit reward catalogue, not a scan of all items or a guess based on their names.
// Unlock IDs share the existing persistent RighteousnessPlayer reward registry.
internal static class SanctuaryForgeRewards
{
    internal readonly record struct Entry(int Type, string UnlockId, int RighteousTier, bool Available);
    internal static IEnumerable<Entry> ForCurrentVisit()
    {
        yield return new(ModContent.ItemType<StLineasEpitaph>(), "forge:st-lineas-epitaph", 3, true);
        yield return new(ModContent.ItemType<SolarisExecutioner>(), "forge:solaris-executioner", 4, true);
        // Absolute's existing recipe requires Meowmere and lunar bars.
        yield return new(ModContent.ItemType<Absolute>(), "forge:absolute", 5,
            SanctuaryAccess.ForgeMoonLordDefeated);
    }

    internal static List<Entry> Eligible(Player player, out bool hasLocked)
    {
        var alignment = player.GetModPlayer<RighteousnessPlayer>();
        var pool = new List<Entry>();
        hasLocked = false;
        foreach (Entry entry in ForCurrentVisit())
        {
            if (alignment.HasUnlockedAngelicReward(entry.UnlockId)) continue;
            if (entry.Available) pool.Add(entry);
            else hasLocked = true;
        }
        return pool;
    }
}

public sealed class SanctuaryForge : ModPlayer
{
    // Five tier-three offerings, three tier-five offerings; excess carries over.
    internal const int Goal = 90;
    public int Progress { get; private set; }
    public override void SaveData(TagCompound tag) => tag["points"] = Progress;
    public override void LoadData(TagCompound tag) =>
        Progress = Math.Clamp(tag.GetInt("points"), 0, Goal - 1);

    internal static string Text(string key, params object[] args) =>
        Language.GetTextValue($"Mods.helluvia01.NPCs.SanctuaryBlacksmith.{key}", args);

    internal bool CanInteract(SanctuaryBlacksmith smith) =>
        SanctuaryAccess.Active && Main.netMode == NetmodeID.SinglePlayer &&
        Player == Main.LocalPlayer && Player.active && !Player.dead && smith.NPC.active &&
        Player.talkNPC == smith.NPC.whoAmI && Player.Distance(smith.NPC.Center) <= 200f;

    // Reward is placed in the freed slot, or a free ordinary inventory slot.
    // Never drop a unique reward into the unsaved subworld.
    private int DeliverySlot(Offering current)
    {
        if (current.Stack == 1) return current.Slot;
        for (int i = 0; i < Math.Min(50, Player.inventory.Length); i++)
            if (Player.inventory[i].IsAir) return i;
        return -1;
    }

    internal bool Submit(SanctuaryBlacksmith smith, Offering expected,
        out string response, out bool rewarded)
    {
        rewarded = false;
        response = Text("Changed");
        if (!CanInteract(smith) || Player.itemAnimation > 0 ||
            !Offering.Inspect(Player, out var current) ||
            !ReferenceEquals(expected.Source, current.Source) || current != expected)
            return false;

        var pool = SanctuaryForgeRewards.Eligible(Player, out bool hasLocked);
        if (pool.Count == 0)
        {
            response = Text(hasLocked ? "Locked" : "Exhausted");
            return false;
        }

        int next = Progress + current.Points;
        int targetSlot = -1;
        string? rewardId = null;
        Item? weapon = null;
        if (next >= Goal)
        {
            targetSlot = DeliverySlot(current);
            if (targetSlot < 0)
            {
                response = Text("InventoryFull");
                return false;
            }
            var choice = pool[Main.rand.Next(pool.Count)];
            weapon = new Item();
            weapon.SetDefaults(choice.Type);
            // Do not hand out an invalid item or consume the offering if configuration is wrong.
            if (weapon.IsAir || weapon.damage <= 0 ||
                !SanctuaryItemAlignment.TrySetLevel(weapon, choice.RighteousTier))
            {
                response = Text("Unavailable");
                return false;
            }
            rewardId = choice.UnlockId;
            next -= Goal;
        }

        // All validation and reward construction precede consumption.
        // ConsumeOffering also records the reward ID and offering in the existing player save.
        Player.GetModPlayer<RighteousnessPlayer>().ConsumeOffering(current.Source, current.Gain, rewardId);
        Progress = next;
        if (weapon != null)
        {
            Player.inventory[targetSlot] = weapon;
            rewarded = true;
            response = Text("Reward", weapon.AffixName());
        }
        else response = Text("Accepted");
        return true;
    }
}
