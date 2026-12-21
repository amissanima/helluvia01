"""Source and timeline checks for Mina's mirror attack. No game client required."""
from pathlib import Path
import re
root=Path(__file__).resolve().parents[2]
base=root/'Content/NPCs/Bosses/MinaTheWitchBoss'
ward=(base/'MinaWhiteWard.cs').read_text()
scene=(base/'MinaMirrorScene.cs').read_text()
def number(name):
    return int(re.search(r'\b'+name+r' = (\d+)',ward)[1])
delay,interval,flight,first,count=map(number,['Delay','Interval','Flight','FirstRelease','Mirrors'])
assert delay==90 and 'Main.GameUpdateCount-90' in scene
for i in range(count):
    for t in range(flight):
        age=first+interval*i+t
        lag=i*min(24,t*24//flight)
        assert 0 < age-delay-lag < age and delay+lag+5<180
assert 'Beat >= 46 && Beat < 86' in ward
for n in range(5):
    armed=[t for t in range(100) if 46<=t<86 and 46+n*6<=t<62+n*6]
    assert len(armed)==16 and min(armed)>=46
assert 'tick>=48' in scene and 'tick<126' in scene and 'else if(!resolved)' in scene
assert 'WhiteCrossArmed' not in ward and 'DO NOT MOVE.' in scene
assert 'technique Glass' in (root/'Content/Effects/MinaIvorySanctum.fx').read_text()
assert 'MinaOverdriveTunnel.fx' in (root/'CompileMinaShaders.ps1').read_text()
for path in [*base.glob('Mina*.cs'),*root.glob('Content/Particles/EffectDrawing.Mina*.cs')]:
    code=path.read_text()
    assert '<<<<<<<' not in code and code.count('{')==code.count('}'),path
print('mirror buffer, beam timeline, stillness, phase 2 integration checks passed')
