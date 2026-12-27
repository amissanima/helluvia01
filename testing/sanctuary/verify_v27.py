"""Offline asset, integration and balance checks (not a tModLoader runtime test)."""
from pathlib import Path
import re
import hashlib
from PIL import Image

root = Path(__file__).resolve().parents[2]
sanctuary = root/'Content/Mechanics/Sanctuary'
def read(name): return (sanctuary/name).read_text(encoding='utf-8')
forge, smith = read('SanctuaryForge.cs'), read('SanctuaryBlacksmith.cs')
altar = read('SanctuaryOfferings.cs')
rates = {int(k): int(v) for k,v in re.findall(r'(\d+) => (\d+)', altar)}
goal = int(re.search(r'const int Goal = (\d+)', forge)[1])
assert rates == {1:12,2:15,3:20,4:24,5:30} and goal == 90
for start in range(goal):
    for amount in rates.values():
        count, rest = divmod(start+amount, goal)
        assert count in (0,1) and 0 <= rest < goal
assert divmod(80+20,goal)==(1,10)
assert 3*rates[5]==goal
assert 'tag["points"] = Progress' in forge and 'tag.GetInt("points")' in forge
assert 'class SanctuaryForge : ModPlayer' in forge
assert 'class SanctuaryBlacksmith : SanctuarySpeaker' in smith
assert 'NPCID.Sets.NoTownNPCHappiness[Type] = true' in smith
assert 'Ensure<SanctuaryBlacksmith>();' in read('SanctuaryRuntime.cs')
assert 'NPC.downedMoonlord' in read('SanctuaryAccess.cs')
assert read('SanctuaryAccess.cs').index('ForgeMoonLordDefeated=NPC.downedMoonlord') < read('SanctuaryAccess.cs').index('SubworldSystem.Enter<SanctuarySubworld>()')
assert 'new(587,219)' in read('SanctuaryLayout.cs')
assert 'new("Forge",582,209,23,10)' in read('SanctuaryArcades.cs')
assert 'if(x>=525)return y==209||y==219||y>=241;' in read('SanctuaryDecorPlacements.cs')
for guard in ('CanInteract(smith)', 'Player.itemAnimation > 0', 'Offering.Inspect(Player',
              'ReferenceEquals(expected.Source', 'current != expected', 'pool.Count == 0',
              'targetSlot < 0', 'weapon.IsAir', 'SanctuaryItemAlignment.TrySetLevel'):
    assert guard in forge and forge.index(guard) < forge.index('.ConsumeOffering('), guard
assert 'item.favorited' in altar and '!Main.mouseItem.IsAir' in altar
assert 'current.Stack == 1' in forge and 'Player.inventory[i].IsAir' in forge
assert forge.index('weapon.SetDefaults') < forge.index('.ConsumeOffering(') < forge.index('Player.inventory[targetSlot] = weapon')
assert 'HasUnlockedAngelicReward(entry.UnlockId)' in forge
keys = re.findall(r'"forge:[^"]+"',forge)
assert len(keys)==len(set(keys))==3
assert 'Progress = next;' in forge
assert 'if (!talking) _pending = null;' in smith
assert 'NPC.Bottom = Origin + new Vector2(_offset, 0)' in smith
assert 'NPC.spriteDirection = facing' in smith
for name in ['Idle','Walk','Forge','Inspect']:
    file = sanctuary/'Assets'/f'AzureBlacksmith_{name}.png'
    img=Image.open(file)
    assert img.mode=='RGBA' and img.size==(80,320), file
    hashes=[]
    for frame in range(4):
        p=img.crop((0,frame*80,80,(frame+1)*80))
        assert p.getchannel('A').getbbox()[3] == 73
        assert p.getchannel('A').getbbox()[0] > 0 and p.getchannel('A').getbbox()[2] < 80
        hashes.append(hashlib.sha256(p.tobytes()).digest())
    assert len(set(hashes))==4
loc = root/'Localization/SanctuaryBlacksmith'
def keys_for(path):
    return set(re.findall(r'^\s*(\w+):\s*"',path.read_text(encoding='utf-8'),re.M))
ru,en = keys_for(loc/'ru-RU.hjson'),keys_for(loc/'en-US.hjson')
assert ru==en
for k in ['DisplayName','Line1','Line2','Line3','Continue','OfferButton','ConfirmButton',
          'Status','Tier','Favorite','HoldItem','Confirm','NextProgress','ReadyReward',
          'Changed','Invalid','Locked','LockedShort','Exhausted','ExhaustedShort',
          'InventoryFull','Unavailable','Accepted','Reward']:
    assert k in ru, k
print('PASS: independent progress balance, reward guards, spawn, localization and four aligned animation sheets.')
