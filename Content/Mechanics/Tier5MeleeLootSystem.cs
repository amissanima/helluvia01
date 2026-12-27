#nullable enable
using helluvia01.Content.Items.Weapons.Melee;
using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Регистрация дропа оружий Тира 5 (Mid Hardmode: Lich / Mechs / Calamitas Clone / Plantera).
/// </summary>
public sealed class Tier5MeleeBossLootNPC : GlobalNPC
{
    public override void ModifyNPCLoot(NPC npc, NPCLoot npcLoot)
    {
        int phylactery = ModContent.ItemType<PhylacteryGreatscythe>();

        // 1. Phylactery Greatscythe -> Lich (Thorium) + Skeletron Prime / Calamitas Clone фоллбек
        int lichNpc = MeleeCrossMod.ThoriumNpc("Lich", "LichHeadless");
        if (lichNpc > 0)
            MeleeCrossMod.TryAddBossLoot(npc, npcLoot, lichNpc, phylactery, chanceDenominator: 3);

        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.SkeletronPrime, phylactery, chanceDenominator: 4);
        int calClone = MeleeCrossMod.CalamityNpc("CalamitasClone");
        if (calClone > 0)
            MeleeCrossMod.TryAddBossLoot(npc, npcLoot, calClone, phylactery, chanceDenominator: 4);
    }
}

public sealed class Tier5MeleeBossBagLootItem : GlobalItem
{
    public override void ModifyItemLoot(Item item, ItemLoot itemLoot)
    {
        int phylactery = ModContent.ItemType<PhylacteryGreatscythe>();

        MeleeCrossMod.TryAddBagLoot(item, itemLoot, MeleeCrossMod.ThoriumItem("LichTreasureBag", "LichBag"), phylactery, chanceDenominator: 3);
        MeleeCrossMod.TryAddBagLoot(item, itemLoot, ItemID.SkeletronPrimeBossBag, phylactery, chanceDenominator: 4);
        MeleeCrossMod.TryAddBagLoot(item, itemLoot, MeleeCrossMod.CalamityItem("CalamitasCloneBag"), phylactery, chanceDenominator: 4);
    }
}
