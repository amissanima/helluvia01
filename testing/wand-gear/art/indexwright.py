"""Original Indexwright pixel art. Run with Pillow: python testing/wand-gear/art/indexwright.py.
Art is authored on a 1x Terraria logical-pixel grid and exported nearest-neighbor 2x.
Reference layouts: installed Armor_Head_14, Player_0_0/7/10, Armor_1/27/71.
No reference textures or their pixels are bundled, sampled or needed by this generator.
"""
from pathlib import Path
from PIL import Image, ImageDraw

OUT = Path(__file__).resolve().parents[3] / 'Content/Mechanics/TinkerWands/Gear'
C = {
    'k':'#251827', 'i':'#362235', 'w':'#533047', 'v':'#70404e', 'l':'#8b515b',
    's':'#683a47', 'r':'#934a49', 't':'#b45e53', 'h':'#cc7762', 'f':'#df9171',
    'n':'#9f6d5a', 'p':'#c39772', 'g':'#e1ba88', 'e':'#f1d5a3', 'q':'#fff0c5',
}

class Tile:
    def __init__(self, size=(20, 28)):
        self.im = Image.new('RGBA', size)
        self.d = ImageDraw.Draw(self.im)
    def p(self,c,*pts, edge=None): self.d.polygon(pts,C[c], outline=C[edge] if edge else None)
    def l(self,c,*pts): self.d.line(pts,C[c])
    def x(self,c,*pts): self.d.point(pts,C[c])
    def put(self,tile,x=0,y=0): self.im.alpha_composite(tile.im,(x,y))


def hat(lift=0, twitch=0, tag=0):
    a=Tile()
    # Crooked crown: the tip bends back behind the wearer, and the right brim flips up.
    a.p('r',(3,3+twitch),(5,2+twitch),(7,2+twitch),(9,3),(10,5),(12,6),(13,7),
        (15,7),(16,6),(18,6),(18,8),(16,10),(13,11),(8,11),(3,12),(1,11),
        (1,10),(4,9),(6,7),(6,5),(5,4),(3,4+twitch),edge='k')
    a.p('t',(5,3+twitch),(7,3+twitch),(9,4),(9,6),(11,7),(8,8),(7,7),(7,5))
    a.l('h',(6,3+twitch),(8,4),(8,5)); a.x('f',(7,4))
    a.p('v',(9,5),(10,6),(12,7),(12,8),(10,9),(9,8),(10,7))
    a.l('s',(7,7),(8,8),(11,8),(13,7))
    # Satin band and a little brass-thread clasp, not a metal brow plate.
    a.l('i',(5,9),(7,9),(9,8),(11,9),(13,8),(15,8))
    a.l('w',(6,9),(8,9),(10,9),(13,8))
    a.x('p',(11,8)); a.x('e',(12,8)); a.x('n',(12,9))
    a.l('h',(2,10),(3,10),(5,9)); a.l('t',(3,11),(7,10),(9,10))
    a.l('t',(13,9),(15,9),(17,7)); a.x('f',(17,7))
    a.l('i',(5,11),(8,10),(11,10),(14,10),(15,9))
    # Waxed catalog slips swing from the rear brim, clear of eyes and skin.
    a.l('k',(5,11),(4+tag,13),(4+tag,14)); a.l('p',(5,11),(5+tag,13))
    a.x('e',(5,12)); a.x('s',(4+tag,14)); a.x('n',(6+tag,13))
    if lift:
        b=Tile(); b.put(a,0,lift); return b
    return a


