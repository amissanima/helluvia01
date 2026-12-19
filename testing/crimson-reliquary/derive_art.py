"""Rebuild only this set: python derive_art.py <reference.png> <output-dir>.

Cut the supplied 2688×1512 reference into articulated parts. Coordinates below
are source pixels and native Terraria cell units, not screenshots of poses.
"""
from pathlib import Path
from math import cos, sin, pi
import argparse
from PIL import Image, ImageChops, ImageDraw, ImageOps

N = Image.Resampling.NEAREST
D = 3
PAD = (12, 10)
BIG = (64 * D, 76 * D)


def xy(x, y):
    return round((x + PAD[0]) * D), round((y + PAD[1]) * D)


def place(layer, art, x, y):
    layer.alpha_composite(art, xy(x, y))


def cut(ref, box, poly=None):
    rgba = ref.crop(box).convert('RGBA')
    # The reference has a soft neutral-gray drop shadow. The exterior silhouette
    # is the near-black stroke; the panel and gold interior must stay opaque.
    allowed = Image.new('L', rgba.size, 255 if poly is None else 0)
    if poly:
        ImageDraw.Draw(allowed).polygon([(x-box[0], y-box[1]) for x, y in poly], fill=255)
    alpha = Image.new('L', rgba.size)
    alpha.putdata([255 if a and (max(r,g,b) < 69 or r-min(g,b) > 15 or max(r,g,b)-min(r,g,b) > 20) else 0
                  for (r,g,b,_),a in zip(rgba.get_flattened_data(),allowed.get_flattened_data())])
    # Preserve enclosed neutral pixels (the hood folds, bright jewel core and
    # brass glints); an open gap still connects to the outside and stays clear.
    exterior = ImageOps.expand(alpha, border=1, fill=0)
    ImageDraw.floodfill(exterior, (0, 0), 127)
    alpha = exterior.crop((1,1,rgba.width+1,rgba.height+1)).point(lambda p: 0 if p == 127 else 255)
    rgba.putalpha(alpha)
    clean = Image.new('RGBA', rgba.size)
    clean.alpha_composite(rgba)
    return clean


def size(im, w, h):
    return im.resize((round(w*D), round(h*D)), N)


def pose_art(art, w, h, angle):
    return size(art,w,h).rotate(angle, resample=N, expand=True)


def pinned_panel(canvas, art, w, h, root, sway, lift):
    """The hip pins the top; displacement builds towards the trailing hem."""
    im = size(art, w, h)
    top_x, top_y = xy(*root)
    height = im.height - round(lift * D)
    im = im.resize((im.width, height), N)
    for row in range(height):
        dx = round(sway * D * (row / (height - 1)) ** 1.5)
        canvas.alpha_composite(im.crop((0, row, im.width, row + 1)), (top_x + dx, top_y + row))


def polygon(draw, color, *points):
    draw.polygon([xy(*p) for p in points], fill=color)


def shin(canvas, hip, knee, ankle):
    """A continuous dark fabric/greave under each moving boot and robe panel."""
    x, y = hip
    u, v = knee
    a, b = ankle
    draw = ImageDraw.Draw(canvas)
    polygon(draw, '#161219', (x-4.4,y), (x+4.4,y), (u+4.1,v), (a+3.6,b),
            (a-3.7,b), (u-4.1,v))
    polygon(draw, '#302832', (x-3.4,y+1), (x+2.8,y+1), (u+2.8,v), (a+2.4,b),
            (a-2.4,b), (u-3.2,v))
    polygon(draw, '#423640', (x-2.6,y+1), (x-1.4,y+1), (u-1.3,v), (a-.8,b),
            (a-2.4,b), (u-3.1,v))


def cloth_cape(ref, box, silhouette, fold, clean_edge):
    """Trace the hidden cloth under the reference glove, then restore the clean hem."""
    local = lambda points: [(x-box[0], y-box[1]) for x,y in points]
    cape = Image.new('RGBA', (box[2]-box[0], box[3]-box[1]))
    ink = ImageDraw.Draw(cape)
    ink.polygon(local(silhouette), fill='#1a141c')
    ink.polygon(local(fold), fill='#392129')
    # Strictly mask the sampled edge: the adjacent full-body hand and gold
    # shoulder trim belong to the articulated body atlas, never this sheet.
    edge = cut(ref, box, clean_edge)
    allowed = Image.new('L', cape.size)
    ImageDraw.Draw(allowed).polygon(local(clean_edge), fill=255)
    edge.putalpha(ImageChops.multiply(edge.getchannel('A'), allowed))
    cape.alpha_composite(edge)
    return cape


