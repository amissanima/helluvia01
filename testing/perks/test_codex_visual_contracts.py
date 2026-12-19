"""Source guards for render ordering and sharing; SealProbeRunner verifies pixels."""
from pathlib import Path
import unittest

UI = Path(__file__).resolve().parents[2] / 'Content' / 'UI'
CODEX = (UI / 'PerkSelectionUISystem.Codex.cs').read_text(encoding='utf-8-sig')
TOOLTIP = (UI / 'CustomToottipRenderer.cs').read_text(encoding='utf-8-sig')


class CodexVisualContracts(unittest.TestCase):
    def test_pact_record_uses_the_tooltip_pentagram_surface(self):
        self.assertIn('CustomTooltipRenderer.DrawPentagramCardPanel(', CODEX)
        self.assertEqual(TOOLTIP.count('DrawPentagramCardPanel('), 2, 'expected one implementation and its tooltip caller')

    def test_ledger_centers_the_icon_without_centering_the_seal(self):
        row = CODEX.split('private void DrawCodexEntry(', 1)[1].split('private void DrawDetails(', 1)[0]
        self.assertRegex(row, r'Rectangle art = new\(plate\.Center\.X - (\d+), plate\.Center\.Y - \1, \d+, \d+\)')

    def test_ledger_draws_the_plate_sigil_before_either_icon(self):
        row = CODEX.split('private void DrawCodexEntry(', 1)[1].split('private void DrawDetails(', 1)[0]
        self.assertIn('EffectDrawing.DrawCodexIconPentagram(', row)
        sigil = row.index('EffectDrawing.DrawCodexIconPentagram(')
        self.assertLess(sigil, row.index('DrawPerkSigilIcon('))
        self.assertLess(sigil, row.index('DrawHereticSigilIcon('))