def torso(jump=False, femme=False):
    a=Tile(); top=12 if jump else 13; bot=19 if jump else 20
    a.p('w',(7,top),(8,top),(10,14),(12,top),(13+femme,top),(14,15),
        (13,17),(13,bot),(8,bot),(6,bot-1),(6,15),edge='k')
    a.p('r',(7,top+1),(8,14),(10,15),(11,15),(13,top+1),(13,16),(11,18),
        (8,18),(7,bot-1),(7,16))
    a.l('s',(8,15),(9,16),(8,18),(8,bot-1)); a.l('v',(12,17),(12,bot-1))
    # Cross wrap with parchment selvage, a clipped register and a wax seal.
    a.l('h',(13,top+1),(12,15),(11,16),(9,17),(8,17)); a.x('f',(12,15))
    a.l('t',(12,16),(11,17),(10,17)); a.x('p',(11,17)); a.x('e',(10,17))
    a.l('i',(7,bot),(10,bot-1),(13,bot-1)); a.x('p',(12,bot-1))
    if femme: a.x('t',(12,16))
    return a

# Each sleeve follows the actual vanilla endpoint and angle. These are disjoint
# sprite cells, not resized inventory graphics. Outline + inner crease are drawn
# in local pose coordinates; wrist turns with the pose so the glove stays attached.
# Shape, crest highlight, cuff endpoints, exposed ink-glove pixels.
FRONT = (
    (((6,12),(7,13),(8,15),(8,18),(9,20),(8,21),(6,21),(4,19),(4,15),(5,13)), ((6,13),(5,15),(5,18)), ((5,19),(8,19)), ((6,20),(7,20),(7,21))),
    (((4,8),(6,8),(7,9),(7,12),(8,14),(8,17),(6,18),(4,16),(4,13),(3,11),(3,9)), ((5,16),(5,14),(4,12)), ((4,10),(6,10)), ((4,8),(5,8),(5,9))),
    (((6,13),(9,11),(11,9),(12,8),(14,8),(15,9),(14,11),(12,12),(10,15),(7,17),(5,17),(5,15)), ((6,15),(8,14),(10,12)), ((11,10),(13,11)), ((13,8),(14,9),(13,9))),
    (((6,12),(8,13),(10,14),(13,15),(15,15),(16,16),(16,18),(15,19),(12,19),(10,18),(7,18),(5,17),(5,14)), ((6,14),(8,15),(11,16)), ((13,16),(13,18)), ((14,16),(15,16),(15,17))),
    (((6,12),(8,13),(9,14),(10,16),(13,18),(15,19),(15,21),(14,22),(12,21),(10,20),(9,19),(7,18),(5,16),(5,14)), ((6,14),(8,15),(9,17),(11,18)), ((12,18),(12,20)), ((13,19),(14,20),(14,21))),
    (((5,8),(6,8),(7,9),(7,12),(8,14),(8,16),(7,18),(5,17),(4,16),(4,13),(3,11),(3,9)), ((5,16),(5,14),(4,12)), ((4,10),(6,10)), ((4,8),(5,8),(5,9))),
    (((6,12),(7,13),(8,15),(7,16),(8,17),(9,17),(10,18),(9,19),(6,19),(4,18),(3,17),(3,15),(4,13)), ((5,14),(4,16),(5,17)), ((7,17),(7,18)), ((8,17),(9,18))),
    (((6,12),(8,13),(7,15),(6,16),(7,17),(8,17),(9,18),(8,19),(5,19),(3,18),(2,17),(2,15),(4,13)), ((4,14),(3,16),(4,17)), ((6,17),(6,18)), ((7,17),(8,18))),
    (((6,12),(7,12),(8,14),(8,16),(9,17),(10,17),(11,18),(10,19),(7,19),(5,18),(4,17),(4,15)), ((6,14),(5,16),(6,17)), ((8,17),(8,18)), ((9,17),(10,18))),
    (((6,12),(8,12),(9,13),(9,16),(10,17),(11,17),(12,18),(11,19),(8,19),(6,18),(5,17),(5,14)), ((7,13),(6,15),(7,17)), ((9,17),(9,18)), ((10,17),(11,18))),
)


def sleeve(frame, rear=False):
    a=Tile(); shape, sheen, cuff, glove=frame
    a.p('v' if rear else 'r',*shape,edge='k')
    a.l('w' if rear else 't',*sheen)
    a.x('v' if rear else 'h',sheen[0])
    a.l('s' if rear else 'v',*cuff)
    a.x('p' if rear else 'g',cuff[0]); a.x('i',*glove)
    a.x('w' if rear else 'l',glove[0]); return a


