#nullable enable
using helluvia01.Content.Items.Weapons.Melee;
using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Регистрация дропа всех 5 оружий Тира 1 с боссов и Treasure Bags (Vanilla + Calamity/Infernum + Ragnarok/Thorium).
/// </summary>
public sealed class Tier1MeleeBossLootNPC : GlobalNPC
{
    public override void ModifyNPCLoot(NPC npc, NPCLoot npcLoot)
    {
        int sirocco = ModContent.ItemType<SiroccoFang>();
        int stormtalon = ModContent.ItemType<StormtalonGlaive>();
        int gloomquartz = ModContent.ItemType<GloomquartzCleaver>();
        int tidebreaker = ModContent.ItemType<TidebreakerHarpoon>();
        int bramblethorn = ModContent.ItemType<BramblethornWhipblade>();

        // 1. Sirocco Fang: Desert Scourge (Calamity)
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, MeleeCrossMod.CalamityNpc("DesertScourgeHead"), sirocco, chanceDenominator: 3);

        // 2. Stormtalon Glaive: Grand Thunder Bird (Thorium/Ragnarok) + Eye of Cthulhu
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, MeleeCrossMod.ThoriumNpc("TheGrandThunderBird", "TheGrandThunderBirdv2"), stormtalon, chanceDenominator: 3);
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.EyeofCthulhu, stormtalon, chanceDenominator: 4);

        // 3. Gloomquartz Cleaver: King Slime
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.KingSlime, gloomquartz, chanceDenominator: 3);

        // 4. Tidebreaker Harpoon: Giant Clam (Calamity Sunken Sea) / Queen Jellyfish (Thorium) / Desert Scourge
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, MeleeCrossMod.CalamityNpc("GiantClam"), tidebreaker, chanceDenominator: 3);
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, MeleeCrossMod.ThoriumNpc("QueenJellyfish"), tidebreaker, chanceDenominator: 3);
        if (npc.type is NPCID.Shark or NPCID.PinkJellyfish)
            npcLoot.Add(ItemDropRule.Common(tidebreaker, 25));

        // 5. Bramblethorn Whipblade: редкий дроп с шершней/людоедов в джунглях + Queen Bee
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.QueenBee, bramblethorn, chanceDenominator: 3);
        if (npc.type is NPCID.ManEater or NPCID.Snatcher)
            npcLoot.Add(ItemDropRule.Common(bramblethorn, 30));
    }
}

public sealed class Tier1MeleeBossBagLootItem : GlobalItem
{
    public override void ModifyItemLoot(Item item, ItemLoot itemLoot)
    {
        int sirocco = ModContent.ItemType<SiroccoFang>();
        int stormtalon = ModContent.ItemType<StormtalonGlaive>();
        int gloomquartz = ModContent.ItemType<GloomquartzCleaver>();
        int tidebreaker = ModContent.ItemType<TidebreakerHarpoon>();
        int bramblethorn = ModContent.ItemType<BramblethornWhipblade>();

        MeleeCrossMod.TryAddBagLoot(item, itemLoot, MeleeCrossMod.CalamityItem("DesertScourgeBag"), sirocco, chanceDenominator: 3);
        MeleeCrossMod.TryAddBagLoot(item, itemLoot, MeleeCrossMod.ThoriumItem("TheGrandThunderBirdTreasureBag", "GrandThunderBirdBag"), stormtalon, chanceDenominator: 3);
        MeleeCrossMod.TryAddBagLoot(item, itemLoot, ItemID.EyeOfCthulhuBossBag, stormtalon, chanceDenominator: 4);
        MeleeCrossMod.TryAddBagLoot(item, itemLoot, ItemID.KingSlimeBossBag, gloomquartz, chanceDenominator: 3);
        MeleeCrossMod.TryAddBagLoot(item, itemLoot, MeleeCrossMod.ThoriumItem("QueenJellyfishTreasureBag", "QueenJellyfishBag"), tidebreaker, chanceDenominator: 3);
        MeleeCrossMod.TryAddBagLoot(item, itemLoot, ItemID.QueenBeeBossBag, bramblethorn, chanceDenominator: 3);
    }
}
