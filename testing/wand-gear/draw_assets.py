"""Draw the native wand gear textures and an optional comparison sheet.
Run from the mod root with Pillow installed; the peer atlas supplies only pose anchors.
"""
from pathlib import Path
import sys
from PIL import Image, ImageDraw, ImageColor

def palette_rgba(color): return ImageColor.getcolor(color, 'RGBA')

out = Path('Content/Mechanics/TinkerWands/Gear')
peer = Path('Content/Items/Armor/Tribal')
index = ('#201d2c','#4b3236','#784b3e','#b9754b','#e7aa61','#f5d997','#5aacc1','#b4fff2')
relay = ('#191629','#38264f','#594074','#8867a2','#b6a0d1','#e9d9ec','#ef789c','#ffd5a0')
items = [
    ('IndexwrightVisor','Head',index), ('IndexwrightCoat','Body',index), ('IndexwrightBoots','Legs',index),
    ('RelayweaverMask','Head',relay), ('RelayweaverMantle','Body',relay), ('RelayweaverTreads','Legs',relay),
    ('AetherRectifier','Cell',relay), ('FusekeepersLoupe','Loupe',index),
]
peers = dict(Head='TribalCrown', Body='TribalRaiment', Legs='TribalGreaves')

def draw_piece(kind, p, r=False):
    img = Image.new('RGBA',(20,20)); d=ImageDraw.Draw(img)
    def poly(points, c, edge=False): d.polygon(points,p[c],p[0] if edge else None)
    def line(points,c): d.line(points,fill=p[c])
    def pix(x,y,c): d.point((x,y),p[c])
    if kind=='Head':
        silhouette = [(2,9),(2,5),(5,2),(9,4),(14,1),(16,5),(18,7),(17,12),(14,17),(7,16),(4,13)] if r else [(1,11),(2,6),(5,3),(13,2),(17,4),(18,8),(16,13),(12,13),(10,16),(5,15)]
        poly(silhouette,2,True)
        poly([(3,7),(6,4),(13,3),(16,5),(16,7),(6,9)],3)
        line([(4,7),(6,5),(12,4),(14,5)],5)
        poly([(3,10),(7,8),(16,7),(16,11),(11,12),(8,14),(4,13)],0)
        if r:
            line([(5,11),(8,9),(10,11),(13,9),(16,9)],6)
            pix(8,9,7);pix(13,9,7)
            line([(14,2),(14,4),(17,7)],4)
            line([(5,3),(5,5),(7,6)],4)
        else:
            line([(6,10),(8,9),(15,8)],6);line([(10,9),(14,8)],7)
            line([(5,12),(7,13),(9,12)],4);pix(6,12,5)
        line([(8,15),(12,14),(13,12)],3)
    elif kind=='Body':
        poly([(3,4),(7,2),(9,4),(12,4),(14,2),(17,4),(19,8),(16,11),(15,10),(16 if r else 14,17),(12,18),(10,16),(7,18),(3 if r else 5,16),(5,10),(3,11),(1,8)],2,True)
        poly([(2,7),(4,5),(7,4),(8,7),(5,10)],4)
        poly([(11,7),(14,4),(17,5),(18,7),(16,10)],4)
        line([(3,7),(5,5),(7,5)],5);line([(13,6),(15,5),(17,6)],5)
        poly([(6,8),(9,6),(13,8),(12,10),(12,14),(9,16),(7,14)],1)
        line([(6,8),(8,10),(8,14),(6,16)],3)
        line([(13,8),(11,10),(11,14),(13,16)],3)
        if r:
            line([(6,8),(8,10),(9,10),(10,12),(11,10),(13,8)],6);pix(10,11,7)
            line([(5,14),(5,16),(7,17)],4);line([(14,14),(15,16),(12,17)],4)
        else:
            line([(6,13),(13,13)],4);poly([(8,12),(11,12),(11,14),(8,14)],5,True);pix(9,13,6)
    elif kind=='Legs':
        poly([(4,3),(9,2),(10,4),(14,2),(17,3),(16,10),(15,13),(17,15),(17,17),(11,17),(10,14),(10,10),(8,14),(9,17),(6,18),(2,17),(2,15),(4,13)],2,True)
        for x,y in [(4,5),(11,5)]:
            poly([(x,y),(x+4,y-1),(x+4,y+3),(x+2,y+6),(x,y+5)],3)
            line([(x,y+2),(x+2,y),(x+3,y)],4)
            if r: line([(x+1,y+4),(x+2,y+3),(x+3,y+3)],6)
            else: pix(x+1,y+4,5)
        line([(3,16),(7,16)],4);line([(12,15),(15,15)],4)
    elif kind=='Cell':
        poly([(6,4),(10,1),(14,3),(14,6),(17,8),(17,14),(13,17),(10,18),(5,16),(3,13),(3,8),(6,6)],2,True)
        poly([(7,5),(10,4),(13,6),(14,13),(10,16),(6,13),(6,8)],0)
        poly([(9,5),(12,7),(13,11),(10,15),(7,12),(7,8)],6)
        poly([(9,6),(11,8),(10,13),(8,11),(8,8)],7)
        line([(5,7),(4,10),(4,12),(6,14)],5);line([(14,7),(16,9),(16,12),(13,15)],4)
        line([(8,3),(10,2),(12,3)],5);line([(7,16),(10,17),(12,16)],4)
    elif kind=='Loupe':
        poly([(8,1),(13,1),(16,4),(16,9),(13,12),(10,13),(8,15),(8,17),(5,18),(2,16),(2,14),(7,9),(6,6)],3,True)
        d.ellipse((7,2,15,11),fill=p[4],outline=p[2]);d.ellipse((8,3,14,10),fill=p[1]);d.ellipse((9,4,13,9),fill=p[6]);
        line([(10,7),(10,6),(12,5)],7);line([(3,15),(6,13),(8,12)],5);line([(4,17),(7,15)],2)
    return img

