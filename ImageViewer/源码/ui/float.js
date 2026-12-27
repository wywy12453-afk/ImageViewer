const root=document.documentElement, area=$('photoArea'), tools=$('photoTools');
let floating=false,press,cornerPress=false,returnClick=false;
const floatButton=$('floatButton');
function cancelReturn(){press=null}
root.classList.add('film');
function floatLayout(){
 const bottom=tools.offsetHeight+(floating?26:10);
 root.style.setProperty('--strip-bottom',bottom+'px');
 if(floating)area.style.bottom=(bottom+8)*(photo.fit?1:photo.reserve||0)+'px';
}
function switchFloat(on,notify=true){
 cancelReturn();
 if(on===floating)return;
 stopZoom();
 floating=on;
 if(notify)send(on?'float':'restore');
 root.classList.toggle('float',on);
 floatButton.textContent=on?'窗口':'悬浮';
 if(!on)area.style.bottom='';
 floatLayout();layoutPhoto(true);
}
const baseLayout=layoutPhoto;
layoutPhoto=function(center,anchor){floatLayout();baseLayout(center,anchor)};
const baseFull=setFull;
setFull=function(on){
 if(on&&floating)switchFloat(false,false);
 document.getElementById("fullClose").hidden=!on; baseFull(on)
};
function toggleFloat(){
 if(photo.full){document.getElementById("fullClose").hidden=true;photo.full=false;tools.querySelector('[data-photo=full]').textContent='全屏'}
 switchFloat(!floating)
}
floatButton.onclick=toggleFloat;
$('film').onclick=()=>{
 const enabled=root.classList.toggle('film');
 $('film').classList.toggle('on',enabled);
 $('film').setAttribute('aria-pressed',String(enabled))
};
const corner=$('leaveFloat');
function insideCorner(e){
 const r=corner.getBoundingClientRect();
 return e.clientX>=r.left&&e.clientX<r.right&&e.clientY>=r.top&&e.clientY<r.bottom
}
corner.onclick=e=>{
 if(floating&&(!e.detail||(cornerPress&&insideCorner(e))))photoAction('close',{reason:'corner'});
 cornerPress=false
};
new ResizeObserver(floatLayout).observe(tools);

document.addEventListener('keydown',e=>{
 cancelReturn();
 if(e.key==='F10'){
   e.stopImmediatePropagation();e.preventDefault();if(!e.repeat)toggleFloat()
 }
},true);
document.addEventListener('pointerdown',e=>{
 cancelReturn();
 returnClick=false;
 cornerPress=floating&&e.button===0&&corner.contains(e.target)&&insideCorner(e);
 if(floating&&!photo.selecting&&e.button===0&&!e.target.closest("#photoTools,#photoStrip,#photoHelp,.photo-head,button"))press={x:e.clientX,y:e.clientY,id:e.pointerId,token:photo.token}
},true);
document.addEventListener('pointermove',e=>{
 if(press&&Math.hypot(e.clientX-press.x,e.clientY-press.y)>4)press=null
},true);
document.addEventListener('pointerup',e=>{
 const p=press;press=null;
 if(!p||e.target.closest("#photoTools,#photoStrip,#photoHelp,.photo-head,button")||p.id!==e.pointerId||Math.hypot(e.clientX-p.x,e.clientY-p.y)>4)return;
 if(floating&&p.token===photo.token&&!photo.selecting){
   returnClick=true;switchFloat(false)
 }
},true);
// A resize on pointerup must not reinterpret the trailing click as a button.
document.addEventListener('click',e=>{
 if(returnClick&&e.detail){returnClick=false;e.stopImmediatePropagation();e.preventDefault()}
},true);
for(const event of ['pointercancel','wheel','blur'])window.addEventListener(event,cancelReturn,true);
bindReader();send('ready');




