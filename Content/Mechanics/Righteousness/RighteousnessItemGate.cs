#nullable enable
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Righteousness;

/// <summary>
/// Контракт для святого оружия/предметов, требующих определённого ранга Праведности (например, Exalted).
/// </summary>
public interface IRighteousnessGatedItem
{
    AlignmentPhase RequiredRighteousnessPhase { get; }
    string UnworthyRefusalText(Player player) => $"Requires {RequiredRighteousnessPhase} Righteousness.";
}

public sealed class RighteousnessGateGlobalItem : GlobalItem
{
    private int _refusalFeedbackCooldown;

    public override bool InstancePerEntity => true;

    public override void UpdateInventory(Item item, Player player)
    {
        if (_refusalFeedbackCooldown > 0)
            _refusalFeedbackCooldown--;
    }

    public override bool CanUseItem(Item item, Player player)
    {
        if (item.ModItem is not IRighteousnessGatedItem gated)
            return base.CanUseItem(item, player);

        if (!player.TryGetModPlayer(out RighteousnessPlayer rp))
            return false;

        if (rp.Phase >= gated.RequiredRighteousnessPhase)
            return base.CanUseItem(item, player);

        if (!Main.dedServ && player.whoAmI == Main.myPlayer && _refusalFeedbackCooldown <= 0)
        {
            _refusalFeedbackCooldown = 45;
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = -0.35f, Volume = 0.55f }, player.Center);
            CombatText.NewText(player.Hitbox, new Color(228, 236, 250), gated.UnworthyRefusalText(player), dramatic: false);
        }

        return false;
    }

    public override void ModifyTooltips(Item item, List<TooltipLine> tooltips)
    {
        if (item.ModItem is not IRighteousnessGatedItem gated)
            return;

        Player p = Main.LocalPlayer;
        bool satisfied = p != null && p.active && p.TryGetModPlayer(out RighteousnessPlayer rp) && rp.Phase >= gated.RequiredRighteousnessPhase;
        string status = satisfied ? "(Satisfied)" : "(Unworthy — Locked)";
        Color col = satisfied ? new Color(215, 245, 225) : new Color(255, 165, 175);

        tooltips.Add(new TooltipLine(
            Mod,
            "RighteousnessGateStatus",
            $"Righteousness Oath: {gated.RequiredRighteousnessPhase} {status}"
        )
        {
            OverrideColor = col
        });
    }
}
