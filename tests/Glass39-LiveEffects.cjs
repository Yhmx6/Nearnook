// These probes run inside the real WebView and inspect the filter attached to the live lens.
function inspectLens(el){
 const host=el.parentElement,rect=host.getBoundingClientRect(),style=getComputedStyle(el);
 const id=el.style.backdropFilter.match(/wc-rf-[0-9]+/)[0],filter=el.ownerDocument.getElementById(id);
 const bend=Number(el.dataset.bend),displacement=filter.querySelector('feDisplacementMap');
 const effectiveBend=Number(displacement.getAttribute('scale'))*parseFloat(el.style.width)/2;
 const atten=effectiveBend/bend;
 const gain=channel=>Number(filter.querySelector('[result='+channel+']').getAttribute('values').split(/\s+/)[2])/(2*atten);
 return {id,kind:el.dataset.kind,duration:Number(el.dataset.duration),bend,effectiveBend,
  highlightGain:gain('hi'),shadowGain:gain('lo'),background:style.backgroundImage,shadow:style.boxShadow,
  position:getComputedStyle(host).position,pointer:getComputedStyle(host).pointerEvents,
  width:rect.width,height:rect.height,viewport:[el.ownerDocument.defaultView.innerWidth,el.ownerDocument.defaultView.innerHeight],sRGB:filter.getAttribute('color-interpolation-filters'),
  displacement:displacement.getAttribute('xChannelSelector')==='R'&&displacement.getAttribute('yChannelSelector')==='G'};
}

function hasLiveDisplacement(doc,kind){
 const lens=doc.querySelector('.wc-refract-lens[data-kind="'+kind+'"]');
 const id=lens?.style.backdropFilter.match(/wc-rf-[0-9]+/)?.[0];
 return !!id&&Number(doc.getElementById(id)?.querySelector('feDisplacementMap')?.getAttribute('scale'))>0;
}

async function sampleWaveMap(){
 const src=document.querySelector('#wcRippleDefs feImage').getAttribute('href');
 const image=new Image();image.src=src;await image.decode();
 const canvas=document.createElement('canvas');canvas.width=image.naturalWidth;canvas.height=image.naturalHeight;
 const ctx=canvas.getContext('2d');ctx.drawImage(image,0,0);
 const {data}=ctx.getImageData(0,0,canvas.width,canvas.height),center=(canvas.width-1)/2;
 const signs=[],lightLength=Math.hypot(.58,.81);
 let maxAlphaError=0,maxMapError=0,maxOppositeError=0,centerAlpha,outerAlpha;
 for(let radius=0;radius<=center;radius++){
  const x=Math.round(center-radius*.58/lightLength),y=Math.round(center-radius*.81/lightLength);
  const dx=x-center,dy=y-center,r=Math.hypot(dx,dy),nx=dx/r,ny=dy/r;
  const u=(r/center-.08)/.80,env=u>0&&u<1?Math.sin(Math.PI*u)**1.35*(.55+.45*Math.sin(Math.PI*Math.min(1,u*1.15))):0;
  const slope=env*Math.sin(2*Math.PI*6.2*Math.max(0,u)**1.12);
  const i=(y*canvas.width+x)*4,j=((canvas.height-1-y)*canvas.width+canvas.width-1-x)*4;
  const alpha=data[i+3],signed=data[i+2]-128;
  if(radius===0)centerAlpha=alpha;
  if(radius===Math.floor(center))outerAlpha=alpha;
  maxAlphaError=Math.max(maxAlphaError,Math.abs(alpha-Math.round(255*env)));
  // At low alpha PNG/canvas round-trips quantize straight RGB. The filter first
  // composites onto neutral gray, so compare the channels at their actual coverage.
  for(const [channel,axis] of [nx,ny,-.58*nx-.81*ny].entries()){
   const actual=(data[i+channel]-128)*alpha/255;
   maxMapError=Math.max(maxMapError,Math.abs(actual-127*slope*axis*env));
  }
  maxOppositeError=Math.max(maxOppositeError,Math.abs(signed*alpha+(data[j+2]-128)*data[j+3])/255);
  if(alpha>=12&&Math.abs(signed)>=5&&signs.at(-1)!==Math.sign(signed))signs.push(Math.sign(signed));
 }
 return {width:canvas.width,height:canvas.height,crests:signs.filter(s=>s>0).length,troughs:signs.filter(s=>s<0).length,
  signs,centerAlpha,outerAlpha,maxAlphaError,maxMapError,maxOppositeError};
}

