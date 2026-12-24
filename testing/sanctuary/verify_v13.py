"""Static check only. Run with Python 3 and Pillow."""
from pathlib import Path
from collections import deque
from PIL import Image
import re
root=Path(__file__).resolve().parents[2]/'Content/Mechanics/Sanctuary'
def read(n):return (root/('Sanctuary'+n+'.cs')).read_text(encoding='utf8')
def group(n):
    s=read('Layout').split(n+'={')[1].split('};')[0]
    return [tuple(map(int,r.split(','))) for r in re.findall(r'new\(([\d,]+)\)',s)]
def rect(x,y,w,h):return {(i,j) for i in range(x,x+w) for j in range(y,y+h)}
occupied=set()
names=set()
for src,dx,dy in [('Arcades',0,0),('DecorCatalog',413,188)]:
    s=read(src)
    for n,x,y,w,h,m in re.findall(r'new\("(\w+)",(\d+),(\d+),(\d+),(\d+)(?:,"([01]+)")?\)',s):
        x,y,w,h=map(int,(x,y,w,h))
        names.add(n)
        with Image.open(root/f'Assets/Bays/{n}.png') as im:
            assert im.size==(16*w,16*h) and im.mode=='RGBA',n
            im.verify()
        for suffix in ('','Stone'):assert 'class AzureBay'+n+suffix+' :' in s
        if not m:m='1'*(w*h)
        assert len(m)==w*h
        cells={(dx+x+k%w,dy+y+k//w) for k,c in enumerate(m) if c=='1'}
        assert not occupied&cells,n
        occupied.update(cells)
assert occupied==rect(413,155,112,112)|rect(333,191,80,55)|rect(525,192,80,58)
print(len(names),'modules,',len(occupied),'unique frames')
def run(n):return list(map(int,read('DecorPlacements').split(n+'={')[1].split('}')[0].split(',')))
stairs=[18]*26+run('West')+[31]*25+run('East')+[19]*11+[20]*2+[21]*16
def solid(x,y):
    if x<413:return (y in (206,219) and not 394<=x<406) or y>=241
    if x>=525:return y in (209,219) or y>=241
    if y<188:return False
    if y<226:return (y>=219 or y==188+stairs[x-413]) and not (y>219 and 463<=x<477)
    if y>=241:return y==241 or y>=257 or x<451 or x>=487
    return False
ledges=[tuple(map(int,m)) for m in re.findall(r'\((\d+),(\d+),(\d+)\)',read('DecorPlacements').split('Ledges={')[1].split('};')[0])]
assert len(ledges)==11
steps={(413+i,188+stairs[i]) for i in [*range(26,44),*range(69,83)] if stairs[i]<31}
rocks=set().union(*(rect(x,y,w,1) for x,y,w in ledges))
platforms=rect(413,181,112,1)|rect(463,219,14,1)|rect(463,241,14,1)|rect(525,209,15,1)|rect(525,219,15,1)|steps|rocks
assert platforms<=occupied
for x,y,w in ledges:
    assert all((u,y) in platforms for u in range(x,x+w))
for name in re.findall(r'new\("(\w+)",',read('Trim')):
    assert (root/'Assets'/f'{name}.png').is_file(),name
with Image.open(root/'Assets/Empyrean.png') as im:
    assert im.size==(2048,1536) and im.convert('RGBA').getchannel('A').getextrema()==(255,255)
assert "DrawScene(sb)" in read("Trim") and "DrawLips(sb)" in read("Materials")
print(len(ledges),'floating ledges,',len(steps),'one-way stair cells')
stations=group('Stations')
assert len(stations)==13
air={p for p in occupied if not solid(*p)}|platforms
def clear(x,y):return all((a,b) in air for a in (x,x+1) for b in range(y-3,y))
for x,y,w,h in group('Shafts'):
    top=y
    assert all(clear(i,j) for i in range(x,x+w-1) for j in range(top,y+h+1)),(x,y)
    assert all((i,y+h) not in air for i in range(x,x+w))
for x,y in steps|rocks:
    assert (x,y) in air and ((x,y+1) in air or y==218),(x,y)
for x in (398,470,531):
    bottom=257 if x==470 else 241
    top=181 if x==470 else (199 if x==398 else 209)
    for yy in range(bottom*16,top*16-1,-1):
        assert all((i,j) in air for i in (x,x+1) for j in range((yy-46)//16,(yy-1)//16+1)),(x,yy)
assert (470,181) in air
seen={(470,257)}
q=deque(seen)
while q:
    x,y=q.popleft()
    for nx,ny in ((x+1,y),(x-1,y),(x,y-1),(x,y+1),(x-1,y-1),(x+1,y-1),(x+1,y+1),(x-1,y+1)):
        if (nx,ny) not in seen and clear(nx,ny):
            seen.add((nx,ny));q.append((nx,ny))
for k,p in enumerate(stations):
    assert (p not in air or p in platforms) and p in seen,(k,p)
for y in (219,241):assert all(clear(x,y) for x in range(335,603) if y==241 or not 438<=x<=498)
print('reachable NPC stations',sum(p in seen for p in stations),'three clear lift routes')
for n,x,y in re.findall(r'new\("(\w+)",(\d+),(\d+)\)',read('Trim')):
    w,h=Image.open(root/f'Assets/{n}.png').size
    x,y=int(x)*16,int(y)*16
    for i,j,sw,sh in group('Shafts'):
        assert x+w<=16*i or x>=(i+sw)*16 or y+h<=16*j or y>=16*(j+sh),(n,x,y)
for n,h in [('Mist',228),('Cloudbank',302),('Nimbus',494)]:
    with Image.open(root/f'Assets/{n}.png') as im:
        assert im.size==(1536,h) and im.mode=='RGBA'
assert 'if(!preview&&!Allowed(p))' in read('Access')
assert 'SetGate(' not in read('DecorPlacements') and 'UpdateSeal(' not in read('Runtime')
assert 'Put(x,y,f,pass,!pass && Solid(x,y));' in read('DecorPlacements')
assert 'SanctuaryAcolyte' not in read('Runtime') and stations[6]==(475,219)
print('PASS: no trim in flight lanes, four sky layers, preview entry')

# These checks model the authored stair geometry, not the game's collision engine.
placements=read('DecorPlacements')
assert 't.Slope=StairSlope(x,y)' in placements
assert 'West[west+1]==row+1' in placements and 'SlopeType.SlopeDownLeft' in placements
assert 'East[east-1]==row+1' in placements and 'SlopeType.SlopeDownRight' in placements
for name,left,runway in [('West',439,run('West')),('East',482,run('East'))]:
    heights=[(188+y)*16 for y in runway]
    segments=[]
    for n,h in enumerate(heights):
        a=heights[max(0,n-1)]
        b=heights[min(n+1,len(heights)-1)]
        if a>h or b>h:
            assert (left+n,h//16) in steps
        segments.append((max(a,h),max(h,b)))
    assert all(abs(a-b)<=16 for a,b in segments)
    assert all(a[1]==b[0] for a,b in zip(segments,segments[1:]))
    path=[a+(b-a)*u/16 for a,b in segments for u in range(16)]+[segments[-1][1]]
    assert sorted([path[0],path[-1]])==[16*(206 if name=='West' else 207),16*219]
    for width in (20,24):
        heights=[min(path[x:x+width]) for x in range(len(path)-width+1)]
        for direction in (heights,heights[::-1]):
            for stride in (1,3,6,9,12):
                assert all(abs(a-b)<=stride for a,b in zip(direction,direction[stride:]))
    print(name,sum(a!=b for a,b in segments),'ramps, continuous in both directions')
for n,size in [('Tracery',(640,1632)),('Zephyr',(768,512)),('Threshold',(240,16))]:
    with Image.open(root/f'Assets/{n}.png') as im:assert im.size==size and im.mode=='RGBA'
assert 'MagicPixel' not in read('Trim') and '"Join"' not in read('Trim')
assert "UpdateSky" not in read("Materials") and "DrawSanctuary(sb)" in read("AmbientSystem")
assert 'DrawSources(sb,time)' in read('AmbientSystem')
# The two cut lines used to split the vertical beam. Test the actual four
# pixels either side of the axis at both interfaces, including their alpha.
def cross_section(name,start,y):
    with Image.open(root/f'Assets/Bays/{name}.png') as im:
        return [im.getpixel(((470-start)*16+u,y)) for u in range(-4,4)]
for up,x,down,z in [('CrownBridge',413,'Angel',455),('Reflection',450,'Meridian',465)]:
    a=cross_section(up,x,-1)
    b=cross_section(down,z,0)
    assert a==b and a==a[::-1],(up,down,a,b)
    assert a[3][-1]==255 and a[3][2]==255
    print(up,down,'8 px core RGBA match')
for n in names:
    with Image.open(root/f'Assets/Bays/{n}.png') as im:
        for i in range(0,im.height,2):
            a=im.crop((0,i,im.width,i+1)).tobytes()
            b=im.crop((0,i+1,im.width,i+2)).tobytes()
            assert a==b and all(a[j::8]==a[j+4::8] for j in range(4)),n
print('All 81 bays use exact 2x2 pixel clusters')
def profile(name,x):
    seq=read('Materials').split('[] '+name+'={')[1].split('};')[0].replace('f','')
    pts=[tuple(map(float,p.split(','))) for p in re.findall(r'\(([.0-9,]+)\)',seq)]
    assert pts==sorted(pts,key=lambda p:p[0])
    if x>=pts[0][0]:
        for (u,y),(v,z) in zip(pts,pts[1:]):
            if x<v:return round((y+(z-y)*(x-u)/(v-u))*8)/8
    return 9999
for x,y in [(470,225),(454,230),(413,205),(525,209),(525,223),(470,186),(470,252),(489,173)]:
    assert profile('Roof' if y>=181 else 'Spire',x)<=y
for x,y in [(520,171),(523,178),(524,185),(527,196),(416,172),(416,184),(409,193),(604,195),(334,195)]:
    assert profile('Roof' if y>=181 else 'Spire',x)>y
for group in ('WarmLights','ColdLights'):
    arr=read('AmbientSystem.Lights').split(group+'={')[1].split('};')[0]
    anchors=[list(map(float,r.replace('f','').split(','))) for r in re.findall(r'new\(([^()]+)\)',arr)]
    assert len(anchors)==(80 if group=='WarmLights' else 74)
    for x,y,*rest in anchors:assert (int(x),int(y)) in occupied
    print(group,len(anchors),'fixtures,',sum(int(r[2]) if len(r)>2 else 1 for r in anchors),'emission points')
assert (root/'Assets/Plume.png').is_file()
assert 'DrawRoomMotion(sb,t)' in read('AmbientSystem.Sources')
assert 'DrawOffering(sb,t)' in read('AmbientSystem.Motion')
assert 'DrawFootfall(sb,t)' in read('AmbientSystem.Motion')
residents=re.findall(r'public sealed class (\w+) : SanctuaryResident\s*\{\s*protected override int Station=>(\d+);\s*protected override string Sprite=>"(\w+)"',read('Residents'))
keeper=read('StarKeeper')
assert 'Station => 12;' in keeper and 'Sprite => "KeeperV3";' in keeper
residents.append(('SanctuaryStarKeeper','12','KeeperV3'))
priest=read('Priest')
assert 'Station => 6;' in priest and 'Sprite => "AzurePriest_Idle";' in priest
residents.append(('SanctuaryPriest','6','AzurePriest_Idle'))
assert sorted(int(idx) for _,idx,_ in residents)==list(range(len(stations)))
assert set(re.findall(r'Ensure<(Sanctuary\w+)>\(\);',read('Runtime')))=={name for name,_,_ in residents}
for name,idx,sprite in residents:
    if sprite=='AzurePriest_Idle':
        for action in ['Idle','Prayer','Walk','Blessing']:
            im=Image.open(root/f'Assets/AzurePriest_{action}.png')
            assert im.mode=='RGBA' and im.size==(48,64*12)
            frames=[im.crop((0,i*64,48,(i+1)*64)) for i in range(12)]
            assert len({f.tobytes() for f in frames})==12
            assert all(f.getbbox()[0]>0 and f.getbbox()[2]<48 for f in frames)
    elif sprite=='KeeperV3':
        for suffix,count in [('',28),('_Idle',24)]:
            im=Image.open(root/f'Assets/{sprite}{suffix}.png')
            assert im.mode=='RGBA' and im.size==(56,84*count)
            frames=[im.crop((0,i*84,56,(i+1)*84)) for i in range(count)]
            assert len({f.tobytes() for f in frames})==count
            assert all(f.getbbox()[3]==82 for f in frames[2:16])
            assert all(f.getbbox()[0]>0 and f.getbbox()[2]<56 for f in frames)
        assert all(clear(x,241) for x in range(370,376))
    else:assert Image.open(root/f'Assets/{sprite}.png').size==(48,46)
assert (root/'Assets/Sigil.png').is_file()
assert 'ShouldSave => false' in read('Subworld')
assert 'SanctuaryAccess.Active' in read('LightLift')
print('PASS: wall atlas, coverage, sky, beam, all NPC registrations and sprites')

# Test the actual atlas samples, rather than a flattened screenshot.
def pixel_at(x,y):
    i,j=x//16+321,y//16+148
    for src,dx,dy in [('Arcades',0,0),('DecorCatalog',413,188)]:
        for name,u,v,w,h,m in re.findall(r'new\("(\w+)",(\d+),(\d+),(\d+),(\d+)(?:,"([01]+)")?\)',read(src)):
            col,row=i-int(u)-dx,j-int(v)-dy
            if 0<=col<int(w) and 0<=row<int(h) and (not m or m[row*int(w)+col]=='1'):
                with Image.open(root/f'Assets/Bays/{name}.png') as im:
                    return im.getpixel((col*16+x%16,row*16+y%16))
    raise AssertionError((i,j))
for x,y in [(2384,112),(2320,136),(3180,706),(3346,710),(4510,1360)]:
    assert pixel_at(x,y)[3]<12,(x,y,pixel_at(x,y))
for x,y in [(2384,142),(3198,706),(3356,720),(4518,1360)]:
    r,g,b,a=pixel_at(x,y)
    assert a>=240 and b>=245,(x,y)
print('PASS: crown, eastern roof, lookout and trial crystal alpha samples')

import math
wind=read('Trim.Wind')
fabric=re.findall(r'new\("(\w+)", (\d+), (\d+), (true|false)\)',wind)
assert len(fabric)==36 and {r[0] for r in fabric}=={p.stem for p in (root/'Assets/Fabric').glob('*.png')}
swags=re.findall(r'new\("SilkFall",(\d+),(\d+)\)',read('Trim'))
assert len(swags)==4
for n,x,y,style in fabric+[('SilkFall',int(x)*16,int(y)*16,'false') for x,y in swags]:
    path=root/'Assets'/('' if n=='SilkFall' else 'Fabric')/(n+'.png')
    with Image.open(path) as im:
        w,h=im.size
        assert im.mode=='RGBA' and im.getchannel('A').getextrema()==(0,255),n
    x,y=int(x),int(y)
    assert not (w%2 or h%2 or x%2 or y%2),n
    assert (x//16,y//16) in occupied,n
    flag=style=='true'
    size=(h if flag else w)-4
    amt=min(4.5,size*.029) if flag else min(2.8,size*.022)
    prev=None
    for frame in range(300):
        t=frame/60
        q=x*.0037+y*.0019
        slow=.24*(.72*math.sin(1.83*t*.54-q)+.28*math.sin(3.1*t*.54+.7*q))
        offsets=[]
        for k in range(size):
            u=k/(size-1)
            weight=u*u if flag else math.sin(math.pi*u)
            if n in ("Pearl","Shell"):
                t0=max(0,min(1,(abs(u-.5)-.16)/.15))
                weight*=t0*t0*(3-2*t0)
                if .34<=u<=.66:assert abs(weight)<1e-8
            if n=="WestLoop":weight*=max(0,min(1,(u-.39)*6))
            if n=="EastLoop":weight*=max(0,min(1,(.61-u)*6))
            offsets.append(weight*(slow+.76*math.sin(t*1.52-x*.006-y*.003-1.85*u))*amt)
        assert offsets[0]==0 and (flag or abs(offsets[-1])<1e-6),n
        if prev:assert max(abs(i-j) for i,j in zip(prev,offsets))<.12,n
        prev=offsets
assert 'MathF.Round' not in wind.split('private static void Wave')[1].split('private void DrawLeaves')[0]
for n in ('Petal','Leaf'):
    with Image.open(root/f'Assets/{n}.png') as im:
        assert im.size==(12,12) and im.getchannel('A').getextrema()==(0,255)
assert 'SanctuaryAmbientSystem.Enabled' in read('Trim')
assert 'DrawCloth(sb,time,moving)' in read('Trim') and 'if(moving)DrawLeaves' in read('Trim')
print('PASS: 40 textile placements, pinning and motion bounds, petal and leaf assets')
mat=read('Materials')
assert 'Math.Round' not in mat.split('private static void Sky')[1].split('internal static void DrawScene')[0]
assert 'DrawLights(sb,RoofLights,true,t)' in read('AmbientSystem.Sources')
assert read('AmbientSystem.Lights').split('RoofLights={')[1].split('};')[0].count('new(')==10
assert mat.count('Rib(sb,')==4
assert 'width/tex.Width' not in mat
lights=read('AmbientSystem.Lights').split('RoofLights={')[1].split('};')[0]
points=re.findall(r'new\(([\d.]+)f,([\d.]+)f\)',lights)
for n,x,y,count in [('HighRib',516,171,2),('FlyingArch',522,179,3),
                    ('HighRibWest',417,171,2),('FlyingArchWest',416,179,3)]:
    assert '"'+n+'"' in mat
    with Image.open(root/f'Assets/{n}.png') as im:
        assert im.size==((960,368) if count==2 else (384,256)) and im.mode=='RGBA'
        assert im.resize((im.width//2,im.height//2),0).resize(im.size,0).tobytes()==im.tobytes()
        for _ in range(count):
            px,py=map(float,points.pop(0))
            u,v=round(abs(px-x)*16),round((py-y)*16)
            r,g,b,a=im.getpixel((u,v))
            assert a==255 and r>200 and g>160,(n,u,v,r,g,b,a)
assert not points
with Image.open(root/'Assets/EastTrim.png') as im:
    assert im.getpixel((512,4))[3]==0
for n in ('Pearl','Shell'):
    assert n in wind.split('float weight=')[1]
assert 'device.SamplerStates[0]=oldSampler' in read('AmbientSystem')
print('PASS: sky, roof trim, ribs and lamp anchors, cloth and graphics state checks')

# All 81 source bays are copied into three continuous surfaces. Compare all
# registered 16x16 RGBA cells, not only the dimensions of the new images.
regions=[('WestWing',333,191,80,55),('Nave',413,155,112,112),('EastWing',525,192,80,58)]
covered=set()
for region,x,y,w,h in regions:
    with Image.open(root/f'Assets/Architecture/{region}.png') as art:
        assert art.mode=='RGBA' and art.size==(w*16,h*16)
        for cat,dx,dy in [('Arcades',0,0),('DecorCatalog',413,188)]:
            for n,u,v,tw,th,mask in re.findall(r'new\("(\w+)",(\d+),(\d+),(\d+),(\d+)(?:,"([01]+)")?\)',read(cat)):
                u,v,tw,th=map(int,(u,v,tw,th));u+=dx;v+=dy
                if not(x<=u and y<=v and u+tw<=x+w and v+th<=y+h):continue
                with Image.open(root/f'Assets/Bays/{n}.png') as original:
                    for j in range(th):
                        for i in range(tw):
                            if mask and mask[j*tw+i]!='1':continue
                            source=(i*16,j*16,(i+1)*16,(j+1)*16)
                            px,py=(u-x+i)*16,(v-y+j)*16
                            output=(px,py,px+16,py+16)
                            assert original.crop(source).tobytes()==art.crop(output).tobytes(),(region,n,i,j)
                            assert (u+i,v+j) not in covered
                            covered.add((u+i,v+j))
assert covered==occupied
assert 'AssetRoot+"Architecture/"+name' in mat
assert 'Register("Nave",SanctuaryLayout.HighSanctum.Left,SanctuaryLayout.HighSanctum.Top)' in mat
assert 'Register(b.Name' not in mat
print('PASS: all 21584 original cell images exactly preserved, with no internal sprite cuts')

# The 5 support variants and 4 flying-arch feet use the same 2px grid as
# the unmodified room textures. Their bases reach the roof or lower ledge.
for n in ('Post','ShortPost','TallPost','Pier','Buttress','IvyEndWest','IvyEndEast'):
    with Image.open(root/f'Assets/{n}.png') as im:
        assert im.mode=='RGBA'
        assert im.resize((im.width//2,im.height//2),0).resize(im.size,0).tobytes()==im.tobytes(),n
for n,spring,level,ax,end,west in [
    ('HighRib',516,171,449,181,False),
    ('HighRibWest',417,171,460,182,True),
    ('FlyingArch',522,179,178,119,False),
    ('FlyingArchWest',416,179,178,123,True)]:
    at=spring+(-1 if west else 1)*(ax+.5)/8
    bottom=level+end/8
    assert bottom>=profile('Roof',at),(n,at,bottom)
    with Image.open(root/f'Assets/{n}.png') as art:
        assert art.getpixel((ax*2,end*2-2))[3]>=240,n
    region,x,y,w,h=regions[0 if west else 2]
    with Image.open(root/f'Assets/Architecture/{region}.png') as art:
        px,py=int((at-x)*16),int((bottom-y)*16)-2
        # EastTrim is drawn in front of the room atlas, and deliberately
        # bridges a transparent recess between the two eastern roof bays.
        contact=any(art.getpixel((px,q))[3]>=200 for q in range(max(0,py-14),py+1))
        if not west:
            tx,ty=int((at-540)*16),int((bottom-190)*16)-2
            with Image.open(root/'Assets/EastTrim.png') as trim:
                if 0<=tx<trim.width:
                    contact |= any(trim.getpixel((tx,q))[3]>=200 for q in range(max(0,ty-14),min(trim.height,ty+1)))
        assert contact,(n,px,py)
assert 'new("IvyEndWest",429,186)' in read('Trim')
assert 'new("IvyEndEast",508,186)' in read('Trim')
print('PASS: pixel-exact support variants and four grounded arch feet')
