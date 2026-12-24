"""Offline checks for altar balance, shared dialogue and transaction guards."""
from pathlib import Path
import re, runpy
here = Path(__file__).resolve().parent
runpy.run_path(str(here/'verify_v15.py'))
root = here.parents[1]/'Content/Mechanics/Sanctuary'
source = (root/'SanctuaryOfferings.cs').read_text()
goal = int(re.search(r'const int Goal = (\d+)',source)[1])
rates = {int(k):int(v) for k,v in re.findall(r'(\d+) => (\d+)',source)}
assert sorted(rates)==[1,2,3,4,5]
assert [rates[k] for k in sorted(rates)]==sorted(set(rates.values()))
assert 5*rates[1]==3*rates[3]==goal
assert max(rates.values())<goal
for start in range(goal):
    for amount in rates.values():
        ranks, after = divmod(start+amount,goal)
        assert ranks in (0,1) and after==start+amount-ranks*goal
assert source.index('if (!perks.TryGrantPerk') < source.index('.ConsumeOffering(')
for guard in ('item.favorited','ReferenceEquals(expected.Source','current != expected',
              'candidate.MaxStacks','PerkRarity.Angelic','candidate.IsUnlocked',
              'perks.HasPendingSelection','pool.Count == 0','IsCompatibleWith'):
    assert guard in source
assert 'tag["points"] = Progress' in source and 'tag.GetInt("points")' in source
for name in ['Priest','StarKeeper']:
    assert ': SanctuarySpeaker' in (root/f'Sanctuary{name}.cs').read_text()
assert 'TrySubmitSanctuaryOffering(' not in (root/'SanctuaryResidents.cs').read_text()
print("PASS: priest and keeper, five tier rates, carry model and submission guards")
command = (root/'OfferingProbe.cs').read_text()
assert 'Command => "offertest"' in command and 'SanctuaryAccess.Preview' not in command
assert 'TrySetLevel(item, -tier)' in command and 'SanctuaryOfferings.Value(tier)' in command
assert 'resident is SanctuarySpeaker' in (root/'SanctuaryAmbientSystem.cs').read_text()
from PIL import Image
for path in (root/'Assets').glob('AzurePriest_*.png'):
    sheet = Image.open(path).convert('RGBA')
    for i in range(12):
        band = sheet.crop((0,i*64+34,48,i*64+47))
        assert sum(b>r+45 and g>r+35 and a>0 for r,g,b,a in band.getdata())>=12, (path,i)
print("PASS: command registration, speaker pass and azure palette selection")
