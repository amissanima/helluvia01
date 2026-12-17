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
    public override string Usage => "/gmphase <p1|p2t|p2|p25|ult1|ult2|p3|astrolabe|salt|death|clear> [attack|list] [orbs]";
    public override string Description => "Spawns (if needed) and jumps Mestarien Mestari to a phase or specific attack.";

    private const string Phase2AttackList = "flame, corner, orbit, rift, arena, acid, poly, tp, deluge, circle, needles";
    private const string Phase3AttackList = "corners(a1), arbiter(a2), saws(a3), stars(a4), colossal, sweep, dropsaw, lattice";
    private const string AstrolabeAttackList = "a1(eyes), a2(bw), a3(giant), a4(rapid), a5(grid), a6(spin), a7(corridor), a8(gold)";

    public override void Action(CommandCaller caller, string input, string[] args)
    {
        if (args.Length == 0)
        {
            caller.Reply($"Usage: {Usage}", Color.Gold);
            return;
        }

        string key = args[0].ToLowerInvariant();
        int bossType = ModContent.NPCType<MestarienMestari>();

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

        // Разбор аргументов: [attack|list] [orbs] ИЛИ [orbs]
        string? attackKey = null;
        int? overrideOrbs = null;

        if (args.Length >= 2)
        {
            if (int.TryParse(args[1], out int parsedOrbs))
            {
                overrideOrbs = parsedOrbs;
            }
            else
            {
                attackKey = args[1].ToLowerInvariant();
                if (args.Length >= 3 && int.TryParse(args[2], out int parsedOrbs2))
                    overrideOrbs = parsedOrbs2;
            }
        }

        // Подсказка по списку атак прямо в чат
        if (attackKey is "list" or "help" or "?")
        {
            string listText = targetState.Value switch
            {
                MestarienMestari.BossPhaseState.Phase2_UnboundWandcraft => $"Phase 2 attacks: {Phase2AttackList}",
                MestarienMestari.BossPhaseState.Phase3_SovereignConclave => $"Phase 3 attacks: {Phase3AttackList}",
                MestarienMestari.BossPhaseState.Desperate_AstrolabeCollapse => $"Astrolabe attacks: {AstrolabeAttackList}",
                _ => $"No individual sub-attacks registered for {targetState.Value}."
            };
            caller.Reply(listText, Color.Gold);
            return;
        }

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

        if (!string.IsNullOrEmpty(attackKey))
        {
            if (boss.DebugTriggerAttack(attackKey, player, out string desc))
            {
                caller.Reply($"Mestarien Mestari -> {desc} (Orbs: {boss.OrbProfile.OrbCount})", Color.Gold);
            }
            else
            {
                string hint = targetState.Value switch
                {
                    MestarienMestari.BossPhaseState.Phase2_UnboundWandcraft => Phase2AttackList,
                    MestarienMestari.BossPhaseState.Phase3_SovereignConclave => Phase3AttackList,
                    MestarienMestari.BossPhaseState.Desperate_AstrolabeCollapse => AstrolabeAttackList,
                    _ => "none"
                };
                caller.Reply($"Unknown attack '{attackKey}' for {targetState.Value}. Available: {hint}", Color.OrangeRed);
            }
            return;
        }

        caller.Reply($"Mestarien Mestari -> {targetState.Value} (Orbs: {boss.OrbProfile.OrbCount})", Color.Gold);
    }
}