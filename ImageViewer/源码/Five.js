(async()=>{
  const delay=ms=>new Promise(r=>setTimeout(r,ms));
  for(let i=0;i<100&&photo.ids.length!==20;i++)await delay(25);
  await showPhoto(0);
  let samples=[],then=performance.now();
  window.turn=dir=>{
    const next=photo.pos+dir,id=photo.ids[next],f=frames.get(id);
    const start=performance.now();
    const s={i:next,hit:!!f?.ready,medium:!!f?.surface,low:!!previews.get(id)?.image};
    samples.push(s);
    const key=dir>0?'ArrowRight':'ArrowLeft';
    document.dispatchEvent(new KeyboardEvent('keydown',{key}));
    document.dispatchEvent(new KeyboardEvent('keyup',{key}));
    function record(){
      if(photo.pos!==next)return;
      if(photo.image&&photo.surface?.parentElement===$('photoStage')){
        s.ready=Math.round(performance.now()-start);
        s.canvas=photo.surface.tagName==='CANVAS';
        s.correct=photo.image===frames.get(id)?.image
      }else requestAnimationFrame(record)
    }
    record()
  };
  window.summary=()=>{
    const list=samples;samples=[];
    return {samples:list,mem:memoryStats,frames:frames.size,low:previews.size,fit:[...frames.values()].filter(f=>f.surface).length}
  };
  window.inspectZoom=()=>{
    photoAction('next');
    const fitted=photo.surface?.tagName;
    photoAction('actual');const actual=photo.surface===photo.image;
    photoAction('fit');const back=photo.surface?.tagName;
    photoAction('right');const rotated=photo.surface?.style.transform;
    photoAction('left');photoAction('box');
    photo.box={x:.2,y:.2,w:.3,h:.3};drawBox();
    return {fitted,actual,back,rotated,box:$('regionBox')?.getBoundingClientRect().width>0}
  };
  await delay(180);send('test-five')
})();
