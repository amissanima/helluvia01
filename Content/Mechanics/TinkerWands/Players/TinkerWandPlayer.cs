using Terraria;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.TinkerWands.Projectiles;

namespace helluvia01.Content.Mechanics.TinkerWands.Players
{
    public class TinkerWandPlayer : ModPlayer
    {
        public int CircleOfVigourHealCooldown;

        public override void ResetEffects()
        {
            if (CircleOfVigourHealCooldown > 0)
                CircleOfVigourHealCooldown--;
        }

        public bool HasActiveChanneledSawblade() => HasActiveChanneledSawblade(null);

        public bool HasActiveChanneledSawblade(Item sourceWand)
        {
            int sawType = ModContent.ProjectileType<OmegaSawbladeProjectile>();
            foreach (Projectile p in Main.ActiveProjectiles)
            {
                if (p.owner == Player.whoAmI && p.type == sawType && p.ModProjectile is OmegaSawbladeProjectile saw && saw.IsChanneling && (sourceWand == null || saw.ChannelsFrom(sourceWand)))
                    return true;
            }
            return false;
        }

        public static int CountActiveNoitaProjectiles(int ownerWhoAmI)
        {
            int count = 0;
            foreach (Projectile p in Main.ActiveProjectiles)
            {
                if (p.owner == ownerWhoAmI && p.ModProjectile is NoitaSpellProjectileBase)
                    count++;
            }
            return count;
        }
    }
}