#nullable enable
using Terraria;
namespace helluvia01.Content.Mechanics.Accessories;

/// <summary>Branch-neutral safety policy. Add the typed upstream adapter when perks/challenges exist.</summary>
internal static partial class GlassHeartCompatibility
{
    internal static bool AllowsDeferral(Player player)
    {
        // Post-Moon Lord item: conservative protection for 1 HP and 100 HP challenge modes,
        // even on branches without the challenge/PerkPlayer types.
        if (player.statLifeMax2 < GlassHeartProfile.Default.Damage.MinimumMaxLife) return false;
        bool allowed = true;
        CheckUpstream(player, ref allowed);
        return allowed;
    }
    static partial void CheckUpstream(Player player, ref bool allowed);
}
