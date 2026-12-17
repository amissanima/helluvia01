#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace helluvia01.Content.NPCs.Bosses.MestarienMestari;

public sealed class MestarienDebugCommand : ModCommand
{
    public override CommandType Type => CommandType.World;
    public override string Command => "gmphase";
    public override string Usage => "/gmphase <astrolabe|salt|p1|p2t|p2|ult2|p3|death|clear> [orbs]";
    public override string Description => "Spawns (if needed) and jumps Mestarien Mestari directly to the specified phase.";

    public override void Action(CommandCaller caller, string input, string[] args)
    {
        if (args.Length == 0)
        {
            caller.Reply($"Usage: {Usage}", Color.Gold);
            return;
        }

        string key = args[0].ToLowerInvariant();
        int bossType = ModContent.NPCType<MestarienMestari>();

        // Быстрая очистка арены и босса
        if (key is "clear" or "kill" or "stop")
        {
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                if (Main.npc[i].active && Main.npc[i].type == bossType)
                    Main.npc[i].active = false;
            }

            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (p.active && p.hostile && p.ModProjectile?.Mod == Mod)
                    p.Kill();
            }

            caller.Reply("Mestarien Mestari and boss projectiles cleared.", Color.LightGreen);
            return;
        }

        MestarienMestari.BossPhaseState? targetState = key switch
        {
            "intro" => MestarienMestari.BossPhaseState.IntroRitual,
            "p1" or "phase1" => MestarienMestari.BossPhaseState.Phase1_MeasuredConclave,
            "p2t" or "rings" => MestarienMestari.BossPhaseState.Phase2Transition_AlchemicalRings,
            "p2" or "phase2" => MestarienMestari.BossPhaseState.Phase2_UnboundWandcraft,
            "p25" => MestarienMestari.BossPhaseState.Phase25_SunkenConclave,
            "ult1" => MestarienMestari.BossPhaseState.Ultimate1_SauvanYdin,
            "ult2" or "eyes" => MestarienMestari.BossPhaseState.Ultimate2_ThousandEyes,
            "p3" or "phase3" => MestarienMestari.BossPhaseState.Phase3_SovereignConclave,
            "astrolabe" or "astro" or "desp" => MestarienMestari.BossPhaseState.Desperate_AstrolabeCollapse,
            "salt" or "apotheosis" => MestarienMestari.BossPhaseState.Desperate_SaltApotheosis,
            "death" or "nova" => MestarienMestari.BossPhaseState.DeathSupernova,
            _ => null
        };

        if (!targetState.HasValue)
        {
            caller.Reply($"Unknown phase '{args[0]}'. {Usage}", Color.OrangeRed);
            return;
        }

        int? overrideOrbs = null;
        if (args.Length >= 2 && int.TryParse(args[1], out int parsedOrbs))
            overrideOrbs = parsedOrbs;

        Player player = caller.Player;
        MestarienMestari? boss = null;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (npc.active && npc.type == bossType && npc.ModNPC is MestarienMestari existing)
            {
                boss = existing;
                break;
            }
        }

        // Если босса нет — спавним его прямо над игроком
        if (boss is null)
        {
            Vector2 spawnPos = player.Center + new Vector2(0f, -340f);
            int idx = NPC.NewNPC(new EntitySource_DebugCommand(input), (int)spawnPos.X, (int)spawnPos.Y, bossType);
            if (idx < 0 || idx >= Main.maxNPCs || Main.npc[idx].ModNPC is not MestarienMestari spawned)
            {
                caller.Reply("Failed to spawn Mestarien Mestari.", Color.OrangeRed);
                return;
            }

            boss = spawned;
        }

        boss.DebugForcePhase(targetState.Value, player, overrideOrbs);
        caller.Reply($"Mestarien Mestari -> {targetState.Value} (Orbs: {boss.OrbProfile.OrbCount})", Color.Gold);
    }
}