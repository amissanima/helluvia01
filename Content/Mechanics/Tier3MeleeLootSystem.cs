#nullable enable
using helluvia01.Content.Items.Weapons.Melee;
using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Помещает OssuaryScythe в запертые золотые сундуки Данжа при генерации нового мира.
/// </summary>
public sealed class Tier3DungeonChestWorldSystem : ModSystem
{
    public override void PostWorldGen()
    {
        int ossuaryType = ModContent.ItemType<OssuaryScythe>();
        int placed = 0;

        for (int c = 0; c < Main.maxChests; c++)
        {
            Chest? chest = Main.chest[c];
            if (chest == null)
                continue;

            Tile tile = Framing.GetTileSafely(chest.x, chest.y);
            if (tile.TileType != TileID.Containers || tile.TileFrameX != 2 * 36)
                continue;

            if (placed > 0 && WorldGen.genRand.NextBool(3) == false)
                continue;

            for (int slot = 0; slot < Chest.maxItems; slot++)
            {
                if (chest.item[slot].IsAir)
                {
                    chest.item[slot].SetDefaults(ossuaryType);
                    placed++;
                    break;
                }
            }
        }
    }
}

public sealed class Tier3MeleeBossLootNPC : GlobalNPC
{
    public override void ModifyNPCLoot(NPC npc, NPCLoot npcLoot)
    {
        int acheron = ModContent.ItemType<AcheronSpire>();
        int ossuary = ModContent.ItemType<OssuaryScythe>();
        int monolith = ModContent.ItemType<MonolithFistGauntlets>();
        int gelatinous = ModContent.ItemType<GelatinousTwinfangs>();
        int starfall = ModContent.ItemType<StarfallHalberd>();

        // 1. AcheronSpire -> Slime God / Skeletron / Star Scouter
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, MeleeCrossMod.CalamityNpc("SlimeGodCore"), acheron, chanceDenominator: 3);
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.SkeletronHead, acheron, chanceDenominator: 4);
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, MeleeCrossMod.ThoriumNpc("StarScouter"), acheron, chanceDenominator: 4);

        // 2. OssuaryScythe -> Dungeon Gold Chests + редкий шанс с Skeletron
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.SkeletronHead, ossuary, chanceDenominator: 5);

        // 3. MonolithFistGauntlets -> Granite Energy Storm / Buried Champion (Thorium) + Granite Golem
        int graniteBoss = MeleeCrossMod.ThoriumNpc("GraniteEnergyStorm");
        int buriedBoss = MeleeCrossMod.ThoriumNpc("BuriedChampion");
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, graniteBoss, monolith, chanceDenominator: 3);
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, buriedBoss, monolith, chanceDenominator: 4);
        if (npc.type is NPCID.GraniteGolem or NPCID.GraniteFlyer)
            npcLoot.Add(ItemDropRule.Common(monolith, 28));

        // 4. GelatinousTwinfangs -> Slime God (Calamity) + редкий шанс с Wall of Flesh / Dungeon Slime
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, MeleeCrossMod.CalamityNpc("SlimeGodCore"), gelatinous, chanceDenominator: 3);
        if (npc.type == NPCID.DungeonSlime)
            npcLoot.Add(ItemDropRule.Common(gelatinous, 10));

        // 5. StarfallHalberd -> Star Scouter (Thorium) + Skeletron / Meteor Head
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, MeleeCrossMod.ThoriumNpc("StarScouter"), starfall, chanceDenominator: 3);
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.SkeletronHead, starfall, chanceDenominator: 4);
        if (npc.type == NPCID.MeteorHead)
            npcLoot.Add(ItemDropRule.Common(starfall, 35));
    }
}

public sealed class Tier3MeleeBossBagLootItem : GlobalItem
{
    public override void ModifyItemLoot(Item item, ItemLoot itemLoot)
    {
        int acheron = ModContent.ItemType<AcheronSpire>();
        int ossuary = ModContent.ItemType<OssuaryScythe>();
        int monolith = ModContent.ItemType<MonolithFistGauntlets>();
        int gelatinous = ModContent.ItemType<GelatinousTwinfangs>();
        int starfall = ModContent.ItemType<StarfallHalberd>();

        if (item.type == ItemID.LockBox)
            itemLoot.Add(ItemDropRule.Common(ossuary, 4));

        MeleeCrossMod.TryAddBagLoot(item, itemLoot, MeleeCrossMod.CalamityItem("SlimeGodBag"), acheron, chanceDenominator: 3);
        MeleeCrossMod.TryAddBagLoot(item, itemLoot, MeleeCrossMod.CalamityItem("SlimeGodBag"), gelatinous, chanceDenominator: 3);
        MeleeCrossMod.TryAddBagLoot(item, itemLoot, ItemID.SkeletronBossBag, acheron, chanceDenominator: 4);
        MeleeCrossMod.TryAddBagLoot(item, itemLoot, ItemID.SkeletronBossBag, ossuary, chanceDenominator: 5);
        MeleeCrossMod.TryAddBagLoot(item, itemLoot, MeleeCrossMod.ThoriumItem("GraniteEnergyStormTreasureBag", "GraniteEnergyStormBag"), monolith, chanceDenominator: 3);
        MeleeCrossMod.TryAddBagLoot(item, itemLoot, MeleeCrossMod.ThoriumItem("BuriedChampionTreasureBag", "BuriedChampionBag"), monolith, chanceDenominator: 4);
        MeleeCrossMod.TryAddBagLoot(item, itemLoot, MeleeCrossMod.ThoriumItem("StarScouterTreasureBag", "StarScouterBag"), starfall, chanceDenominator: 3);
        MeleeCrossMod.TryAddBagLoot(item, itemLoot, ItemID.SkeletronBossBag, starfall, chanceDenominator: 4);
    }
}