def rear_pose(index):
    a=Tile()
    shapes={
        0:((14,17),(15,17),(16,19),(15,21),(14,21)),
        1:((14,14),(15,14),(16,16),(16,19),(15,20),(14,19)),
        2:((14,17),(15,17),(16,18),(15,21),(14,21)),
        5:((14,8),(15,8),(16,9),(16,11),(15,12),(15,16),(14,17),(13,15),(13,10)),
        6:((14,15),(15,15),(16,17),(16,19),(14,19)),
        7:((14,14),(15,14),(17,16),(17,18),(16,19),(14,19)),
        8:((14,15),(15,16),(15,19),(14,19)),
        9:((14,16),(15,17),(15,19),(14,19)),
    }
    if index in shapes:
        pts=shapes[index]; a.p('w',*pts,edge='k')
        a.x('n',pts[1]); a.x('i',pts[-2]);
        if index==5: a.l('v',(14,10),(14,14)); a.x('w',(14,9))
    return a


def shoulder(back=False):
    a=Tile()
    if back:
        # Small shoulder seam; the facing side is mostly beneath the torso.
        a.l('i',(14,13),(14,15)); a.x('v',(14,14))
    else:
        a.p('r',(6,12),(7,12),(8,13),(8,14),(7,15),(5,15),(4,16),(3,16),(4,14),(5,13),edge='i')
        a.l('t',(6,13),(5,14)); a.x('p',(6,13))
    return a


def stretched(back, n):
    if not back:
        return sleeve(FRONT[0]) if n==0 else sleeve((
            ((6,12),(7,12),(8,14),(8,16),(8,20-n),(7,21-n),(5,20-n),(4,19-n),(4,15),(5,13)),
            ((6,13),(5,15),(5,max(15,18-n))),
            ((5,19-n),(7,19-n)), ((6,20-n),(7,20-n))))
    return sleeve((
        ((13,12),(14,12),(15,13),(15,15),(16,18),(15,21-n),(12,21-n),(11,19-n),(11,16),(12,14)),
        ((13,13),(12,15),(12,17)),
        ((12,19-n),(15,19-n)), ((13,20-n),(14,20-n))), True)


def body_atlas():
    am=Tile((180,112))
    def put(col,row,a): am.put(a,20*col,28*row)
    for row in (0,2):
        put(0,row,torso(False,row==2)); put(1,row,torso(True,row==2))
        put(0,row+1,shoulder()); put(1,row+1,shoulder(True))
    for j,frame in enumerate(FRONT):
        col,row=j%5+2,j//5
        put(col,row,sleeve(frame)); put(col,row+2,rear_pose(j))
    for row in range(4):
        put(7,row,stretched(False,row)); put(8,row,stretched(True,row))
    return am

# Leg keyframes use the vanilla 20-entry order: stand/use x5, air, 14 run cels.
# Entries store separate far/near knees and feet plus the wind/bob of the hem.
# Opposite legs keep separate value groups throughout the run, including crosses.
STAND=((8,24),(8,26),(11,24),(12,26),0,0)
LEGS=(STAND,STAND,STAND,STAND,STAND,
      ((6,23),(7,26),(13,23),(15,25),0,-2),
      ((9,24),(10,26),(10,24),(11,26),0,-1),
      ((6,23),(6,26),(12,23),(13,24),-1,-1),
      ((6,23),(7,26),(13,23),(14,25),-1,-2),
      ((6,23),(7,25),(13,23),(14,26),-1,-2),
      ((7,24),(7,25),(12,24),(12,26),0,-2),
      ((8,24),(9,25),(11,24),(12,26),0,-1),
      ((9,24),(11,25),(10,24),(10,26),0,0),
      ((11,24),(13,26),(8,24),(8,26),0,0),
      ((13,23),(14,24),(6,23),(6,26),-1,-1),
      ((14,23),(15,25),(6,23),(7,26),-1,-2),
      ((13,23),(14,26),(6,23),(7,26),-1,-2),
      ((12,24),(14,26),(7,24),(6,26),0,-1),
      ((11,24),(13,26),(7,24),(7,26),0,-1),
      ((10,24),(12,26),(8,24),(9,26),0,0))


