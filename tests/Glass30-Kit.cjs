/* Isolated Chromium smoke for the shared kit loupe; no user browser profile. */
const fs=require('node:fs'),path=require('node:path'),http=require('node:http'),assert=require('node:assert/strict'),{spawn}=require('node:child_process');
const root=path.resolve(__dirname,'..'),out=process.env.WHALECHAT_TEST_ROOT||path.join(root,'build/v30-liquid-magnifier');
const delay=ms=>new Promise(r=>setTimeout(r,ms));
async function until(fn){for(let i=0;i<150;i++){const value=await fn();if(value)return value;await delay(100);}throw Error('kit timeout');}
(async()=>{
 const dir=path.join(root,'design/glass');
 const server=http.createServer((req,res)=>{const p=path.resolve(dir,'.'+decodeURIComponent(req.url.split('?')[0]));if(!p.startsWith(dir+path.sep)){res.writeHead(403).end();return;}try{const ext=path.extname(p);res.setHeader('Content-Type',({'.html':'text/html','.js':'text/javascript','.css':'text/css','.jpg':'image/jpeg','.ttf':'font/ttf'})[ext]||'application/octet-stream');res.end(fs.readFileSync(p));}catch{res.writeHead(404).end();}});
 await new Promise(r=>server.listen(0,'127.0.0.1',r));
 const exe=[process.env.CHROMIUM_PATH,...[process.env.ProgramFiles,process.env['ProgramFiles(x86)']].filter(Boolean).flatMap(p=>['Microsoft/Edge/Application/msedge.exe','Google/Chrome/Application/chrome.exe'].map(s=>path.join(p,s)))].find(p=>p&&fs.existsSync(p));
 const profile=fs.mkdtempSync(path.join(out,'kit-profile-'));
 const browser=spawn(exe,['--headless=new','--no-first-run','--disable-sync','--disable-extensions','--remote-debugging-port=0','--user-data-dir='+profile,'about:blank'],{windowsHide:true,stdio:'ignore'});
 let ws;const errors=[];
 try{
  const port=await until(()=>{try{return +fs.readFileSync(path.join(profile,'DevToolsActivePort'),'utf8').split('\n')[0]}catch{return 0}});
  const target=(await(await fetch('http://127.0.0.1:'+port+'/json/list')).json()).find(t=>t.type==='page');ws=new WebSocket(target.webSocketDebuggerUrl);await new Promise((r,j)=>{ws.onopen=r;ws.onerror=j});
  let serial=0;const pending=new Map();ws.onmessage=e=>{const m=JSON.parse(e.data);if(m.method==='Runtime.exceptionThrown')errors.push(m.params.exceptionDetails);pending.get(m.id)?.(m);pending.delete(m.id)};
  const call=(method,params={})=>new Promise((r,j)=>{const id=++serial;const t=setTimeout(()=>j(Error(method+' timeout')),20000);pending.set(id,m=>{clearTimeout(t);m.error?j(Error(m.error.message)):r(m.result)});ws.send(JSON.stringify({id,method,params}))});
  const evaluate=async expression=>{const r=await call('Runtime.evaluate',{expression,returnByValue:true,awaitPromise:true});if(r.exceptionDetails)throw Error(r.exceptionDetails.exception?.description);return r.result.value;};
  await call('Runtime.enable');await call('Emulation.setDeviceMetricsOverride',{width:1320,height:940,deviceScaleFactor:1,mobile:false});await call('Page.navigate',{url:'http://127.0.0.1:'+server.address().port+'/kit.html'});
  await until(()=>evaluate("document.querySelectorAll('.wc-segmented.glass-group').length>=5 && !!window.WhaleOptics"));await evaluate('WhaleOptics.ready()');
  const groups=await evaluate("[...document.querySelectorAll('.wc-segmented')].map(g=>({markers:g.querySelectorAll(':scope>.glass-marker').length,clones:g.querySelectorAll(':scope>.wc-loupe-viewport').length,thumb:getComputedStyle(g,'::before').content}))");assert(groups.every(g=>g.markers===1&&g.clones===1&&g.thumb==='none'));
  const point=await evaluate("(()=>{const r=document.querySelector('#phase>button').getBoundingClientRect();return {x:r.x+r.width/2,y:r.y+r.height/2}})()");await call('Input.dispatchMouseEvent',{type:'mousePressed',...point,button:'left',clickCount:1});
  await until(()=>evaluate("document.querySelector('#phase').dataset.magnifying==='true'"));
  const held=await evaluate("({scale:getComputedStyle(document.querySelector('#phase .wc-loupe-clone')).transform,ids:document.querySelectorAll('.wc-loupe-clone [id]').length,inert:document.querySelector('#phase .wc-loupe-viewport').inert})");assert(held.scale.startsWith('matrix(1.36,')&&held.ids===0&&held.inert);
  const shot=await call('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(out,'kit-loupe-wide.png'),Buffer.from(shot.data,'base64'));
  await call('Input.dispatchMouseEvent',{type:'mouseReleased',...point,button:'left',clickCount:1});
  await evaluate("document.querySelector('#protocol>button:nth-child(3)').click()");
  await until(()=>evaluate("!document.querySelector('#protocol').dataset.magnifying"));
  // Clone labels refresh, but IDs and semantic relationships never escape the original.
  await evaluate("document.querySelector('#protocol>button:nth-child(3)').textContent='Gemini 测试'");
  await until(()=>evaluate("document.querySelector('#protocol .wc-loupe-clone').textContent.includes('Gemini 测试')"));
  await call('Emulation.setDeviceMetricsOverride',{width:390,height:844,deviceScaleFactor:1,mobile:false});await delay(300);
  const narrow=await evaluate("({width:innerWidth,groups:[...document.querySelectorAll('.wc-segmented')].map(g=>g.querySelectorAll(':scope>.glass-marker').length)})");assert(narrow.groups.every(n=>n===1));
  const small=await call('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(out,'kit-loupe-narrow.png'),Buffer.from(small.data,'base64'));
  assert.deepEqual(errors,[]);fs.writeFileSync(path.join(out,'kit-checks.json'),JSON.stringify({groups,held,narrow,errors,passed:true},null,2));console.log('PASS shared kit loupe wide/narrow and live label sync');
 }finally{ws?.close();browser.kill();server.close();}
})().catch(e=>{console.error(e);process.exitCode=1});
