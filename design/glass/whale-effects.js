(() => {
 'use strict';
 const media=matchMedia('(prefers-reduced-motion: reduce), (forced-colors: active)');
 const errors=[];window.addEventListener('error',e=>errors.push(e.message));document.addEventListener('securitypolicyviolation',e=>errors.push(e.violatedDirective+' '+e.blockedURI));
 const disabled=()=>media.matches||document.documentElement.dataset.motion==='reduced';
 const ns='http://www.w3.org/2000/svg',pool=[],hosts=new Map();let defs,mapReady,sequence=0,mapEncodes=0;
 const svg=(name,attrs,parent)=>{const n=document.createElementNS(ns,name);for(const [k,v] of Object.entries(attrs))n.setAttribute(k,v);parent?.append(n);return n;};
 function prepareMap(){if(mapReady)return mapReady;
   const root=svg('svg',{width:0,height:0,'aria-hidden':'true'});root.style.cssText='position:absolute;width:0;height:0;overflow:hidden;pointer-events:none';defs=svg('defs',{id:'wcRippleDefs'},root);document.body.append(root);
   const S=384,C=(S-1)/2;
   const canvas=document.createElement('canvas');canvas.width=canvas.height=S;const ctx=canvas.getContext('2d'),im=ctx.createImageData(S,S);
   for(let y=0;y<S;y++)for(let x=0;x<S;x++){
     const dx=x-C,dy=y-C,r=Math.hypot(dx,dy),u=(r/C-.08)/.80;
     let env=0,slope=0;
     if(u>0&&u<1){
       env=Math.sin(Math.PI*u)**1.35*(.55+.45*Math.sin(Math.PI*Math.min(1,u*1.15)));
       const phase=2*Math.PI*6.2*(u**1.12);
       slope=Math.sin(phase)*env;
     }
     const nx=dx/r,ny=dy/r,facing=-.58*nx-.81*ny,i=(y*S+x)*4;
     im.data[i]=128+Math.round(127*slope*nx);
     im.data[i+1]=128+Math.round(127*slope*ny);
     im.data[i+2]=128+Math.round(127*slope*facing);
     im.data[i+3]=Math.round(255*env);
   }
   ctx.putImageData(im,0,0);const url=canvas.toDataURL();mapEncodes++;const image=new Image();image.src=url;mapReady=image.decode().then(()=>url);return mapReady;
 }
 function hostFor(el){const owner=el?.closest('dialog[open]')||document.body;let host=hosts.get(owner);if(!host){host=document.createElement('div');host.className='wc-ui-ripple-mask';host.setAttribute('aria-hidden','true');owner.append(host);hosts.set(owner,host);}return host;}
 function release(item){cancelAnimationFrame(item.raf);item.active=false;const host=item.lens.parentElement,owner=host?.parentElement;item.lens.remove();item.lens.style.backdropFilter='none';if(host&&!host.childElementCount){host.remove();if(hosts.get(owner)===host)hosts.delete(owner);}}
 function slot(url){let item=pool.find(x=>!x.active);if(!item&&pool.length>=5){item=pool.reduce((a,b)=>a.started<b.started?a:b);release(item);}if(item)return item;
   const filter=svg('filter',{filterUnits:'objectBoundingBox',primitiveUnits:'objectBoundingBox',x:0,y:0,width:1,height:1,'color-interpolation-filters':'sRGB'},defs);
   svg('feFlood',{'flood-color':'rgb(128,128,128)','flood-opacity':1,result:'neutral'},filter);
   svg('feImage',{href:url,x:0,y:0,width:1,height:1,preserveAspectRatio:'none',result:'wave'},filter);
   svg('feComposite',{in:'wave',in2:'neutral',operator:'over',result:'map'},filter);
   const displacement=svg('feDisplacementMap',{in:'SourceGraphic',in2:'map',xChannelSelector:'R',yChannelSelector:'G',scale:0,result:'bent'},filter);
   const hi=svg('feColorMatrix',{in:'map',type:'matrix',result:'hi'},filter);
   const lo=svg('feColorMatrix',{in:'map',type:'matrix',result:'lo'},filter);
   svg('feComposite',{in:'bent',in2:'hi',operator:'arithmetic',k2:1,k3:1,result:'plusHi'},filter);
   // plusHi + (1 - lo) - 1 subtracts shadow on RGB while retaining alpha.
   // Direct subtraction of two opaque primitives would subtract their alphas too.
   const inverse=svg('feComponentTransfer',{in:'lo',result:'oneMinusLo'},filter);
   for(const channel of ['R','G','B'])svg('feFunc'+channel,{type:'linear',slope:-1,intercept:1},inverse);
   svg('feComposite',{in:'plusHi',in2:'oneMinusLo',operator:'arithmetic',k2:1,k3:1,k4:-1,result:'lit'},filter);
   svg('feComposite',{in:'lit',in2:'wave',operator:'in',result:'ring'},filter);
   svg('feComposite',{in:'SourceGraphic',in2:'wave',operator:'out',result:'outside'},filter);
   // Both inputs already carry complementary coverage; adding preserves a neutral flat backdrop.
   svg('feComposite',{in:'ring',in2:'outside',operator:'arithmetic',k2:1,k3:1},filter);
   const lens=document.createElement('div');lens.className='wc-refract-lens';item={filter,displacement,hi,lo,lens,active:false};pool.push(item);return item;
 }
 function reliefMatrix(gain){
   const rgbRow='0 0 '+(2*gain)+' 0 '+(-gain*256/255)+' ';
   return rgbRow.repeat(3)+'0 0 0 0 1';
 }
 async function ripple(el,x,y,r0,r1,duration,bend,type){if(!el||disabled())return;
   const owner=el.closest('dialog[open]')||document.body,url=await prepareMap();
   if(disabled()||!owner.isConnected||owner.matches('dialog:not([open])'))return;
   const item=slot(url),host=hostFor(owner);item.active=true;item.started=performance.now();
   Object.assign(item.lens.dataset,{duration,kind:type,bend});host.append(item.lens);
   const tick=now=>{if(disabled()||document.hidden||!host.isConnected||host.parentElement.matches('dialog:not([open])')){release(item);return;}const p=Math.min(1,(now-item.started)/duration);if(p>=1){release(item);return;}
     const ease=1-(1-p)**1.7,r=r0+(r1-r0)*ease,dpr=devicePixelRatio||1,snap=v=>Math.round(v*dpr)/dpr,size=snap(2*r),h=host.getBoundingClientRect();
     Object.assign(item.lens.style,{left:snap(x-r-h.left)+'px',top:snap(y-r-h.top)+'px',width:size+'px',height:size+'px'});
     const atten=Math.sin(Math.PI*Math.min(1,p*4.5)/2)*(1-p)**1.25,relief=(type==='page' ? 0.105 : 0.088)*atten;
     item.displacement.setAttribute('scale',2*bend*atten/size);
     item.hi.setAttribute('values',reliefMatrix(relief));item.lo.setAttribute('values',reliefMatrix(-relief));
     item.filter.id='wc-rf-'+(++sequence);item.lens.style.backdropFilter='url(#'+item.filter.id+')';item.raf=requestAnimationFrame(tick);
   };item.raf=requestAnimationFrame(tick);return item.lens;
 }
 function buttonRipple(el,x,y){if(!el||disabled())return;const r=el.getBoundingClientRect();return ripple(el,x??r.x+r.width/2,y??r.y+r.height/2,14,Math.max(250,Math.hypot(r.width,r.height)*1.65),1950,4.5,'button');}
 function pageWave(el=document.body,x,y){if(disabled())return;const r=el.getBoundingClientRect();return ripple(el,x??r.x+r.width/2,y??r.y+r.height/2,24,Math.min(820,Math.max(innerWidth,innerHeight)*.78),2500,6.0,'page');}
 function bubbleSendRipple(el){if(!el||disabled())return;const r=el.getBoundingClientRect();el.classList.add('wc-bubble-rise');setTimeout(()=>el.classList.remove('wc-bubble-rise'),2200);return ripple(el,r.x+r.width/2,r.y+r.height/2,22,260,2100,4.8,'bubble');}
 function openGallery(){document.querySelector('#wallpaperDialog[open]')?.close();let dialog=document.querySelector('#effectsGalleryDialog');if(!dialog){dialog=document.createElement('dialog');dialog.id='effectsGalleryDialog';dialog.setAttribute('aria-label','念隅 · Nearnook · 灵动动效展板');dialog.innerHTML='<header><strong>念隅 · Nearnook · 灵动动效展板</strong><button type="button" aria-label="关闭动效展板">×</button></header>';dialog.querySelector('button').onclick=()=>dialog.close();dialog.addEventListener('click',e=>{if(e.target===dialog)dialog.close();});dialog.addEventListener('close',()=>dialog.querySelector('iframe')?.remove());document.body.append(dialog);}const frame=document.createElement('iframe');frame.title='灵动光学与物理动效展板';frame.src='effects-gallery.html';dialog.append(frame);dialog.showModal();}
 const viewSwitchSelector = [
   '.rail-item', '.compact-tab', '.icon-segments > button', '.archive-directory > button',
   '.wc-segmented > button', '[data-books-tab]', '[data-growth-tab]', '[data-desk-section]',
   '[data-thread]', '[data-viewport]', '#compactToggleIndexBtn'
 ].join(',');
 const buttonSelector = 'button, [role="button"], .wc-btn, .workbench-action, .command-trigger';
 function rippleForControl(event, keyboard) {
   const target = event.target;
   if (!(target instanceof Element) || target.closest('input, textarea, select, [contenteditable=true], #waterCanvas, [inert], :disabled, [aria-disabled=true]')) return;
   const switcher = target.closest(viewSwitchSelector);
   const control = switcher || target.closest(buttonSelector);
   if (!control || control.matches('#pageDemo, #sendDemo, #domeDemo')) return;
   const effect = switcher ? pageWave : buttonRipple;
   if (keyboard) effect(control);
   else effect(control, event.clientX, event.clientY);
 }
 document.addEventListener('pointerdown', event => {
   if (event.button === 0) rippleForControl(event, false);
 }, true);
 // A click handler can forward its action to another control synchronously.
 // Only the originating gesture should get a wave.
 let originatingClick;
 document.addEventListener('click', event => {
   if (originatingClick?.eventPhase) return;
   originatingClick = event;
   setTimeout(() => { if (originatingClick === event) originatingClick = null; }, 0);
   if (event.detail === 0) rippleForControl(event, true);
 }, true);
 document.addEventListener('click', event => {
   if (event.target.closest('#effectsGalleryOpen')) openGallery();
 });
 function clear(){pool.forEach(release);window.WhaleGravity?.stop();for(const [owner,host] of hosts)if(!owner.isConnected){host.remove();hosts.delete(owner);}}
 media.addEventListener('change',()=>{if(disabled())clear();});new MutationObserver(()=>{if(disabled())clear();}).observe(document.documentElement,{attributes:true,attributeFilter:['data-motion']});document.addEventListener('visibilitychange',()=>{if(document.hidden)clear();});window.addEventListener('pagehide',clear);
 window.WhaleEffects={buttonRipple,pageWave,bubbleSendRipple,openGallery,disabled,errors,gravityBubble:(stage,options)=>window.WhaleGravity?.launch(stage,options),get gravityState(){return window.WhaleGravity?.state;},get rippleState(){return {active:pool.filter(x=>x.active).length,mapEncodes,sequence};}};
})();
