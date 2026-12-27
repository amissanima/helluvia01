#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.DamageClasses;

namespace helluvia01.Content.Mechanics.Righteousness;

public sealed class RighteousnessGlobalNPC : GlobalNPC
{
    private static bool IsBossOrSegment(NPC npc)
    {
        if (npc.boss || (npc.type >= 0 && npc.type < NPCID.Sets.ShouldBeCountedAsBoss.Length && NPCID.Sets.ShouldBeCountedAsBoss[npc.type]))
            return true;

        if (npc.realLife >= 0 && npc.realLife < Main.maxNPCs)
        {
            NPC head = Main.npc[npc.realLife];
            if (head.active && (head.boss || (head.type >= 0 && head.type < NPCID.Sets.ShouldBeCountedAsBoss.Length && NPCID.Sets.ShouldBeCountedAsBoss[head.type])))
                return true;
        }

        return false;
    }

    private static bool IsAnyBossActive()
    {
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (n.active && n.boss)
                return true;
        }
        return false;
    }

    public override void EditSpawnRate(Player player, ref int spawnRate, ref int maxSpawns)
    {
        if (IsAnyBossActive() || !player.TryGetModPlayer(out RighteousnessPlayer rp))
            return;

        if (rp.IsCorrupted)
        {
            float boost = 1f + RighteousnessConfig.MaxCorruptSpawnRateBoost * rp.CorruptionRatio;
            spawnRate = Math.Max(10, (int)MathF.Round(spawnRate / boost));
            maxSpawns = (int)MathF.Round(maxSpawns * (1f + 0.40f * rp.CorruptionRatio));
        }
        else if (rp.IsRighteous)
        {
            float cut = 1f - RighteousnessConfig.MaxRighteousSpawnRateCut * rp.RighteousnessRatio;
            spawnRate = (int)MathF.Round(spawnRate / Math.Max(0.5f, cut));
        }
    }

    public override void OnSpawn(NPC npc, IEntitySource source)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        if (npc.friendly || npc.townNPC || npc.CountsAsACritter || npc.lifeMax <= 5 || IsBossOrSegment(npc))
            return;

        if (npc.ModNPC is IAzurePunisherNPC)
            return;

        Player? nearest = null;
        float bestDistSq = 2800f * 2800f;
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (!p.active || p.dead)
                continue;

            float dSq = Vector2.DistanceSquared(p.Center, npc.Center);
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                nearest = p;
            }
        }

        if (nearest == null || !nearest.TryGetModPlayer(out RighteousnessPlayer rp))
            return;

        float lifeMult = 1f;
        float dmgMult = 1f;

        if (rp.IsCorrupted)
        {
            lifeMult += RighteousnessConfig.MaxCorruptEnemyLifeBonus * rp.CorruptionRatio;
            dmgMult += RighteousnessConfig.MaxCorruptEnemyDamageBonus * rp.CorruptionRatio;
        }
        else if (rp.IsRighteous)
        {
            lifeMult -= RighteousnessConfig.MaxRighteousEnemyLifeCut * rp.RighteousnessRatio;
            dmgMult -= RighteousnessConfig.MaxRighteousEnemyDamageCut * rp.RighteousnessRatio;
        }

        if (MathF.Abs(lifeMult - 1f) > 0.005f)
        {
            npc.lifeMax = Math.Max(5, (int)MathF.Round(npc.lifeMax * lifeMult));
            npc.life = npc.lifeMax;
        }

        if (MathF.Abs(dmgMult - 1f) > 0.005f)
            npc.damage = Math.Max(1, (int)MathF.Round(npc.damage * dmgMult));
    }

    public override void ModifyActiveShop(NPC npc, string shopName, Item[] items)
    {
        if (Main.dedServ || Main.LocalPlayer is not { active: true } player)
            return;

        if (!player.TryGetModPlayer(out RighteousnessPlayer rp))
            return;

        float mult = rp.PriceMultiplier;
        if (MathF.Abs(mult - 1f) < 0.005f)
            return;

        for (int i = 0; i < items.Length; i++)
        {
            Item item = items[i];
            if (item == null || item.IsAir || item.shopSpecialCurrency != -1)
                continue;

            int basePrice = item.shopCustomPrice ?? item.GetStoreValue();
            if (basePrice <= 0)
                continue;

            item.shopCustomPrice = Math.Max(1, (int)MathF.Round(basePrice * mult));
        }
    }

    public override void GetChat(NPC npc, ref string chat)
    {
        if (npc.ModNPC is not IRighteousnessGatedNPC gated)
            return;

        Player player = Main.LocalPlayer;
        if (!player.TryGetModPlayer(out RighteousnessPlayer rp))
            return;

        if (!rp.MeetsRighteousnessRank(gated.MinRequiredPhase))
            chat = gated.GetRejectionDialogue(player, rp.Phase);
    }
}

