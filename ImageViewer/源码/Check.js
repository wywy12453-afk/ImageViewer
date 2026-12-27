(async()=>{
 const wait=ms=>new Promise(r=>setTimeout(r,ms));
 const check=(ok,msg)=>{if(!ok)throw Error(msg)};
 try{
  for(let i=0;i<100&&photo.ids.length<3;i++)await wait(60);
  if(photo.ids.length===48){
   for(let i=0;i<210&&(!previews.get(41)?.image||!frames.get(13)?.ready);i++)await wait(70);
   check(frames.get(13)?.ready,'full +12');
   check(previews.get(41)?.image?.naturalWidth===512,'low +40 '+previews.size);
   check(!frames.has(41),'far full');
   let hits=0;const trace=[];
   for(let i=0;i<31;i++){
     document.dispatchEvent(new KeyboardEvent('keydown',{key:'ArrowRight',repeat:i>0}));
     if($('photoStage').querySelector('.quickPhoto')===previews.get(photo.ids[photo.pos])?.image)hits++;
     trace.push([photo.pos,!!photo.image,!!deferred,!!previews.get(photo.pos)?.image].join("/"));await wait(12)
   }
   check(hits>0,'no previews '+trace.slice(-5));
   document.dispatchEvent(new KeyboardEvent('keyup',{key:'ArrowRight'}));
   for(let i=0;i<60&&!photo.image;i++)await wait(50);
   check(photo.pos===32&&photo.image?.alt==='test32.jpg'&&photo.image.naturalWidth===4000,'stop '+photo.pos);
   await wait(400);check(photo.image.alt==='test32.jpg','stale');
   applyPressure([6300,6400,7]);check(frames.size<=3&&photo.image?.alt==='test32.jpg','pressure trim');
   applyPressure([1800,6400,7]);check(frames.size>=3&&photo.image?.alt==='test32.jpg','pressure restore');
   send('CHECK RAPID PASS');return
  }
  if(floating){
   await wait(650);
   check(photo.image?.naturalWidth===4000&&innerWidth>1000,'single start');
   send('pixel');
   const pointer=(kind,x)=>area.dispatchEvent(new PointerEvent(kind,{pointerId:42,clientX:x,clientY:30,button:0}));
   pointer('pointerdown',20);pointer('pointermove',80);pointer('pointerup',80);

   check(floating,"drag");
   for(const type of ["pointerdown","pointerup"])photo.surface.dispatchEvent(new PointerEvent(type,{pointerId:43,button:0}));
   check(!floating,"immediate");
   await wait(450);check(outerWidth<screen.width,"window");
   check(!document.getElementById("fullClose").getClientRects().length&&!document.getElementById("leaveFloat").getClientRects().length,"duplicate X");
   area.dispatchEvent(new MouseEvent("dblclick"));check(photo.fit,"double disabled");
   send('CHECK SINGLE PASS');return;
  }
  check(photo.pos===1&&photo.image.naturalWidth===4000,'start');
  const originalScale=photo.scale;
  const tap=key=>{
   document.dispatchEvent(new KeyboardEvent("keydown",{key}));
   document.dispatchEvent(new KeyboardEvent("keyup",{key}));
  };
  tap("ArrowUp");await wait(35);tap("ArrowUp");await wait(260);
  check(Math.abs(photo.scale-originalScale*1.5625)<.0001&&!photo.heldKey,"two taps");
  area.dispatchEvent(new WheelEvent("wheel",{deltaY:90,clientX:250,clientY:250}));
  await wait(220);check(Math.abs(photo.scale-originalScale*1.25)<.0001,"wheel step");
  photoAction("fit");tap("ArrowUp");await wait(35);
  await showPhoto(2);check(photo.image.alt==='照片 1.jpg','next');
  await wait(250);check(photo.fit&&photo.image.alt==='照片 1.jpg'&&!photo.motion&&!photo.proxy,"zoom cancel on next");
  $('photoStrip').firstChild.click();await wait(900);
  check(photo.pos===0&&photo.image.alt==='照片 12.jpg','strip');
  photoAction('actual');check(photo.scale===1/devicePixelRatio,'actual');
  document.dispatchEvent(new KeyboardEvent('keydown',{key:'ArrowUp'}));await wait(550);
  document.dispatchEvent(new KeyboardEvent('keyup',{key:'ArrowUp'}));
  check(photo.scale>1.25/devicePixelRatio&&!photo.heldKey,'zoom '+[photo.scale,devicePixelRatio,photo.heldKey,document.hasFocus()]);
  photoAction('right');check(photo.angle===90,'angle');
  photoAction('fit');photoAction('box');check(photo.selecting,'box');
  photoAction('full');await wait(350);check(photo.full&&!document.getElementById("leaveFloat").getClientRects().length&&document.getElementById('fullClose').getClientRects().length,'full');
  photoAction('full');await wait(500);
  check([...$('photoStrip').querySelectorAll('img')].every(i=>i.naturalWidth>0),'thumbs');
  photoAction('box');photoAction('left');floatButton.click();await wait(950);
  check(floating&&tools.getBoundingClientRect().bottom<innerHeight,'floating');
  send('pixel');
  photoAction('in');await wait(200);check(!photo.fit,'overlay zoom');
  photoAction('fit');await wait(200);check(photoStrip.offsetHeight>0,'default strip');
  const bounds=photo.surface.getBoundingClientRect();
  film.click();await wait(220);check(!photoStrip.offsetHeight,'hide');
  const hidden=photo.surface.getBoundingClientRect();
  check(hidden.y===bounds.y&&hidden.height===bounds.height,'main moved');
  film.click();await wait(300);check(photoStrip.offsetHeight>0,'film');
  document.getElementById('photoViewer').dispatchEvent(new PointerEvent('pointerdown',{button:0,pointerId:42}));
  document.getElementById('photoViewer').dispatchEvent(new PointerEvent('pointerup',{button:0,pointerId:42}));
  await wait(400);check(!floating,'return');
  send('CHECK PASS');
 }catch(e){send('CHECK '+e.message)}
})();











