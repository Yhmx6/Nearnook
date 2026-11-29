module.exports=async({ev,call,wait,check,shot,out,errors})=>{
 const fs=require('fs'),path=require('path'),pause=ms=>new Promise(r=>setTimeout(r,ms));
 async function click(selector,exact=false){
  const point=await ev(`(()=>{for(const el of document.querySelectorAll(${JSON.stringify(selector)})){const r=el.getBoundingClientRect();for(const fy of [.5,.3,.7,.1,.9,.01,.99])for(const fx of [.46,.18,.82,.02,.98,.006,.994]){const x=r.left+r.width*fx,y=r.top+r.height*fy,hit=document.elementFromPoint(x,y);if(hit&&(${exact}?hit===el:el.contains(hit)))return {x,y}}}return null})()`);
  if(!point)throw Error('No visible hit target: '+selector);
  for(const type of ['mousePressed','mouseReleased'])await call('Input.dispatchMouseEvent',{type,...point,button:'left',clickCount:1});
  return point;
 }
 async function resetWaves(){
  await ev("document.documentElement.dataset.motion='reduced'");await wait('WhaleEffects.rippleState.active===0','previous waves cleared');
  await ev("delete document.documentElement.dataset.motion");
 }
 async function silentClick(selector,exact=false){
  const sequence=await ev('WhaleEffects.rippleState.sequence');await click(selector,exact);await pause(65);
  check(await ev(`WhaleEffects.rippleState.active===0&&WhaleEffects.rippleState.sequence===${sequence}`),'no ripple on '+selector);
 }
 await ev("WhaleWorkbench.run({action:'view',value:'chat'});WhaleScenery.choose('day')");
 await ev("document.querySelector('#draftInput').value='把这一句话轻轻落进海里。';document.querySelector('#draftInput').dispatchEvent(new Event('input',{bubbles:true}))");
 await resetWaves();await silentClick('#messageList',true);await silentClick('#messageList .bubble-text');await silentClick('#draftInput');
 await wait("!document.querySelector('#sendBtn').disabled",'send ready');
 const sendSequence=await ev('WhaleEffects.rippleState.sequence');
 for(const type of ['keyDown','keyUp'])await call('Input.dispatchKeyEvent',{type,key:'Enter',code:'Enter',windowsVirtualKeyCode:13});
 await wait("WhaleEffects.gravityState?.playing&&WhaleEffects.gravityState.backend==='WebGL2'",'live WebGL2 gravity');
 const preset=await ev('WhaleEffects.gravityState');
 check(preset.pull===1&&preset.viscosity===.8&&preset.speed===2&&preset.amplitude===1.2&&preset.mode==='A','live send uses approved preset');
 await wait("[...document.querySelectorAll('#messageList .msg-row.user')].some(x=>x.textContent.includes('把这一句话轻轻落进海里。'))",'sent message visible before settle');
 check(await ev('WhaleEffects.gravityState.playing'),'message arrived while decorative animation still plays');
 await wait("['neck','arch'].includes(WhaleEffects.gravityState.phase)",'live liquid bridge');
 const bridge=await ev('WhaleEffects.gravityState');check(Math.abs(bridge.overlayTop+bridge.border-bridge.cardTop)<.5,'liquid border aligns with composer top');
 const staticRims=await ev("(()=>{const c=document.querySelector('.composer-card.wc-composer-coalescing'),s=c.querySelector(':scope>.lg-surface');return {surfacePresent:!!s,clips:[getComputedStyle(c,'::before').clipPath,...(s?[getComputedStyle(s).clipPath]:[])]}})()");
 check(staticRims.clips.every(v=>v.startsWith('inset(10px')),'rendered static composer top rims clipped during liquid coalescence: '+JSON.stringify(staticRims));
 await wait('!WhaleEffects.gravityState.playing','gravity settled',3500);
 check(await ev(`WhaleEffects.rippleState.active===0&&WhaleEffects.rippleState.sequence===${sendSequence}`),'Enter send and arriving messages produce gravity only');
 check(await ev("!document.querySelector('.wc-gravity-overlay,.wc-composer-coalescing')"),'gravity canvas and composer state cleaned after settle');
 await ev("WhaleEffects.gravityBubble(document.querySelector('.composer-wrap'),{forceCPU:true,text:'fallback'})");
 await wait("WhaleEffects.gravityState.backend==='Canvas2D'&&WhaleEffects.gravityState.elapsed>0",'CPU fallback frame');
 check(await ev("document.querySelector('.wc-gravity-canvas').getContext('2d').getImageData(0,0,document.querySelector('.wc-gravity-canvas').width,document.querySelector('.wc-gravity-canvas').height).data.some((v,i)=>i%4===3&&v>0)"),'Canvas2D fallback renders transparent liquid pixels');await ev('WhaleGravity.stop()');
 await click('#quickCompanionBtn');
 await wait("document.querySelector('.wc-refract-lens')?.style.backdropFilter.includes('wc-rf-')",'live refractive mask');
 const inspect=`(()=>[...document.querySelectorAll('.wc-refract-lens')].map(el=>{const c=getComputedStyle(el),h=el.parentElement,r=h.getBoundingClientRect(),id=el.style.backdropFilter.match(/wc-rf-[0-9]+/)[0],f=document.getElementById(id);return {id,duration:+el.dataset.duration,kind:el.dataset.kind,background:c.backgroundImage,shadow:c.boxShadow,filter:c.backdropFilter,position:getComputedStyle(h).position,pointer:getComputedStyle(h).pointerEvents,width:r.width,height:r.height,viewport:[innerWidth,innerHeight],sRGB:f.getAttribute('color-interpolation-filters'),displacement:!!f.querySelector('feDisplacementMap')}}))()`;
 const first=await ev(inspect);check(first.every(x=>x.sRGB==='sRGB'&&x.displacement&&x.background==='none'&&x.shadow==='none'&&x.pointer==='none'&&x.position==='fixed'&&Math.abs(x.width-x.viewport[0])<1&&Math.abs(x.height-x.viewport[1])<1),'viewport-sized pointer-transparent mask with real SVG displacement and no glow');
 check(first.length===1&&first[0].kind==='button'&&first[0].duration===1950&&await ev("+document.querySelector('.wc-refract-lens').dataset.bend===19"),'physical button click emits exactly one 1950ms 19px wave');
 await pause(60);const second=await ev(inspect);check(second.some(x=>!first.some(y=>y.id===x.id)),'filter identity updates on animation frames');
 await click('#quickCompanionBtn');await resetWaves();
 const switchPoint=await click('.rail-item[data-nav="books"]');
 await wait("document.querySelector('.rail-item[data-nav=books]').classList.contains('active')&&document.querySelector('.photo-card-caption')&&document.querySelector('.wc-refract-lens')?.style.backdropFilter.includes('wc-rf-')",'books interface visible with switch wave');
 const page=await ev(inspect);
 const sweep=await ev(`(()=>{const el=document.querySelector('.wc-refract-lens'),r=el.getBoundingClientRect(),f=document.getElementById(el.style.backdropFilter.match(/wc-rf-[0-9]+/)[0]);return {bend:+el.dataset.bend,x:r.x+r.width/2,y:r.y+r.height/2,signed:!!f.querySelector('feColorMatrix[result=hi]')&&!!f.querySelector('feColorMatrix[result=lo]')&&!!f.querySelector('feComposite[result=lit]')&&!!f.querySelector('feComposite[in=lit][in2=wave]')}})()`);
 check(page.length===1&&page[0].kind==='page'&&page[0].duration===2500&&sweep.bend===25,'rail switch emits exactly one 2500ms 25px page wave');
 check(Math.hypot(switchPoint.x-sweep.x,switchPoint.y-sweep.y)<2&&sweep.signed,'page wave is centered at the click and applies signed highlights and shadows');
 await pause(680);await shot('09-fullui-refractive-ripple');
 await resetWaves();const beforeRipple=(await call('Page.captureScreenshot',{format:'png',captureBeyondViewport:false})).data;
 await silentClick('.photo-card-caption');await call('Input.dispatchKeyEvent',{type:'keyDown',key:'Escape',code:'Escape',windowsVirtualKeyCode:27});await call('Input.dispatchKeyEvent',{type:'keyUp',key:'Escape',code:'Escape',windowsVirtualKeyCode:27});
 check(await ev('WhaleEffects.rippleState.mapEncodes===1&&WhaleEffects.rippleState.active<=5'),'single decoded displacement map and bounded pool');
 await ev("for(let i=0;i<8;i++)WhaleEffects.buttonRipple(document.querySelector('.chat-header'),300+i*10,100)");await pause(30);
 check(await ev("WhaleEffects.rippleState.active===5&&document.querySelectorAll('#wcRippleDefs filter').length===5"),'rapid clicks recycle a maximum of five filters and lenses');
 await ev("document.documentElement.dataset.motion='reduced';WhaleEffects.gravityBubble(document.querySelector('.composer-wrap'));WhaleEffects.buttonRipple(document.body)");await pause(40);
 check(await ev("!WhaleEffects.gravityState.playing&&WhaleEffects.rippleState.active===0&&!document.querySelector('.wc-gravity-overlay,.wc-refract-lens')"),'reduced motion cancels and suppresses both effects');
 await ev("delete document.documentElement.dataset.motion;WhaleWorkbench.run({action:'gallery',value:''})");
 await wait("document.querySelector('#effectsGalleryDialog iframe')?.contentWindow.WhaleGallery?.ready",'gallery ready');
 const g=s=>ev(`(()=>{const w=document.querySelector('#effectsGalleryDialog iframe').contentWindow;return (${s})})()`);
 check(await g("['pull','viscosity','speed','amplitude'].map(k=>+w.document.getElementById(k).value).join(',')==='1,0.8,2,1.2'&&w.document.querySelector('#physicsMode').value==='A'"),'gallery defaults match live chat');
 const neck=await g('w.WhaleGallery.probe(2)');check(neck.centerGapInside&&neck.neckWidth>5&&neck.neckWidth<150&&!neck.internalSeam,'approved viscosity retains connected gallery neck');
 await ev("WhaleEffects.buttonRipple(document.querySelector('#effectsGalleryDialog header'))");await pause(40);
 check(await ev("!!document.querySelector('#effectsGalleryDialog>.wc-ui-ripple-mask .wc-refract-lens')"),'top-layer dialog owns a refractive mask');
 await g("w.document.querySelector('#rippleDemo').click()");await pause(50);
 check(await g("w.WhaleEffects.rippleState.active===1&&w.document.querySelector('.wc-refract-lens').dataset.duration==='1950'"),'gallery Card 02 keyboard click emits one slower refractive wave');
 await g("(w.document.documentElement.dataset.motion='reduced',true)");await g("(delete w.document.documentElement.dataset.motion,w.document.querySelector('#sendDemo').click(),true)");
 await wait("document.querySelector('#effectsGalleryDialog iframe').contentDocument.querySelector('.wc-refract-lens[data-kind=bubble]')",'explicit bubble demo wave');
 const demo=await g("Array.from(w.document.querySelectorAll('.wc-refract-lens'),el=>({kind:el.dataset.kind,duration:+el.dataset.duration,bend:+el.dataset.bend}))");
 check(demo.length===1&&demo[0].duration===2100&&demo[0].bend===20,'explicit gallery send demo emits one 2100ms 20px bubble wave');
 await g("(w.document.documentElement.dataset.motion='reduced',w.WhaleEffects.buttonRipple(w.document.querySelector('#rippleDemo')),w.WhaleGallery.launch())");await pause(30);
 check(await g("!w.WhaleGallery.state.playing&&w.WhaleEffects.rippleState.active===0&&w.WhaleEffects.errors.length===0"),'gallery reduced motion and error log clean');
 check(await ev('WhaleEffects.errors.length===0')&&errors.length===0,'zero JS/CSP errors');
 const afterRipple=fs.readFileSync(path.join(out,'screens/09-fullui-refractive-ripple.png')).toString('base64');
 const pixels=await ev(`(async()=>{
  async function load(data){
   const image=new Image();image.src='data:image/png;base64,'+data;await image.decode();
   const canvas=document.createElement('canvas');canvas.width=image.width;canvas.height=image.height;
   const ctx=canvas.getContext('2d');ctx.drawImage(image,0,0);return {width:image.width,data:ctx.getImageData(0,0,image.width,image.height).data};
  }
  const a=await load(${JSON.stringify(beforeRipple)}),b=await load(${JSON.stringify(afterRipple)}),scale=a.width/innerWidth;
  let changed=0,maxDelta=0,brighter=0,darker=0;
  for(let y=Math.round(70*scale);y<210*scale;y++)for(let x=Math.round(90*scale);x<330*scale;x++){
   const i=(y*a.width+x)*4,r=b.data[i]-a.data[i],g=b.data[i+1]-a.data[i+1],blue=b.data[i+2]-a.data[i+2];
   const delta=Math.max(Math.abs(r),Math.abs(g),Math.abs(blue)),lightness=.2126*r+.7152*g+.0722*blue;
   if(delta>6)changed++;if(lightness>4)brighter++;if(lightness< -4)darker++;maxDelta=Math.max(maxDelta,delta);
  }
  return {changed,maxDelta,brighter,darker};
 })()`);
 check(pixels.changed>80&&pixels.maxDelta>12&&pixels.brighter>10&&pixels.darker>10,'books directory shows both brighter crests and darker troughs: '+JSON.stringify(pixels));
 fs.writeFileSync(path.join(out,'live-effects-proof.json'),JSON.stringify({passed:true,preset,bridge,staticRims,mask:first,page,sweep,switchPoint,durations:[first[0].duration,page[0].duration,demo[0].duration],neck,pixels},null,2));
};
