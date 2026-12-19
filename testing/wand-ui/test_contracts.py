"""Integration wiring checks for tML-only inventory and crafting hooks. Run directly."""
from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2]
WAND = ROOT / 'Content/Mechanics/TinkerWands'
ITEM = (WAND / 'Items/WandBase.cs').read_text(encoding='utf-8-sig')
UI = (ROOT / 'Content/UI/WandTinkerUI.cs').read_text(encoding='utf-8-sig')

class Contracts(unittest.TestCase):
    def test_upgrades_require_exact_unloaded_chassis(self):
        recipes = ''.join(p.read_text(encoding='utf-8-sig') for p in (WAND/'Wands').glob('*.cs'))
        for wand in ['CrackedMinesWand', 'WandOfSwiftness', 'WandOfMultitudes', 'WandOfDestruction', 'SauvanYdinWand']:
            self.assertFalse(f'.AddIngredient(ModContent.ItemType<{wand}>())' in recipes, wand + ' may consume loaded copy')
            self.assertIn(f'.AddIngredient<{wand}Chassis>()', recipes)
        self.assertIn('TrySealChassis', ITEM)

    def test_exchange_costs_a_chassis_and_lunar_bars(self):
        recipes = (WAND/'Wands/IconicNoitaWands.cs').read_text(encoding='utf-8-sig')
        self.assertEqual(recipes.count(' : TowerExchangeWand'), 4)
        exchange = recipes[recipes.index('class TowerExchangeWand'):recipes.index('class WandOfSwiftness')]
        for term in ['.AddIngredient(chassis)', 'ItemID.LunarBar', 'TileID.LunarCraftingStation', '.DisableDecraft()']:
            self.assertTrue(term in exchange, term)

    def test_editor_mutations_require_ownership(self):
        click = UI[UI.index('override void LeftClick'):UI.index('override void DrawSelf')]
        self.assertTrue('CanEdit' in click, 'stale wand can be edited')
        self.assertTrue('GetItem(' in click and 'QuickSpawnItem' not in click, 'ejection must keep full-inventory remainder')
        self.assertTrue('_closeButtonRect.Contains' in UI and 'TrySealChassis(' in UI)
        self.assertTrue('NetStateChanged()' in ITEM[ITEM.index('void CommitEdit'):ITEM.index('void RebuildEngine')])

    def test_item_resources_survive_edit_clone_net_and_save(self):
        for term in ['ReconfigurePreservingResources(', 'clone.Engine', 'writer.Write(Engine.CurrentMana)', 'writer.Write(Engine.CooldownTicks)',
                     'reader.ReadSingle()', 'tag.ContainsKey("WandMana")', 'tag.ContainsKey("WandCooldown")']:
            self.assertTrue(term in ITEM, term)

    def test_preview_and_portal_follow_compiled_result(self):
        shoot = ITEM[ITEM.index('override bool Shoot'):ITEM.index('protected virtual TooltipProfile BuildTooltipProfile')]
        self.assertLess(shoot.find('result.Shots.Count == 0') if 'result.Shots.Count == 0' in shoot else len(shoot), shoot.index('SpawnCastPortal'))
        preview_dir = ROOT / 'Content/UI'
        playback = preview_dir / 'WandPreviewPlayback.cs'
        self.assertTrue(playback.is_file())
        self.assertIn('engine.PreviewCast()', playback.read_text(encoding='utf-8-sig'))
        for term in ['LastCast', '_preview.Update(', 'WandPreviewPanel.Draw(']:
            self.assertIn(term, UI)
        self.assertNotIn('"Next: "', UI)
        renderer = ROOT / 'Content/Particles/EffectDrawing.WandPreview.cs'
        for file in [*preview_dir.glob('WandPreview*.cs'), renderer]:
            for side_effect in ['Projectile.NewProjectile', 'SpawnCompiledShots', 'SoundEngine', 'Lighting.',
                                'Dust.', 'Main.screenPosition', 'Main.rand', 'NetMessage', 'TryConsumeMana(',
                                'spriteBatch.Begin(', 'spriteBatch.End(', 'SetRenderTarget(']:
                self.assertNotIn(side_effect, file.read_text(encoding='utf-8-sig'), str(file))

    def test_cross_mod_presence_does_not_buff_damage(self):
        cross = (WAND/'Systems/TinkerWandCrossMod.cs').read_text(encoding='utf-8-sig')
        self.assertNotRegex(cross, r'return 1\.(?:25|12)f;')

    def test_first_wand_can_get_a_low_value_starter_bolt(self):
        cards = (WAND/'Items/WandSpellItem.cs').read_text(encoding='utf-8-sig')
        self.assertTrue('SpellId.SparkBolt' in cards and 'override void AddRecipes' in cards)
        self.assertTrue('Item.sellPrice(copper:' in cards, 'craftable starter card must not sell for two gold')

    def test_one_starter_only_for_new_crafts(self):
        mines = (WAND/'Wands/ProgressionWands.cs').read_text(encoding='utf-8-sig').split('class GildedVaultWand')[0]
        self.assertTrue('RecipeItemCreationContext' in mines and 'SpellId.SparkBolt' in mines and '.DisableDecraft()' in mines)

    def test_preset_wand_cannot_refresh_by_cloning_or_switching(self):
        presets = (WAND/'Wands/TestWand.cs').read_text(encoding='utf-8-sig')
        self.assertTrue('CopyForItem()' in presets and 'ReconfigurePreservingResources(' in presets)
    def test_only_channeling_source_pauses_regen(self):
        for source in [ITEM, (WAND/'Wands/TestWand.cs').read_text(encoding='utf-8-sig')]:
            self.assertIn('HasActiveChanneledSawblade(Item)', source.split('bool isChanneling = ')[1].split(';')[0])

    def test_preset_resources_round_trip(self):
        source = (WAND/'Wands/TestWand.cs').read_text(encoding='utf-8-sig')
        for hook in ['SaveData', 'LoadData', 'NetSend', 'NetReceive']:
            self.assertTrue('override void ' + hook in source, hook)

if __name__ == '__main__':
    unittest.main()
