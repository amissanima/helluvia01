"""Additional checks for the 0.14 masonry assets. Python 3 + Pillow."""
from pathlib import Path
from PIL import Image, ImageStat
import runpy
here=Path(__file__).resolve().parent
runpy.run_path(str(here/'verify_v13.py'))
assets=here.parents[1]/'Content/Mechanics/Sanctuary/Assets'
def read(n):
    return Image.open(assets/(n+'.png')).convert('RGBA')
for n in ('ApseWest','ApseEast','EastTrim','PierLit','ApseSupportWest','ApseSupportEast'):
    im=read(n)
    assert im.resize((im.width//2,im.height//2),0).resize(im.size,0).tobytes()==im.tobytes(),n
for n in ('ApseWest','ApseEast','EastTrim'):
    im=read(n).getchannel('A')
    im=im.resize((im.width//2,im.height//2),0)
    # All shapes below the cornice must attach to it (no loose rectangle fragments).
    connected={(x,25) for x in range(im.width) if im.getpixel((x,25))}
    stack=list(connected)
    while stack:
        x,y=stack.pop()
        for dx in (-1,0,1):
            for dy in (-1,0,1):
                u,v=x+dx,y+dy
                if 0<=u<im.width and 25<=v<im.height and (u,v) not in connected and im.getpixel((u,v)):
                    stack.append((u,v));connected.add((u,v))
    assert all((x,y) in connected for y in range(26,im.height) for x in range(im.width) if im.getpixel((x,y))),n
for n,x in [('ApseSupportWest',430),('ApseSupportEast',508)]:
    support=read(n)
    assert support.getchannel('A').crop((0,support.height-2,support.width,support.height)).getbbox(),n
    roof=read('Architecture/Nave')
    px=(x-413)*16
    py=(188-155)*16+support.height-2
    assert roof.getchannel('A').crop((px,py-6,px+support.width,py+2)).getbbox(),n
dark,lit=read('Pier'),read('PierLit')
assert dark.size==lit.size
# The exterior capital has its own cornice. Compare the shared shaft silhouette.
assert dark.getchannel('A').crop((0,106,70,202)).tobytes()==lit.getchannel('A').crop((0,106,70,202)).tobytes()
for a,b in zip(ImageStat.Stat(dark.crop((18,106,44,190)).convert('RGB')).mean,ImageStat.Stat(lit.crop((18,106,44,190)).convert('RGB')).mean):
    assert a<b
print('PASS: grounded cornice ends, no detached lower fragments, exact pixel grid and shaded outer columns')
