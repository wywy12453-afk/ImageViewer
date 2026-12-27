(async()=>{
 await new Promise(r=>setTimeout(r,500));
 const button=$('leaveFloat'), face=button.firstElementChild;
 const hits=(x,y)=>document.elementFromPoint(innerWidth-x,y)?.closest('button')===button;
 if(!floating||face.offsetWidth!==36||face.offsetHeight!==36||!hits(1,0)||!hits(1,71)||!hits(71,0)||!hits(71,71)||!hits(36,36)||hits(74,36)||hits(36,74)){
   send('CHECK BOUNDS ERROR');return
 }
 button.addEventListener('click',()=>send(floating?'CHECK CORNER':'CHECK LOST MODE'),true);
 send('test-corner')
})();