async function holdLiveFrame(){
 // Hold the next callbacks after the live switch wave has expanded. Both PNGs
 // then contain the very same UI frame, including the moving scenery behind it.
 const original=window.requestAnimationFrame,next=original.bind(window),held=[];
 const animations=document.getAnimations().filter(animation=>animation.playState==='running');
 animations.forEach(animation=>animation.pause());
 window.requestAnimationFrame=callback=>next(()=>held.push(callback));
 const lens=document.querySelector('.wc-refract-lens');
 window.releaseRippleCapture=()=>{
  lens.style.removeProperty('visibility');window.requestAnimationFrame=original;
  held.forEach(callback=>next(callback));animations.forEach(animation=>animation.play());
  delete window.releaseRippleCapture;
 };
 await new Promise(resolve=>next(()=>next(resolve)));
 const rect=lens.getBoundingClientRect();
 return {x:rect.x+rect.width/2,y:rect.y+rect.height/2,radius:rect.width/2,viewportWidth:innerWidth};
}

async function measureShimmer(before,after,frame){
 async function decode(data){
  const img=new Image();img.src='data:image/png;base64,'+data;await img.decode();
  const canvas=document.createElement('canvas');canvas.width=img.width;canvas.height=img.height;
  const ctx=canvas.getContext('2d');ctx.drawImage(img,0,0);
  return {img,data:ctx.getImageData(0,0,img.width,img.height).data};
 }
 const [calm,wave]=await Promise.all([decode(before),decode(after)]);
 const {width,height}=wave.img,scale=width/frame.viewportWidth,cx=frame.x*scale,cy=frame.y*scale,radius=frame.radius*scale;
 const hist=new Uint32Array(256);
 let samples=0,sum=0,brighter=0,darker=0,strong=0,outside=0,outsideChanged=0;
 for(let y=0;y<height;y++)for(let x=0;x<width;x++){
  const rho=Math.hypot(x+.5-cx,y+.5-cy)/radius,i=(y*width+x)*4;
  const r=wave.data[i]-calm.data[i],g=wave.data[i+1]-calm.data[i+1],b=wave.data[i+2]-calm.data[i+2];
  const delta=Math.max(Math.abs(r),Math.abs(g),Math.abs(b));
  if(rho<.06||rho>1.02){outside++;if(delta>3)outsideChanged++;continue;}
  if(rho<.10||rho>.85)continue;
  samples++;sum+=delta;hist[delta]++;
  const luminance=.2126*r+.7152*g+.0722*b;
  if(luminance>2)brighter++;if(luminance< -2)darker++;if(delta>32)strong++;
 }
 let cumulative=0,p95=0;
 while(p95<255&&(cumulative+=hist[p95])<samples*.95)p95++;
 // Copy integer device pixels directly from 09, preserving the rail origin, ring train and text.
 const cropX=Math.max(0,Math.floor(cx-.15*radius)),cropY=Math.max(0,Math.floor(cy-.85*radius));
 const cropWidth=Math.min(width-cropX,Math.ceil(cx+radius)-cropX);
 const cropHeight=Math.min(height-cropY,Math.ceil(cy+.95*radius)-cropY);
 const crop=document.createElement('canvas');crop.width=cropWidth;crop.height=cropHeight;
 crop.getContext('2d').drawImage(wave.img,cropX,cropY,crop.width,crop.height,0,0,crop.width,crop.height);
 return {crop:crop.toDataURL('image/png').split(',')[1],cropRect:{x:cropX,y:cropY,width:cropWidth,height:cropHeight},
  pixels:{samples,brighter,darker,meanDelta:sum/samples,p95,strongFraction:strong/samples,outsideChangedFraction:outsideChanged/outside}};
}

