#nullable enable
using helluvia01.Content.Items.Weapons.Melee;
using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Регистрация дропа всех 5 оружий Тира 2 с боссов и Treasure Bags
/// (SanguineVesper, MyceliumCrescent, Carnifex, VoltaicJellyspear, SkyforgedRapier).
/// </summary>
public sealed class Tier2MeleeBossLootNPC : GlobalNPC
{
    public override void ModifyNPCLoot(NPC npc, NPCLoot npcLoot)
    {
        int vesper = ModContent.ItemType<SanguineVesper>();
        int mycelium = ModContent.ItemType<MyceliumCrescent>();
        int carnifex = ModContent.ItemType<Carnifex>();
        int jellyspear = ModContent.ItemType<VoltaicJellyspear>();
        int skyforged = ModContent.ItemType<SkyforgedRapier>();

        // 1. SanguineVesper -> Post-Viscount (Thorium / Ragnarok; фоллбек EoW/BoC без Thorium)
        int viscountNpc = MeleeCrossMod.ThoriumNpc("Viscount");
        if (viscountNpc > 0)
        {
            MeleeCrossMod.TryAddBossLoot(npc, npcLoot, viscountNpc, vesper, chanceDenominator: 3);
        }
        else
        {
            if (npc.type == NPCID.EaterofWorldsHead)
            {
                var bossRule = new LeadingConditionRule(new Conditions.LegacyHack_IsABoss());
                bossRule.OnSuccess(ItemDropRule.ByCondition(new Conditions.NotExpert(), vesper, 3));
                npcLoot.Add(bossRule);
            }
            MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.BrainofCthulhu, vesper, chanceDenominator: 3);
        }

        // 2. MyceliumCrescent -> Post-Crabulon (Calamity) + редкий дроп в грибном биоме
        int crabulonNpc = MeleeCrossMod.CalamityNpc("Crabulon");
        if (crabulonNpc > 0)
            MeleeCrossMod.TryAddBossLoot(npc, npcLoot, crabulonNpc, mycelium, chanceDenominator: 3);
        else if (npc.type is NPCID.SporeSkeleton or NPCID.AnomuraFungus or NPCID.FungiBulb)
            npcLoot.Add(ItemDropRule.Common(mycelium, 25));

        // 3. Carnifex -> Post-Perforators (Calamity) + Brain of Cthulhu
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, MeleeCrossMod.CalamityNpc("PerforatorHive"), carnifex, chanceDenominator: 3);
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.BrainofCthulhu, carnifex, chanceDenominator: 4);

        // 4. VoltaicJellyspear -> Queen Jellyfish (Thorium) + Giant Clam (Calamity) + редкий дроп с медуз
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, MeleeCrossMod.ThoriumNpc("QueenJellyfish"), jellyspear, chanceDenominator: 3);
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, MeleeCrossMod.CalamityNpc("GiantClam"), jellyspear, chanceDenominator: 4);
        if (npc.type is NPCID.PinkJellyfish or NPCID.BlueJellyfish)
            npcLoot.Add(ItemDropRule.Common(jellyspear, 30));

        // 5. SkyforgedRapier -> Hive Mind (Calamity) + Star Scouter (Thorium) + Harpy
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, MeleeCrossMod.CalamityNpc("HiveMind"), skyforged, chanceDenominator: 3);
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, MeleeCrossMod.ThoriumNpc("StarScouter"), skyforged, chanceDenominator: 3);
        if (npc.type == NPCID.Harpy)
            npcLoot.Add(ItemDropRule.Common(skyforged, 25));
    }
}

public sealed class Tier2MeleeBossBagLootItem : GlobalItem
{
    public override void ModifyItemLoot(Item item, ItemLoot itemLoot)
    {
        int vesper = ModContent.ItemType<SanguineVesper>();
        int mycelium = ModContent.ItemType<MyceliumCrescent>();
        int carnifex = ModContent.ItemType<Carnifex>();
        int jellyspear = ModContent.ItemType<VoltaicJellyspear>();
        int skyforged = ModContent.ItemType<SkyforgedRapier>();

        int viscountBag = MeleeCrossMod.ThoriumItem("ViscountTreasureBag", "ViscountBag");
        if (viscountBag > 0)
        {
            MeleeCrossMod.TryAddBagLoot(item, itemLoot, viscountBag, vesper, chanceDenominator: 3);
        }
        else
        {
            MeleeCrossMod.TryAddBagLoot(item, itemLoot, ItemID.EaterOfWorldsBossBag, vesper, chanceDenominator: 3);
            MeleeCrossMod.TryAddBagLoot(item, itemLoot, ItemID.BrainOfCthulhuBossBag, vesper, chanceDenominator: 3);
        }

        MeleeCrossMod.TryAddBagLoot(item, itemLoot, MeleeCrossMod.CalamityItem("CrabulonBag"), mycelium, chanceDenominator: 3);
        MeleeCrossMod.TryAddBagLoot(item, itemLoot, MeleeCrossMod.CalamityItem("PerforatorBag"), carnifex, chanceDenominator: 3);
        MeleeCrossMod.TryAddBagLoot(item, itemLoot, ItemID.BrainOfCthulhuBossBag, carnifex, chanceDenominator: 4);
        MeleeCrossMod.TryAddBagLoot(item, itemLoot, MeleeCrossMod.ThoriumItem("QueenJellyfishTreasureBag", "QueenJellyfishBag"), jellyspear, chanceDenominator: 3);
        MeleeCrossMod.TryAddBagLoot(item, itemLoot, MeleeCrossMod.CalamityItem("HiveMindBag"), skyforged, chanceDenominator: 3);
        MeleeCrossMod.TryAddBagLoot(item, itemLoot, MeleeCrossMod.ThoriumItem("StarScouterTreasureBag", "StarScouterBag"), skyforged, chanceDenominator: 3);
    }
}
