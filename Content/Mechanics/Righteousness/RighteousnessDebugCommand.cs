#nullable enable
using System;
using System.Globalization;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using helluvia01.Content.Buffs.Righteous;

namespace helluvia01.Content.Mechanics.Righteousness;

public sealed class RighteousnessDebugCommand : ModCommand
{
    public override string Command => "right";
    public override CommandType Type => CommandType.World;
    public override string Usage => "/right <status | set <value|phase> | add <delta> | debuff [brand|shackle|blind|disarm|poly|stupor|both|clear] [sec] | ambush [force] | pass>";
    public override string Description => "Debug tools for the Righteousness scale, debuffs, and Azure Portal ambush.";

    public override void Action(CommandCaller caller, string input, string[] args)
    {
        if (caller.Player is not { active: true } player)
        {
            caller.Reply("This command must be executed by an active player.", Color.OrangeRed);
            return;
        }

        if (!player.TryGetModPlayer(out RighteousnessPlayer rp))
        {
            caller.Reply("RighteousnessPlayer is not attached.", Color.OrangeRed);
            return;
        }

        if (args.Length == 0 || args[0].Equals("status", StringComparison.OrdinalIgnoreCase))
        {
            ReplyStatus(caller, rp);
            return;
        }

        switch (args[0].ToLowerInvariant())
        {
            case "set": HandleSet(caller, rp, args); break;
            case "add": HandleAdd(caller, rp, args); break;
            case "debuff": HandleDebuff(caller, player, rp, args); break;
            case "ambush": HandleAmbush(caller, player, args); break;
            case "pass":
                rp.GrantPortalSanctuaryPass();
                caller.Reply("Portal Sanctuary Pass granted. CanEnterSanctuary = true.", new Color(255, 226, 148));
                break;
            default:
                caller.Reply($"Unknown subcommand '{args[0]}'. Usage: {Usage}", Color.OrangeRed);
                break;
        }
    }

    private static void HandleSet(CommandCaller caller, RighteousnessPlayer rp, string[] args)
    {
        if (args.Length < 2 || !TryParseValueOrPhase(args[1], out float target))
        {
            caller.Reply("Usage: /right set <-100..100 | anathema|apostate|heretic|tainted|unmarked|devout|consecrated|sanctified|exalted>", Color.OrangeRed);
            return;
        }

        float clamped = Math.Clamp(target, RighteousnessConfig.MinValue, RighteousnessConfig.MaxValue);
        rp.ModifyRighteousness(clamped - rp.Value, sync: true);
        caller.Reply($"Righteousness set to {rp.Value:+0.0;-0.0;0.0} ({RighteousnessConfig.GetPhaseDisplayName(rp.Phase)}).", RighteousnessConfig.GetPhaseColor(rp.Phase));
    }

