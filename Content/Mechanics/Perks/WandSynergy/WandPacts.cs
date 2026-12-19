using System;
using System.Collections.Generic;
using helluvia01.Content.Mechanics.TinkerWands.Engine;
using helluvia01.Content.Mechanics.TinkerWands.Items;
using Terraria;

namespace helluvia01.Content.Mechanics.Perks.WandSynergy;

internal enum WandPactUnlock { Wand, Eye, Hardmode, Mechanic, Plantera, MoonLord }

internal sealed record WandPactProfile(string Title, string Icon, PerkRarity Rarity, WandPactUnlock Unlock,
    string BoonStat, float BoonValue, float BoonLimit, string TollStat, float TollValue,
    IReadOnlyList<string> Boon, IReadOnlyList<string> Toll, string Quote);

public abstract class WandPactDefinition : PerkDefinition
{
    internal abstract WandPactProfile Profile { get; }
    public sealed override string DisplayName => Profile.Title;
    public sealed override string IconTexture => $"{Mod.Name}/Content/Mechanics/TinkerWands/Assets/Spells/{Profile.Icon}";
    public sealed override PerkRarity Rarity => Profile.Rarity;
    public sealed override IReadOnlyList<string> BoonLines => Profile.Boon;
    public sealed override IReadOnlyList<string> TollLines => Profile.Toll;
    public sealed override string FlavorQuote => Profile.Quote;

    public sealed override bool IsUnlocked(Player player)
    {
        bool progressed = Profile.Unlock switch
        {
            WandPactUnlock.Wand => true,
            WandPactUnlock.Eye => NPC.downedBoss1,
            WandPactUnlock.Hardmode => Main.hardMode,
            WandPactUnlock.Mechanic => NPC.downedMechBossAny,
            WandPactUnlock.Plantera => NPC.downedPlantBoss,
            WandPactUnlock.MoonLord => NPC.downedMoonlord,
            _ => false
        };
        if (!progressed) return false;
        foreach (Item item in player.inventory)
            if (item is { IsAir: false, ModItem: NoitaWandBase }) return true;
        return false;
    }
}

public sealed class PrimerTithePerk : WandPactDefinition
{
    internal override WandPactProfile Profile { get; } = new("The Primer's Tithe", "AddMana", PerkRarity.Profane, WandPactUnlock.Wand,
        "ModifierManaDiscount", .20f, .55f, "CycleDelayTicks", 3f,
        ["Wands save 20% mana on the first paid modifier drawn for the primary cast."],
        ["Adds 3 ticks to the cycle whenever the discount is used."],
        "The first word is cheap. The pause after it is not.");
}

public sealed class TerminalProofPerk : WandPactDefinition
{
    internal override WandPactProfile Profile { get; } = new("Terminal Proof", "DamagePlus", PerkRarity.Profane, WandPactUnlock.Eye,
        "FinalLaneDamageBonus", .14f, .32f, "CycleDelayTicks", 4f,
        ["When an ordered wand finishes a deck of 2+ cards without wrapping, its last damaging primary lane gains 14% damage."],
        ["Adds 4 ticks to that reload cycle."],
        "Close the proof with the only word that cannot be answered.");
}

public sealed class ReliquaryOfLotsPerk : WandPactDefinition
{
    internal override WandPactProfile Profile { get; } = new("Reliquary of Lots", "ReduceRechargeTime", PerkRarity.Ascendant, WandPactUnlock.Hardmode,
        "RechargeReduction", .18f, .40f, "CycleDelayTicks", 3f,
        ["If recharge sets the cooldown, projectile casts that reload a shuffled wand with 2+ cards cut recharge by 18% (up to 12 ticks)."],
        ["Adds 3 ticks to that reload cycle after the reduction."],
        "Cast the bones. The hand will wait for their verdict.");
}

public sealed class ChoirOfSplitLightPerk : WandPactDefinition
{
    internal override WandPactProfile Profile { get; } = new("Choir of Split Light", "TripleSpell", PerkRarity.Ascendant, WandPactUnlock.Hardmode,
        "BoltSpreadReduction", .30f, .65f, "BoltSpeedLoss", .12f,
        ["Cast two different bolt types together to reduce their compiled spread by 30%.",
         "Works with Spark, Trigger Spark, Triplicate and Bouncing bolts, excluding Nolla."],
        ["Those bolts launch 12% slower."],
        "Different voices, one note.");
}

