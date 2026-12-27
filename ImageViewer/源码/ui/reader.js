const photo={ids:[],pos:0,scale:1,fit:true,angle:0,token:0,full:false};
function currentFilters(){
  return {episode:state.episode,within:state.within,descendants:deepCats.has(+state.category),category_id:state.category??'',tag_ids:[...state.tagIds],search:state.search,sort:state.sort,
          folder:state.folder,direct:!!state.direct,exts:state.exts,buckets:state.buckets,desc:state.desc,kind:state.kind,recent:!!state.recent};
}
async function openFromLibrary(mid){
  const info=await postJSON('/api/open/'+mid,currentFilters());
  if(!info.ids)return;
  photo.ids=info.ids;
  photo.pos=photo.ids.indexOf(mid);
  if(!$('photoViewer').open)$('photoViewer').showModal();
  showPhoto(photo.pos);
}
// Cache decoded images, not just their URLs. Navigation promotes an in-flight
// request to the foreground without starting a second download.
const frames=new Map();
// Reserve space for WebView2, thumbnails, decoding and rendering. The
// previous 8 GB default had room for 4096 MiB of estimated full frames.
function aheadBudget(){return Math.floor((limitMiB-512)*4096/(7629-512))*1024*1024}
let thumbJobs=0;
function dropFrame(id){
  const f=frames.get(id);
  if(!f)return;
  frames.delete(id);
  releaseFrame(f)
}
function readFrame(index,foreground=false){
  const id=photo.ids[index];
  let f=frames.get(id);
  if(f){
    if(foreground)f.image.fetchPriority='high';
    return f
  }
  const image=new Image();
  image.draggable=false;image.fetchPriority=foreground?'high':'auto';
  f={id,image,abort:new AbortController(),ready:false,bytes:0};
  frames.set(id,f);
  f.job=(async()=>{
    try{
      const m=window.photosOnly?{filename:photosOnly[index].name}:await api('/api/media/'+id,{signal:f.abort.signal});
      if(frames.get(id)!==f)return;
      image.alt=m.filename;
      const url=window.photosOnly?'/api/beta/viewer/'+id:'/api/photo/'+id+'?v='+m.mtime;
      await prepareSource(f,url);
      if(frames.get(id)!==f)return;
      f.bytes=f.bytes||4*image.naturalWidth*image.naturalHeight;
      if(rememberedCosts.size>512)rememberedCosts.clear();
      rememberedCosts.set(id,f.bytes);
      f.ready=true
    }catch(e){f.failed=true}
  })();
  return f
}
function queueAhead(){
  const current=frames.get(photo.ids[photo.pos]);
  if(!current)return;
  const order=neighbours();
  const keep=new Set([current.id]);
  let used=current.bytes||0;
  const max=aheadBudget()*[1,.55,.22,.04][pressure];
  const limit=Math.min(limitMiB<2800?1:limitMiB<4700?2:3,[3,2,1,0][pressure]);
  for(const i of order){
    const id=photo.ids[i],item=frames.get(id);
    const cost=item?.bytes||rememberedCosts.get(id)||current.bytes||64*1024*1024;
    if(used+cost>max)continue;
    keep.add(id);used+=cost
  }
  for(const id of frames.keys())if(!keep.has(id))dropFrame(id);
  let running=[...frames.values()].filter(f=>!f.ready&&!f.failed).length;
  for(const i of order){
    if(running>=limit)break;
    const id=photo.ids[i];
    if(!keep.has(id)||frames.has(id))continue;
    const pending=readFrame(i);
    running++;
    pending.job.then(()=>{if(frames.get(id)===pending)queueAhead()})
  }
}
const previews=new Map();
let previewOrder=[],deferred=null;
function finishFlip(){
 if(deferred){const d=deferred;deferred=null;clearTimeout(d.timer);d.resolve()}
}
function waitForStop(){
 return new Promise(resolve=>{deferred={resolve,timer:setTimeout(finishFlip,110)}})
}
function displayPreview(id){
 if(photo.image||photo.ids[photo.pos]!==id)return;
 const img=previews.get(id)?.image;
 if(!img)return;
 const low=img;low.className='quickPhoto';low.draggable=false;
 $('photoStage').replaceChildren(low);
 $('photoLoading').textContent=''
}
function paintThumb(id){
 const target=$('photoStrip').querySelector('button[data-mid="'+id+'"] img');
 const entry=previews.get(id);
 if(target&&entry?.image&&!target.hasAttribute('src')){
   target.src=entry.image.src;scheduleStripLayout()
 }
 if(target&&entry?.failed)target.classList.add('missing')
}
async function loadPreview(id){
 const entry={};previews.set(id,entry);thumbJobs++;
 try{
   let img=new Image();img.fetchPriority='low';
   img.src='/api/beta/viewer/thumb/'+id;
   await img.decode();
   if(previews.get(id)!==entry)return;
   // WebP may be decoded by WebView2 instead of the native thumbnailer.
   const k=512/Math.max(img.naturalWidth,img.naturalHeight);
   if(k<1){
     const c=document.createElement('canvas');
     c.width=Math.max(1,Math.round(k*img.naturalWidth));c.height=Math.max(1,Math.round(k*img.naturalHeight));
     c.getContext('2d').drawImage(img,0,0,c.width,c.height);
     img=new Image();img.src=c.toDataURL('image/jpeg',.8);await img.decode()
   }
   if(previews.get(id)!==entry)return;
   entry.image=img;displayPreview(id)
 }catch{entry.failed=true}
 finally{thumbJobs--;paintThumb(id);pumpPreviews()}
}
function pumpPreviews(){
 for(const id of previewOrder){
   if(thumbJobs>=(pressure||limitMiB<3000?1:2))break;
   if(!previews.has(id))loadPreview(id)
 }
}
function fillThumbs(){
 if(!window.photosOnly)return;
 const offsets=[0];
 for(let d=1;d<=[40,28,14,6][pressure];d++){
   offsets.push(direction*d);
   if(d%2===0&&d<=32)offsets.push(-direction*d/2)
 }
 if(!pressure&&photo.ids.length<=25)for(let k=17;k<=24;k++)offsets.push(-direction*k);
 previewOrder=offsets.map(d=>photo.ids[photo.pos+d]).filter(id=>id!==undefined);
 const keep=new Set(previewOrder);
 for(const id of previews.keys())if(!keep.has(id))previews.delete(id);
 for(const button of $('photoStrip').children)paintThumb(+button.dataset.mid);
 pumpPreviews()
}
// Preserve each thumbnail node while it travels through the row. CSS can
// retarget an unfinished transition on the next key repeat without a queue.
let wheelFrame=0,lastStripIndex=-1,lastStripMove=-Infinity;
function scheduleStripLayout(){
 if(!wheelFrame)wheelFrame=requestAnimationFrame(()=>{wheelFrame=0;positionStrip()})
}
function positionStrip(){
 const strip=$('photoStrip');
 if(strip.hidden||!photo.ids.length)return;
 const height=Math.round(Math.max(58,Math.min(94,innerHeight*.092)));
 strip.style.setProperty('--thumb-height',height+'px');
 const byOffset=new Map(),limit=innerWidth/2-14;
 for(const b of strip.children){
   const d=Number(b.dataset.number)-1-photo.pos;
   const img=previews.get(+b.dataset.mid)?.image;
   const ratio=img?.naturalHeight?img.naturalWidth/img.naturalHeight:.8;
   const w=Math.min(height*1.36,height*ratio),h=Math.min(height,height*1.36/ratio);
   const scale=d===0?1:.72;
   b.style.width=w+'px';b.style.height=h+'px';
   byOffset.set(d,{b,scale,half:w*scale/2})
 }
 const center=byOffset.get(0);
 if(!center)return;
 function place(item,x,d,visible){
   const b=item.b;
   b.style.setProperty('--x',x+'px');
   b.style.setProperty('--scale',item.scale);
   b.style.setProperty('--opacity',visible?(d===0?1:.92):0);
   b.style.zIndex=String(7-d);
   b.tabIndex=visible?0:-1;
   b.setAttribute('aria-hidden',String(!visible))
 }
 place(center,0,0,true);
 for(const sign of [-1,1]){
   let edge=center.half,visibleEdge=edge;
   for(let d=1;d<=6;d++){
     const item=byOffset.get(d*sign);
     if(!item)break;
     const x=edge+(d===1?12:9)+item.half;
     edge=x+item.half;
     const visible=d<=5&&edge<=limit;
     if(visible)visibleEdge=edge;
     place(item,x*sign,d,visible)
   }
   strip.style.setProperty(sign<0?"--left-span":"--right-span",visibleEdge+"px")
 }
}
function updateStrip(){
  const index=photo.pos,n=photo.ids.length,strip=$('photoStrip');
  const size=photo.image?' · '+photo.image.naturalWidth+' × '+photo.image.naturalHeight:'';
  $('photoIndex').textContent=(index+1)+' / '+n+size;
  for(const b of $('photoTools').querySelectorAll('[data-photo]')){
    b.disabled=(b.dataset.photo==='prev'&&!index)||(b.dataset.photo==='next'&&index===n-1)
  }
  strip.hidden=n<2;
  if(n<2){strip.replaceChildren();return}
  if(lastStripIndex!==index){
    const now=performance.now();
    strip.classList.toggle('fast',now-lastStripMove<125);
    lastStripMove=now;lastStripIndex=index
  }
  const start=Math.max(0,index-6),end=Math.min(n,index+7);
  const old=new Map([...strip.children].map(b=>[+b.dataset.mid,b]));
  const keep=new Set(photo.ids.slice(start,end));
  for(const [id,b] of old)if(!keep.has(id))b.remove();
  // One invisible neighbour at either edge can slide into view.
  for(let i=start;i<end;i++){
    const id=photo.ids[i];
    let b=old.get(id);
    if(!b){
      b=document.createElement('button');b.dataset.mid=id;
      const img=new Image();img.draggable=false;img.alt='';img.fetchPriority='low';
      b.append(img);
      const next=strip.children[i-start]||null;
      strip.insertBefore(b,next)
    }

    b.title=window.photosOnly?photosOnly[i].name:'第 '+(i+1)+' 张';
    b.setAttribute('aria-label',b.title);b.setAttribute('aria-current',String(index===i));
    b.dataset.number=i+1;b.onclick=()=>{if(i!==photo.pos)showPhoto(i)}
  }

  fillThumbs();positionStrip()
}
async function showPhoto(index,rapid=false){
  if(index<0||index>=photo.ids.length)return;
  finishFlip();clearBox();stopZoom(true);
  const token=++photo.token,id=photo.ids[index],stage=$('photoStage');
  if(index!==photo.pos)direction=Math.sign(index-photo.pos);
  photo.pos=index;photo.fit=true;photo.angle=0;photo.image=null;photo.surface=null;
  const nearby=new Set([id,...neighbours().map(i=>photo.ids[i])]);
  for(const k of frames.keys())if(!nearby.has(k))dropFrame(k);
  if(frames.get(id)?.failed)dropFrame(id);
  let frame=frames.get(id);
  const pause=rapid&&!frame?.ready;
  if(!pause)frame=readFrame(index,true);
  $('photoLoading').textContent='';
  if(!frame?.ready){
    $('photoName').textContent=window.photosOnly?photosOnly[index].name:'';
    stage.style.width=stage.style.height='100%';stage.replaceChildren();
    updateStrip();
    $('photoLoading').textContent='正在读取原图…';
    displayPreview(id);
    if(pause){
      await waitForStop();
      if(token!==photo.token)return;
      frame=readFrame(index,true)
    }
    await frame.job
  }
  if(token!==photo.token)return;
  if(!frame.ready){$('photoLoading').textContent='图片暂时无法读取，可切换到其他图片';return}
  photo.image=frame.image;
  // layoutPhoto attaches the prepared bitmap or the original, never both.
  $('photoLoading').textContent='';
  $('photoName').textContent=photo.image.alt;
  queueAhead();updateStrip();layoutPhoto(true)
}