    private static void HandleAdd(CommandCaller caller, RighteousnessPlayer rp, string[] args)
    {
        if (args.Length < 2 || !float.TryParse(args[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float delta))
        {
            caller.Reply("Usage: /right add <delta> (e.g. /right add -25)", Color.OrangeRed);
            return;
        }

        rp.ModifyRighteousness(delta, sync: true);
        caller.Reply($"Righteousness changed by {delta:+0.0;-0.0;0.0} -> {rp.Value:+0.0;-0.0;0.0} ({RighteousnessConfig.GetPhaseDisplayName(rp.Phase)}).", RighteousnessConfig.GetPhaseColor(rp.Phase));
    }

    private static void HandleDebuff(CommandCaller caller, Player player, RighteousnessPlayer rp, string[] args)
    {
        string mode = args.Length >= 2 ? args[1].ToLowerInvariant() : "both";
        int seconds = 6;
        if (args.Length >= 3 && int.TryParse(args[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedSec))
            seconds = Math.Clamp(parsedSec, 1, 120);

        int brand = ModContent.BuffType<SanctumBrandDebuff>();
        int shackle = ModContent.BuffType<PenitentShackleDebuff>();
        int blind = ModContent.BuffType<AzureBlindnessDebuff>();
        int disarm = ModContent.BuffType<AzureDisarmDebuff>();
        int poly = ModContent.BuffType<AzurePolymorphDebuff>();
        int stupor = ModContent.BuffType<AzureStuporDebuff>();

        if (mode == "clear")
        {
            player.ClearBuff(brand);
            player.ClearBuff(shackle);
            player.ClearBuff(blind);
            player.ClearBuff(disarm);
            player.ClearBuff(poly);
            player.ClearBuff(stupor);
            caller.Reply("Cleared all Righteous debuffs.", new Color(152, 214, 242));
            return;
        }

        int ticks = seconds * 60;
        switch (mode)
        {
            case "brand": player.AddBuff(brand, ticks); break;
            case "shackle": player.AddBuff(shackle, ticks); break;
            case "blind": player.AddBuff(blind, ticks); break;
            case "disarm": player.AddBuff(disarm, ticks); break;
            case "poly": player.AddBuff(poly, ticks); break;
            case "stupor": player.AddBuff(stupor, ticks); break;
            case "both":
                player.AddBuff(brand, ticks);
                player.AddBuff(shackle, ticks);
                break;
            default:
                caller.Reply("Usage: /right debuff [brand|shackle|blind|disarm|poly|stupor|both|clear] [seconds]", Color.OrangeRed);
                return;
        }

        caller.Reply($"Applied '{mode}' for {seconds}s (CorruptionRatio: {rp.CorruptionRatio:P0}).", new Color(115, 226, 255));
    }

    private static void HandleAmbush(CommandCaller caller, Player player, string[] args)
    {
        bool force = args.Length >= 2 && args[1].Equals("force", StringComparison.OrdinalIgnoreCase);

        if (AzureAmbushSystem.IsActive)
        {
            caller.Reply($"Azure Ambush is already active (State: {AzureAmbushSystem.State}).", Color.Orange);
            return;
        }

        bool started = AzureAmbushSystem.TryForceStart(player, ignoreEnvironmentGuards: force);
        caller.Reply(
            started
                ? (force ? "Azure Portal Ambush forced (guards bypassed)." : "Azure Portal Ambush triggered.")
                : "Ambush blocked by environment guards (boss/event, town NPCs, Underworld, or cramped cave). Use '/right ambush force'.",
            started ? new Color(115, 226, 255) : Color.Orange
        );
    }

    private static void ReplyStatus(CommandCaller caller, RighteousnessPlayer rp)
    {
        caller.Reply(
            $"[{RighteousnessConfig.GetPhaseDisplayName(rp.Phase)}] Value: {rp.Value:+0.0;-0.0;0.0} | Drift/5s: {rp.LastDriftPerInterval:+0.00;-0.00;0.00}\n" +
            $"Prices: {rp.PriceMultiplier:0.00}x | Potions: {(rp.PotionHealMultiplier - 1f) * 100f:+0;-0;0}% | " +
            $"Occult Dmg: +{rp.OccultDamageBonus * 100f:0}% | Distortion: {rp.DistortionMultiplier:0.00}x\n" +
            $"Sanctuary Access: {rp.CanEnterSanctuary} (PortalPass: {rp.HasPortalSanctuaryPass}, Offerings: {rp.TotalSanctuaryOfferings}) | Ambush: {AzureAmbushSystem.State}",
            RighteousnessConfig.GetPhaseColor(rp.Phase)
        );
    }

    private static bool TryParseValueOrPhase(string token, out float value)
    {
        if (float.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
            return true;

        value = token.ToLowerInvariant() switch
        {
            "anathema" => -100f,
            "apostate" => -80f,
            "heretic" => -55f,
            "tainted" => -25f,
            "unmarked" or "neutral" or "reset" => 0f,
            "devout" => 25f,
            "consecrated" => 55f,
            "sanctified" => 80f,
            "exalted" => 100f,
            _ => float.NaN
        };

        return !float.IsNaN(value);
    }
}
