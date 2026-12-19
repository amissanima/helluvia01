#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Orbs;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

/// <summary>
/// Чат-команда быстрого тестирования всех фаз, анимаций и порогов Axiom Orbs:
/// /minaphase <intro|p1|meditate|p2|p25|desp|apotheosis|death|clear> [orbs]
/// </summary>
public sealed class MinaDebugCommand : ModCommand
{
    public override CommandType Type => CommandType.World;
    public override string Command => "minaphase";
    public override string Usage => "/minaphase <intro|p1|meditate|p2|p25|desp|apotheosis|death|clear> [orbs]";
    public override string Description => "Spawns (if needed) and jumps MinaTheWitchBoss to a phase or Axiom Orb tier.";

    public override void Action(CommandCaller caller, string input, string[] args)
    {
        if (args.Length == 0)
        {
            caller.Reply($"Usage: {Usage}", Color.Violet);
            return;
        }

        string key = args[0].ToLowerInvariant();
        int bossType = ModContent.NPCType<MinaTheWitchBoss>();

        if (key is "clear" or "kill" or "stop")
        {
            for (int i = 0; i < Main.maxNPCs; i++)
                if (Main.npc[i].active && Main.npc[i].type == bossType)
                    Main.npc[i].active = false;

            string? ns = typeof(MinaTheWitchBoss).Namespace;
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (p.active && p.ModProjectile?.GetType().Namespace == ns)
                    p.Kill();
            }

            caller.Reply("MinaTheWitchBoss and her projectiles cleared.", Color.LightGreen);
            return;
        }

        MinaTheWitchBoss.BossPhaseState? targetState = key switch
        {
            "intro" => MinaTheWitchBoss.BossPhaseState.IntroRitual,
            "p1" or "phase1" => MinaTheWitchBoss.BossPhaseState.Phase1_HexWaltz,
            "meditate" or "hell" or "p2t" => MinaTheWitchBoss.BossPhaseState.Phase2Transition_MeditationHell,
            "p2" or "phase2" => MinaTheWitchBoss.BossPhaseState.Phase2_UnboundArcana,
            "p25" or "schism" => MinaTheWitchBoss.BossPhaseState.Phase25_AxiomSchism,
            "desp" or "sampo" => MinaTheWitchBoss.BossPhaseState.Desperate_SampoCollapse,
            "apotheosis" or "apo" => MinaTheWitchBoss.BossPhaseState.Desperate_TrueAxiomApotheosis,
            "death" or "nova" => MinaTheWitchBoss.BossPhaseState.DeathSupernova,
            _ => null
        };

        if (!targetState.HasValue)
        {
            caller.Reply($"Unknown phase '{args[0]}'. {Usage}", Color.OrangeRed);
            return;
        }

        int? overrideOrbs = (args.Length >= 2 && int.TryParse(args[1], out int parsed)) ? parsed : null;
        if (overrideOrbs.HasValue)
            caller.Player.GetModPlayer<AxiomOrbPlayer>().SetDebugOrbCount(overrideOrbs.Value);

        MinaTheWitchBoss? boss = null;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            if (Main.npc[i].active && Main.npc[i].type == bossType && Main.npc[i].ModNPC is MinaTheWitchBoss existing)
            {
                boss = existing;
                break;
            }
        }

        if (boss is null)
        {
            Vector2 spawnPos = caller.Player.Center + new Vector2(0f, -300f);
            int idx = NPC.NewNPC(new EntitySource_DebugCommand(input), (int)spawnPos.X, (int)spawnPos.Y, bossType);
            if (idx < 0 || idx >= Main.maxNPCs || Main.npc[idx].ModNPC is not MinaTheWitchBoss spawned)
            {
                caller.Reply("Failed to spawn MinaTheWitchBoss.", Color.OrangeRed);
                return;
            }
            boss = spawned;
        }

        boss.DebugForcePhase(targetState.Value, caller.Player, overrideOrbs);
        caller.Reply($"MinaTheWitchBoss -> {targetState.Value} (Orbs: {boss.OrbProfile.OrbCount})", Color.Violet);
    }
}

public sealed partial class MinaTheWitchBoss
{
    public void DebugForcePhase(BossPhaseState state, Player player, int? overrideOrbs = null)
    {
        if (overrideOrbs.HasValue)
        {
            _orbProfile = MinaOrbScaleProfile.FromOrbCount(overrideOrbs.Value);
            NPC.lifeMax = (int)(Balance.BaseMaxLife * _orbProfile.HealthMultiplier);
        }

        _initialized = true;
        _covenantState = EvaluatePlayerCovenants(player);
        _meditationAnchor = player.Center + new Vector2(0f, -40f);

        _phase2Triggered = state is BossPhaseState.Phase2Transition_MeditationHell
            or BossPhaseState.Phase2_UnboundArcana
            or BossPhaseState.Phase25_AxiomSchism
            or BossPhaseState.Desperate_SampoCollapse
            or BossPhaseState.Desperate_TrueAxiomApotheosis
            or BossPhaseState.DeathSupernova;

        _phase25Triggered = state is BossPhaseState.Phase25_AxiomSchism
            or BossPhaseState.Desperate_SampoCollapse
            or BossPhaseState.Desperate_TrueAxiomApotheosis
            or BossPhaseState.DeathSupernova;

        _desperateTriggered = state is BossPhaseState.Desperate_SampoCollapse
            or BossPhaseState.Desperate_TrueAxiomApotheosis
            or BossPhaseState.DeathSupernova;

        _apotheosisTriggered = state is BossPhaseState.Desperate_TrueAxiomApotheosis or BossPhaseState.DeathSupernova;
        _readyToDie = false;

        NPC.life = state switch
        {
            BossPhaseState.IntroRitual or BossPhaseState.Phase1_HexWaltz => NPC.lifeMax,
            BossPhaseState.Phase2Transition_MeditationHell => Math.Max(2, (int)(NPC.lifeMax * Balance.Phase2HealthRatio)),
            BossPhaseState.Phase2_UnboundArcana => Math.Max(2, (int)(NPC.lifeMax * 0.55f)),
            BossPhaseState.Phase25_AxiomSchism => Math.Max(2, (int)(NPC.lifeMax * Balance.Phase25HealthRatio)),
            _ => Math.Max(1, (int)(NPC.lifeMax * Balance.DesperateHealthRatio))
        };

        TransitionTo(state);
    }
}