def legs(key):
    fk,ff,nk,nf,lift,wind=key
    a=Tile(); top=21+lift
    # Pants and two bespoke articulated shoes: heel notch, bent ankle, forward toe.
    def step(hip,knee,foot,rear):
        hx=hip; x,y=knee; u,v=foot
        a.p('i' if rear else 'w',(hx-1,top),(hx+1,top),(x+1,y-1),
            (u+1,v-1),(u+2,v-1),(u+2,v),(u-1,v),(u-2,v-1),(x-2,y),(hx-2,top+1),edge='k')
        a.l('w' if rear else 'v',(hx,top+1),(x,y),(u,v-1))
        a.x('r' if rear else 't',(x,y)); a.x('v' if rear else 'p',(u+1,v-1));
        a.l('k',(u-1,v),(u+2,v))
    step(9,fk,ff,True); step(11,nk,nf,False)
    # Waxed side-flap is sewn into the high gaiters. The long lined fold
    # stretches through the stride; the split stays behind the leading boot.
    sweep=top+4 if wind==0 else top+3
    a.p('w',(7,top-1),(12,top-1),(13,top+1),(10,top+2),(8+wind,sweep),
        (5+wind,sweep),(4+wind,sweep-1),(6+wind,top+2),(7,top+1),edge='k')
    a.l('v',(8,top),(7,top+1),(6+wind,sweep-1)); a.x('r',(7+wind,sweep-1))
    a.x('s',(5+wind,sweep-1)); a.x('n',(6+wind,sweep))
    a.p('r',(8,top-1),(12,top-1),(14,top+1),(12,top+2),(10,top+1),(7+wind,top+2),edge='k')
    a.l('t',(8,top),(11,top),(12,top+1)); a.x('p',(12,top+1)); a.x('h',(9,top))
    return a


def inventory_hat():
    a=Tile((20,20))
    a.p('r',(2,5),(4,3),(7,2),(10,4),(11,6),(13,8),(14,10),(16,9),
        (18,7),(19,8),(19,10),(17,13),(13,15),(10,15),(4,17),(1,16),(0,14),
        (3,13),(6,11),(6,7),(4,5),edge='k')
    a.p('t',(4,4),(7,3),(9,4),(10,7),(12,9),(11,10),(9,11),(7,10),(7,6))
    a.l('h',(5,4),(7,4),(9,5),(9,6)); a.x('f',(7,4))
    a.p('v',(10,6),(12,8),(13,10),(12,12),(9,12),(10,10),(11,9))
    a.p('i',(6,11),(9,10),(11,11),(14,10),(15,11),(13,13),(7,14),(5,13))
    a.l('w',(7,12),(10,12),(12,11),(14,11)); a.x('p',(12,11)); a.x('q',(13,11)); a.x('n',(13,12))
    a.l('h',(1,14),(4,14),(6,13)); a.l('t',(2,15),(7,15),(11,14));
    a.l('h',(14,13),(16,12),(18,9)); a.x('f',(17,10)); a.l('i',(4,16),(9,15))
    a.p('n',(4,15),(6,15),(6,17),(5,19),(3,19),(3,17),edge='k')
    a.l('e',(4,16),(4,18)); a.x('g',(5,17)); a.x('s',(4,19))
    return a