for name, kind, palette in items:
    art = draw_piece(kind,palette,palette==relay)
    art.resize((40,40), Image.Resampling.NEAREST).save(out/f'{name}.png')
    if kind not in peers: continue
    suffix = f'_{kind}.png'
    anchors = Image.open(peer/f'{peers[kind]}{suffix}').convert('RGBA')
    atlas = Image.new('RGBA',anchors.size)
    sprite = art.crop(art.getbbox())
    for row in range(0,atlas.height,56):
        for col in range(0,atlas.width,40):
            frame = anchors.crop((col,row,col+40,row+56)); bounds = frame.getbbox()
            if not bounds: continue
            x,y,x2,y2=bounds
            if kind == 'Head':
                # Anchor at the bottom of the vanity crown, but cover the face with a new shell.
                tile=sprite.resize((28,25 if palette==relay else 22),Image.Resampling.NEAREST)
                atlas.alpha_composite(tile,(col+7,row+max(0,y2-17)))
            elif kind == 'Body' and col in (0,40) and row in (0,112):
                tile=sprite.resize((16,19),Image.Resampling.NEAREST)
                atlas.alpha_composite(tile,(col+13,row+24))
            else:
                # The pose atlas locates boots and limbs; metal panels and stitches are drawn independently.
                for sy in range(y,y2):
                    for sx in range(x,x2):
                        if frame.getpixel((sx,sy))[3] < 128: continue
                        edge = any(frame.getpixel((sx+dx,sy+dy))[3]<128 for dx,dy in [(0,-1),(1,0),(-1,0),(0,1)])
                        band = (sy-y) % (7 if palette==index else 9)
                        c = 0 if edge else 5 if band==2 and sx<x+4 else 4 if band==2 else 6 if palette==relay and band==4 and sx%4==0 else 3 if sx%4 in (0,1) else 2
                        atlas.putpixel((col+sx,row+sy),palette_rgba(palette[c]))
    atlas.save(out/f'{name}{suffix}')

if len(sys.argv)>1:
    sheet=Image.new('RGB',(640,365),'#191621')
    for i,(name,kind,_) in enumerate(items):
        art=Image.open(out/f'{name}.png'); x=i*80
        ImageDraw.Draw(sheet).rectangle((x,0,x+79,78),fill='#344864')
        sheet.paste(art,(x+20,20),art)
        art=art.resize((80,80),Image.Resampling.NEAREST); sheet.paste(art,(x,82),art)
        if kind in peers:
            atlas=Image.open(out/f'{name}_{kind}.png'); frame=atlas.crop((0,0,40,56)); frame=frame.resize((80,112),Image.Resampling.NEAREST);sheet.paste(frame,(x,167),frame)
            old=Image.open(peer/f'{peers[kind]}.png').convert('RGBA').resize((80,80),Image.Resampling.NEAREST);sheet.paste(old,(x,283),old)
    sheet.save(sys.argv[1])
