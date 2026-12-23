from pathlib import Path
import runpy,math
from PIL import Image
here=Path(__file__).resolve().parent
env=runpy.run_path(str(here/'verify_v14.py'))
read=env['read']
for n in ('ButtressEast','Buttress','Pier','ShortPost','TallPost','Post'):
    im=read(n)
    assert im.resize((im.width//2,im.height//2),0).resize(im.size,0).tobytes()==im.tobytes()
assert 521*16+18==520*16+34
for row in range(10,144+80):
    upper=read('ButtressEast') if row==10 else upper
    assert (row<94 and upper.getpixel((18,row*2))[3]) or (row>=80 and read('Pier').getpixel((34,(row-80)*2))[3]),row
for n,a,b,y,x0 in [('HighRib',449,92,116,19),('HighRibWest',460,92,116,12),('FlyingArch',178,50,70,0),('FlyingArchWest',178,50,70,0)]:
    im=read(n)
    for x in range(x0,a-10):
        cy=round(y-b*math.sqrt(1-(x/a)**2))
        assert all(im.getpixel((2*x,2*j))[3] for j in range(cy-6,cy+7)),(n,x)
    for x in ([211,333] if a>200 else [43,89,133]):
        top=round(y-b*math.sqrt(1-(x/a)**2))-11
        # A jewel or blossom may extend above the stone, but never a chain.
        assert not any(im.getpixel((2*x,2*j))[:3]==(222,184,114) for j in range(top+11)),(n,x)
print('PASS: 4 continuous masonry bands, 10 chain tops, aligned eastern supports')
