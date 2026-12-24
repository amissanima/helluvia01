#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using helluvia01.Content.Mechanics.Perks;
using helluvia01.Content.Mechanics.Righteousness;

namespace helluvia01.Content.Mechanics.Sanctuary;

// Signed item alignment, independent of the wearer's phase and of equip requirements.
// A fixed ISanctuaryOfferingItem takes precedence over per-instance data.
public sealed class SanctuaryItemAlignment : GlobalItem
{
    public override bool InstancePerEntity => true;
    public int Level { get; private set; }

    public static bool TrySetLevel(Item item, int level)
    {
        if (item.IsAir || item.maxStack != 1 || item.ModItem is ISanctuaryOfferingItem ||
            level < -5 || level > 5) return false;
        item.GetGlobalItem<SanctuaryItemAlignment>().Level = level;
        return true;
    }

    public override void SaveData(Item item, TagCompound tag)
    {
        if (Level != 0) tag["level"] = Level;
    }
    private void Read(int value) => Level = value is >= -5 and <= 5 ? value : 0;
    public override void LoadData(Item item, TagCompound tag) => Read(tag.GetInt("level"));
    public override void NetSend(Item item, BinaryWriter writer) => writer.Write((sbyte)Level);
    public override void NetReceive(Item item, BinaryReader reader) => Read(reader.ReadSByte());

    public override void ModifyTooltips(Item item, List<TooltipLine> tooltips)
    {
        if (Level == 0) return;
        string label = Level < 0 ? "Скверна" : "Праведность";
        tooltips.Add(new TooltipLine(Mod, "SanctuaryAlignment", $"{label} · {Math.Abs(Level)} / 5")
        { OverrideColor = Level < 0 ? Color.LightCoral : Color.SkyBlue });
    }
}

internal readonly record struct Offering(Item Source, int Slot, int Type, int Prefix, int Stack,
    int Tier, int Points, float Gain)
{
    internal static bool Inspect(Player player, out Offering quote)
    {
        quote = default;
        if (player.selectedItem < 0 || player.selectedItem >= 10 || !Main.mouseItem.IsAir) return false;
        Item item = player.HeldItem;
        if (item.IsAir || item.favorited || item.stack <= 0 ||
            item.ModItem is Terraria.ModLoader.Default.UnloadedItem) return false;
        var relic = item.ModItem as ISanctuaryOfferingItem;
        if (relic == null && item.maxStack != 1) return false;
        int tier = relic?.OfferingTier ?? -item.GetGlobalItem<SanctuaryItemAlignment>().Level;
        float gain = relic?.RighteousnessGain ?? 0f;
        int value = SanctuaryOfferings.Value(tier);
        if (value == 0 || !float.IsFinite(gain)) return false;
        quote = new(item, player.selectedItem, item.type, item.prefix, item.stack, tier, value, gain);
        return true;
    }
}

public sealed class SanctuaryOfferings : ModPlayer
{
    internal const int Goal = 60;
    internal static int Value(int tier) => tier switch {
        1 => 12, 2 => 15, 3 => 20, 4 => 24, 5 => 30, _ => 0
    };
    public int Progress { get; private set; }
    public override void SaveData(TagCompound tag) => tag["points"] = Progress;
    public override void LoadData(TagCompound tag) =>
        Progress = Math.Clamp(tag.GetInt("points"), 0, Goal - 1);

    private bool Eligible(PerkDefinition candidate, PerkPlayer perks)
    {
        if (candidate.Rarity != PerkRarity.Angelic || !candidate.IsUnlocked(Player) ||
            perks.GetStacks(candidate.Name) >= candidate.MaxStacks) return false;
        foreach (var active in perks.ActiveStacks)
        {
            if (active.Value <= 0 || active.Key == candidate.Name ||
                !PerkRegistry.TryGet(active.Key, out var other) || other == null) continue;
            if (!candidate.IsCompatibleWith(other) || !other.IsCompatibleWith(candidate)) return false;
        }
        return true;
    }

    internal bool Submit(SanctuaryPriest priest, Offering expected, out string response, out bool rewarded)
    {
        rewarded = false;
        response = "Подношение изменилось. Ничего не взято.";
        if (!SanctuaryAccess.Active || Main.netMode != NetmodeID.SinglePlayer ||
            Player != Main.LocalPlayer || !Player.active || Player.dead ||
            !priest.NPC.active || Player.talkNPC != priest.NPC.whoAmI ||
            Player.Distance(priest.NPC.Center) > 200f || Player.itemAnimation > 0 ||
            !Offering.Inspect(Player, out var current) || !ReferenceEquals(expected.Source, current.Source) ||
            current != expected) return false;

        var perks = Player.GetModPlayer<PerkPlayer>();
        if (perks.HasPendingSelection)
        {
            response = "Сначала заверши выбор дара. Я подожду.";
            return false;
        }
        var pool = new List<PerkDefinition>();
        bool hasUnclaimedRanks = false;
        foreach (var perk in PerkRegistry.All)
        {
            if (perk.Rarity != PerkRarity.Angelic) continue;
            if (perks.GetStacks(perk.Name) < perk.MaxStacks) hasUnclaimedRanks = true;
            if (Eligible(perk, perks)) pool.Add(perk);
        }
        if (pool.Count == 0)
        {
            response = hasUnclaimedRanks
                ? "Оставшиеся дары пока закрыты или несовместимы с твоими дарами. Вещь осталась у тебя."
                : "Ты уже получил все доступные ранги ангельских даров. Оставь вещь у себя.";
            return false;
        }

        int next = Progress + current.Points;
        PerkDefinition? reward = null;
        if (next >= Goal)
        {
            reward = pool[Main.rand.Next(pool.Count)];
            // Commit the rank before consuming the last item. A rejected grant costs nothing.
            if (!perks.TryGrantPerk(reward))
            {
                response = "Алтарь не отозвался. Вещь осталась у тебя.";
                return false;
            }
            next -= Goal;
            rewarded = true;
        }
        Player.GetModPlayer<RighteousnessPlayer>().ConsumeOffering(current.Source, current.Gain, reward?.Name);
        Progress = next;
        response = reward == null
            ? "Я приму эту ношу. Ещё немного, и алтарь отзовётся."
            : $"Вот и всё. Береги этот дар. Он достался тебе не просто так. «{reward.DisplayName}» · ранг {perks.GetStacks(reward.Name)}.";
        return true;
    }
}
