"""Original Relayweaver pixel art; run from the mod root with Pillow.

Only regenerates the six Relayweaver PNGs. Drawn on the 20x28 pixel grid
then doubled, rather than filtering an inventory sprite into equip cells.
"""
from pathlib import Path
import sys
from PIL import Image, ImageDraw

OUT = Path('Content/Mechanics/TinkerWands/Gear')
PAL = dict(zip('oxsmdtTGabciw', (
    '#0c101b', '#141c2a', '#1c2e3a', '#2a4650', '#385f65', '#408a88',
    '#73bdad', '#bbf0d4', '#555766', '#7d7f80', '#a3a69c', '#d0c7a9', '#fbefd0',
)))


class Tile:
    def __init__(self, size=(20, 28)):
        self.im = Image.new('RGBA', size)
        self.d = ImageDraw.Draw(self.im)

    def p(self, c, *xy, outline=None):
        self.d.polygon(xy, fill=PAL[c], outline=PAL[outline] if outline else None)

    def l(self, c, *xy, width=1):
        self.d.line(xy, fill=PAL[c], width=width)

    def x(self, c, x, y):
        self.d.point((x, y), fill=PAL[c])

    def raster(self, rows, offset=(0, 0)):
        for y, row in enumerate(rows.strip().splitlines()):
            for x, c in enumerate(row.strip()):
                if c != '.':
                    self.x(c, x+offset[0], y+offset[1])


def mask(bob=0, flutter=0):
    t = Tile()
    # Asymmetric horned bone hood: left backward hook, right shorter fang,
    # raised brow, waxed dark face veil, ivory sides and teal chain links.
    t.raster('''
    .o.........o...
    oco.......oio..
    oico.....oiio..
    .owiooo.oiwio..
    .obiwiiiwiiio..
    ..obwiwiiicbo..
    ..oaiwwiiicbo..
    .osaiwciwccbo..
    .osbcwxowooao..
    .oxaiwoooGTco..
    .oxaicooooibo..
    ..osbcoooobboo.
    ..osaaiooiaao..
    ..osacbioibo...
    ...osbciibo...
    ....osstao.....
    ''', (4, 1+bob))
    # The rear cloth tip flicks behind the collar on stride reversals.
    t.p('s', (8,13+bob), (9,14+bob), (8+flutter,16+bob), (6+flutter,17+bob),
        (6+flutter,16+bob), outline='o')
    t.l('m', (8,14+bob), (7+flutter,16+bob))
    return t.im


def torso(leaping=False, female=False):
    t = Tile()
    if leaping:
        t.p('x', (7,13),(11,12),(14,13),(15,15),(14,18),(15,21), (7,21), (6,19), (6,15), outline='o')
        t.p('s', (7,15),(12,14),(14,15),(13,19),(14,20),(7,20))
    else:
        t.p('x', (6,14),(8,12),(13,12),(15,14),(14,18),(15,21), (6,21),(7,18),(6,17), outline='o')
        t.p('s', (7,14),(10,13),(11,15),(13,14),(14,14),(13,18),(14,20),(7,20))
    # Pinched waist; the two bands continue onto moving split cloth panels.
    t.p('m', (8,15),(10,16),(10,19),(8,20),(8,18))
    t.p('d', (13,14),(14,14),(14,16),(13,18),(14,20),(13,20),(12,18))
    t.l('a',(8,13),(9,15),(10,16),(12,15),(13,13))
    t.l('i',(8,12),(9,14),(10,15))
    t.l('c',(13,12),(13,14),(11,15))
    t.x('w',9,14)
    t.l('o',(7,19),(9,19),(10,20),(12,20),(14,19))
    t.l('t',(12,17),(12,18),(13,18))
    t.x('G',12,17)
    t.l('t',(8,20),(9,20)); t.l('b',(12,20),(13,20),(14,19))
    t.x('T',11,16); t.x('G',11,15); t.x('t',11,17)
    if female:
        t.x('s',7,17); t.x('m',13,16); t.x('x',7,18)
    return t.im


def shoulder(front, female):
    t = Tile()
    if front:
        t.p('s',(4,12),(7,11),(9,13),(8,15),(6,16),(3,15),(3,13),outline='o')
        t.l('b',(4,12),(6,12),(8,13)); t.l('i',(5,12),(6,12))
        t.l('m',(4,14),(6,15),(8,14)); t.x('t',6,14)
        if female: t.x('a',7,13)
    else:
        t.p('x',(13,13),(14,11),(17,12),(17,14),(16,15),(13,15),outline='o')
        t.l('m',(14,12),(16,13)); t.x('b',15,12)
    return t.im


