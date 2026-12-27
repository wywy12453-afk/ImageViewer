const $=id=>document.getElementById(id);
const send=value=>chrome.webview.postMessage(value);
function api(path){if(path.startsWith('/api/reveal/'))send('folder:'+path.split('/').pop())}

chrome.webview.addEventListener('message',async e=>{
 const pics=e.data;
 if(pics.startInput){
   if(pics.restore&&floating)switchFloat(false);
   if(pics.zoom)photoAction(pics.zoom);
   return
 }
 if(pics.limit)applyPressure([0,0,0,pics.limit]);
 if(pics.memory){applyPressure(pics.memory);return;}
 if(typeof pics.float==="boolean"){if(pics.float)switchFloat(true,false);return;}
 if(!window.photosOnly){
   window.photosOnly=pics;
   photo.ids=pics.map(f=>f.id);
   $('photoViewer').showModal();
   await showPhoto(0);
   requestAnimationFrame(()=>requestAnimationFrame(()=>send('visible')));
 }else{
   const current=photo.ids[photo.pos];
   window.photosOnly=pics;photo.ids=pics.map(f=>f.id);photo.pos=photo.ids.indexOf(current);
   updateStrip();queueAhead();
 }
});




