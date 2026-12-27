#nullable enable
using System.Collections.Generic;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

public sealed partial class MinaTheWitchBoss
{
    /// <summary>
    /// Мгновенно убирает всех враждебных мобов с карты при старте боя с Миной
    /// (сохраняет саму Мину, городских NPC, связанных/питомцев, мирных существ и манекены).
    /// </summary>
    internal void DespawnAllHostileMobsForEncounter()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            if (i == NPC.whoAmI)
                continue;

            NPC other = Main.npc[i];
            if (!other.active || other.type == Type)
                continue;

            if (!MinaEncounterSpawnSuppressionGlobalNPC.IsHostileEnemyToClear(other))
                continue;

            other.active = false;
            other.life = 0;
            other.netUpdate = true;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.SyncNPC, number: i);
        }
    }
}

/// <summary>
/// Глобальный контроллер спавна на время боя с Миной:
/// полностью блокирует естественный и событийный спавн любых врагов, пока Мина активна в мире
/// (работает и поверх модов вроде Calamity / Fargo's Souls).
/// </summary>
public sealed class MinaEncounterSpawnSuppressionGlobalNPC : GlobalNPC
{
    internal static bool IsMinaEncounterActive()
    {
        int minaType = ModContent.NPCType<MinaTheWitchBoss>();
        return minaType > 0 && NPC.AnyNPCs(minaType);
    }

    internal static bool IsHostileEnemyToClear(NPC npc)
    {
        if (npc.friendly
            || npc.townNPC
            || npc.isLikeATownNPC
            || npc.CountsAsACritter
            || npc.type == NPCID.TargetDummy
            || NPCID.Sets.ActsLikeTownNPC[npc.type]
            || NPCID.Sets.IsTownSlime[npc.type]
            || NPCID.Sets.TownCritter[npc.type])
            return false;

        return true;
    }

    public override void EditSpawnRate(Player player, ref int spawnRate, ref int maxSpawns)
    {
        if (!IsMinaEncounterActive())
            return;

        spawnRate = int.MaxValue;
        maxSpawns = 0;
    }

    public override void EditSpawnPool(IDictionary<int, float> pool, NPCSpawnInfo spawnInfo)
    {
        if (!IsMinaEncounterActive())
            return;

        pool.Clear();
    }

    public override void OnSpawn(NPC npc, IEntitySource source)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        if (!IsMinaEncounterActive())
            return;

        if (npc.type == ModContent.NPCType<MinaTheWitchBoss>())
            return;

        // Страховка против принудительного спавна событийных/модовых врагов в обход EditSpawnPool
        if (source is EntitySource_SpawnNPC && IsHostileEnemyToClear(npc))
        {
            npc.active = false;
            npc.life = 0;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.SyncNPC, number: npc.whoAmI);
        }
    }
}