def inventory_coat():
    a=Tile((20,20))
    # Open, draped coat laid out for the item slot, not a copy of the equipped cel.
    a.p('w',(4,3),(7,2),(9,3),(11,2),(15,3),(16,5),(19,10),(18,13),(16,14),
        (15,12),(16,17),(12,18),(9,17),(6,19),(3,17),(4,13),(1,13),(0,11),(2,5),edge='k')
    a.p('s',(4,4),(6,4),(8,7),(8,12),(6,16),(4,17),(5,13),(4,10),(2,11),(1,10),(3,6))
    a.p('r',(7,3),(9,4),(10,5),(12,3),(14,4),(15,6),(17,8),(18,11),(16,12),
        (14,9),(13,11),(14,15),(12,16),(9,14),(8,15),(9,11),(8,7))
    a.l('t',(4,5),(3,7),(2,10)); a.l('t',(15,5),(16,7),(17,10));
    a.l('v',(6,8),(6,11),(5,14),(5,16)); a.l('v',(10,13),(11,15),(13,17));
    a.l('i',(4,12),(6,11),(6,8)); a.l('i',(13,8),(14,10),(16,12)); a.l('k',(9,5),(10,6),(11,5));
    a.l('h',(13,4),(12,6),(10,8),(8,9)); a.x('f',(12,6)); a.x('g',(9,9)); a.x('e',(10,8));
    a.l('n',(2,11),(3,11)); a.l('p',(16,11),(17,11));
    a.l('i',(6,13),(9,12),(13,12)); a.x('p',(9,12)); a.x('e',(10,12));
    a.p('n',(11,12),(13,11),(14,13),(14,15),(11,16),(10,15),edge='i')
    a.l('g',(11,14),(12,13),(13,13)); a.x('e',(12,13)); a.x('t',(11,15));
    a.x('l',(4,16),(7,16),(12,17)); a.x('s',(6,17),(14,16));
    return a


def inventory_boots():
    a=Tile((20,20))
    a.p('w',(7,3),(10,2),(14,2),(15,4),(14,8),(15,11),(18,11),(19,13),(19,15),
        (16,16),(11,15),(8,15),(7,13),(8,10),(7,7),edge='k')
    a.p('i',(8,5),(12,6),(11,9),(12,12),(15,13),(18,13),(18,14),(16,15),(10,13),(9,11))
    a.l('l',(8,4),(11,3),(14,3)); a.l('n',(12,6),(13,6)); a.l('v',(13,8),(13,11),(15,12),(17,12));
    a.p('v',(2,4),(4,3),(8,3),(10,4),(10,6),(9,8),(10,11),(11,13),(14,13),
        (16,14),(17,16),(16,18),(10,19),(6,18),(4,18),(2,17),(2,14),(3,11),(2,8),edge='k')
    a.p('w',(3,7),(5,8),(7,7),(7,10),(6,12),(7,14),(10,15),(14,15),(15,16),
        (13,17),(8,17),(6,16),(3,16),(4,13),(4,10))
    a.p('r',(3,5),(5,4),(8,4),(9,5),(8,7),(6,7),(5,8),(3,7)); a.l('t',(4,5),(7,5),(8,4)); a.x('h',(5,5))
    a.l('l',(7,8),(7,10),(8,12),(10,13)); a.l('s',(4,12),(8,11),(9,12));
    a.l('t',(5,12),(7,11)); a.x('p',(8,11)); a.x('e',(8,12));
    a.l('l',(10,15),(12,15),(14,14)); a.x('v',(15,15)); a.l('i',(5,17),(8,17),(10,18),(15,17));
    a.x('n',(3,15),(13,17)); return a


def make():
    head=Tile((20,560)); leg=Tile((20,560))
    for i,k in enumerate(LEGS):
        head.put(hat(-1 if i in (7,8,9,14,15,16) else 0,
                     -1 if i in (5,7,14,15) else 1 if i in (9,11,16,18) else 0,
                      1 if i in (5,7,8,9,14,15,16) else 0),y=i*28)
        leg.put(legs(k),y=i*28)
    return {'IndexwrightVisor':inventory_hat(), 'IndexwrightCoat':inventory_coat(),
            'IndexwrightBoots':inventory_boots(), 'IndexwrightVisor_Head':head,
            'IndexwrightCoat_Body':body_atlas(), 'IndexwrightBoots_Legs':leg}


if __name__ == '__main__':
    for name,t in make().items():
        image=t.im.resize((t.im.width*2,t.im.height*2),Image.Resampling.NEAREST)
        image.save(OUT/f'{name}.png',optimize=True)
        print(name,image.size)
