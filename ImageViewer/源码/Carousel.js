(async()=>{
 const wait=ms=>new Promise(r=>setTimeout(r,ms));
 const check=(ok,m)=>{if(!ok)throw Error(m)};
 const strip=$('photoStrip'),at=i=>strip.querySelector('[data-mid="'+i+'"]');
 const rect=i=>at(i).getBoundingClientRect();
 const mid=i=>rect(i).x+rect(i).width/2;
 const wheel=d=>strip.dispatchEvent(new WheelEvent('wheel',{deltaY:d,cancelable:true,bubbles:true}));
 const centered=i=>check(photo.pos===i&&Math.abs(mid(i)-innerWidth/2)<1,'center '+i);
 try{
   for(let i=0;i<100&&!at(11)?.firstChild.naturalWidth;i++)await wait(50);
   await wait(500);centered(10);
   check(rect(10).height>rect(11).height*1.2,'scale');
   check(getComputedStyle(strip).backgroundColor==='rgba(0, 0, 0, 0)'&&getComputedStyle(at(10)).backgroundColor==='rgba(0, 0, 0, 0)','background');
   floatButton.click();await wait(700);centered(10);
   const old=photo.surface.getBoundingClientRect();
   $('film').click();await wait(90);
   check(!strip.offsetHeight,'hide');
   $('film').click();await wait(350);
   check(strip.offsetHeight>0&&old.top===photo.surface.getBoundingClientRect().top&&old.height===photo.surface.getBoundingClientRect().height,'main resized');
   send('test-strip');await wait(450);
   const node=at(11),before=mid(11),small=rect(11).height;
   wheel(100);
   const motion=node.getAnimations().find(t=>t.transitionProperty==='transform');
   if(!matchMedia('(prefers-reduced-motion: reduce)').matches){
     check(motion,'transform missing');
     motion.pause();motion.currentTime=70;
     check(mid(11)<before&&mid(11)>innerWidth/2&&rect(11).height>small,'mid transition');
     motion.play()
   }
   await wait(400);centered(11);
   check(at(11)===node&&rect(10).height<rect(11).height,'identity');
   wheel(-100);await wait(400);centered(10);
   at(13).click();await wait(400);centered(13);
   await showPhoto(0);await wait(400);centered(0);
   await showPhoto(20);await wait(400);centered(20);
   for(let i=0;i<12;i++){wheel(-100);await wait(24)}
   await wait(550);centered(8);
   check(photo.image?.alt==='slide-8.jpg','active image');
   send('CHECK CAROUSEL PASS')
 }catch(e){send('CHECK '+e.message)}
})();

