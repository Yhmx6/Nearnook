const fs=require('fs'),path=require('path'),assert=require('assert/strict'),{spawn}=require('child_process');
const out=process.env.WHALECHAT_TEST_ROOT,link=process.env.WHALECHAT_PAIR_TEST;
const delay=ms=>new Promise(r=>setTimeout(r,ms));async function until(fn){for(let i=0;i<120;i++){try{const v=await fn();if(v)return v;}catch{}await delay(100);}throw Error('mobile timeout');}
(async()=>{
 assert(out&&link);const exe=[process.env.ProgramFiles,process.env['ProgramFiles(x86)']].flatMap(p=>['Microsoft/Edge/Application/msedge.exe','Google/Chrome/Application/chrome.exe'].map(s=>path.join(p,s))).find(p=>fs.existsSync(p));
 const profile=fs.mkdtempSync(path.join(out,'m-'));const browser=spawn(exe,['--headless=new','--no-first-run','--disable-sync','--disable-extensions','--remote-debugging-port=0','--user-data-dir='+profile,'about:blank'],{windowsHide:true,stdio:'ignore'});let ws;
 try{
  const port=await until(()=>+fs.readFileSync(path.join(profile,'DevToolsActivePort'),'utf8').split('\n')[0]);const target=(await(await fetch('http://127.0.0.1:'+port+'/json/list')).json()).find(t=>t.type==='page');ws=new WebSocket(target.webSocketDebuggerUrl);await new Promise((r,j)=>{ws.onopen=r;ws.onerror=j});
  let serial=0;const pending=new Map();ws.onmessage=e=>{const m=JSON.parse(e.data);pending.get(m.id)?.(m);pending.delete(m.id);};
  const call=(method,params={})=>new Promise((r,j)=>{const id=++serial;const timer=setTimeout(()=>j(Error(method+' timeout')),20000);pending.set(id,m=>{clearTimeout(timer);m.error?j(Error(m.error.message)):r(m.result)});ws.send(JSON.stringify({id,method,params}));});
  const evaluate=async expression=>{const r=await call('Runtime.evaluate',{expression,returnByValue:true,awaitPromise:true});if(r.exceptionDetails)throw Error(r.exceptionDetails.text);return r.result.value;};
  await call('Emulation.setDeviceMetricsOverride',{width:390,height:844,deviceScaleFactor:1,mobile:true});await call('Page.navigate',{url:link});
  await until(()=>evaluate("document.querySelectorAll('#messages article').length>=2"));assert.equal(await evaluate('location.hash'),'');
  await evaluate("document.getElementById('draft').value='记进日记：v34 手机端听见同一阵海风。';document.getElementById('compose').requestSubmit()");
  await until(()=>evaluate("[...document.querySelectorAll('#messages article.mine')].some(e=>e.textContent.includes('v34 手机端听见'))"));
  assert(await evaluate("!sessionStorage.getItem('whalePending') && document.body.scrollWidth<=innerWidth"));
  await call('Page.reload');await until(()=>evaluate("[...document.querySelectorAll('#messages article.mine')].filter(e=>e.textContent.includes('v34 手机端听见')).length===1"));
  await evaluate("(()=>{const list=document.querySelector('#messages');list.scrollTop=list.scrollHeight})()");await delay(400);const s=await call('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(out,'screens','15-mobile-companion.png'),Buffer.from(s.data,'base64'));
  const contrast=await require('./GlassTextContrast.cjs').auditText(call,evaluate,c=>c('Page.captureScreenshot',{format:'png'}),true);fs.writeFileSync(path.join(out,'mobile-contrast.json'),JSON.stringify(contrast,null,2));assert(!contrast.failures.length);
  await require('./Glass38-Mobile.cjs')({call,evaluate,out});
  fs.writeFileSync(path.join(out,'mobile-checks.json'),JSON.stringify({passed:true,width:390,paired:true,fragmentCleared:true,realDesktopTurn:true,reloadUnique:true,contrast},null,2));console.log('PASS real EXE mobile pairing, turn, reload persistence and AA');
 }finally{ws?.close();browser.kill();}
})().catch(e=>{console.error(e);process.exitCode=1});
