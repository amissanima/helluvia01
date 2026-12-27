#nullable enable
using helluvia01.Content.Items.Weapons.Melee;
using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Регистрация дропа оружий Тира 4 (Early Hardmode: Cryogen / Aquatic Scourge / Brimstone Elemental / Queen Slime).
/// </summary>
public sealed class Tier4MeleeBossLootNPC : GlobalNPC
{
    public override void ModifyNPCLoot(NPC npc, NPCLoot npcLoot)
    {
        int glacial = ModContent.ItemType<GlacialSorrow>();
        int sulphur = ModContent.ItemType<SulphurMawSawblade>();
        int brimstone = ModContent.ItemType<BrimstoneExecutioner>();
        int prismOdachi = ModContent.ItemType<PrismOdachi>();
        int pilebunker = ModContent.ItemType<ClockworkPilebunker>();

        // 1. Glacial Sorrow -> Post-Cryogen (Calamity) + Ice Golem / Ice Mimic фоллбек
        int cryogenNpc = MeleeCrossMod.CalamityNpc("Cryogen");
        if (cryogenNpc > 0)
            MeleeCrossMod.TryAddBossLoot(npc, npcLoot, cryogenNpc, glacial, chanceDenominator: 3);
        if (npc.type is NPCID.IceGolem or NPCID.IceMimic)
            npcLoot.Add(ItemDropRule.Common(glacial, 5));

        // 2. Sulphur Maw Sawblade -> Aquatic Scourge (Calamity) + Toxic Sludge / Corruptor фоллбек
        int scourgeHead = MeleeCrossMod.CalamityNpc("AquaticScourgeHead");
        if (scourgeHead > 0)
            MeleeCrossMod.TryAddBossLoot(npc, npcLoot, scourgeHead, sulphur, chanceDenominator: 3);
        if (npc.type is NPCID.ToxicSludge or NPCID.Corruptor)
            npcLoot.Add(ItemDropRule.Common(sulphur, 30));

        // 3. Brimstone Executioner -> Brimstone Elemental (Calamity) + Red Devil фоллбек
        int brimNpc = MeleeCrossMod.CalamityNpc("BrimstoneElemental");
        if (brimNpc > 0)
            MeleeCrossMod.TryAddBossLoot(npc, npcLoot, brimNpc, brimstone, chanceDenominator: 3);
        if (npc.type == NPCID.RedDevil)
            npcLoot.Add(ItemDropRule.Common(brimstone, 25));

        // 4. Prism Odachi -> Queen Slime + Hallow rare drop
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.QueenSlimeBoss, prismOdachi, chanceDenominator: 3);
        if (npc.type is NPCID.IlluminantSlime or NPCID.IlluminantBat or NPCID.ChaosElemental)
            npcLoot.Add(ItemDropRule.Common(prismOdachi, 35));

        // 5. Clockwork Pilebunker -> Biome Mimics & Queen Slime фоллбек (основной способ — крафт на Мифриловой наковальне)
        if (npc.type is NPCID.BigMimicCorruption or NPCID.BigMimicCrimson or NPCID.BigMimicHallow)
            npcLoot.Add(ItemDropRule.Common(pilebunker, 4));
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.QueenSlimeBoss, pilebunker, chanceDenominator: 4);
    }
}

public sealed class Tier4MeleeBossBagLootItem : GlobalItem
{
    public override void ModifyItemLoot(Item item, ItemLoot itemLoot)
    {
        int glacial = ModContent.ItemType<GlacialSorrow>();
        int sulphur = ModContent.ItemType<SulphurMawSawblade>();
        int brimstone = ModContent.ItemType<BrimstoneExecutioner>();
        int prismOdachi = ModContent.ItemType<PrismOdachi>();
        int pilebunker = ModContent.ItemType<ClockworkPilebunker>();

        MeleeCrossMod.TryAddBagLoot(item, itemLoot, MeleeCrossMod.CalamityItem("CryogenBag"), glacial, chanceDenominator: 3);
        MeleeCrossMod.TryAddBagLoot(item, itemLoot, MeleeCrossMod.CalamityItem("AquaticScourgeBag"), sulphur, chanceDenominator: 3);
        MeleeCrossMod.TryAddBagLoot(item, itemLoot, MeleeCrossMod.CalamityItem("BrimstoneWaifuBag", "BrimstoneElementalBag"), brimstone, chanceDenominator: 3);
        MeleeCrossMod.TryAddBagLoot(item, itemLoot, ItemID.QueenSlimeBossBag, prismOdachi, chanceDenominator: 3);
        MeleeCrossMod.TryAddBagLoot(item, itemLoot, ItemID.QueenSlimeBossBag, pilebunker, chanceDenominator: 4);
    }
}