public sealed class RighteousnessGlobalItem : GlobalItem
{
    public override bool CanUseItem(Item item, Player player)
    {
        if (player.TryGetModPlayer(out RighteousnessPlayer rp))
        {
            if (!rp.TryEnforceCorruptionGate(item, isActiveUse: true))
                return false;

            if (item.damage > 0 && item.DamageType.CountsAsClass(ModContent.GetInstance<OccultDamageClass>()))
                rp.NotifyOccultWeaponActivity();
        }

        return base.CanUseItem(item, player);
    }

    public override void UpdateAccessory(Item item, Player player, bool hideVisual)
    {
        if (item.ModItem is ICorruptionGatedItem && player.TryGetModPlayer(out RighteousnessPlayer rp))
            rp.TryEnforceCorruptionGate(item, isActiveUse: false);
    }

    public override void UpdateEquip(Item item, Player player)
    {
        if (item.ModItem is ICorruptionGatedItem && player.TryGetModPlayer(out RighteousnessPlayer rp))
            rp.TryEnforceCorruptionGate(item, isActiveUse: false);
    }

    public override void HoldItem(Item item, Player player)
    {
        if (item.ModItem is ICorruptionGatedItem gated
            && RighteousnessConfig.IsWearableCorruptionGate(gated.RequiredCorruptionPhase)
            && player.TryGetModPlayer(out RighteousnessPlayer rp))
        {
            rp.NotifyTier1CorruptItemActivity(gated.Tier1CorruptionRateMultiplier, applyUseImpulse: false);
        }
    }

    public override void ModifyTooltips(Item item, List<TooltipLine> tooltips)
    {
        if (Main.dedServ || Main.LocalPlayer is not { active: true } player || !player.TryGetModPlayer(out RighteousnessPlayer rp))
            return;

        if (item.ModItem is ICorruptionGatedItem gated)
        {
            bool met = rp.MeetsCorruptionRank(gated.RequiredCorruptionPhase);
            string reqName = RighteousnessConfig.GetPhaseDisplayName(gated.RequiredCorruptionPhase);

            if (RighteousnessConfig.IsWearableCorruptionGate(gated.RequiredCorruptionPhase))
            {
                string text = met
                    ? $"Corruption Tier I ({reqName}): Satisfied — yields Corruption points while worn or used"
                    : $"Corruption Tier I ({reqName}): usable without penalty — inflicts Corruption points while worn or used";

                tooltips.Add(new TooltipLine(Mod, "CorruptionGate", text)
                {
                    OverrideColor = met ? new Color(185, 225, 165) : new Color(255, 178, 102)
                });
            }
            else
            {
                string text = met
                    ? $"Corruption Pact: {reqName} (Satisfied)"
                    : $"Requires {reqName} — will devour the unworthy upon use";

                tooltips.Add(new TooltipLine(Mod, "CorruptionGate", text)
                {
                    OverrideColor = met ? new Color(185, 225, 165) : new Color(245, 58, 78)
                });
            }
        }

        if (item.ModItem is ISanctuaryOfferingItem offering)
        {
            tooltips.Add(new TooltipLine(Mod, "SanctuaryOffering",
                $"Sanctuary Offering (Tier {offering.OfferingTier}): surrender for +{offering.RighteousnessGain:0.#} Righteousness")
            {
                OverrideColor = new Color(140, 228, 255)
            });
        }
    }
}

public static class RighteousnessNpcHelper
{
    public static bool CanInteract(ModNPC npc, Player player)
    {
        if (npc is not IRighteousnessGatedNPC gated)
            return true;

        return player.TryGetModPlayer(out RighteousnessPlayer rp)
            && rp.MeetsRighteousnessRank(gated.MinRequiredPhase);
    }
}