# Source coordinates (logical pixels) from the installed 1.4.4-style
# PlayerDrawSet composite layout. Each tuple is shoulder, elbow, wrist,
# cloth width. Front: idle, overhead, forward high, forward, low;
# jump, then walking positions; col 7 pivots through custom arm stretches.
FRONT = {
  (2,0): ((6,13),(5,17),(6,20),5), (3,0): ((6,16),(5,13),(5,10),5),
  (4,0): ((6,16),(9,13),(12,10),5), (5,0): ((6,14),(9,15),(13,17),5),
  (6,0): ((6,14),(9,17),(12,20),5),
  (2,1): ((6,16),(5,13),(5,10),5), (3,1): ((6,13),(6,15),(8,18),5),
  (4,1): ((6,13),(5,15),(6,18),5), (5,1): ((6,13),(7,15),(9,18),5),
  (6,1): ((6,13),(8,15),(10,18),5),
  (7,0): ((6,13),(5,17),(6,20),5), (7,1): ((6,13),(5,16),(6,19),5),
  (7,2): ((6,13),(5,15),(6,18),5), (7,3): ((6,13),(5,15),(6,17),5),
}
# Back fragments deliberately sit further right in their atlas tile. The
# central portions of normal walk arms are occluded; keep only visible tips.
BACK = {
  (2,2): ((14,16),(14,17),(15,20),3), (3,2): ((14,16),(15,16),(15,18),3),
  (4,2): ((14,16),(14,17),(15,20),3), (2,3): ((14,16),(14,13),(14,10),4),
  (3,3): ((14,16),(15,16),(15,18),3), (4,3): ((14,16),(15,16),(16,18),3),
  (5,3): ((14,15),(14,16),(15,18),3), (6,3): ((14,16),(14,16),(14,18),2),
  (8,0): ((13,14),(13,17),(13,20),5), (8,1): ((13,14),(13,16),(13,19),5),
  (8,2): ((13,13),(13,15),(13,18),5), (8,3): ((13,13),(13,15),(13,17),5),
}