def pivot_arm(canvas, art, w, h, shoulder, angle, front):
    # Rotate the reference gauntlet around the shoulder, not its raster center.
    # The cutout narrows to a diagonal stroke at that pivot; on the raised
    # poses this can amount to just a corner touching the chest. Paint a
    # rooted sleeve under the cutout, including the missing inside of the elbow.
    x, y = shoulder
    rad = angle*pi/180
    dx, dy = sin(rad), cos(rad)
    socket_x = max(11.5, min(x, 29 if front else 28.8))
    socket_y = y + .25
    draw = ImageDraw.Draw(canvas)
    for color, root_width, elbow_width, offset in (
        ('#17131c', 3.1, 2.5, 0), ('#3a2936', 2.2, 1.65, -.18), ('#4b3745', .9, .7, -.66),
    ):
        polygon(draw, color,
                (socket_x-root_width, socket_y-2.35+offset), (socket_x+root_width, socket_y-2.35+offset),
                (x+dx*6+dy*elbow_width, y+dy*6-dx*elbow_width+offset),
                (x+dx*6-dy*elbow_width, y+dy*6+dx*elbow_width+offset),
                (socket_x-root_width, socket_y+2.5+offset))
    im=size(art,w,h)
    pad=Image.new('RGBA',(132,132))
    pin=(im.width//2,round(2.5*D))
    pad.alpha_composite(im,(66-pin[0],66-pin[1]))
    place(canvas,pad.rotate(angle,resample=N),shoulder[0]-22,shoulder[1]-22)


def running_arm(canvas, front):
    """Paint the fixed pose in padded 3x pixels around the existing joints."""
    ink = ImageDraw.Draw(canvas)
    outline, wool = '#110e15', '#322a35'
    leather, leather_light = '#4a2e21', '#785334'
    brass_dark, brass, gleam = '#72502c', '#aa8148', '#c9a568'
    if front:
        # Keep the mount under the real shoulder pad. The rotating composite
        # cutout includes a piece of that pad and a sliver of robe; neither
        # belongs on the forearm. One contour separates the bent arm from
        # the animated cape even in rows where their silhouettes overlap.
        ink.polygon([(80,101),(76,108),(76,116),(73,122),(70,126),(65,129),
                     (60,129),(55,131),(53,129),(47,134),(44,139),(38,144),
                     (31,142),(25,136),(23,129),(26,124),(32,121),(38,119),
                     (47,112),(54,108),(63,101),(72,99)], outline)
        # The pad overlaps the root above y=119. Curve the inner silhouette
        # out from underneath it, then tuck the cloth back into the bracer.
        # Shade across the bulge, leaving an unlit lip on the cape side.
        ink.polygon([(77,103),(72,113),(73,118),(70,122),(67,125),(62,126),
                     (57,129),(54,127),(53,122),(50,117),(56,112),(64,105)], '#241c28')
        ink.polygon([(72,105),(69,113),(71,118),(68,121),(63,123),(59,123),
                     (55,126),(54,122),(51,117),(57,113),(63,110)], wool)
        ink.polygon([(67,112),(66,116),(68,118),(66,120),(62,121),(58,121),
                     (55,124),(55,120),(53,117),(58,115),(62,115)], '#473947')
        ink.polygon([(64,117),(61,119),(57,118),(55,121),(55,119),(58,117)], '#564452')
        ink.polygon([(69,121),(66,124),(62,124),(58,126),(56,126),(60,123),
                     (65,122)], '#19151e')
        # Diagonal bracer, a dark wrist break, then curled leather fingers.
        ink.polygon([(47,115),(51,115),(55,120),(54,124),(48,130),(43,130),
                     (39,124),(40,120)], brass_dark)
        ink.polygon([(45,118),(48,116),(51,118),(52,120),(49,123),(46,124),
                     (45,128),(42,126),(41,123)], brass)
        ink.polygon([(47,117),(50,117),(49,119),(44,123),(42,123),(43,121)], gleam)
        ink.line([(53,122),(50,126),(46,129),(43,129)], fill='#52351f', width=2)
        ink.polygon([(36,123),(39,124),(39,129),(44,132),(42,136),(37,141),
                     (32,139),(27,135),(26,130),(30,126)], leather)
        ink.polygon([(33,125),(36,125),(38,129),(37,132),(34,134),(30,132),
                     (28,130),(31,127)], leather_light)
        ink.polygon([(33,126),(35,126),(36,129),(32,131),(30,130)], '#956b41')
        ink.line([(37,136),(39,134),(40,132)], fill=leather_light, width=2)
    else:
        # The far joint is mostly occluded. Keep a softer, shorter bracer in
        # the same materials so the visible fingertips don't read as trim.
        ink.polygon([(114,98),(125,95),(134,98),(138,104),(137,112),(139,117),
                     (142,125),(140,133),(136,137),(128,136),(123,132),(121,127),
                     (122,121),(117,116),(113,114)], outline)
        ink.polygon([(115,100),(125,97),(134,100),(136,105),(135,111),(137,116),
                     (130,119),(124,117),(119,115),(115,112)], wool)
        ink.polygon([(117,100),(125,98),(133,101),(131,104),(126,103),(123,107),
                     (119,109),(117,108)], '#473844')
        ink.polygon([(130,106),(134,106),(135,108),(133,109),(130,108)], '#673038')
        ink.polygon([(132,115),(137,115),(139,120),(138,124),(132,125),(126,123),
                     (125,120),(127,117)], brass_dark)
        ink.polygon([(132,116),(136,116),(137,119),(135,121),(131,121),(129,119)], '#97703d')
        ink.polygon([(125,126),(130,127),(135,127),(139,125),(139,130),(135,135),
                     (129,134),(125,131)], leather)
        ink.polygon([(130,128),(134,129),(137,127),(137,130),(134,133),(131,132)], '#906039')


# Native composite poses: unused rear-arm cells remain transparent.
FRONT={(2,0):(12,26,0), (3,0):(12,28,-146), (4,0):(12,28,110), (5,0):(12,27,72),
       (6,0):(12,27,40), (2,1):(12,27,-142), (3,1):(12,26,22), (4,1):(12,26,-18),
       (5,1):(12,26,36), (6,1):(12,26,55), (7,0):(12,26,0), (7,1):(12,26,24),
       (7,2):(12,26,63), (7,3):(12,26,92)}
BACK={(2,2):(32,25,2), (3,2):(32,25,24), (4,2):(32,25,40), (2,3):(32,26,124),
      (3,3):(32,25,32), (4,3):(32,25,-13), (5,3):(32,25,43), (6,3):(32,25,53),
      (8,0):(31,25,0), (8,1):(31,25,24), (8,2):(31,25,63), (8,3):(31,25,92)}


def write_strip(out, name, cells, cols, rows, pieces=False, display_only=()):
    padded=Image.new('RGBA',(192*cols,228*(rows + (len(display_only) + cols - 1)//cols)))
    native=Image.new('RGBA',(40*(cols if pieces else 1),56*(rows if pieces else 20)))
    for i, cell in enumerate([*cells, *display_only]):
        padded.alpha_composite(cell, (i%cols*192, i//cols*228))
        if i >= len(cells):
            continue
        x,y=xy(0,0)
        core=cell.crop((x,y,x+120,y+168)).resize((40,56),N)
        native.alpha_composite(core, ((i%cols*40 if pieces else 0),(i//cols if pieces else i)*56))
    for suffix,im in [('',native),('_Mask',Image.new('RGBA',native.size)),('_Wide',padded),('_Wide_Mask',Image.new('RGBA',padded.size))]:
        im.save(out/f'{name}{suffix}.png',optimize=True)


def derive(ref, out):
    assert ref.size == (2688,1512), 'Expected the supplied full-size reference'
    out.mkdir(parents=True,exist_ok=True)
    blank=lambda: Image.new('RGBA',BIG)
    hood=cut(ref,(2048,81,2461,508))
    mantle_icon=cut(ref,(2032,540,2481,1032))
    trousers=cut(ref,(2032,1088,2472,1432))
    for item,art,shape in [('Hood',hood,(33,34)),('Mantle',mantle_icon,(33,36)),('Treads',trousers,(33,26))]:
        art.resize(shape,N).save(out/f'CrimsonReliquary{item}.png')

    head=[]
    for i in range(20):
        cell=blank()
        # A lightly lagged rear hood point; face and jewel retain their pivot.
        image=size(hood,30,30)
        bob=-2 if i in (7,8,9,14,15,16) else 0
        flick=(i in (5,8,9,15,16))-(i in (10,11,12,17,18))
        if flick:
            src=image.copy()
            p=image.load()
            for y in range(7,46):
                for x in range(27):
                    amt=round(flick*2*max(0,1-x/27)*sin(pi*(y-7)/39))
                    p[x,y]=src.getpixel((max(0,x-amt),y))
        # In the reference the eye sits just forward of the waist buckle. The
        # engine's head and torso already share a pivot: place the face over the
        # straps, and bring the lower hood onto the collar instead of floating.
        place(cell,image,5,-6+bob)
        head.append(cell)
    write_strip(out,'CrimsonReliquaryHood_Head',head,5,4)
    glow=Image.new('RGBA',(960,912))
    for i, cell in enumerate(head):
        light=blank()
        x_shift=30
        y_shift=0 if i in (7,8,9,14,15,16) else 6
        for y in range(32+y_shift,57+y_shift):
            for x in range(72+x_shift,99+x_shift):
                r,g,b,alpha=cell.getpixel((x,y))
                if alpha and ((r>143 and g<b+32 and r>b+26) or min(r,g,b)>190):
                    light.putpixel((x,y),(r,g,b,255))
        glow.alpha_composite(light,(i%5*192,i//5*228))
    glow.save(out/'CrimsonReliquaryHood_Head_Wide_Glow.png',optimize=True)

    chest=cut(ref,(2065,542,2449,821),[(2142,543),(2228,544),(2231,568),(2266,572),(2280,592),
              (2326,591),(2330,564),(2392,565),(2420,602),(2415,677),(2393,708),(2405,813),
              (2122,817),(2133,725),(2100,698),(2100,600)])
    near=cut(ref,(2036,586,2160,842),[(2125,585),(2148,600),(2153,648),(2134,678),(2158,734),
              (2148,785),(2143,831),(2092,841),(2033,810),(2045,732),(2056,686),(2056,642)])
    far=cut(ref,(2373,586,2480,840),[(2404,587),(2445,606),(2458,648),(2447,682),(2460,708),
             (2477,773),(2477,817),(2427,838),(2396,824),(2373,755),(2390,704),(2389,635)])
    body=[blank() for _ in range(36)]
    for k in (0,18):
        for offset in (0,1):
            # Each body frame uses the native torso pivot. Keep the crossed straps,
            # the flask pair, and waist buckle visible under the independently moving arm.
            place(body[k+offset],size(chest,28 if k==0 else 27,20),6 if k==0 else 6.3,18.5)
        place(body[k+9],size(near,10,18).crop((0,0,30,21)),3.5,22.5)
        place(body[k+10],size(far,8,17).crop((0,0,24,18)),28.5,22.5)
    for tbl,art,w in [(FRONT,near,10),(BACK,far,8)]:
        for (c,r),(x,y,a) in tbl.items():
            front = tbl is FRONT
            pivot_arm(body[r*9+c],art,w,16.5,(x-4.5 if front else x+1,y),a,front)
    # Draw the near glove behind its shoulder and keep the far glove close to
    # the opposite seam, mostly behind the torso. Both share the gait pivots.
    run_front, run_back = blank(), blank()
    running_arm(run_front, front=True)
    running_arm(run_back, front=False)
    write_strip(out,'CrimsonReliquaryMantle_Body',body,9,4,True,display_only=(run_front,run_back))

    left=cut(ref,(2032,1129,2252,1375),[(2125,1130),(2247,1133),(2248,1195),(2200,1281),
             (2190,1335),(2161,1374),(2125,1372),(2112,1354),(2076,1365),(2034,1342),
             (2032,1319),(2065,1245),(2096,1214)])
    right=cut(ref,(2336,1131,2471,1380),[(2342,1131),(2397,1130),(2411,1158),(2417,1220),
              (2444,1270),(2470,1327),(2462,1366),(2410,1374),(2370,1310),(2340,1273)])
    stole=cut(ref,(2233,1135,2352,1359),[(2240,1136),(2344,1136),(2348,1275),(2332,1323),(2289,1358),(2244,1327),(2236,1281)])
    back_boot=cut(ref,(2126,1244,2259,1431),[(2197,1245),(2234,1247),(2246,1296),(2242,1320),
                  (2247,1356),(2258,1382),(2258,1430),(2128,1430),(2128,1375),(2150,1346),(2150,1304),(2175,1280)])
    fore_boot=cut(ref,(2275,1245,2428,1431),[(2350,1246),(2376,1253),(2386,1296),(2388,1334),
                  (2395,1361),(2427,1387),(2427,1430),(2277,1430),(2277,1380),(2301,1330),(2308,1293)])
    waist=trousers.crop((95,0,370,61))
    legs=[]
    for i in range(20):
        cell=blank()
        step=(i-6)*2*pi/14
        move=i>=6
        stride=sin(step) if move else 0
        lift=cos(step) if move else 0
        air=(i==5)
        bob=-2 if i in (7,8,9,14,15,16) else 0
        # Keep the waist in the torso's overlap band. When the engine bobs the
        # torso, the leg sheet compensates at the hip, not at the foot contacts.
        lx,rx=(4,-3) if air else (5*stride,-5*stride)
        ly,ry=(2.5,4.5) if air else (max(0,lift)*3,max(0,-lift)*3)
        drag=-2.3 if air else -abs(stride)*2.3
        shin(cell,(26.5,36+bob),(26.5+rx*.66,42.5-ry*.55),(26.5+rx,47-ry))
        shin(cell,(15.8,36+bob),(15.8+lx*.66,42.5-ly*.55),(15.8+lx,47-ly))
        boots = [(size(fore_boot,10,13.5),22+rx,39.7-ry,ry), (size(back_boot,9,13.5),12+lx,39.7-ly,ly)]
        for boot, x, y, _ in boots:
            place(cell,boot,x,y)
        # Under-robe spans the hips; leave daylight below it between the feet.
        # Its overlap hides the cut where the two shin silhouettes diverge.
        polygon(ImageDraw.Draw(cell), '#2f232e', (9,34+bob), (31,34+bob),
                (31+rx*.35,41.5), (27+rx*.4,44.8), (13+lx*.4,44.8), (9+lx*.35,41.5))
        pinned_panel(cell,right,12,13.6,(24,35.4+bob),rx*.62+drag*.4,ry*.34)
        pinned_panel(cell,left,16,14.3,(5.5,35+bob),lx*.6+drag,ly*.28)
        pinned_panel(cell,stole,9,14,(16,35.1+bob),drag*.7+stride*.55,.65 if air else .25*abs(stride))
        place(cell,size(waist,20.2,4.5),10,33+bob)
        # The hems normally fall in front of both greaves. On a lift, the
        # toe guard clears the hem; don't let the skirt swallow the boot.
        for boot, x, y, lift_amount in boots:
            if lift_amount > 0:
                toe = round((11.2 - .65*lift_amount)*D)
                place(cell,boot.crop((0,toe,boot.width,boot.height)),x,y+toe/D)
        legs.append(cell)
    write_strip(out,'CrimsonReliquaryTreads_Legs',legs,5,4)

    hanging=cloth_cape(ref,(93,648,404,1116),
        [(368,719),(403,720),(372,827),(351,903),(372,1003),(346,1052),(277,1083),
         (226,1108),(209,1085),(177,1032),(115,1089),(98,1111),(93,1065),(107,1004),
         (159,934),(205,889),(230,848),(252,802),(276,773),(316,753)],
        [(371,763),(367,817),(322,878),(297,949),(341,1034),(260,1073),(226,1086),
         (207,1031),(178,1013),(232,920),(260,848),(302,786)],
        [(276,813),(264,850),(242,915),(239,975),(263,1037),(251,1095),(211,1115),
         (176,1040),(132,1107),(98,1115),(93,1084),(98,985),(155,915),(214,861),(243,823)])
    flying=cloth_cape(ref,(896,712,1244,1040),
        [(1176,758),(1243,765),(1240,984),(1208,1014),(1160,1039),(1103,1026),(1045,1007),
         (1001,1037),(973,1010),(979,976),(952,986),(910,1024),(899,1016),(899,938),
         (950,876),(1014,848),(1050,824),(1090,794)],
        [(1204,788),(1228,787),(1220,953),(1174,1014),(1108,1009),(1054,978),(995,1015),
         (1002,958),(1038,914),(1066,856),(1138,819)],
        [(1080,794),(1083,823),(1055,869),(1034,919),(1025,971),(1051,1001),
         (1001,1039),(971,1023),(978,980),(951,992),(909,1030),(896,1024),
         (896,918),(951,869),(1010,840),(1057,809)])
    cape=Image.new('RGBA',(960,912))
    for i in range(20):
        c=blank()
        if i>=5:
            place(c,pose_art(flying,28,21,(-4 if i==5 else 4*cos((i-6)*2*pi/14))),-11,20+sin(i)*1.3)
        else:
            place(c,size(hanging,23,29),-7,18)
        cape.alpha_composite(c,(192*(i%5),228*(i//5)))
    cape.save(out/'CrimsonReliquaryCape.png',optimize=True)


if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('reference',type=Path)
    p.add_argument('output',type=Path)
    args=p.parse_args()
    with Image.open(args.reference) as src:
        derive(src,args.output)
