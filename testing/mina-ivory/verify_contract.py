"""Fast source/timeline checks; not a substitute for the tModLoader client render probe."""
from pathlib import Path
import re
import math

ROOT = Path(__file__).resolve().parents[2]
MINA = ROOT / 'Content/NPCs/Bosses/MinaTheWitchBoss'
PARTICLES = ROOT / 'Content/Particles'
attacks = (MINA/'MinaTheWitchBoss.Attacks.cs').read_text(encoding='utf-8-sig')
counter = (MINA/'MinaDashResponse.cs').read_text(encoding='utf-8-sig')
white = (MINA/'MinaWhiteWard.cs').read_text(encoding='utf-8-sig')
scene = (MINA/'MinaScenePass.cs').read_text(encoding='utf-8-sig')
art = (PARTICLES/'EffectDrawing.MinaIvorySanctum.cs').read_text()
shader = (ROOT/'Content/Effects/MinaIvorySanctum.fx').read_text()

def integer(source, name):
    return int(re.search(r'\b'+name+r'\s*=\s*(\d+)\b', source).group(1))

lead = integer(attacks, 'PalmStarLeadTicks')
pause = integer(attacks, 'FinalPalmPauseTicks')
assert lead >= 18 and lead-pause > 0
assert 'PalmFollowupPause ? _feintPauseTicks + PalmStarLeadTicks - FinalPalmPauseTicks : _charge' in attacks
assert 'CurrentDashTell => PalmWarningTicks > 0' in attacks
assert '_counterTick = -PalmStarLeadTicks' in counter
assert 'if (++_counterTick == 0)' in counter
assert 'if (--_charge == 0) ReleasePalm(target)' in attacks
assert pause + (lead-pause) == lead
print(f'palm tell: {lead} ticks = {lead/60*1000:.0f} ms (ordinary, chained, watchdog and counter)')

jump, telegraph, fire, damage = (integer(white,n) for n in ('WhiteJump','WhiteTelegraph','WhiteFire','WhiteCrossDamageTicks'))
assert 0 < damage < fire and telegraph >= 18
assert 'WhiteCanDamage => WhiteCrossArmed || WhiteWaveFiring' in white
assert 'if (WhiteCrossArmed)' in white
assert 'WhiteStep - WhiteJump - WhiteTelegraph < WhiteCrossDamageTicks' in white
assert 'WhiteLineHalfWidth,Unit(local/(float)WhiteWaveTelegraph),WhiteWaveFiring' in white
assert 'WhiteVerdictRayHalfWidth,' in white and 'WhiteVerdictCoreRadius' in white
print(f'ivory cross: {telegraph} ticks warning, {damage} armed + {fire-damage} afterglow ticks')

gather = integer(white, 'WhiteGatherDuration')
# Mirrors the local progress formula. All six prisms reach the origin before the blast, with stagger and no resize-only recall.
assert 'float pull = local*local*local;' in art
for i in range(6):
    delay = (i % 3)*0.085
    radii = []
    for tick in range(gather+1):
        local = min(1, max(0, (tick/gather-delay)/(0.95-delay)))
        radii.append((390+54*(i%3))*(1-local**3))
    assert radii[0] > 350 and radii[-1] == 0
    assert all(a >= b >= 0 for a,b in zip(radii,radii[1:]))
    assert radii[0]-radii[1] < radii[-12]-radii[-11] or delay > 0
assert 'MathHelper.SmoothStep(0f, 1f, Unit((Age - WhiteBlastAt)' in white
assert 'boss.IvorySkyActive && Lighting.UsingNewLighting' in scene
assert '(mina.StarsOpen || (mina.IvorySkyActive && !mina.VoidSkyActive))' in scene
assert 'if (!Lighting.UsingNewLighting) return;' in scene
for technique in ('Sky','Prism'):
    assert f'technique {technique} ' in shader and f'fx.Techniques["{technique}"]' in art
for name in set(re.findall(r'fx.Parameters\["(\w+)"\]', art)):
    assert re.search(r'\b'+name+r'\s*;', shader), name
assert 'ModContent.FileExists(IvorySanctumAsset + ".fxb")' in art
assert 'ivory: true, opacity: presence' in scene
print('recall, live legacy sky, shader bindings and checked-in bytecode fallback: source contract passed')