def sleeve(data, rear=False):
    t = Tile()
    a,b,c,w = data
    def ring(p,r,q):
        dx,dy = q[0]-r[0],q[1]-r[1]
        n=max(abs(dx),abs(dy),1)
        off=(-dy/n,dx/n)
        return tuple((round(p[0]+i*off[0]),round(p[1]+i*off[1])) for i in (-(w//2),w//2))
    ap,am = ring(a,a,b if b!=a else c)
    bp,bm = ring(b,a,c)
    cp,cm = ring(c,b,c)
    t.p('x' if rear else 's', ap,bp,cp,cm,bm,am,outline='o')
    t.l('s' if rear else 'm', a,b,c)
    if w>=4 and abs(c[1]-a[1])+abs(c[0]-a[0])>=3:
        t.l('m' if rear else 'd', (a[0]-1,a[1]), (b[0]-1,b[1]))
    m = tuple((u+v)//2 for u,v in zip(b,c))
    if abs(c[1]-a[1])+abs(c[0]-a[0]) > 3 and w>2:
        dx,dy = c[0]-m[0],c[1]-m[1]
        band=((m[0]+1,m[1]),(m[0]-1,m[1])) if abs(dy)>=abs(dx) else ((m[0],m[1]-1),(m[0],m[1]+1))
        t.l('b' if rear else 'c', *band)
        if not rear:t.x('t',*m)
    t.x('s' if rear else 'a',*c)
    return t.im


# Vanilla feet establish contact poses; panels lag as separate, weighted cloth.
# back toe x/y, front toe x/y, left train drag, front turning flutter.
KEYS = [
    (7,26,13,26,0,1), (7,26,13,26,0,1),(7,26,13,26,0,1),(7,26,13,26,0,1),(7,26,13,26,0,1),
    (6,24,16,24,-2,2), (10,26,12,26,0,-1), (8,25,12,23,-1,-2),
    (7,25,14,24,-2,-1), (7,24,15,26,-3,1), (8,24,13,26,-2,2), (9,25,13,26,-1,1),
    (11,25,12,26,0,0), (13,24,12,26,1,-1), (13,23,10,26,1,-2), (14,24,8,26,0,-2),
    (14,26,8,24,-2,-1),(14,26,8,24,-2,0),(14,26,9,25,-1,1),(12,26,13,26,0,0),
]
RAISED = {7,8,9,14,15,16}


def legs(row):
    back,by,front,fy,train,swirl=KEYS[row]
    y = 20-(row in RAISED)
    t=Tile()
    # Two pointed fabric pieces trail off separate knees, not a recolored greave.
    bx=min(10,back)+train
    fx=min(16,front+swirl)
    tip=min(26,by+2)
    t.p('x',(6,y+1),(10,y),(11,y+2),(back+1,by-2),(bx+2,tip),
        (bx,tip),(bx-2,tip-1),(bx-2,tip-2),(7+min(0,train),y+3),outline='o')
    t.l('s',(8,y+1),(7+min(0,train),y+3),(bx-1,tip-1))
    t.l('m',(9,y+1),(8+min(0,train),y+3),(bx,tip-2))
    t.l('t',(8+min(0,train),y+3),(bx,tip-2))
    t.x('a',bx,tip-1)
    t.p('s',(10,y+1),(13,y),(14,y+2),(fx+2,fy-1),
        (fx+1,min(25,fy+1)),(fx-1,min(26,fy+2)),(fx-2,fy-1),(11,y+3),outline='o')
    t.l('d',(13,y+1),(13+swirl//2,y+3),(fx,min(25,fy)))
    t.l('t',(12,y+1),(12+swirl//2,y+2),(fx-1,fy-1))
    t.l('G',(12+swirl//2,y+2),(fx-1,fy-1))
    t.l('b',(fx-1,fy-1),(fx,min(25,fy)))
    if abs(front-back)>=3 or by!=fy:
        t.p('x',(back-1,by-3),(back+1,by-2),(back+1,by-1),(back+2,by),(back-1,by),outline='o')
        t.x('a',back,by-1)
    t.p('x',(front-1,fy-2),(front+1,fy-2),(front+1,fy-1),(front+2,fy-1),
        (front+2,fy),(front-1,fy),(front-2,fy-1),outline='o')
    t.l('m',(front,fy-1),(front+1,fy-1));t.x('c',front,fy-2)
    # Waist joins the separately bobbed torso even at maximum stride.
    t.p('s',(7,y),(10,y),(13,y),(13,y+1),(11,y+1),(10,y+2),(7,y+1))
    return t.im


def icon(which):
    t=Tile((20,20))
    if which=='Mask':
        t.im.alpha_composite(mask(),(0,0))
        t.l('c',(11,17),(12,17),(13,16)); t.x('t',10,16)
    elif which=='Mantle':
        # Folded dalmatic with an embroidered hanging stole visible between the sleeves.
        t.p('s',(2,6),(5,4),(7,3),(12,3),(15,4),(17,6),(18,11),(16,13),(14,12),(16,17),
            (13,18),(10,17),(7,18),(4,17),(5,12),(3,13),(1,12),outline='o')
        t.p('m',(4,6),(7,4),(8,5),(6,7),(5,11),(3,11))
        t.p('m',(12,5),(14,5),(16,7),(17,11),(15,11),(14,8))
        t.p('x',(7,6),(9,8),(11,8),(13,6),(12,10),(13,16),(11,16),(10,14),(8,16),(6,16),(8,12))
        t.l('a',(6,4),(8,6),(10,7),(12,6),(13,4));t.l('w',(7,4),(8,5),(9,6))
        t.l('i',(11,6),(12,5),(13,4));t.l('t',(8,7),(9,8),(9,11),(8,15));t.l('d',(11,8),(11,12),(12,16))
        t.x('G',10,8);t.x('T',10,9);t.l('b',(2,11),(4,11));t.l('b',(15,11),(17,11));t.x('c',3,11)
        t.l('d',(5,16),(7,17));t.l('d',(13,17),(15,16));t.x('i',10,3)
    else:
        # Wrapped riding shoes sold with their hanging ritual panels.
        t.p('x',(6,3),(14,3),(15,5),(15,10),(16,12),(18,14),(18,16),(16,17),(12,17),
            (10,14),(9,17),(6,18),(2,17),(1,15),(3,13),(5,10),(4,6),outline='o')
        t.p('m',(6,5),(9,5),(9,9),(8,12),(6,13),(4,13),(6,10))
        t.p('s',(11,5),(14,5),(14,10),(16,13),(14,14),(11,12),(10,9))
        t.l('d',(6,5),(6,10),(4,12));t.l('t',(13,5),(13,9),(15,12));t.l('m',(3,15),(5,14),(7,14))
        t.l('m',(13,15),(16,15));t.l('b',(7,12),(8,11));t.l('c',(13,12),(14,12))
        t.l('a',(6,4),(9,4),(11,4),(13,4));t.x('T',10,4)
    return t.im


def save(img, name):
    img.resize((2*img.width,2*img.height),Image.Resampling.NEAREST).save(OUT/f'Relayweaver{name}.png')


def main():
    h=Image.new('RGBA',(20,560)); le=Image.new('RGBA',(20,560)); b=Image.new('RGBA',(180,112))
    for r in range(20):
        flutter=(-1 if r in {8,9,15,16} else 1 if r in {5,6,12,13,14} else 0)
        h.alpha_composite(mask(-int(r in RAISED),flutter),(0,28*r))
        le.alpha_composite(legs(r),(0,28*r))
    for female,y in ((False,0),(True,2)):
        for c in range(2):
            b.alpha_composite(torso(c==1,female),(20*c,28*y))
            b.alpha_composite(shoulder(c==0,female),(20*c,28*(y+1)))
    for sleeve_map,rear in ((FRONT,False),(BACK,True)):
        for (c,r),data in sleeve_map.items():
            b.alpha_composite(sleeve(data,rear),(20*c,28*r))
    assert len({legs(r).tobytes() for r in range(5,20)})==15
    assert [b.crop((c*20,r*28,c*20+20,r*28+28)).getbbox() is not None
            for r in range(4) for c in range(9)] == [((c,r) in FRONT or (c,r) in BACK or c<2)
            for r in range(4) for c in range(9)]
    for n,a in [('Mask_Head',h),('Mantle_Body',b),('Treads_Legs',le)]:save(a,n)
    for name in ('Mask','Mantle','Treads'):save(icon(name),name)
    if len(sys.argv)>1:
        import preview_relayweaver
        preview_relayweaver.preview(Path(sys.argv[1]),h,b,le)


if __name__=='__main__':main()
