import fs from 'node:fs';
import path from 'node:path';
import {execFileSync as run} from 'node:child_process';
const root=path.resolve(process.argv[2]||'Content/Mechanics/Sanctuary/Assets');
if(fs.existsSync(path.join(root,'PierLit.png')))throw new Error('Use an unmodified v0.13 asset directory');
const read=n=>{
 const p=path.join(root,n+'.png');
 const [w,h]=run('identify',['-format','%w %h',p],{encoding:'utf8'}).split(' ').map(v=>+v/2);
 return {w,h,data:run('convert',[p,'-sample','50%','-depth','8','rgba:-'],{maxBuffer:24e6})};
};
const get=(im,x,y)=>x>=0&&y>=0&&x<im.w&&y<im.h?im.data.subarray(4*(y*im.w+x),4*(y*im.w+x+1)):Buffer.alloc(4);
const put=(im,x,y,p)=>{if(x>=0&&y>=0&&x<im.w&&y<im.h)im.data.set(p,4*(y*im.w+x));};
const save=(n,im)=>run('convert',['-size',im.w+'x'+im.h,'-depth','8','rgba:-','-sample','200%','-strip','PNG32:'+path.join(root,n+'.png')],{input:im.data});
const copy=im=>({...im,data:Buffer.from(im.data)});
const clamp=v=>Math.max(0,Math.min(255,Math.round(v)));
const gold=([r,g,b])=>r>b+17&&g>b+6;
const foliage=([r,g,b])=>g>b+6&&g>r*.85&&r<190;
function shade(p) {
 const [r,g,b,a]=p;
 if(!a)return p;
 // Cooler skylight on marble, without making gilded details blue.
 return gold(p)?[clamp(r*.78),clamp(g*.79),clamp(b*.82),a]:
 [clamp(r*.70+5),clamp(g*.72+6),clamp(b*.75+8),a];
}
fs.copyFileSync(path.join(root,'Pier.png'),path.join(root,'PierLit.png'));
for(const [n,top] of [['Post',11],['Pier',11],['ShortPost',9],['TallPost',11],['Buttress',8]]){
 const im=read(n);
 for(let y=top+3;y<im.h;y++)for(let x=0;x<im.w;x++){
 const p=get(im,x,y);
 if(y<top+32&&foliage(p))continue;
 put(im,x,y,shade(p));
 }
 save(n,im);
}
// Use an analytic continuous curve to locate the masonry's upper/lower border.
// Preserve every lantern, drop chain, fleur and jewel beyond the narrow stone seam.
for(const [n,ax,ry,y0,foot,cap,high] of [
 ['HighRib',449,102,23,449,116,true],['HighRibWest',460,102,23,460,116,true],
 ['FlyingArch',182,60,19,178,70,false],['FlyingArchWest',179,60,19,178,70,false]
]){
 const im=read(n),src=copy(im);
 const points=Array.from({length:2049},(_,i)=>{
 const t=i*Math.PI/2/2048, c=Math.cos(t),s=Math.sin(t),len=Math.hypot(ax*c,ry*s);
 return [ax*s,y0+ry*(1-c),-ry*s/len,ax*c/len];
 });
 const dec=high?[90,204,315,425]:[51,125];
 const chains=high?[211,333]:[43,89,133];
 const protectedFoliage=high?(n.endsWith('West')?[8,63,375,foot]:[58,393,foot]):[30,foot];
 for(let x=0;x<im.w;x++){
 const t=Math.asin(Math.min(x/ax,1)), mid=y0+ry*(1-Math.cos(t));
 for(let y=0;y<im.h;y++){
 const p=get(src,x,y);
 if(x>=foot-15&&y>=cap+5){
 if(p[3]&&!foliage(p)&&(!(!high&&y>im.h-20)))put(im,x,y,shade(p));
 continue;
 }
 if(x>ax-11||Math.abs(y-mid)>32)continue;
 let best=Infinity,d=0;
 // Restrict nearest-point walk to the relevant curve neighborhood.
 const at=t*2048/(Math.PI/2);
 for(let i=Math.max(0,Math.floor(at)-240);i<=Math.min(2048,Math.ceil(at)+240);i+=2){
 const [u,v,nx,ny]=points[i],dist=(x-u)**2+(y-v)**2;
 if(dist<best){best=dist;d=(x-u)*nx+(y-v)*ny;}
 }
 const plant=protectedFoliage.some(u=>Math.abs(u-x)<20);
 const chain=chains.some(u=>Math.abs(u-x)<=2);
 const jewel=dec.some(u=>Math.abs(u-x)<8);
 if(d>=7.0&&d<=14.7&&!plant&&!chain&&!jewel){
   if(d>10.9){put(im,x,y,[0,0,0,0]);continue;}
   // Replace the dangling gold stripe by a recessed cool marble bevel.
   const band=d>9.2?[68,71,91,255]:d>8.1?[91,94,117,255]:[110,111,135,255];
   if(!p[3]||gold(p)||d>9.2)put(im,x,y,band);
 } else if(p[3]&&d>8&&d<13&&gold(p)&&!chain&&!jewel&&(!plant||!foliage(p))){
   // Under flower stamps, recolor only the line itself; leave the leaves.
   put(im,x,y,[clamp(p[0]*.47+12),clamp(p[1]*.54+15),clamp(p[1]*.58+31),p[3]]);
 }
 // A dark fringe around gem tops is not part of the silhouette.
 if(p[3]&&d<-8.8&&d>-17&&!plant&&p[0]<65&&p[1]<77&&p[2]<106)put(im,x,y,[0,0,0,0]);
 // Tiny gilded remnants along the lower stroke are not jewel settings.
 if(p[3]&&d>9.6&&d<14&&gold(p)&&!chain&&!foliage(p)){
   put(im,x,y,d<=11.1?[82,84,108,255]:[0,0,0,0]);
 }
 if(d>=-7.7&&d<7&&!p[3]&&!plant&&!jewel){
   let q=get(src,x,y+1);
   if(!q[3])q=get(src,x,y-1);
   if(q[3])put(im,x,y,q);
 }
 }
 }
 // The high eastern springer previously crossed the open bay behind the pillar.
 if(high){
 const cut=n.endsWith('West')?12:19;
 for(let x=0;x<cut;x++)for(let y=0;y<im.h;y++)put(im,x,y,[0,0,0,0]);
 }
 save(n,im);
}
// Keep only the actual cornice and foliage from the flat rectangular inserts.
// The lower arches are already painted in the room atlas: don't paste a second
// set of incomplete voussoirs over those arches. Use a dark carved drip edge.
for(const n of ['ApseWest','ApseEast','EastTrim']){
 const im=read(n),old=copy(im);
 for(let x=0;x<im.w;x++){
 for(let y=23;y<im.h;y++){
   const p=get(old,x,y);
   if(!p[3])continue;
   const green=foliage(p), petal=p[0]>175&&p[1]>160&&p[2]>130&&Math.max(p[0],p[1],p[2])-Math.min(p[0],p[1],p[2])<75;
   // Only retain plant edge pixels in the hanging floral clusters.
   const flower=(green||petal)&&([n==='ApseWest'?186:n==='ApseEast'?90:111,...(n==='EastTrim'?[391]:[])].some(u=>Math.abs(u-x)<27));
   if(y>=26&&!flower)put(im,x,y,[0,0,0,0]);
   else if(y>=24&&!flower)put(im,x,y,y===25?[61,64,82,255]:[93,94,116,255]);
 }
 }
 // Remove isolated flecks (mostly chain fragments from the old cutout).
 const visited=new Set(), clear=[0,0,0,0];
 for(let y=26;y<im.h;y++)for(let x=0;x<im.w;x++){
   const k=y*im.w+x;
   if(visited.has(k)||!get(im,x,y)[3])continue;
   const q=[[x,y]];visited.add(k);let connected=false;
   for(let j=0;j<q.length;j++){
     const [a,b]=q[j];
     for(let dx=-1;dx<=1;dx++)for(let dy=-1;dy<=1;dy++){
       const u=a+dx,v=b+dy;
       if(!get(im,u,v)[3])continue;
       if(v<26){connected=true;continue;}
       const t=v*im.w+u;
       if(!visited.has(t)){visited.add(t);q.push([u,v]);}
     }
   }
   if(!connected)for(const [a,b] of q)put(im,a,b,clear);
 }
 save(n,im);
}
// Corbels use the same carved support as the side pillars. Their short shafts
// do not extend into a passage, and their plinth contacts the lower roof.
const src=read('ShortPost');
for(const [n,flip] of [['ApseSupportWest',false],['ApseSupportEast',true]]){
 const im={w:src.w,h:34,data:Buffer.alloc(src.w*34*4)};
 for(let y=0;y<34;y++)for(let x=0;x<src.w;x++){
   const sy=y<20?y+7:src.h-34+y;
   put(im,x,y,get(src,flip?src.w-1-x:x,sy));
 }
 save(n,im);
}
