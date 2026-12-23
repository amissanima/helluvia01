// Offline asset compiler. Node.js + ImageMagick; no runtime dependency.
// Run from any working directory after editing the original bay PNGs.
import fs from 'node:fs';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
import {execFileSync} from 'node:child_process';
const root=path.resolve(path.dirname(fileURLToPath(import.meta.url)),'../../Content/Mechanics/Sanctuary');
const dest=path.join(root,'Assets','Architecture');
fs.mkdirSync(dest,{recursive:true});
const entries=[];
for(const [file,dx,dy] of [['Arcades',0,0],['DecorCatalog',413,188]]){
    const src=fs.readFileSync(path.join(root,'Sanctuary'+file+'.cs'),'utf8');
    for(const [,name,x,y,w,h,mask] of src.matchAll(/new\("(\w+)",(\d+),(\d+),(\d+),(\d+)(?:,"([01]+)")?\)/g)){
        entries.push({name,x:+x+dx,y:+y+dy,w:+w,h:+h,mask});
    }
}
const regions=[
    {name:'WestWing',x:333,y:191,w:80,h:55},
    {name:'Nave',x:413,y:155,w:112,h:112},
    {name:'EastWing',x:525,y:192,w:80,h:58}
];
const used=new Set();
for(const region of regions){
    const width=region.w*16,height=region.h*16;
    const rgba=Buffer.alloc(width*height*4);
    const cells=new Set();
    for(const p of entries){
        if(p.x<region.x||p.y<region.y||p.x+p.w>region.x+region.w||p.y+p.h>region.y+region.h) continue;
        const sw=p.w*16,sh=p.h*16,ox=(p.x-region.x)*16,oy=(p.y-region.y)*16;
        const src=execFileSync('convert',[path.join(root,'Assets','Bays',p.name+'.png'),'-depth','8','rgba:-'],{maxBuffer:32*1024*1024});
        if(src.length!==sw*sh*4)throw Error('Unexpected image dimensions: '+p.name);
        // Every tile cell belongs to exactly one authored bay. Copy the full
        // RGBA cell once, so adjacent internal edges share a texture sampler.
        for(let cy=0;cy<p.h;cy++)for(let cx=0;cx<p.w;cx++){
            if(p.mask && p.mask[cy*p.w+cx]!=='1')continue;
            const key=((oy/16+cy)*region.w+ox/16+cx);
            if(cells.has(key))throw Error('Overlapping bay cells: '+p.name);
            cells.add(key);
            for(let py=0;py<16;py++){
                const si=((cy*16+py)*sw+cx*16)*4;
                const di=((oy+cy*16+py)*width+ox+cx*16)*4;
                src.copy(rgba,di,si,si+64);
            }
        }
        // No visible paint may live outside a bay's registered cells.
        if(p.mask)for(let row=0;row<sh;row++)for(let col=0;col<sw;col++){
            if(p.mask[Math.floor(row/16)*p.w+Math.floor(col/16)]==='0'&&src[(row*sw+col)*4+3]!==0)
                throw Error('Unexpected visible paint outside mask: '+p.name+' '+col+','+row);
        }
        used.add(p.name);
    }
    if(cells.size!==region.w*region.h)throw Error('Missing world cells in '+region.name);
    execFileSync('convert',['-size',width+'x'+height,'-depth','8','rgba:-','-strip','PNG32:'+path.join(dest,region.name+'.png')],{input:rgba,maxBuffer:32*1024*1024});
    console.log(region.name,width,height,cells.size);
}
if(used.size!==entries.length)throw Error('An architecture bay was omitted.');
