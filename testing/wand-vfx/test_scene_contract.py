"""Source-level integration guards; not a substitute for live rendering."""
import unittest
from pathlib import Path
ROOT = Path(__file__).resolve().parents[2] / 'Content'
VIS = (ROOT/'Mechanics/TinkerWands/Systems/TinkerWandVisualSystem.cs').read_text(encoding='utf-8-sig')
DRAW = (ROOT/'Particles/EffectDrawing.TinkerWands.cs').read_text(encoding='utf-8-sig')

class SceneContracts(unittest.TestCase):
    def test_idle_hook_skips_batch(self):
        hook = VIS.split('orig(self);', 1)[1].split('sb.Begin(', 1)[0]
        self.assertIn('_effects.Count == 0', hook)
        self.assertIn('NoitaWandBase', hook)
    def test_omega_shows_ballistic_heading_after_steering(self):
        rail = DRAW.split('if (isReturn)', 1)[1].split('DrawUltraHDLightningCluster', 1)[0]
        self.assertIn('stateTimer <= 20', rail)
        self.assertIn('velocity.SafeNormalize', rail)
    def test_normal_healing_ring_is_exact(self):
        radius = DRAW.split('float curRadius = isNolla', 1)[1].split(';',1)[0]
        self.assertEqual(radius.rsplit(':',1)[-1].strip(), 'radiusPx')
    def test_transients_use_live_viewport(self):
        hook = VIS.split('orig(self);', 1)[1].split('private static void DrawTransient', 1)[0]
        self.assertIn('GetFullViewportRect', hook)
        self.assertIn('Intersects', hook)
    def test_world_post_yields_to_boss(self):
        for name in ('TryConsumePostPulseCooldown','PunchCamera','OnBlackHoleTick','OnOmegaSawbladeReturnTick','OnOmegaSawbladeReturnTrigger','OnOmegaSawbladeSelfHit'):
            block = VIS.split(' ' + name + '(', 1)[1].split('\n        }',1)[0]
            self.assertIn('BossSceneActive', block, name)
    def test_render_pass_caps_optional_ribbon_meshes(self):
        hook = VIS.split('private static void OnDrawProjectiles',1)[1]
        self.assertLess(hook.index('BeginWandDrawPass'), hook.index('orig(self)'))
        self.assertIn('trailWorldPoints.Length >= 3 && TryReserveWandRibbon()', DRAW)
    def test_drill_has_stable_line(self):
        self.assertIn('new Vector2(lengthPx, 22f)', DRAW)
    def test_hud_uses_actual_cooldown(self):
        self.assertIn('engine.LastAppliedCooldownTicks', VIS)

if __name__ == '__main__': unittest.main()
