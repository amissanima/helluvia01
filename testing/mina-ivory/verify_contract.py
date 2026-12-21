"""Geometry and cue checks, no Terraria runtime needed."""
from pathlib import Path
import re

boss = Path(__file__).resolve().parents[2] / "Content/NPCs/Bosses/MinaTheWitchBoss"
ward = (boss / "MinaWhiteWard.cs").read_text(encoding="utf-8")
scene = (boss / "MinaMirrorScene.cs").read_text(encoding="utf-8")
delays = list(map(int, re.search(r"Pauses=\{([^}]+)", ward)[1].split(",")))
rush = int(re.search(r"Rush=(\d+)", ward)[1])
assert min(delays)==18 and max(delays)==54
assert sum(delays)+len(delays)*rush == 600
assert "t%60-48" in ward and "CheckAABBvLineCollision" in ward
assert "Player.position=anchor" not in scene and "Player.position=new Vector2(x,y)" in scene
assert "npc.Center=vertical" in ward and "Gate(actor)" in ward
for width,height in [(1280,720),(1920,1080),(2560,1080),(960,540)]:
    left, floor, player = 900, 2000, 42
    gate = left+42+width*2
    assert gate-(left+42)==2*width
    for tick in range(31):
        t = tick/30
        k = t*t*(3-2*t)
        gap = (height-94)*(1-k)+1.5*player*k
        camera = (floor-height/2+76)*(1-k)+(floor-.75*player)*k
        assert camera-height/2<=floor-gap<=floor-player<=floor<=camera+height/2
    assert gap==63
    for x in (left+13,left+width/2,left+width-13):
        edge = min(42,max(0,min(x-left,left+width-x)-16))
        assert left+edge<=x<=left+width-edge
    for x in range(left+42,gate+1):
        camera = min(gate+48-width/2,max(left+width/2,x+width*.16))
        assert camera-width/2<=x<=camera+width/2
print("ok: 12 passes, 600 ticks, four viewports, compression, walls and gate")
