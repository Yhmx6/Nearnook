(() => {
 'use strict';
 const media=matchMedia('(prefers-reduced-motion: reduce), (forced-colors: active)');
 const errors=[];window.addEventListener('error',e=>errors.push(e.message));document.addEventListener('securitypolicyviolation',e=>errors.push(e.violatedDirective+' '+e.blockedURI));
 const disabled=()=>media.matches||document.documentElement.dataset.motion==='reduced';
 const ns='http://www.w3.org/2000/svg',pool=[],hosts=new Map();let defs,mapReady,sequence=0,mapEncodes=0;
 const svg=(name,attrs,parent)=>{const n=document.createElementNS(ns,name);for(const [k,v] of Object.entries(attrs))n.setAttribute(k,v);parent?.append(n);return n;};
 function prepareMap(){if(mapReady)return mapReady;
   const root=svg('svg',{width:0,height:0,'aria-hidden':'true'});root.style.cssText='position:absolute;width:0;height:0;overflow:hidden;pointer-events:none';defs=svg('defs',{id:'wcRippleDefs'},root);document.body.append(root);
   const canvas=document.createElement('canvas');canvas.width=canvas.height=256;const ctx=canvas.getContext('2d'),im=ctx.createImageData(256,256);
   for(let y=0;y<256;y++)for(let x=0;x<256;x++){const dx=x-127.5,dy=y-127.5,r=Math.hypot(dx,dy),rho=r/127.5,env=rho>.16&&rho<.86?Math.sin(Math.PI*(rho-.16)/.70)**2:0,slope=Math.sin(2*Math.PI*1.55*(rho-.16))*env,i=(y*256+x)*4;im.data[i]=128+Math.round(127*slope*(r>.5?dx/r:0));im.data[i+1]=128+Math.round(127*slope*(r>.5?dy/r:0));im.data[i+2]=128;im.data[i+3]=Math.round(255*env);}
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
   svg('feComposite',{in:'bent',in2:'wave',operator:'in',result:'ring'},filter);svg('feComposite',{in:'SourceGraphic',in2:'wave',operator:'out',result:'outside'},filter);svg('feComposite',{in:'ring',in2:'outside',operator:'over'},filter);
   const lens=document.createElement('div');lens.className='wc-refract-lens';item={filter,displacement,lens,active:false};pool.push(item);return item;
 }
 async function ripple(el,x,y,r0,r1,duration,bend,type){if(!el||disabled())return;const url=await prepareMap();if(disabled()||!el.isConnected)return;
   const item=slot(url),host=hostFor(el);item.active=true;item.started=performance.now();item.lens.dataset.duration=duration;item.lens.dataset.kind=type;host.append(item.lens);
   const tick=now=>{if(disabled()||document.hidden||!host.isConnected||host.parentElement.matches('dialog:not([open])')){release(item);return;}const p=Math.min(1,(now-item.started)/duration);if(p>=1){release(item);return;}
     const ease=1-(1-p)**2.6,r=r0+(r1-r0)*ease,dpr=devicePixelRatio||1,snap=v=>Math.round(v*dpr)/dpr,size=snap(2*r),h=host.getBoundingClientRect();
     Object.assign(item.lens.style,{left:snap(x-r-h.left)+'px',top:snap(y-r-h.top)+'px',width:size+'px',height:size+'px'});
     item.displacement.setAttribute('scale',2*bend*Math.sin(Math.PI*Math.min(1,p*4)/2)*(1-p)**1.35/size);item.filter.id='wc-rf-'+(++sequence);item.lens.style.backdropFilter='url(#'+item.filter.id+')';item.raf=requestAnimationFrame(tick);
   };item.raf=requestAnimationFrame(tick);return item.lens;
 }
 function buttonRipple(el,x,y){if(!el||disabled())return;const r=el.getBoundingClientRect();return ripple(el,x??r.x+r.width/2,y??r.y+r.height/2,16,Math.max(220,Math.hypot(r.width,r.height)*1.45),1220,7.5,'button');}
 function pageWave(el=document.body){if(disabled())return;const r=el.getBoundingClientRect();return ripple(el,r.x+r.width/2,r.y+r.height/2,28,Math.min(720,Math.max(innerWidth,innerHeight)*.72),1620,10.5,'page');}
 function bubbleSendRipple(el){if(!el||disabled())return;const r=el.getBoundingClientRect();el.classList.add('wc-bubble-rise');setTimeout(()=>el.classList.remove('wc-bubble-rise'),1420);return ripple(el,r.x+r.width/2,r.y+r.height/2,22,260,1320,8,'bubble');}
 function openGallery(){document.querySelector('#wallpaperDialog[open]')?.close();let dialog=document.querySelector('#effectsGalleryDialog');if(!dialog){dialog=document.createElement('dialog');dialog.id='effectsGalleryDialog';dialog.setAttribute('aria-label','DeepSeek娘 · 灵动光学与物理动效展板');dialog.innerHTML='<header><strong>DeepSeek娘 · 灵动动效展板</strong><button type="button" aria-label="关闭动效展板">×</button></header>';dialog.querySelector('button').onclick=()=>dialog.close();dialog.addEventListener('click',e=>{if(e.target===dialog)dialog.close();});dialog.addEventListener('close',()=>dialog.querySelector('iframe')?.remove());document.body.append(dialog);}const frame=document.createElement('iframe');frame.title='灵动光学与物理动效展板';frame.src='effects-gallery.html';dialog.append(frame);dialog.showModal();}
 const selector='.wc-btn,.workbench-action,.seg-btn,.rail-item,.archive-directory button,#sendBtn,.command-trigger,.wc-segmented>button';
 document.addEventListener('pointerdown',e=>{if(e.button===0&&!e.target.closest('input[type=range],#waterCanvas'))buttonRipple(e.target,e.clientX,e.clientY);});
 document.addEventListener('click',e=>{const button=e.target.closest(selector);if(button&&e.detail===0)buttonRipple(button);},true);
 document.addEventListener('click',e=>{const button=e.target.closest(selector);if(e.target.closest('.icon-segments>button,.archive-directory>button,.wc-segmented>button'))pageWave(button);if(e.target.closest('#effectsGalleryOpen'))openGallery();});
 function clear(){pool.forEach(release);window.WhaleGravity?.stop();for(const [owner,host] of hosts)if(!owner.isConnected){host.remove();hosts.delete(owner);}}
 media.addEventListener('change',()=>{if(disabled())clear();});new MutationObserver(()=>{if(disabled())clear();}).observe(document.documentElement,{attributes:true,attributeFilter:['data-motion']});document.addEventListener('visibilitychange',()=>{if(document.hidden)clear();});window.addEventListener('pagehide',clear);
 window.WhaleEffects={buttonRipple,pageWave,bubbleSendRipple,openGallery,disabled,errors,gravityBubble:(stage,options)=>window.WhaleGravity?.launch(stage,options),get gravityState(){return window.WhaleGravity?.state;},get rippleState(){return {active:pool.filter(x=>x.active).length,mapEncodes,sequence};}};
})();
