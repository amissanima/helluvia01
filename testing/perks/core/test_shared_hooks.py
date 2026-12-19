"""Regression guards for wiring at Terraria gameplay hook boundaries."""
from pathlib import Path
import unittest

PERKS = Path(__file__).resolve().parents[3] / 'Content/Mechanics/Perks'


class SharedHooks(unittest.TestCase):
    def test_basic_tradeoff_separates_boons_from_harmful_deltas(self):
        source = (PERKS / 'BasicPerkStats.cs').read_text(encoding='utf-8-sig')
        self.assertIn('PerkStatPipeline.ResolveDownside', source)
        self.assertIn('PerkStatPipeline.Resolve(player', source)
        self.assertNotIn('1f + IncomingDamageTakenPerStack * stacks', source)

    def test_eclipse_uses_the_aura_owner_for_enemy_tolls(self):
        source = (PERKS / 'PerksGlobalNPC.cs').read_text(encoding='utf-8-sig')
        self.assertIn('FindSanctuaryOwner', source)
        self.assertIn('ResolveDownside(sanctuaryOwner, nameof(EclipseMartyrPerk)', source)
        self.assertIn('if (Main.netMode != NetmodeID.MultiplayerClient && npc.life < npc.lifeMax)', source)

    def test_only_authority_creates_extra_hostile_projectiles(self):
        source = (PERKS / 'PerksGlobalProjectile.cs').read_text(encoding='utf-8-sig')
        self.assertIn('Main.netMode != NetmodeID.MultiplayerClient && cfg.ExtraHostileProjectile', source)
        self.assertNotIn('ApplyScaleAndHitbox(Main.projectile[idx]', source)
        self.assertNotIn('override void ModifyDamageHitbox', source)
        self.assertIn('projectile.position = networkPosition;', source)

    def test_ink_preview_cannot_supply_gameplay_effects(self):
        source = (PERKS / 'CovenantPerks.cs').read_text(encoding='utf-8-sig')
        ink = source.split('public sealed class InkBleedCovenantPerk', 1)[1].split('public sealed class RadiantStigmaPerk', 1)[0]
        self.assertNotIn('CovenantVisualSystem.IsInsideInkPool', ink)
        self.assertIn('InkPoolState.FindOwner', ink)


if __name__ == '__main__':
    unittest.main()