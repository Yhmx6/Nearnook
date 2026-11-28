/* Wallpaper lenses use pattern C; the floating composer uses live backdrop pattern D. */
(()=>{
 'use strict';
 const {createGlass,createSpring,engine}=window.WhaleGlass;
 const entries=new Map(),roots=[document.querySelector('#app'),document.querySelector('#detail')];
 const selectors='.bubble,.composer,.person.active,.rail button.active,.index-row.active,.search-trigger,.tabs button.active';
 const reducedMotion=matchMedia('(prefers-reduced-motion: reduce)');
 const reducedGlass=matchMedia('(prefers-reduced-transparency: reduce), (prefers-contrast: more)');
 let frame=0,scanQueued=false,bend=20,tint=70,opticsOn=true;
 let width=1600,height=900;
 const wallpaper=new Image();wallpaper.onload=()=>{width=wallpaper.naturalWidth;height=wallpaper.naturalHeight;schedule()};wallpaper.src='assets/mountain.jpg';
 function align(){
  frame=0;const scale=Math.max(innerWidth/width,innerHeight/height),w=width*scale,h=height*scale;
  const wrap=document.querySelector('.composer-wrap'),scroll=document.querySelector('.chat-scroll');
  if(wrap&&scroll){
   const space=Math.ceil(wrap.getBoundingClientRect().height)+24;
   if(scroll.style.getPropertyValue('--composer-space')!==space+'px'){
    const atBottom=scroll.scrollHeight-scroll.clientHeight-scroll.scrollTop<3;
    scroll.style.setProperty('--composer-space',space+'px');
    if(atBottom)scroll.scrollTop=scroll.scrollHeight;
   }
  }
  for(const [el,item]of entries){
   if(!el.isConnected){item.glass.destroy();item.spring?.stop();resizeObserver.unobserve(el);entries.delete(el);continue}
   if(item.liveBackdrop)continue;
   const r=el.getBoundingClientRect();item.back.style.backgroundSize=`${w}px ${h}px`;
   item.back.style.backgroundPosition=`${(innerWidth-w)/2-r.left}px ${(innerHeight-h)/2-r.top}px`;
  }
 }
 function schedule(){if(!frame)frame=requestAnimationFrame(align)}
 function scan(){
  scanQueued=false;
  for(const root of roots)for(const el of root.querySelectorAll(selectors)){
   if(entries.has(el))continue;
   const isButton=el.tagName==='BUTTON',liveBackdrop=el.classList.contains('composer');
   const content=document.createElement(isButton?'span':'div');content.className='glass-content';
   while(el.firstChild)content.appendChild(el.firstChild);
   const back=document.createElement('span'),film=document.createElement('span');back.className='glass-backdrop';film.className='glass-film';back.setAttribute('aria-hidden','true');film.setAttribute('aria-hidden','true');
   el.append(back,film,content);el.classList.add('refractive');
   const radius=parseFloat(getComputedStyle(el).borderTopLeftRadius)||26;
   const glass=createGlass(back,{...(liveBackdrop?{mode:'backdrop',fallback:'blur(8px) saturate(1.12)'}:{}),fit:true,clip:true,radius,refraction:opticsOn?bend:0,bezel:.32,curvature:4,chroma:liveBackdrop?0:.08,blur:liveBackdrop?3:.6,specular:.55,specularWidth:1.5,mapScale:.7});
   let spring=null;
   if(isButton){
    el.classList.add('press-surface');
    spring=createSpring(0,value=>{el.style.transform=reducedMotion.matches?'':`scale(${1+value*.025},${1-value*.055})`},{stiffness:560,damping:36});
    el.addEventListener('pointerdown',()=>{if(!el.disabled&&!reducedMotion.matches)spring.set(1)});
    for(const type of ['pointerup','pointercancel','pointerleave','blur'])el.addEventListener(type,()=>spring.set(0));
   }
   entries.set(el,{back,glass,spring,liveBackdrop});
   if(liveBackdrop)resizeObserver.observe(el);
  }
  schedule();
 }
 function requestScan(){if(!scanQueued){scanQueued=true;requestAnimationFrame(scan)}}
 const observer=new MutationObserver(records=>{
  if(records.some(r=>!r.target.closest?.('.glass-backdrop,.glass-film')&&[...r.addedNodes].some(n=>n.nodeType===1&&!n.classList.contains('glass-content')&&!n.classList.contains('glass-backdrop')&&!n.classList.contains('glass-film'))))requestScan();
 });
 roots.forEach(root=>observer.observe(root,{childList:true,subtree:true}));
 const resizeObserver=new ResizeObserver(schedule);roots.forEach(root=>resizeObserver.observe(root));
 addEventListener('scroll',schedule,true);addEventListener('resize',()=>{for(const [el,item]of entries)item.glass.update({radius:parseFloat(getComputedStyle(el).borderTopLeftRadius)||26});schedule()});
 function updateOptics(){for(const {glass}of entries.values())glass.update({refraction:opticsOn&&!reducedGlass.matches?bend:0});document.body.classList.toggle('glass-off',!opticsOn||reducedGlass.matches);document.documentElement.style.setProperty('--glass-tint',String(tint/100));}
 reducedGlass.addEventListener('change',updateOptics);
 document.querySelector('#glass-settings')?.addEventListener('click',()=>{
  openDetail('玻璃与鹅卵石',`<p class="glass-settings-intro">让山色透进来，也让每一句话读得清楚。</p><label class="field"><span>玻璃雾度 <output id="tint-value">${tint}%</output></span><input id="glass-tint" type="range" min="64" max="90" value="${tint}"><small>向右更柔和，文字底层更稳定。</small></label><label class="field"><span>边缘折射 <output id="bend-value">${bend}</output></span><input id="glass-bend" type="range" min="0" max="30" value="${bend}"><small>只弯折背景，文字保持平直。</small></label><div class="line-row"><div><h3>玻璃折射</h3><p>关闭可直接对比边缘变化。</p></div><button id="optics-switch" class="switch" role="switch" aria-label="玻璃折射" aria-checked="${opticsOn}"></button></div><label class="field-inline"><input id="readability" type="checkbox" ${document.body.classList.contains('high-readability')?'checked':''}>增强文字可读性</label><div class="actions"><button id="reset-glass" class="outlined">恢复默认材质</button></div><p class="glass-note">当前调整仅用于原型，刷新恢复默认。系统减少透明度或动态效果的偏好会优先保留。</p>`);
  document.querySelector('#glass-tint').addEventListener('input',e=>{tint=Number(e.target.value);document.querySelector('#tint-value').textContent=tint+'%';updateOptics()});
  document.querySelector('#glass-bend').addEventListener('input',e=>{bend=Number(e.target.value);document.querySelector('#bend-value').textContent=bend;updateOptics()});
  document.querySelector('#optics-switch').onclick=e=>{opticsOn=!opticsOn;e.currentTarget.setAttribute('aria-checked',String(opticsOn));updateOptics()};
  document.querySelector('#readability').onchange=e=>document.body.classList.toggle('high-readability',e.target.checked);
  document.querySelector('#reset-glass').onclick=()=>{tint=70;bend=20;opticsOn=true;document.body.classList.remove('high-readability');updateOptics();document.querySelector('#glass-settings').click()};
 });
 // Settings page retains its existing route; bring the current material controls into that flow.
 document.addEventListener('click',e=>{if(e.target.closest('[data-action="appearance"]')){document.querySelector('#glass-settings').click()}if(e.target.closest('[data-action="appearance-reset"]')){tint=70;bend=20;opticsOn=true;document.body.classList.remove('high-readability');updateOptics()}});
 addEventListener('pagehide',()=>{observer.disconnect();resizeObserver.disconnect();for(const v of entries.values()){v.glass.destroy();v.spring?.stop()}entries.clear()},{once:true});
 addEventListener("whale-optics",e=>{bend=e.detail.bend;tint=e.detail.tint;wallpaper.src=e.detail.wall;updateOptics();schedule()});scan();updateOptics();
})();
