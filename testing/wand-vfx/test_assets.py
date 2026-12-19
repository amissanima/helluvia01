"""Verify packaged Tinker Wand cues resolve to readable PCM samples."""
from pathlib import Path
import re
import unittest
import wave

ROOT = Path(__file__).resolve().parents[2]

class Assets(unittest.TestCase):
    def test_referenced_sounds_exist(self):
        folder = ROOT / 'Content/Assets/Sounds/TinkerWands'
        code = (ROOT / 'Content/Mechanics/TinkerWands/Systems/TinkerWandAudio.cs').read_text(encoding='utf-8-sig')
        names = set(re.findall(r'TryPlayCustom\("([A-Za-z0-9_]+)"', code)) | {'WandCast_Heavy','WandCast_Arcane'}
        for name in sorted(names):
            with self.subTest(name=name), wave.open(str(folder / (name + '.wav'))) as stream:
                self.assertEqual((stream.getsampwidth(), stream.getframerate()), (2, 44100))
                self.assertGreater(stream.getnframes(), 0)

if __name__ == '__main__':
    unittest.main()