module.exports=async({ev,call,wait,check,out,errors})=>{
 const fs=require('fs'),path=require('path'),pause=ms=>new Promise(r=>setTimeout(r,ms));
 function matchesTuning(lens,kind,duration,bend,gain){
  return lens.kind===kind&&lens.duration===duration&&lens.bend===bend&&lens.effectiveBend>0&&lens.effectiveBend<=bend
   &&Math.abs(lens.highlightGain-gain)<.00001&&Math.abs(lens.shadowGain+gain)<.00001;
 }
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
 await wait(`(${hasLiveDisplacement})(document,'button')`,'live refractive mask');
 const inspect=`[...document.querySelectorAll('.wc-refract-lens')].map(${inspectLens})`;
 const first=await ev(inspect);check(first.every(x=>x.sRGB==='sRGB'&&x.displacement&&x.background==='none'&&x.shadow==='none'&&x.pointer==='none'&&x.position==='fixed'&&Math.abs(x.width-x.viewport[0])<1&&Math.abs(x.height-x.viewport[1])<1),'viewport-sized pointer-transparent mask with real SVG displacement and no glow');
 check(first.length===1&&matchesTuning(first[0],'button',1950,4.5,.088),'physical button emits exactly one 1950ms 4.5px wave with signed 0.088 relief');
 const map=await ev(`(${sampleWaveMap})()`);
 check(map.width===384&&map.height===384&&map.centerAlpha===0&&map.outerAlpha===0,'384px displacement map has transparent center and exterior');
 check(map.crests===6&&map.troughs===6&&map.signs[0]===1&&map.maxAlphaError===0&&map.maxMapError<3&&map.maxOppositeError<3,
  'top-left ray matches the dispersed 6.2-cycle envelope, with alternating crests and troughs and opposite lighting across the ring: '+JSON.stringify(map));
 await pause(60);const second=await ev(inspect);check(second.some(x=>!first.some(y=>y.id===x.id)),'filter identity updates on animation frames');
 await click('#quickCompanionBtn');await resetWaves();
 const switchPoint=await click('.rail-item[data-nav="books"]');
 await wait(`document.querySelector('.rail-item[data-nav=books]').classList.contains('active')&&document.querySelector('.photo-card-caption')&&(${hasLiveDisplacement})(document,'page')`,'books interface visible with switch wave');
 const page=await ev(inspect);
 const sweep=await ev(`(()=>{const el=document.querySelector('.wc-refract-lens'),r=el.getBoundingClientRect(),f=document.getElementById(el.style.backdropFilter.match(/wc-rf-[0-9]+/)[0]);return {bend:+el.dataset.bend,x:r.x+r.width/2,y:r.y+r.height/2,signed:!!f.querySelector('feColorMatrix[result=hi]')&&!!f.querySelector('feColorMatrix[result=lo]')&&!!f.querySelector('feComposite[result=lit]')&&!!f.querySelector('feComposite[in=lit][in2=wave]')}})()`);
 check(page.length===1&&matchesTuning(page[0],'page',2500,6,.105),'rail switch emits exactly one 2500ms 6px wave with signed 0.105 relief');
 check(Math.hypot(switchPoint.x-sweep.x,switchPoint.y-sweep.y)<2&&sweep.signed,'page wave is centered at the click and applies signed highlights and shadows');
 await wait("document.querySelector('.wc-refract-lens')?.getBoundingClientRect().width>620",'expanded live switch wave');
 let frame,beforeRipple,afterRipple;
 try{
  frame=await ev(`(${holdLiveFrame})()`);
  afterRipple=(await call('Page.captureScreenshot',{format:'png',captureBeyondViewport:false})).data;
  await ev("document.querySelector('.wc-refract-lens').style.visibility='hidden'");
  beforeRipple=(await call('Page.captureScreenshot',{format:'png',captureBeyondViewport:false})).data;
 }finally{await ev('window.releaseRippleCapture?.()');}
 await resetWaves();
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
 await g("(w.document.documentElement.dataset.motion='reduced',true)");
 await wait("document.querySelector('#effectsGalleryDialog iframe').contentWindow.WhaleEffects.rippleState.active===0",'previous gallery wave cleared');
 await g("(delete w.document.documentElement.dataset.motion,w.document.querySelector('#sendDemo').click(),true)");
 await wait(`(${hasLiveDisplacement})(document.querySelector('#effectsGalleryDialog iframe').contentDocument,'bubble')`,'explicit bubble demo wave');
 const demo=await g(`Array.from(w.document.querySelectorAll('.wc-refract-lens'),${inspectLens})`);
 check(demo.length===1&&matchesTuning(demo[0],'bubble',2100,4.8,.088),'explicit gallery send demo emits one 2100ms 4.8px wave with signed 0.088 relief: '+JSON.stringify(demo));
 await g("(w.document.documentElement.dataset.motion='reduced',w.WhaleEffects.buttonRipple(w.document.querySelector('#rippleDemo')),w.WhaleGallery.launch())");await pause(30);
 check(await g("!w.WhaleGallery.state.playing&&w.WhaleEffects.rippleState.active===0&&w.WhaleEffects.errors.length===0"),'gallery reduced motion and error log clean');
 check(await ev('WhaleEffects.errors.length===0')&&errors.length===0,'zero JS/CSP errors');
 const {crop,cropRect,pixels}=await ev(`(${measureShimmer})(${JSON.stringify(beforeRipple)},${JSON.stringify(afterRipple)},${JSON.stringify(frame)})`);
 check(pixels.samples>10000&&pixels.brighter>pixels.samples*.01&&pixels.darker>pixels.samples*.01
  &&pixels.meanDelta<9&&pixels.p95<40&&pixels.strongFraction<.08&&pixels.outsideChangedFraction<.005,
  'live books frame shows gentle signed shimmer confined to the wave packet: '+JSON.stringify(pixels));
 fs.writeFileSync(path.join(out,'screens/09-fullui-refractive-ripple.png'),Buffer.from(afterRipple,'base64'));
 fs.writeFileSync(path.join(out,'screens/10-raindrop-rings-closeup.png'),Buffer.from(crop,'base64'));
 fs.writeFileSync(path.join(out,'live-effects-proof.json'),JSON.stringify({passed:true,preset,bridge,staticRims,mask:first,page,sweep,switchPoint,demo,durations:[first[0].duration,page[0].duration,demo[0].duration],neck,map,frame,cropRect,pixels},null,2));
};
