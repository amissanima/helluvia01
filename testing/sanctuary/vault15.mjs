import fs from 'node:fs';
import path from 'node:path';
import {execFileSync as run} from 'node:child_process';
const root=path.resolve(process.argv[2]||'Content/Mechanics/Sanctuary/Assets');
const read=n=>{
 const p=path.join(root,n+'.png');
 const [w,h]=run('identify',['-format','%w %h',p],{encoding:'utf8'}).split(' ').map(v=>+v/2);
 return {w,h,data:run('convert',[p,'-sample','50%','-depth','8','rgba:-'],{maxBuffer:24e6})};
};
const get=(im,x,y)=>x>=0&&y>=0&&x<im.w&&y<im.h?im.data.subarray(4*(y*im.w+x),4*(y*im.w+x+1)):Buffer.alloc(4);
const put=(im,x,y,p)=>{if(x>=0&&y>=0&&x<im.w&&y<im.h)im.data.set(p,4*(y*im.w+x));};
const save=(n,im)=>run('convert',['-size',im.w+'x'+im.h,'-depth','8','rgba:-','-sample','200%','-strip','PNG32:'+path.join(dest,n+'.png')],{input:im.data});
const copy=im=>({...im,data:Buffer.from(im.data)});
const dest=path.resolve(process.argv[3]);
const blank=(w,h)=>({w,h,data:Buffer.alloc(4*w*h)});
const trim=read('ApseWest'),ivy=read('IvyEndWest');
function stamp(out,src,x,y,flip=false){
 for(let j=0;j<src.h;j++)for(let i=0;i<src.w;i++){
 const c=get(src,flip?src.w-1-i:i,j);
 if(c[3])put(out,x+i,y+j,c);
 }
}
function tone(p,v){return [...p.slice(0,3)].map(c=>Math.max(0,Math.min(255,c+v))).concat(255)}
// Sample only the intact marble between medallions. The soffit has its own shadow course.
function stone(s,k){
 const u=Math.floor(s)%17, x=64+u;
 const row=[13,14,15,16,17,18,19,20,21,22,23,24,20,21,22,23,24,25][k];
 const q=get(trim,x,row);
 if(k===0)return tone(q,6);
 if(k>=12)return tone(get(trim,64+(u+8)%17,row),[-34,-33,-28,-17,-8,-10][k-12]);
 return tone(q,u===0?-14:0);
}
const post=read('Post'),small=read('ShortPost');
function column(src,h,big){
 const w=src.w,c=big?14:12,top=big?11:9,cap=big?26:14,base=big?30:15;
 const out=blank(w,h);
 for(let y=0;y<h;y++)for(let x=0;x<w;x++){
 const shaft=y>=cap&&y<h-base;
 const sy=y<cap?top+y:y>=h-base?src.h-h+y:top+cap+2+(y-cap)%13;
 let p=get(src,x,sy);
 if(!p[3])continue;
 if(shaft&&Math.abs(x-c)>(big?7:5))continue;
 const dark=y>=h-3?[-21,-42,-59][y-h+3]:y>=h-base?-17:shaft?-12:-8;
 put(out,x,y,tone(p,dark));
 }
 return out;
}
for(const west of [false,true])for(const high of [false,true]){
 const name=(high?'HighRib':'FlyingArch')+(west?'West':'');
 const src=read(name),out=blank(src.w,src.h);
 const a=high?(west?460:449):178,cap=high?116:70,start=high?24:20,b=cap-start;
 const floor=high?(west?182:181):(west?123:119);
 const lamps=high?[[211,85],[333,123]]:[[43,58],[89,76],[133,83]];
 const edge=high?(west?12:19):0;
 // Reuse the complete hanging lights and restore a continuous chain above each one.
 for(const [x,y] of lamps){
 for(let j=Math.round(cap-b*Math.sqrt(1-(x/a)**2));j<y-16;j++)for(let i=-1;i<=1;i++)
 put(out,x+i,j,[[97,71,55,255],[222,184,114,255],[108,82,62,255]][i+1]);
 for(let j=y-16;j<y+16;j++)for(let i=x-11;i<=x+11;i++){
 const p=get(src,i,j);if(p[3]&&(j>=y-10||Math.abs(i-x)<=2))put(out,i,j,p);
 }
 }
 // Parallel curves with a common arc-length coordinate, rasterized on the 2px grid.
 const steps=4096,curve=[];let s=0;
 for(let i=0;i<=steps;i++){
 const t=i*Math.PI/2/steps,x=a*Math.sin(t),y=start+b*(1-Math.cos(t));
 if(i)s+=Math.hypot(x-curve[i-1].x,y-curve[i-1].y);
 curve.push({x,y,s});
 }
 for(let x=edge;x<=a+9;x++)for(let y=start-9;y<=cap;y++){
 let l=0,r=steps;
 const dist=i=>(x-curve[i].x)**2+(y-curve[i].y)**2;
 while(l<r){let m=(l+r)>>1;if(dist(m)<dist(m+1))r=m;else l=m+1;}
 const d=Math.sqrt(dist(l)),inside=(x/a)**2+((cap-y)/b)**2<1;
 const k=Math.round(inside?d:-d)+9;
 if(k>=0&&k<18)put(out,x,y,stone(curve[l].s,k));
 }
 // Carved diamond, with all surrounding black matte and the original strip excluded.
 for(const x of (high?[92,206,319,425]:[57,132])){
 const y=Math.round(cap-b*Math.sqrt(1-(x/a)**2))-3;
 for(let j=-10;j<=10;j++)for(let i=-9;i<=9;i++){
 if(Math.abs(i)+Math.abs(j)>10)continue;
 const p=get(trim,48+i,16+j);
 if(p[3]&&p[0]+p[1]+p[2]>150)put(out,x+i,y+j,p);
 }
 }
 const col=column(high?post:small,floor-cap,high);
 stamp(out,col,a-(high?14:12),cap);
 for(const x of (high?[62,a-60]:[29])){
 const y=Math.round(cap-b*Math.sqrt(1-(x/a)**2))-3;
 stamp(out,ivy,x-17,y-15,west);
 }
 stamp(out,ivy,a-17,cap-13,!west);
 save(name,out);
}
// Upper supports. Both levels of the eastern pier meet under the same coping.
for(const [name,c,h] of [['Buttress',12,105],['ButtressEast',9,94]]){
 const out=blank(28,h),col=column(small,h-10,false);
 stamp(out,col,c-12,10);
 stamp(out,ivy,c-17,0);
 if(name==="Buttress")stamp(out,ivy,c-12,h-23,true);
 save(name,out);
}
for(const [name,c,h] of [['Post',14,104],['Pier',17,145],['TallPost',17,176],['ShortPost',12,80]]){
 const src=read(name),out=blank(src.w,h),big=name!=='ShortPost';
 const gap=name==='Pier'?21:10;
 if(name==="Pier"){
  for(let x=0;x<32;x++)for(let y=0;y<14;y++)put(out,x,7+y,tone(get(trim,64+x%17,12+y),-17));
 }
 stamp(out,column(big?post:small,h-gap,big),c-(big?14:12),gap);
 stamp(out,ivy,c-17,0,true);
 save(name,out);
}
