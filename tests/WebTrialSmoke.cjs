const fs=require('node:fs'),os=require('node:os'),path=require('node:path'),assert=require('node:assert/strict'),{spawn}=require('node:child_process');
const {serve}=require('../tools/trial-server.cjs');const root=path.resolve(__dirname,'..');
const pause=ms=>new Promise(r=>setTimeout(r,ms));
async function run(){
 const dir=fs.mkdtempSync(path.join(os.tmpdir(),'whale-browser-'));const server=serve(0,path.join(dir,'trial'),{synthetic:true});await new Promise(r=>server.once('listening',r));
 const url='http://127.0.0.1:'+server.address().port,profile=path.join(dir,'browser');
 const child=spawn('C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe',['--headless','--disable-gpu','--no-first-run','--remote-debugging-port=0','--user-data-dir='+profile,url],{windowsHide:true,stdio:'ignore'});
 let socket;let passes=0;function check(value,name){assert.ok(value,name);console.log('PASS: '+name);passes++;}
 try{
  const portFile=path.join(profile,'DevToolsActivePort');for(let i=0;!fs.existsSync(portFile)&&i<100;i++)await pause(100);
  const port=fs.readFileSync(portFile,'utf8').split('\n')[0];let pages=[];for(let i=0;i<50;i++){pages=await(await fetch('http://127.0.0.1:'+port+'/json/list')).json();if(pages.some(p=>p.type==='page'))break;await pause(100);}
  socket=new WebSocket(pages.find(p=>p.type==='page').webSocketDebuggerUrl);await new Promise((r,j)=>{socket.onopen=r;socket.onerror=j;});
  let serial=0;const pending=new Map();socket.onmessage=e=>{const message=JSON.parse(e.data);if(message.id){const p=pending.get(message.id);if(p){pending.delete(message.id);message.error?p.reject(Error(message.error.message)):p.resolve(message.result);}}};
  function call(method,params={}){return new Promise((resolve,reject)=>{const id=++serial;pending.set(id,{resolve,reject});socket.send(JSON.stringify({id,method,params}));});}
  async function evaluate(expression){const r=await call('Runtime.evaluate',{expression,returnByValue:true,awaitPromise:true});if(r.exceptionDetails)throw Error(r.exceptionDetails.text);return r.result.value;}
  async function waitFor(expression){for(let i=0;i<50;i++){if(await evaluate(expression))return;await pause(100);}throw Error('UI did not settle: '+expression);}
  await waitFor("document.getElementById('progress')?.textContent.includes('0 / 20')");
  const raw=await(await fetch(url+'/api/state')).json();check(raw.pairs.length===20&&!('newSide' in raw.pairs[0]),'browser receives twenty pairs without version assignments');
  check(raw.state.synthetic&&raw.state.completed===0,'browser automation uses isolated synthetic records');
  await call('Emulation.setDeviceMetricsOverride',{width:440,height:1200,deviceScaleFactor:1,mobile:true});
  await pause(150);check(await evaluate('document.documentElement.scrollWidth<=440'),'440 pixel comparison has no horizontal overflow');
  let shot=await call('Page.captureScreenshot',{format:'png',captureBeyondViewport:true});fs.writeFileSync(path.join(root,'build/Stage6-trial-440.png'),Buffer.from(shot.data,'base64'));
  await call('Emulation.setDeviceMetricsOverride',{width:1100,height:1000,deviceScaleFactor:1,mobile:false});
  shot=await call('Page.captureScreenshot',{format:'png',captureBeyondViewport:true});fs.writeFileSync(path.join(root,'build/Stage6-trial-1100.png'),Buffer.from(shot.data,'base64'));
  await evaluate("document.querySelector('[data-choice=tie]').click()");await waitFor("document.getElementById('message').textContent.includes('代号')");
  check((await(await fetch(url+'/api/state')).json()).state.completed===0,'missing rater is rejected through the real UI');
  await evaluate("document.getElementById('rater').value='synthetic-ui';document.getElementById('voteReason').value='Synthetic UI check';document.querySelector('[data-choice=tie]').click()");
  await waitFor("document.getElementById('progress').textContent.includes('1 / 20')");
  let data=(await(await fetch(url+'/api/state')).json()).state;check(Object.values(data.votes)[0].choice==='tie'&&Object.values(data.votes)[0].reason==='Synthetic UI check','tie and reason are durably recorded');
  await evaluate("document.getElementById('previous').click()");check(await evaluate("document.getElementById('previousVote').textContent.includes('平局')"),'previous answer can be revisited');
  await evaluate("document.getElementById('diaryTab').click()");check(await evaluate("!document.getElementById('diary').classList.contains('hidden')"),'seven-day tab opens');
  await call('Emulation.setDeviceMetricsOverride',{width:440,height:1000,deviceScaleFactor:1,mobile:true});
  check(await evaluate('document.documentElement.scrollWidth<=440'),'440 pixel diary has no horizontal overflow');
  shot=await call('Page.captureScreenshot',{format:'png',captureBeyondViewport:true});fs.writeFileSync(path.join(root,'build/Stage6-diary-440.png'),Buffer.from(shot.data,'base64'));
  await evaluate("document.getElementById('note').value='Synthetic browser fixture only';document.querySelector('[name=used]').checked=true;document.getElementById('dayForm').requestSubmit()");
  await waitFor("document.getElementById('dayProgress').textContent.includes('1 / 7')");data=(await(await fetch(url+'/api/state')).json()).state;
  check(Object.keys(data.days).length===1&&!data.sevenDaysComplete,'one saved synthetic day cannot count as seven days');
  const refused=await fetch(url+'/api/vote',{method:'POST',headers:{'Content-Type':'application/json'},body:'{}'});check(refused.status===400,'missing request token is rejected');
  check((await(await fetch(url+'/api/export')).json()).synthetic===true,'export retains synthetic marker');
  await call('Page.reload');await waitFor("document.getElementById('progress')?.textContent.includes('1 / 20')");check(true,'reloading restores prior vote progress');
  console.log('Total '+passes);
 }finally{if(socket)socket.close();child.kill();server.closeAllConnections();await new Promise(r=>server.close(r));}
}
run().catch(e=>{console.error(e);process.exitCode=1;});