public sealed class LiveFuseLitanyPerk : WandPactDefinition
{
    internal override WandPactProfile Profile { get; } = new("Litany of the Live Fuse", "SparkBoltTrigger", PerkRarity.Cataclysmic, WandPactUnlock.Mechanic,
        "PayloadDamageBonus", .18f, .40f, "CarrierDamageLoss", .12f,
        ["Damage passes down the fuse: a damaging carrier gives its immediate damaging trigger payload 18% more damage."],
        ["The carrier pays 12% of its own damage. No extra payload shots are created."],
        "The first flame is only a messenger.");
}

public sealed class CinderHourglassPerk : WandPactDefinition
{
    internal override WandPactProfile Profile { get; } = new("The Cinder Hourglass", "SpeedUp", PerkRarity.Cataclysmic, WandPactUnlock.Plantera,
        "CastDelayReductionTicks", 4f, 8f, "BoltLifetimeLoss", .18f,
        ["Draw 2 different paid modifiers before a wand reloads to cut that primary bolt cast's delay by 4 ticks.",
         "Works with Spark, Trigger Spark, Triplicate and Bouncing bolts, excluding Nolla."],
        ["Affected bolts expire 18% sooner."],
        "Burn the sand before it reaches the other glass.");
}

public sealed class LastPalimpsestPerk : WandPactDefinition
{
    internal override WandPactProfile Profile { get; } = new("The Last Palimpsest", "Gamma", PerkRarity.Diabolical, WandPactUnlock.MoonLord,
        "WrappedLaneDamageBonus", .24f, .48f, "CycleDelayTicks", 8f,
        ["If a draw wraps into the discard pile, the first damaging primary lane after the wrap gains 24% damage."],
        ["Adds 8 ticks to that reload cycle."],
        "What they scratched out was still hungry.");
}

internal static class WandPacts
{
    private static readonly (string Id, WandPactMark Mark)[] Bindings =
    [
        (nameof(PrimerTithePerk), WandPactMark.Primer),
        (nameof(TerminalProofPerk), WandPactMark.Terminal),
        (nameof(ReliquaryOfLotsPerk), WandPactMark.Shuffle),
        (nameof(ChoirOfSplitLightPerk), WandPactMark.Chorus),
        (nameof(LiveFuseLitanyPerk), WandPactMark.Fuse),
        (nameof(CinderHourglassPerk), WandPactMark.Cinder),
        (nameof(LastPalimpsestPerk), WandPactMark.Wrap)
    ];

    internal static WandPactStats Resolve(Player player)
    {
        if (!player.TryGetModPlayer(out PerkPlayer owner)) return default;
        WandPactStats stats = default;
        foreach (var (id, mark) in Bindings)
        {
            if (owner.GetEffectiveStacks(id) <= 0 || !PerkRegistry.TryGet(id, out var definition) || definition is not WandPactDefinition pact)
                continue;

            var p = pact.Profile;
            float boon = Math.Clamp(PerkStatPipeline.Resolve(player, id, p.BoonStat, p.BoonValue), 0f, p.BoonLimit);
            // All base tolls are safe at the pipeline's 4x provider cap. Do not clamp after sealing:
            // that would apply the seal to a different unsealed magnitude than the cast actually uses.
            float toll = PerkStatPipeline.ResolveDownside(player, id, p.TollStat, p.TollValue);
            stats = stats with { Enabled = stats.Enabled | mark };
            stats = mark switch
            {
                WandPactMark.Primer => stats with { PrimerDiscount = boon, PrimerDelay = toll },
                WandPactMark.Terminal => stats with { TerminalDamage = boon, TerminalDelay = toll },
                WandPactMark.Shuffle => stats with { ShuffleRecharge = boon, ShuffleDelay = toll },
                WandPactMark.Chorus => stats with { ChorusSpread = boon, ChorusSpeed = toll },
                WandPactMark.Fuse => stats with { FuseDamage = boon, FuseCarrier = toll },
                WandPactMark.Cinder => stats with { CinderHaste = boon, CinderLifetime = toll },
                WandPactMark.Wrap => stats with { WrapDamage = boon, WrapDelay = toll },
                _ => stats
            };
        }
        return stats;
    }
}
