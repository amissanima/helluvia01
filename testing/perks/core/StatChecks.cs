using System;
using helluvia01.Content.Mechanics.Perks;
using Terraria;

internal static class StatChecks
{
    private static void Near(float expected, float actual)
    {
        if (!float.IsFinite(actual) || MathF.Abs(expected - actual) > 0.0001f)
            throw new Exception($"Expected {expected}, got {actual}");
    }

    public static void Main()
    {
        var player = new Player();
        const string perk = "Cataclysmic";
        const string toll = "Toll";
        Near(0.25f, PerkStatPipeline.ResolveDownside(player, perk, toll, 0.25f));
        player.armor[3] = new Item(1);
        player.Perks.Stacks["Profane"] = 2;
        player.Perks.Stacks[perk] = 1;
        player.Perks.Stacks["Diabolical"] = 1;
        player.Seal.RequestToggleSeal("Profane");
        Near(0f, PerkStatPipeline.ResolveDownside(player, "Profane", toll, 0.25f));
        Near(2f, player.Perks.GetEffectiveStacks("Profane"));
        Near(0.25f, PerkStatPipeline.Resolve(player, perk, toll, 0.25f));
        player.Seal.RequestToggleSeal(perk);
        Near(-0.10f, PerkStatPipeline.ResolveDownside(player, perk, toll, -0.25f));
        player.Seal.RequestToggleSeal("Diabolical");
        Near(0.15f, PerkStatPipeline.ResolveDownside(player, "Diabolical", toll, 0.25f));
        player.Seal.RequestToggleSeal(perk);

        using (PerkStatPipeline.Register("Zed/boost", perk, toll, (_, current) => current + 0.25f))
        using (PerkStatPipeline.Register("Alpha/halve", perk, toll, (_, current) => current / 2f))
        {
            Near(0.4f, PerkStatPipeline.Resolve(player, perk, toll, 0.3f));
            Near(0.16f, PerkStatPipeline.ResolveDownside(player, perk, toll, 0.3f));
            Near(0.3f, PerkStatPipeline.Resolve(player, perk, "Boon", 0.3f));
            Near(0.3f, PerkStatPipeline.Resolve(player, "OtherPact", toll, 0.3f));
        }
        Near(0.3f, PerkStatPipeline.Resolve(player, perk, toll, 0.3f));

        using (PerkStatPipeline.Register("Test/mod", perk, toll, (_, _) => float.PositiveInfinity))
            Near(0.25f, PerkStatPipeline.Resolve(player, perk, toll, 0.25f));
        using (PerkStatPipeline.Register("Test/mod", perk, toll, (_, _) => throw new InvalidOperationException()))
            Near(0.25f, PerkStatPipeline.Resolve(player, perk, toll, 0.25f));
        using (PerkStatPipeline.Register("Test/mod", perk, toll, (_, _) => -100f))
        {
            Near(0f, PerkStatPipeline.Resolve(player, perk, toll, 0.25f));
            Near(-1f, PerkStatPipeline.Resolve(player, perk, toll, -0.25f));
            Near(0f, PerkStatPipeline.Resolve(player, perk, toll, 0f));
        }
        Near(0f, PerkStatPipeline.Resolve(player, perk, toll, float.NaN));
        SealChecks.Run(player);
        Console.WriteLine("Perk stat pipeline checks passed.");
    }
}