function layoutPhoto(center=false,anchor=null){
  const img=photo.image;
  if(!img)return;
  const area=$('photoArea'),stage=$('photoStage');
  const x=anchor?.x??area.clientWidth/2,y=anchor?.y??area.clientHeight/2;
  const fx=(area.scrollLeft+x)/Math.max(1,stage.offsetWidth);
  const fy=(area.scrollTop+y)/Math.max(1,stage.offsetHeight);
  const rotated=photo.angle%180!==0;
  const w=rotated?img.naturalHeight:img.naturalWidth;
  const h=rotated?img.naturalWidth:img.naturalHeight;
  if(photo.fit)photo.scale=Math.min((area.clientWidth-20)/w,(area.clientHeight-20)/h);
  const scale=photo.scale;
  stage.style.width=Math.ceil(w*scale)+'px';
  stage.style.height=Math.ceil(h*scale)+'px';
  const surface=selectSurface(img,scale);
  const base=photo.motion?.base||scale;
  surface.style.width=img.naturalWidth*base+'px';
  surface.style.height=img.naturalHeight*base+'px';
  surface.style.transform=`translate(-50%,-50%) rotate(${photo.angle}deg)`;
  if(base!==scale)surface.style.transform+=' scale('+scale/base+')';
  $('photoZoom').textContent=Math.round(scale*devicePixelRatio*100)+'%';
  area.scrollLeft=center?(area.scrollWidth-area.clientWidth)/2:fx*stage.offsetWidth-x;
  area.scrollTop=center?(area.scrollHeight-area.clientHeight)/2:fy*stage.offsetHeight-y;
  drawBox();
  $('photoTools').querySelector('[data-photo=fit]').classList.toggle('on',photo.fit);
}
function setFull(value){
  if(photo.full===value)return;
  photo.full=value;
  if(window.chrome?.webview)window.chrome.webview.postMessage(value?'fullscreen':'restore');
  else if(value)$('photoViewer').requestFullscreen().catch(()=>{});
  else if(document.fullscreenElement)document.exitFullscreen();
  $('photoTools').querySelector('[data-photo=full]').textContent=value?'退出全屏':'全屏';
}
function photoAction(action,anchor){
  const area=$('photoArea');
  if(action!=='in'&&action!=='out')stopZoom(action==='fit'||action==='actual');
  switch(action){
    case 'box':return toggleBox();

    case 'prev':return showPhoto(photo.pos-1);
    case 'next':return showPhoto(photo.pos+1);
    case 'first':return showPhoto(0);
    case 'last':return showPhoto(photo.ids.length-1);
    case 'close':
      if(photo.closing)return;
      photo.closing=true;send('close:'+anchor.reason);return;
    case 'full':return setFull(!photo.full);
    case 'help':return $('photoHelp').classList.toggle('hidden');
    case 'settings':return send('memory');
    case 'folder':return api('/api/reveal/'+photo.ids[photo.pos],{method:'POST'});
    case 'pgup':case 'pgdn':area.scrollTop+=area.clientHeight*.85*(action==='pgdn'?1:-1);return;
    case 'actual':photo.fit=false;photo.scale=1/devicePixelRatio;return layoutPhoto(true);
    case 'fit':photo.fit=true;return layoutPhoto(true);
    case 'left':case 'right':clearBox();photo.angle+=action==='left'?-90:90;return layoutPhoto(true);
    case 'in':case 'out':
      return animateZoom(action,anchor);
  }
}
function bindReader(){
  const viewer=$('photoViewer'),area=$('photoArea');
  viewer.onclick=e=>{
    const op=e.target.closest('[data-photo]');
    if(!op)return;
    if(op.dataset.photo==='close'){
      if(photo.full&&op===$('fullClose')&&!op.hidden)photoAction('close',{reason:'full'});
      return
    }
    photoAction(op.dataset.photo)
  };
  const pressureTimer=setInterval(()=>{if(viewer.open)send("pressure")},650);
  viewer.onclose=()=>{
    // Native window lifetime is controlled only by intentional close commands.
    if(!photo.closing){viewer.showModal();return}
    clearInterval(pressureTimer);closeFit();
    previewOrder=[];previews.clear();finishFlip();stopZoom();clearBox();setFull(false);photo.token++;photo.image=null;photo.ids=[];
    for(const id of frames.keys())dropFrame(id);
    $('photoStrip').replaceChildren();
    $('photoHelp').classList.add('hidden');$('photoStage').replaceChildren();
  };
  viewer.oncancel=e=>e.preventDefault();
  document.addEventListener('keydown',e=>{
    if(!viewer.open)return;
    e.stopImmediatePropagation();
    if(e.ctrlKey&&!e.altKey&&!e.shiftKey&&(e.code==='Comma'||e.key===','||e.key==='，'||e.keyCode===188)){
      e.preventDefault();if(!e.repeat)photoAction('settings');return
    }
    const map={ArrowLeft:'prev',ArrowRight:'next',ArrowUp:'in',ArrowDown:'out',PageUp:'pgup',PageDown:'pgdn',
      Home:'first',End:'last','+':'in','=':'in','-':'out','1':'actual','0':'fit','r':'right','R':'left',F11:'full','?':'help'};
    let action=map[e.key];
    if(e.key==='Escape'){e.preventDefault();photoAction('close',{reason:'esc'});return}
    if(!action)return;
    e.preventDefault();
    const keyboard=e.key==='ArrowUp'||e.key==='ArrowDown';
    if(keyboard&&e.repeat)return;
    if(e.repeat&&(action==="prev"||action==="next")){
      showPhoto(photo.pos+(action==="next"?1:-1),true);return
    }
    photoAction(action,keyboard?{keyboard:true}:undefined)
  },true);
  document.addEventListener('keyup',e=>{
    if(e.key==="ArrowRight"||e.key==="ArrowLeft")finishFlip();
    if(!viewer.open||!photo.heldKey||photo.heldKey!==e.key)return;
    e.preventDefault();
    photo.heldKey=null;
    if(photo.motion?.elapsed>=135)stopZoom()
  },true);
  window.addEventListener('blur',()=>stopZoom());
  document.addEventListener('visibilitychange',()=>{if(document.hidden)stopZoom()});
  let wheelDistance=0,lastWheel=-Infinity,lastFlip=-Infinity;
  $('photoStrip').addEventListener('wheel',e=>{
    e.preventDefault();
    const now=performance.now();
    const delta=Math.abs(e.deltaX)>Math.abs(e.deltaY)?e.deltaX:e.deltaY;
    if(!delta)return;
    if(now-lastWheel>160||wheelDistance*delta<0)wheelDistance=0;
    lastWheel=now;
    wheelDistance+=delta*(e.deltaMode===1?32:e.deltaMode===2?100:1);
    if(Math.abs(wheelDistance)<42)return;
    const dir=Math.sign(wheelDistance);wheelDistance=0;
    showPhoto(photo.pos+dir,now-lastFlip<110);lastFlip=now;
  },{passive:false});
  area.onwheel=e=>{
    e.preventDefault();
    const rect=area.getBoundingClientRect();
    photoAction(e.deltaY<0?'in':'out',{x:e.clientX-rect.left,y:e.clientY-rect.top});
  };
  area.onpointerdown=e=>{
    if(e.button!==0)return;
    if(photo.selecting&&photo.image)return boxDrag(e);
    area.setPointerCapture(e.pointerId);
    const startX=area.scrollLeft+e.clientX,startY=area.scrollTop+e.clientY;
    area.onpointermove=ev=>{area.scrollLeft=startX-ev.clientX;area.scrollTop=startY-ev.clientY};
  };
  area.onlostpointercapture=()=>{area.onpointermove=null};
  new ResizeObserver(()=>{if(viewer.open&&photo.ids.length){updateStrip();layoutPhoto()}}).observe(area);
  $('viewerChoice').onchange=async e=>{await postJSON('/api/viewer',{viewer:e.target.value})};
}
// Keep using the visible texture during motion. Decode the full JPEG only
// after the last step and only when the screen-sized bitmap is insufficient.
function stopZoom(discard=false){
  cancelAnimationFrame(photo.anim);
  const motion=photo.motion;
  photo.heldKey=null;photo.motion=null;photo.reserve=0;
  if(discard){
    clearTimeout(photo.sharpTimer);photo.proxy=null;photo.sharpJob=null;return
  }
  if(!motion)return;
  layoutPhoto(false,motion.anchor);
  const img=photo.image,proxy=photo.proxy;
  if(!proxy)return;
  if(photo.scale*devicePixelRatio*img.naturalWidth<=proxy.width+1){photo.proxy=null;return}
  photo.sharpTimer=setTimeout(async()=>{
    const job=photo.sharpJob={};
    try{await img.decode()}catch{}
    if(job!==photo.sharpJob||photo.image!==img||photo.motion||photo.proxy!==proxy)return;
    photo.proxy=null;photo.sharpJob=null;
    layoutPhoto(false,motion.anchor)
  },55)
}
function animateZoom(action,anchor){
  if(!photo.image)return;
  const key=action==='in'?'ArrowUp':'ArrowDown';
  if(anchor?.keyboard&&photo.heldKey===key)return;
  const from=photo.scale,rate=action==='in'?1.25:.8;
  const clamp=v=>Math.min(32/devicePixelRatio,Math.max(.005/devicePixelRatio,v));
  const prior=photo.motion;
  const base=prior?.key===key&&!photo.heldKey?prior.target:from;
  const target=clamp(base*rate);
  cancelAnimationFrame(photo.anim);clearTimeout(photo.sharpTimer);photo.sharpJob=null;
  photo.heldKey=anchor?.keyboard?key:null;
  if(photo.surface?.tagName==='CANVAS')photo.proxy=photo.surface;
  const reserve=photo.fit?1:photo.reserve||0;
  photo.fit=false;
  const m=photo.motion={key,anchor,target,base:prior?.base||from,elapsed:0};
  let last=prior?.last??performance.now();
  // Never consume a whole tap in one frame after a delayed first paint.
  function step(t){
    m.elapsed+=Math.min(32,Math.max(0,t-last));last=m.last=t;
    const steps=m.elapsed/135;
    const scale=steps<1?from*Math.pow(target/from,steps):
      photo.heldKey?clamp(target*Math.pow(rate,steps-1)):target;
    photo.reserve=reserve*Math.max(0,1-steps);
    photo.scale=scale;layoutPhoto(false,anchor);
    if(steps>=1&&(!photo.heldKey||scale===clamp(scale*rate))){stopZoom();return}
    photo.anim=requestAnimationFrame(step)
  }
  if(prior)step(performance.now());
  else photo.anim=requestAnimationFrame(step)
}
function clearBox(){
  photo.box=null;photo.selecting=false;$('regionBox')?.remove();
  $('photoArea').classList.remove('drawing');
  document.querySelector('[data-photo=box]').classList.remove('on')
}
function toggleBox(){
  if(photo.selecting)return clearBox();
  if(!photo.image)return;
  photo.selecting=true;$('photoArea').classList.add('drawing');
  document.querySelector('[data-photo=box]').classList.add('on')
}
function drawBox(){
  if(!photo.box||!photo.image)return;
  const stage=$('photoStage'),r=photo.surface.getBoundingClientRect(),s=stage.getBoundingClientRect(),b=photo.box;
  let box=$('regionBox');
  if(!box){box=document.createElement('div');box.id='regionBox';stage.append(box)}
  Object.assign(box.style,{left:r.left-s.left+b.x*r.width+'px',top:r.top-s.top+b.y*r.height+'px',width:b.w*r.width+'px',height:b.h*r.height+'px'});
  box.dataset.size=Math.round(b.w*r.width/photo.scale)+' × '+Math.round(b.h*r.height/photo.scale)
}
function boxDrag(e){
  const area=$('photoArea'),old=photo.box;
  const clamp=(x,max=1)=>Math.min(max,Math.max(0,x));
  function point(ev){
    const r=photo.surface.getBoundingClientRect();
    return [clamp((ev.clientX-r.left)/r.width),clamp((ev.clientY-r.top)/r.height)]
  }
  const [x,y]=point(e),moving=old&&x>=old.x&&x<=old.x+old.w&&y>=old.y&&y<=old.y+old.h;
  area.setPointerCapture(e.pointerId);
  area.onpointermove=ev=>{
    if(!photo.image||!photo.selecting)return;
    const [u,v]=point(ev);
    photo.box=moving?{...old,x:clamp(old.x+u-x,1-old.w),y:clamp(old.y+v-y,1-old.h)}:
      {x:Math.min(x,u),y:Math.min(y,v),w:Math.abs(u-x),h:Math.abs(v-y)};
    drawBox()
  }
}









