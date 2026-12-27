// Decode JPEGs at display size off the UI thread. The original blob remains
// available for native-scale inspection. Never flatten animated image formats.
const workers=[];
function bitmapWorker(){
 self.onmessage=async({data:{blob,w,h}})=>{
   try{
     const image=await createImageBitmap(blob,{resizeWidth:w,resizeHeight:h,resizeQuality:'medium'});
     self.postMessage(image,[image])
   }catch{self.postMessage(null)}
 }
}
function decodeFit(blob,w,h){
 let slot=workers.find(x=>!x.busy);
 if(!slot){
   if(workers.length>=4)return Promise.resolve(null);
   const url=URL.createObjectURL(new Blob(['('+bitmapWorker.toString()+')()'],{type:'application/javascript'}));
   try{slot={worker:new Worker(url)};workers.push(slot)}
   finally{URL.revokeObjectURL(url)}
 }
 slot.busy=true;
 return new Promise(resolve=>{
   const done=bitmap=>{
     clearTimeout(timer);slot.busy=false;
     slot.worker.onmessage=slot.worker.onerror=null;
     if(!bitmap){slot.worker.terminate();workers.splice(workers.indexOf(slot),1)}
     resolve(bitmap)
   };
   const timer=setTimeout(()=>done(null),12000);
   slot.worker.onmessage=e=>done(e.data);
   slot.worker.onerror=()=>done(null);
   slot.worker.postMessage({blob,w,h})
 })
}
function loadImage(img,url){
 return new Promise((resolve,reject)=>{
   img.onload=()=>{img.onload=img.onerror=null;resolve()};
   img.onerror=()=>{img.onload=img.onerror=null;reject(new Error('load'))};
   img.src=url
 })
}
async function prepareSource(f,url){
 const img=f.image;
 if(!/\.(jpe?g|jfif)$/i.test(img.alt)){
   img.src=url;await img.decode();return
 }
 try{
   const r=await fetch(url,{signal:f.abort.signal,cache:'no-store'});
   if(!r.ok)throw Error('read');
   const blob=await r.blob();
   if(f.abort.signal.aborted)return;
   f.url=URL.createObjectURL(blob);
   await loadImage(img,f.url);
   if(f.abort.signal.aborted)return;
   const w=img.naturalWidth,h=img.naturalHeight;
   f.bytes=w*h*4+blob.size;
   const s=Math.min((screen.width-20)*devicePixelRatio/w,(screen.height-20)*devicePixelRatio/h,Math.sqrt(12000000/(w*h)));
   if(s<1&&w*h>=2000000){
     const a=Math.max(1,Math.round(w*s)),b=Math.max(1,Math.round(h*s));
     const bitmap=await decodeFit(blob,a,b);
     if(bitmap){
       if(f.abort.signal.aborted){bitmap.close();return}
       const canvas=document.createElement('canvas');
       canvas.width=a;canvas.height=b;
       canvas.getContext('bitmaprenderer').transferFromImageBitmap(bitmap);
       canvas.className='fitPhoto';
       canvas.setAttribute('aria-label',img.alt);
       f.surface=canvas;
       f.bytes+=a*b*4;
       return
     }
   }
 }catch{
   if(f.abort.signal.aborted)return;
   if(!img.naturalWidth)img.src=url
 }
 await img.decode()
}
function selectSurface(img,scale){
 const f=frames.get(photo.ids[photo.pos]);
 const canvas=f?.surface;
 const use=canvas&&(photo.proxy===canvas||scale*devicePixelRatio*img.naturalWidth<=canvas.width+1);
 const node=use?canvas:img;
 const stage=$('photoStage');
 if(node!==photo.surface||node.parentNode!==stage){
   if(photo.surface?.parentNode===stage)photo.surface.replaceWith(node);
   else stage.replaceChildren(node);
   photo.surface=node
 }
 return node
}
function releaseFrame(f){
 f.abort.abort();
 if(f.url)URL.revokeObjectURL(f.url);
 f.image.removeAttribute('src');
 if(f.surface){f.surface.width=f.surface.height=0;f.surface=null}
}
let direction=1,pressure=0,memoryStats=[0,0,0],limitMiB=7629;
const rememberedCosts=new Map();
function applyPressure(stats){
 memoryStats=stats;
 const changed=stats[3]>0&&stats[3]!==limitMiB;
 if(changed)limitMiB=stats[3];
 const used=stats[0]/limitMiB;
 let next=used<0?1:used>.77?3:used>.65?2:used>.53?1:0;
 if(limitMiB<1500)next=Math.max(2,next);
 if(!changed&&next<pressure&&used>[0,.45,.58,.70][pressure])return;
 if(changed||next!==pressure){pressure=next;queueAhead();fillThumbs()}
}
function neighbours(){
 const list=[];
 // A larger allowance extends the cache without increasing decode concurrency.
 const ahead=Math.max(24,Math.min(96,2*Math.floor(limitMiB*12/7629)));
 for(let k=1;k<=ahead;k++){
   list.push(direction*k);
   if(k===1)list.push(-direction);
   else if(k%2===0)list.push(-direction*(1+k/2))
 }
 // Preserve nearby frames across direction changes and keep all of small albums.
 if(photo.ids.length<=ahead+1)for(let k=ahead/2+2;k<=ahead;k++)list.push(-direction*k);
 return list.map(d=>photo.pos+d).filter(i=>i>=0&&i<photo.ids.length)
}
function closeFit(){
 for(const slot of workers)slot.worker.terminate();
 workers.length=0;rememberedCosts.clear()
}


