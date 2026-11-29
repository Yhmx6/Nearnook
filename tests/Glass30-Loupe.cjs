const assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path');
module.exports=async({click,wait,evaluate,call,evidence})=>{
 const group='#view-books .icon-segments';
 const point=async selector=>evaluate(`(()=>{const r=document.querySelector(${JSON.stringify(selector)}).getBoundingClientRect();return {x:r.x+r.width/2,y:r.y+r.height/2}})()`);
 const metric=()=>evaluate(`(()=>{const g=document.querySelector(${JSON.stringify(group)}),a=g.querySelector(':scope>button.active,:scope>button[aria-pressed=true]'),m=g.querySelector(':scope>.glass-marker'),v=g.querySelector('.wc-loupe-viewport'),c=g.querySelector('.wc-loupe-clone'),ar=a.getBoundingClientRect(),mr=m.getBoundingClientRect();return {magnifying:g.dataset.magnifying,scale:new DOMMatrix(getComputedStyle(c).transform).a,w:mr.width/ar.width,h:mr.height/ar.height,error:Math.max(...['x','y','width','height'].map(k=>Math.abs(ar[k]-mr[k]))),preset:m.dataset.wcGlass,filter:getComputedStyle(m).backdropFilter,overflow:getComputedStyle(g).overflow,opacity:+getComputedStyle(v).opacity,inert:v.inert,hidden:v.getAttribute('aria-hidden'),ids:c.querySelectorAll('[id]').length}})()`);
 const settled=()=>wait(`(()=>{const g=document.querySelector(${JSON.stringify(group)}),a=g.querySelector(':scope>button.active,:scope>button[aria-pressed=true]')?.getBoundingClientRect(),m=g.querySelector(':scope>.glass-marker')?.getBoundingClientRect();return a&&m&&!g.dataset.magnifying&&+getComputedStyle(g.querySelector('.wc-loupe-viewport')).opacity===0&&['x','y','width','height'].every(k=>Math.abs(a[k]-m[k])<.5)})()`,'水滴精确落位');
 await settled();
 const p=await point(group+' > button[aria-pressed=true]');
 await call('Input.dispatchMouseEvent',{type:'mousePressed',...p,button:'left',clickCount:1});
 await wait(`document.querySelector(${JSON.stringify(group)}).dataset.magnifying==='true'`,'真实指针按住放大');
 await evaluate('WhaleOptics.ready()');
 await wait(`getComputedStyle(document.querySelector(${JSON.stringify(group)}+' > .glass-marker')).boxShadow.includes('0.95')`,'晶体水滴完成材质切换');
 const hold=await metric();assert.equal(hold.scale,1.36);assert(hold.w>=1.27&&hold.h>=1.35,JSON.stringify(hold));assert.equal(hold.preset,'magnifier');assert(hold.filter.includes('url('));assert(hold.inert&&hold.hidden==='true'&&hold.ids===0);assert.equal(hold.overflow,'visible');
 const image=await call('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(evidence,'09-magnifier-loupe-action.png'),Buffer.from(image.data,'base64'));
 const q=await point(group+' > button[data-books-tab="diary"]');
 await call('Input.dispatchMouseEvent',{type:'mouseMoved',...q,button:'left',buttons:1});
 await wait("document.querySelector('[data-books-tab=diary]').getAttribute('aria-pressed')==='true'",'按住跨按钮拖动切换');
 await call('Input.dispatchMouseEvent',{type:'mouseReleased',...q,button:'left',clickCount:1});
 try{await settled();}catch(e){console.error('release diagnostics',await metric(),await evaluate(`(()=>{const g=document.querySelector(${JSON.stringify(group)});return [...g.children].map(e=>({tag:e.tagName,cls:e.className,style:e.getAttribute('style'),rect:e.getBoundingClientRect().toJSON(),transform:getComputedStyle(e).transform}))})()`));throw e;}
 const rest=await metric();assert(rest.error<.5&&rest.opacity===0);
 for(const tab of ['photos','diary','photos'])await click('[data-books-tab="'+tab+'"]');await settled();
 const fast=await metric();assert(fast.error<.5);
 // Real pointer capture keeps the release observable outside the original track.
 const heldPoint=await point(group+' > button[aria-pressed=true]');
 await call('Input.dispatchMouseEvent',{type:'mousePressed',...heldPoint,button:'left',clickCount:1});
 await call('Input.dispatchMouseEvent',{type:'mouseMoved',x:heldPoint.x,y:heldPoint.y+100,buttons:1,button:'left'});
 await call('Input.dispatchMouseEvent',{type:'mouseReleased',x:heldPoint.x,y:heldPoint.y+100,button:'left',clickCount:1});await settled();
 const fallbacks=[];
 for(const feature of ['prefers-reduced-motion','prefers-reduced-transparency','forced-colors']){
   await call('Emulation.setEmulatedMedia',{features:[{name:feature,value:feature==='forced-colors'?'active':'reduce'}]});
   const r=await point(group+' > button[aria-pressed=true]');await call('Input.dispatchMouseEvent',{type:'mousePressed',...r,button:'left',clickCount:1});
   await settled();const result=await metric();assert.equal(result.scale,1);assert.equal(result.opacity,0);
   if(feature!=='prefers-reduced-motion')assert.equal(result.filter,'none');
   fallbacks.push({feature,...result});await call('Input.dispatchMouseEvent',{type:'mouseReleased',...r,button:'left',clickCount:1});
 }
 await call('Emulation.setEmulatedMedia',{features:[]});
 await evaluate("document.documentElement.dataset.motion='reduced'");await click('[data-books-tab=diary]');await settled();assert.equal((await metric()).scale,1);await evaluate('delete document.documentElement.dataset.motion');
 await click('[data-books-tab=photos]');await settled();
 const surfaces=await evaluate(`(()=>{const style=s=>getComputedStyle(document.querySelector(s)),h=getComputedStyle(document.querySelector('#view-books .subview-header'),'::before'),b=[...document.querySelectorAll('.msg-bubble')];return {rail:{radius:style('.nav-rail').borderRadius,margin:style('.nav-rail').margin,width:style('.nav-rail').width},header:{background:style('#view-books .subview-header').backgroundColor,filter:style('#view-books .subview-header').backdropFilter,mask:h.maskImage,bottom:h.bottom},canvas:document.querySelectorAll('.msg-bubble canvas').length,bubbles:b.map(e=>({preset:e.dataset.wcGlass,after:getComputedStyle(e,'::after').content,filter:getComputedStyle(e).backdropFilter,shadow:getComputedStyle(e).boxShadow})),clonedIds:document.querySelectorAll('.wc-loupe-clone [id]').length}})()`);
 assert.equal(surfaces.rail.radius,'24px');assert.equal(surfaces.rail.width,'62px');// v37 extends the existing lower feather and adds the independently masked left shoulder.
 assert.equal(surfaces.header.bottom,'-44px');assert.equal(surfaces.header.mask.match(/linear-gradient/g).length,2);assert.equal(surfaces.header.filter,'none');assert.equal(surfaces.canvas,0);assert.equal(surfaces.clonedIds,0);assert(surfaces.bubbles.length>0&&surfaces.bubbles.every(b=>b.preset==='bubble'&&b.after==='none'&&!b.shadow.includes('-3px')));
 fs.writeFileSync(path.join(evidence,'loupe-checks.json'),JSON.stringify({hold,rest,fast,fallbacks,surfaces,passed:true},null,2));
 console.log('PASS v30 held loupe 1.36x, scrub, rapid retarget, exact landing, accessibility and continuous surfaces');
};
module.exports.holdGroup=async({evaluate,call,wait,evidence},selector)=>{
 const expression=`(()=>{const g=document.querySelector(${JSON.stringify(selector)}),b=g.querySelector(':scope>button.active,:scope>button[aria-pressed=true],:scope>button[aria-selected=true]');const r=b.getBoundingClientRect();return {x:r.x+r.width/2,y:r.y+r.height/2}})()`;
 const point=await evaluate(expression);
 await call('Input.dispatchMouseEvent',{type:'mousePressed',...point,button:'left',clickCount:1});
 await wait(`document.querySelector(${JSON.stringify(selector)}).dataset.magnifying==='true'`,selector+'按住');
 await wait(`getComputedStyle(document.querySelector(${JSON.stringify(selector)}+' > .glass-marker')).boxShadow.includes('0.95')`,selector+'晶体材质');
 const state=await evaluate(`(()=>{const g=document.querySelector(${JSON.stringify(selector)}),m=g.querySelector(':scope>.glass-marker'),c=g.querySelector('.wc-loupe-clone');return {scale:new DOMMatrix(getComputedStyle(c).transform).a,preset:m.dataset.wcGlass,markers:g.querySelectorAll(':scope>.glass-marker').length}})()`);
 assert.equal(state.scale,1.36);assert.equal(state.preset,'magnifier');assert.equal(state.markers,1);
 const crystal=await evaluate(`(()=>{const m=document.querySelector(${JSON.stringify(selector)}+' > .glass-marker'),s=getComputedStyle(m),id=s.getPropertyValue('--wc-optics').match(/#[^\")]+/);return {background:s.backgroundImage,shadow:s.boxShadow,frost:id?document.querySelector(id[0])?.querySelector('feGaussianBlur')?.getAttribute('stdDeviation'):null}})()`);
 assert(crystal.background.startsWith('radial-gradient'),JSON.stringify(crystal));assert.equal(+crystal.frost,.45);assert(crystal.shadow.includes('0.95'),JSON.stringify(crystal));
 await call('Input.dispatchMouseEvent',{type:'mouseReleased',...point,button:'left',clickCount:1});
 await wait(`(()=>{const g=document.querySelector(${JSON.stringify(selector)});return !g.dataset.magnifying&&+getComputedStyle(g.querySelector('.wc-loupe-viewport')).opacity===0})()`,selector+'释放');
 fs.appendFileSync(path.join(evidence,'group-coverage.jsonl'),JSON.stringify({selector,...state,...crystal})+'\n');
};
