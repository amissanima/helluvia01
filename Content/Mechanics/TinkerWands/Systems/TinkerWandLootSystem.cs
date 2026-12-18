#nullable enable
using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.TinkerWands.Items.Grimoires;

namespace helluvia01.Content.Mechanics.TinkerWands.Systems
{
    public class TinkerWandGlobalNPC : GlobalNPC
    {
        public override void ModifyNPCLoot(NPC npc, NPCLoot npcLoot)
        {
            TinkerWandCrossMod.EnsureInitialized();

            int t1 = ModContent.ItemType<MinesSpellGrimoire>();
            int t2 = ModContent.ItemType<VaultSpellGrimoire>();
            int t3 = ModContent.ItemType<MestariForbiddenGrimoire>();
            int t4 = ModContent.ItemType<CodexOfThe33rdOrb>();

            // --- TIER 1: Pre-Hardmode боссы (Classic) ---
            if (npc.type is NPCID.EyeofCthulhu or NPCID.BrainofCthulhu or NPCID.QueenBee or NPCID.SkeletronHead)
            {
                npcLoot.Add(ItemDropRule.ByCondition(new Conditions.NotExpert(), t1, 1));
            }
            else if (npc.type is NPCID.EaterofWorldsHead or NPCID.EaterofWorldsBody or NPCID.EaterofWorldsTail)
            {
                npcLoot.Add(ItemDropRule.ByCondition(new Conditions.LegacyHack_IsBossAndNotExpert(), t1, 1));
            }

            // --- TIER 2: Hardmode боссы (Classic) ---
            if (npc.type is NPCID.WallofFlesh or NPCID.TheDestroyer or NPCID.SkeletronPrime or NPCID.Plantera or NPCID.Golem)
            {
                npcLoot.Add(ItemDropRule.ByCondition(new Conditions.NotExpert(), t2, 1));
            }
            else if (npc.type is NPCID.Retinazer or NPCID.Spazmatism)
            {
                var twinsRule = new LeadingConditionRule(new Conditions.MissingTwin());
                twinsRule.OnSuccess(ItemDropRule.ByCondition(new Conditions.NotExpert(), t2, 1));
                npcLoot.Add(twinsRule);
            }

            // Редкий дроп Tier 2 в Пост-Плантера Данже и Храме Ящеров (для фарма без респавна боссов)
            if (npc.type is NPCID.Necromancer or NPCID.RaggedCaster or NPCID.DiabolistRed or NPCID.DiabolistWhite or NPCID.Lihzahrd or NPCID.FlyingSnake)
            {
                npcLoot.Add(ItemDropRule.ByCondition(new Conditions.IsHardmode(), t2, 30));
            }

            // --- TIER 3 / TIER 4: Поздняя игра (Ветвление Vanilla vs Calamity / Infernum / Ragnarok) ---
            if (npc.type is NPCID.DukeFishron or NPCID.HallowBoss)
            {
                npcLoot.Add(ItemDropRule.ByCondition(new Conditions.NotExpert(), t2, 1, 2, 2));
            }
            else if (npc.type == NPCID.CultistBoss)
            {
                // Лунатик-культист не имеет Treasure Bag, поэтому дропает во всех сложностях
                npcLoot.Add(ItemDropRule.Common(t3, 2));
            }
            else if (npc.type == NPCID.MoonLordCore)
            {
                npcLoot.Add(ItemDropRule.ByCondition(new Conditions.NotExpert(), t3, 1));

                // Если Calamity НЕ обнаружен — Codex 33-й Сферы доступен уже с Мунлорда (и с Местари)
                if (!TinkerWandCrossMod.HasCalamity)
                    npcLoot.Add(ItemDropRule.ByCondition(new Conditions.NotExpert(), t4, 2));
            }

            // --- CALAMITY / INFERNUM / RAGNAROK CROSS-MOD ЛУТ ---
            if (TinkerWandCrossMod.HasCalamity)
            {
                if (IsMatch(npc.type, TinkerWandCrossMod.ProvidenceNpcType) ||
                    IsMatch(npc.type, TinkerWandCrossMod.PolterghastNpcType))
                {
                    npcLoot.Add(ItemDropRule.ByCondition(new Conditions.NotExpert(), t3, 1));
                }

                if (IsMatch(npc.type, TinkerWandCrossMod.DevourerOfGodsHeadType) ||
                    IsMatch(npc.type, TinkerWandCrossMod.YharonNpcType) ||
                    IsMatch(npc.type, TinkerWandCrossMod.SupremeCalamitasNpcType))
                {
                    npcLoot.Add(ItemDropRule.ByCondition(new Conditions.NotExpert(), t4, 1));
                }
            }
        }

        private static bool IsMatch(int npcType, int cachedTargetType) =>
            cachedTargetType > 0 && npcType == cachedTargetType;
    }

    public class TinkerWandGlobalItem : GlobalItem
    {
        public override void ModifyItemLoot(Item item, ItemLoot itemLoot)
        {
            TinkerWandCrossMod.EnsureInitialized();

            int t1 = ModContent.ItemType<MinesSpellGrimoire>();
            int t2 = ModContent.ItemType<VaultSpellGrimoire>();
            int t3 = ModContent.ItemType<MestariForbiddenGrimoire>();
            int t4 = ModContent.ItemType<CodexOfThe33rdOrb>();

            // --- TIER 1: Pre-Hardmode Treasure Bags ---
            if (item.type is ItemID.EyeOfCthulhuBossBag
                or ItemID.EaterOfWorldsBossBag
                or ItemID.BrainOfCthulhuBossBag
                or ItemID.QueenBeeBossBag
                or ItemID.SkeletronBossBag)
            {
                itemLoot.Add(ItemDropRule.Common(t1, 1));
            }

            // --- TIER 2: Hardmode Treasure Bags ---
            if (item.type is ItemID.WallOfFleshBossBag
                or ItemID.TwinsBossBag
                or ItemID.DestroyerBossBag
                or ItemID.SkeletronPrimeBossBag
                or ItemID.PlanteraBossBag
                or ItemID.GolemBossBag)
            {
                itemLoot.Add(ItemDropRule.Common(t2, 1));
            }
            else if (item.type is ItemID.FishronBossBag or ItemID.FairyQueenBossBag)
            {
                itemLoot.Add(ItemDropRule.Common(t2, 1, 2, 2));
            }

            // --- TIER 3 / TIER 4: Moon Lord Bag ---
            if (item.type == ItemID.MoonLordBossBag)
            {
                itemLoot.Add(ItemDropRule.Common(t3, 1));

                if (!TinkerWandCrossMod.HasCalamity)
                    itemLoot.Add(ItemDropRule.Common(t4, 2));
            }

            // --- CALAMITY / INFERNUM / RAGNAROK Treasure Bags ---
            if (TinkerWandCrossMod.HasCalamity)
            {
                if (IsMatch(item.type, TinkerWandCrossMod.ProvidenceBagType) ||
                    IsMatch(item.type, TinkerWandCrossMod.PolterghastBagType))
                {
                    itemLoot.Add(ItemDropRule.Common(t3, 1));
                }

                if (IsMatch(item.type, TinkerWandCrossMod.DevourerOfGodsBagType) ||
                    IsMatch(item.type, TinkerWandCrossMod.YharonBagType) ||
                    IsMatch(item.type, TinkerWandCrossMod.SupremeCalamitasBagType))
                {
                    itemLoot.Add(ItemDropRule.Common(t4, 1));
                }
            }
        }

        private static bool IsMatch(int itemType, int cachedTargetType) =>
            cachedTargetType > 0 && itemType == cachedTargetType;
    }
}