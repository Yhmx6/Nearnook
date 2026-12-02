const fs=require('fs'),path=require('path'),assert=require('assert/strict');
const [port,out]=process.argv.slice(2),pause=ms=>new Promise(r=>setTimeout(r,ms)),checks=[],errors=[],networkWarnings=[];
async function until(fn,label,ms=5000){const start=Date.now();while(Date.now()-start<ms){const v=await fn();if(v)return v;await pause(35)}throw Error('Timeout: '+label)}
async function standalone(){
 const net=require('net'),cp=require('child_process'),url=require('url');
 const edge=[process.env['ProgramFiles(x86)'],process.env.ProgramFiles].map(p=>path.join(p,'Microsoft/Edge/Application/msedge.exe')).find(fs.existsSync);assert(edge,'installed Edge for headless file-mode proof');
 const listener=net.createServer();await new Promise(r=>listener.listen(0,'127.0.0.1',r));const port=listener.address().port;await new Promise(r=>listener.close(r));
 const browser=cp.spawn(edge,['--headless=new','--disable-gpu','--no-first-run','--no-default-browser-check',`--remote-debugging-port=${port}`,`--user-data-dir=${path.join(out,'t','gallery-'+Date.now())}`,url.pathToFileURL(path.resolve('design/glass/effects-gallery.html')).href],{windowsHide:true,stdio:'ignore'});
 let ws;
 try{
  const t=await until(async()=>{try{return(await(await fetch(`http://127.0.0.1:${port}/json/list`)).json()).find(t=>t.type==='page'&&t.url.startsWith('file:'))}catch{return null}},'standalone file page');
  ws=new WebSocket(t.webSocketDebuggerUrl);await new Promise((r,j)=>{ws.onopen=r;ws.onerror=j});let id=0;const jobs=new Map();ws.onmessage=({data})=>{const m=JSON.parse(data);jobs.get(m.id)?.(m);jobs.delete(m.id)};
  const evaluate=expression=>new Promise((resolve,reject)=>{jobs.set(++id,m=>m.error||m.result?.exceptionDetails?reject(Error(JSON.stringify(m))):resolve(m.result.result.value));ws.send(JSON.stringify({id,method:'Runtime.evaluate',params:{expression,returnByValue:true,awaitPromise:true}}))});
  await until(()=>evaluate('!!window.WhaleGallery?.ready'),'standalone scripts');
  assert(await evaluate("WhaleEffects.errors.length===0 && document.querySelectorAll('.effect-card').length===6"),'standalone no JS/CSP errors');
  assert(await evaluate("WhaleGallery.launch({speed:2,text:'独立预览'});WhaleGallery.active.length===1"),'standalone live physics');
  checks.push('standalone file:// gallery loads six cards and runs physics without JS/CSP errors');
 }finally{ws?.close();browser.kill()}
}
async function main(){
 const target=await until(async()=>{try{return (await(await fetch(`http://127.0.0.1:${port}/json/list`)).json()).find(t=>t.url==='https://ui.whalechat.test/index.html')}catch{return null}},'real app');
 const socket=new WebSocket(target.webSocketDebuggerUrl);await new Promise((r,j)=>{socket.onopen=r;socket.onerror=j});let id=0;const pending=new Map();
 socket.onmessage=({data})=>{const m=JSON.parse(data);if(m.id){const cb=pending.get(m.id);pending.delete(m.id);cb?.(m)}else if(m.method==='Runtime.exceptionThrown')errors.push(m.params.exceptionDetails.text+': '+m.params.exceptionDetails.exception?.description);else if(m.method==='Log.entryAdded'&&m.params.entry.level==='error'){const e=m.params.entry;(e.source==='network'?networkWarnings:errors).push(e.text+' '+(e.url||''))}};
 const call=(method,params={})=>new Promise((resolve,reject)=>{pending.set(++id,m=>m.error?reject(Error(m.error.message)):resolve(m.result));socket.send(JSON.stringify({id,method,params}))});
 const ev=async expression=>{const r=await call('Runtime.evaluate',{expression,returnByValue:true,awaitPromise:true});if(r.exceptionDetails)throw Error(r.exceptionDetails.exception?.description||r.exceptionDetails.text);return r.result.value};
 const wait=(s,label,ms)=>until(()=>ev(s),label,ms),check=(v,label)=>{assert(v,label);checks.push(label);console.log('PASS '+label)};
 const shot=async name=>fs.writeFileSync(path.join(out,'screens',name+'.png'),Buffer.from((await call('Page.captureScreenshot',{format:'png',captureBeyondViewport:false})).data,'base64'));
 const wheel=async(selector,deltaY=100)=>{const r=await ev(`(()=>{const r=document.querySelector(${JSON.stringify(selector)}).getBoundingClientRect();return {x:r.x+r.width/2,y:r.y+r.height/2}})()`);await call('Input.dispatchMouseEvent',{type:'mouseWheel',...r,deltaY,deltaX:0})};
 try {
 await call('Runtime.enable');await call('Log.enable');
 await wait('window.WhaleWorkbench?.ready','host ready');
 if(process.argv.includes('--chat-tail')){
  const proof=await require('./Glass39-ChatTail.cjs')({ev,call,wait,check,shot,errors});
  fs.writeFileSync(path.join(out,'chat-tail-webview.json'),JSON.stringify({passed:true,...proof,checks,errors,networkWarnings},null,2));return;
 }
 if(process.argv.includes('--live-effects')){await require('./Glass39-LiveEffects.cjs')({ev,call,wait,check,shot,out,errors});fs.writeFileSync(path.join(out,'live-effects-webview.json'),JSON.stringify({passed:true,checks,errors,networkWarnings},null,2));return;}
 if(process.argv.includes('--wide-wave')){await require('./Glass39-WideWave.cjs')({ev,wait,check,shot,out,errors});fs.writeFileSync(path.join(out,'wide-wave-webview.json'),JSON.stringify({passed:true,checks,errors,networkWarnings},null,2));return;}
 if(process.argv.includes('--coalescence')){await require('./Glass39-Coalescence.cjs')({ev,call,wait,check,shot,out,errors});fs.writeFileSync(path.join(out,'coalescence-webview.json'),JSON.stringify({passed:true,checks,errors,networkWarnings},null,2));return;}
 await ev(`window.v39Csp=[];document.addEventListener('securitypolicyviolation',e=>v39Csp.push(e.violatedDirective));WhaleWorkbench.run({action:'view',value:'photos'});WhaleScenery.choose('day')`);
 await wait("document.querySelectorAll('.album-entry .photo-card').length===2",'two real photo cards');
 await ev('document.fonts.ready');await pause(250);
 const alignment=`(()=>[...document.querySelectorAll('.album-entry .photo-card')].map(c=>{const r=c.getBoundingClientRect(),b=c.querySelector('.msg-source').getBoundingClientRect(),s=c.querySelector('.album-stamp').getBoundingClientRect();return {card:{left:r.left,right:r.right,bottom:r.bottom},source:{right:b.right,bottom:b.bottom},stamp:{right:s.right,bottom:s.bottom},baseline:Math.abs((s.y+s.height/2)-(b.y+b.height/2)),caption:c.querySelector('.photo-card-caption').getBoundingClientRect().height,nestedButtons:c.querySelectorAll('button button').length}}))()`;
 const positions=[];
 for(const [tone,name] of [['day','01-photos-aligned-day'],['night','02-photos-aligned-night']]){await ev(`WhaleScenery.choose('${tone}')`);await pause(220);const a=await ev(alignment);positions.push({tone,a});check(a.length===2&&a.every(x=>x.source.right<=x.card.right-10&&x.source.bottom<=x.card.bottom-8&&x.stamp.bottom<=x.card.bottom-8&&x.baseline<1&&!x.nestedButtons),tone+' unequal-caption footers stay inside, aligned, no nested buttons');check(a[0].caption!==a[1].caption,tone+' uses unequal caption heights');await shot(name)}
 await ev("WhaleScenery.choose('day')");await wheel('#view-books .icon-segments');
 await wait("document.querySelector('#view-books .icon-segments').dataset.magnifying==='true'",'wheel loupe');
 check(await ev("document.querySelector('#view-books .icon-segments .active').textContent.includes('日记')"),'real wheel switches books tab');
 check(await ev("getComputedStyle(document.querySelector('#view-books .wc-loupe-clone')).transform.startsWith('matrix(1.36')"),'held foreground glyph zoom 1.36x');
 await wheel('.nav-rail');await wait("document.querySelector('#view-growth').classList.contains('active')&&document.querySelector('#view-growth .timeline-item')",'wheel switches growth');
 check(await ev("document.querySelector('#chatHeaderName').textContent.includes('DeepSeek娘')&&document.querySelector('#draftInput').placeholder.includes('DeepSeek娘')"),'DeepSeek娘 header and draft');
 check(await ev("document.querySelector('#view-growth').textContent.includes('她的设定')&&!document.querySelector('#view-growth').textContent.includes('伴侣设定')"),'growth filter and ledger use 她的设定');
 await wait("!!document.querySelector('.wc-refract-lens')",'wheel activation emits refractive ripple');check(true,'wheel activation emits ripple');await shot('03-deepseek-growth-and-wheel');
 await pause(140);await wheel('.nav-rail',100);check(await ev("document.querySelector('#view-growth').classList.contains('active')"),'nav last item clamps, never enters console');
 await pause(650);check(await ev("!document.querySelector('.nav-rail').dataset.magnifying"),'wheel hold condenses after release');
 await ev("document.documentElement.dataset.motion='reduced'");await wheel('.nav-rail',-100);await pause(70);check(await ev("document.querySelector('#view-books').classList.contains('active')&&!document.querySelector('.nav-rail').dataset.magnifying"),'reduced motion still switches, no swelling');
 await ev("document.documentElement.removeAttribute('data-motion');WhaleWorkbench.run({action:'gallery',value:''})");
 await wait("document.querySelector('#effectsGalleryDialog iframe')?.contentWindow.WhaleGallery",'in-window gallery');
 const g=s=>ev(`(()=>{const w=document.querySelector('#effectsGalleryDialog iframe').contentWindow;return (${s})})()`);
 await g('w.document.fonts.ready');
 check(await g("w.document.querySelectorAll('.effect-card').length===6"),'six live reusable effect cards');
 check(await ev("document.documentElement.dataset.ownedWindows==='0'"),'in-window gallery creates zero owned OS windows');
 await shot('04-effects-gallery-overview');
 await ev("document.querySelector('#effectsGalleryDialog').close()");
 await require('./Glass39-Coalescence.cjs')({ev,call,wait,check,shot,out,errors});
 await standalone();
 fs.writeFileSync(path.join(out,'webview.json'),JSON.stringify({passed:true,checks,positions,errors,networkWarnings},null,2));
 }finally{socket.close()}
}
main().catch(e=>{fs.writeFileSync(path.join(out,'webview.json'),JSON.stringify({passed:false,checks,errors,networkWarnings,failure:e.stack},null,2));console.log(e.stack);process.exitCode=1});
