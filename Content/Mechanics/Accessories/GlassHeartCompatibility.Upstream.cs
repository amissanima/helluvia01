#nullable enable
using Terraria;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Mechanics.Perks;
namespace helluvia01.Content.Mechanics.Accessories;

internal static partial class GlassHeartCompatibility
{
    static partial void CheckUpstream(Player player, ref bool allowed)
    {
        if (player.TryGetModPlayer(out ChallengePlayer challenge) && challenge.ActiveProfile != null)
            allowed = false;
        if (player.TryGetModPlayer(out PerkPlayer perks))
        {
            // These effects depend on the original hit size or own the death prevention path.
            if (perks.LastChanceWheel.IsActive ||
                perks.GetEffectiveStacks(nameof(SavingGracePerk)) > 0 ||
                perks.GetEffectiveStacks(nameof(CovenantOfNineLivesPerk)) > 0 ||
                perks.GetEffectiveStacks(nameof(TriadOfPerditionPerk)) > 0 ||
                perks.GetEffectiveStacks(nameof(EdictOfZeroFrameMercyPerk)) > 0 ||
                perks.GetEffectiveStacks(nameof(FalseProphetsGospelPerk)) > 0 ||
                perks.GetEffectiveStacks(nameof(TheMidasPact)) > 0)
                allowed = false;
        }
    }
}
