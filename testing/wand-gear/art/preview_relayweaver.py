"""Offline preview of the standard right-facing composite poses (not a live capture)."""
from pathlib import Path
from PIL import Image,ImageDraw
from draw_relayweaver import OUT,RAISED


def preview(folder,head,body,legs):
    folder.mkdir(exist_ok=True,parents=True)
    canvas=Image.new('RGB',(930,730),'#171e28');d=ImageDraw.Draw(canvas)
    def load(p):return Image.open(p).convert('RGBA')
    def paste(im,x,y,z=1):
        im=im.resize((im.width*z,im.height*z),Image.Resampling.NEAREST)
        canvas.paste(im,(x,y),im)
    def cell(c,r):return body.crop((20*c,28*r,20*c+20,28*r+28))
    def char(r,other=False):
        b=1 if r>=5 else 0; c=(2,3,4,5,6,2,3,4,4,4,4,3,3,3,5,6,6,5,3,3)[r]
        sex=2*other; y=-int(r in RAISED)
        jump=r==5
        im=Image.new('RGBA',(20,28))
        im.alpha_composite(cell(1,1+sex),(0,y)); im.alpha_composite(cell(c,b+2),(0,y));
        im.alpha_composite(legs.crop((0,28*r,20,28*(r+1))))
        im.alpha_composite(cell(int(jump),sex),(0,y))
        im.alpha_composite(head.crop((0,28*r,20,28*(r+1))))
        if r not in (1,2,5): im.alpha_composite(cell(c,b),(0,y))
        if not jump: im.alpha_composite(cell(0,1+sex),(0,y))
        if r in (1,2,5): im.alpha_composite(cell(c,b),(0,y))
        return im
    d.text((16,13),'RELAYWEAVER / COMPOSITE STUDY (nearest-neighbor)',fill='#e0e8e6')
    for i,r in enumerate((0,5,7,9,12,14,16,18)):
        x=18+i*111
        d.rectangle((x,36,x+100,175),fill='#3b5660' if i%2==0 else '#334a66')
        paste(char(r),x,36,5); d.text((x,180),f'{r:02} '+('idle' if r==0 else 'air' if r==5 else 'walk'),fill='white')
        paste(char(r),x+22,207,2)
    d.text((16,280),'TML BODY TILE ORDER / TORSO + SHOULDERS + FRONT AND BACK POSES',fill='#e0e8e6')
    for r in range(4):
        for c in range(9):
            x,y=16+60*c,304+68*r
            d.rectangle((x,y,x+45,y+56),fill='#344961');paste(cell(c,r),x+3,y,2)
            d.text((x,y+55),f'{c},{r}',fill='white')
    for j,(prefix,names) in enumerate((('Relayweaver',('Mask','Mantle','Treads')),('Indexwright',('Visor','Coat','Boots')),('Tribal',('Crown','Raiment','Greaves')))):
        x=590+109*j
        d.text((x,280),prefix,fill='white'); d.rectangle((x,303,x+100,650),fill='#355477')
        for i,name in enumerate(names):
            p=(Path('Content/Items/Armor/Tribal') if j==2 else OUT)/(prefix+name+'.png'); a=load(p)
            paste(a,x+54,310+104*i); paste(a,x-1,330+104*i,2)
    for i,r in enumerate((0,1,2,3,4,5,7,16)):
        paste(char(r,True),17+64*i,589,3)
    d.text((17,677),'Female torso / layered idle, attacks, jump and run',fill='white')
    canvas.save(folder/'relayweaver_review_cassock.png')
    (folder/'relayweaver_review_cassock.html').write_text('<body style="margin:0;background:#171e28"><img src="relayweaver_review_cassock.png">',encoding='utf-8')
    frames=[]
    for r in range(6,20):
        frame=Image.new('RGB',(24,28),'#365566'); im=char(r);frame.paste(im,(2,0),im);frames.append(frame.resize((144,168),Image.Resampling.NEAREST))
    frames[0].save(folder/'relayweaver_walk_cassock.gif',save_all=True,append_images=frames[1:],loop=0,duration=76,disposal=2)
