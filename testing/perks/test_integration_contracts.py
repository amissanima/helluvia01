"""Static guards at the legacy PerkPlayer integration boundaries."""
from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2] / 'Content'


class IntegrationContracts(unittest.TestCase):
    def test_combat_compatibility_gates_use_active_not_owned_perks(self):
        for path in ('Mechanics/Accessories/GlassHeartCompatibility.Upstream.cs',
                     'Mechanics/NPCs/Bosses/MestarienMestari/MestarienMestari.Covenants.cs'):
            with self.subTest(path=path):
                text = (ROOT / path).read_text(encoding='utf-8-sig')
                self.assertIn('.GetEffectiveStacks(', text)
                self.assertNotIn('.GetStacks(', text)

    def test_relic_gate_uses_same_eligibility_as_roll(self):
        text = (ROOT / 'Items/BloodOathRelic.cs').read_text(encoding='utf-8-sig')
        self.assertIn('perk.IsUnlocked(player) && perkPlayer.GetStacks(perk.Name) < perk.MaxStacks', text)


if __name__ == '__main__':
    unittest.main()
