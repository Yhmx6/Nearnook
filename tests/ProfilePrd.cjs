const fs = require('node:fs');
const path = require('node:path');
const assert = require('node:assert/strict');
const {pathToFileURL} = require('node:url');
const {spawn} = require('node:child_process');
const root = path.resolve(__dirname, '..');
const sleep = ms => new Promise(r => setTimeout(r, ms));
const check = (value, label) => { assert.ok(value, label); console.log('PASS: ' + label); };
const read = name => JSON.parse(fs.readFileSync(path.join(root,name),'utf8').replace(/^\uFEFF/,'').match(/<script id="project-data" type="application\/json">([\s\S]*?)<\/script>/)[1]);
async function run() {
 const data=read('WhaleChat-PRD.html'), old=read('build/g1-baseline-c01df735d22449bd9c297a874c382424/WhaleChat-PRD.html');
 const nodes=data.phases.flatMap(p=>p[3]), prior=old.phases.flatMap(p=>p[3]);
 check(new Set(nodes.map(n=>n[0])).size===nodes.length,'PRD node identities are unique');
 check(data.log.every(l=>nodes.some(n=>n[0]===l[3])),'historical log links resolve');
 check(data.nextSteps.every(s=>data.phases.some(p=>p[0]===s[0]&&p[3].some(n=>n[0]===s[1]))),'roadmap links resolve');
 check(prior.every(n=>nodes.some(x=>x[0]===n[0])),'all prior node IDs remain');
 check(old.log.every(l=>data.log.some(x=>JSON.stringify(x)===JSON.stringify(l))),'all previous logs remain unchanged');
 check(prior.filter(n=>n[0]!=='growth-foundation').every(n=>nodes.find(x=>x[0]===n[0])[2]===n[2]),'only G1 acceptance state changes');
 check(data.version==='0.25-g1'&&data.growthPlan.status==='g1-accepted','runtime and plan report the G1 delivery');
 const growth=data.phases.find(p=>p[0]==='growth')[3];
 check(growth.length===7&&growth[0][2]==='done'&&growth.slice(1).every(n=>n[2]==='todo'),'G1 accepted and G2 through G7 remain pending');
 check(nodes.find(n=>n[0]==='scene-experience')[2]==='todo','scene module remains deferred');
 const profile=fs.mkdtempSync(path.join(root,'build/g1-prd-browser-'));
 const child=spawn('C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe',['--headless','--disable-gpu','--no-first-run','--remote-debugging-port=0','--user-data-dir='+profile,pathToFileURL(path.join(root,'WhaleChat-PRD.html')).href],{windowsHide:true,stdio:'ignore'});
 let socket,timer;
 try {
  const file=path.join(profile,'DevToolsActivePort');
  for(let i=0;!fs.existsSync(file)&&i<100;i++)await sleep(100);
  const port=fs.readFileSync(file,'utf8').split('\n')[0];
  const pages=await(await fetch('http://127.0.0.1:'+port+'/json/list')).json();
  socket=new WebSocket(pages.find(p=>p.type==='page').webSocketDebuggerUrl);
  await new Promise((resolve,reject)=>{socket.onopen=resolve;socket.onerror=reject;});
  let serial=0;const pending=new Map(),errors=[];
  socket.onmessage=e=>{const m=JSON.parse(e.data);if(m.method==='Runtime.exceptionThrown')errors.push(m.params);if(m.id){const p=pending.get(m.id);pending.delete(m.id);m.error?p.reject(Error(m.error.message)):p.resolve(m.result);}};
  const call=(method,params={})=>new Promise((resolve,reject)=>{const id=++serial;pending.set(id,{resolve,reject});socket.send(JSON.stringify({id,method,params}));});
  const evaluate=async expression=>{const r=await call('Runtime.evaluate',{expression,returnByValue:true,awaitPromise:true});if(r.exceptionDetails)throw Error(r.exceptionDetails.text);return r.result.value;};
  timer=setTimeout(()=>child.kill(),25000);await call('Runtime.enable');
  for(const hash of ['#overview','#changes','#roadmap/life/agency-loop','#roadmap/life/scene-experience','#roadmap/growth',...growth.map(n=>'#roadmap/growth/'+n[0])]){
   await evaluate('location.hash='+JSON.stringify(hash));await sleep(120);
   const body=await evaluate("document.getElementById('main').innerText");
   check(body.length>100&&(hash.endsWith('/growth-foundation')?body.includes('G1 已验收'):true),'browser renders '+hash);
  }
  for(const width of [440,1060]){
   await call('Emulation.setDeviceMetricsOverride',{width,height:1000,deviceScaleFactor:1,mobile:width===440});
   await evaluate("location.hash='#roadmap/growth/growth-foundation'");await sleep(120);
   check(await evaluate('document.documentElement.scrollWidth<='+width),'G1 PRD fits '+width);
   const shot=await call('Page.captureScreenshot',{format:'png'});
   fs.writeFileSync(path.join(root,'build/G1-prd-'+width+'.png'),Buffer.from(shot.data,'base64'));
  }
  check(errors.length===0,'PRD has no JavaScript errors');
 }finally{clearTimeout(timer);if(socket)socket.close();child.kill();}
}
run().catch(e=>{console.error(e);process.exitCode=1;});
