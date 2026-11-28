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
 const release=process.argv.includes('--real-photos')?['RealPhotos','growth-photo-batches',12,'0.36-real-photos','build/real-scenes-baseline/WhaleChat-PRD.html']:
  process.argv.includes('--reference')?['Reference','growth-photo-reference',11,'0.35-reference','build/photo-reference-baseline/WhaleChat-PRD.html']:
  process.argv.includes('--mixed')?['Mixed','growth-mixed',10,'0.34-mixed','build/mixed-baseline/WhaleChat-PRD.html']:
  process.argv.includes('--dissent')?['Dissent','growth-dissent',9,'0.33-dissent','build/disagreement-baseline/WhaleChat-PRD.html']:
  process.argv.includes('--natural')?['Natural','growth-natural',8,'0.32-natural','build/natural-baseline/WhaleChat-PRD.html']:
  process.argv.includes('--g7')?['G7','growth-acceptance',7,'0.31-g7','build/g7-baseline/WhaleChat-PRD.html']:
  process.argv.includes('--g6')?['G6','growth-visuals',6,'0.30-g6','build/g6-baseline/WhaleChat-PRD.html']:
  process.argv.includes('--g5')?['G5','growth-practice',5,'0.29-g5','build/g5-baseline/WhaleChat-PRD.html']:
  process.argv.includes('--g4')?['G4','growth-revisions',4,'0.28-g4','build/g4-baseline/WhaleChat-PRD.html']:
  ['G3','growth-semantics',3,'0.27-g3','build/g3-prd-baseline.html'];
 const [stage,focus,accepted,version,baseline]=release;
 const data=read('WhaleChat-PRD.html'), old=read(baseline);
 const nodes=data.phases.flatMap(p=>p[3]), prior=old.phases.flatMap(p=>p[3]);
 check(new Set(nodes.map(n=>n[0])).size===nodes.length,'PRD node identities are unique');
 check(data.log.every(l=>nodes.some(n=>n[0]===l[3])),'historical log links resolve');
 check(data.nextSteps.every(s=>data.phases.some(p=>p[0]===s[0]&&p[3].some(n=>n[0]===s[1]))),'roadmap links resolve');
 check(prior.every(n=>nodes.some(x=>x[0]===n[0])),'all prior node IDs remain');
 check(old.log.every(l=>data.log.some(x=>JSON.stringify(x)===JSON.stringify(l))),'all previous logs remain unchanged');
 check(prior.filter(n=>n[0]!==focus).every(n=>nodes.find(x=>x[0]===n[0])[2]===n[2]),'only '+stage+' acceptance state changes');
 check(data.version===version&&data.growthPlan.status===stage.toLowerCase()+'-accepted','runtime and plan report the '+stage+' delivery');
 const growth=data.phases.find(p=>p[0]==='growth')[3];
 check(growth.length===(stage==='RealPhotos'?12:stage==='Reference'?11:stage==='Mixed'?10:stage==='Dissent'?9:stage==='Natural'?8:7)&&growth.slice(0,accepted).every(n=>n[2]==='done')&&growth.slice(accepted).every(n=>n[2]==='todo'),'roadmap matches delivered stages');
 check(nodes.find(n=>n[0]==='scene-experience')[2]==='todo','scene module remains deferred');
 const profile=fs.mkdtempSync(path.join(root,'build/'+stage.toLowerCase()+'-prd-browser-'));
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
   check(body.length>100&&(!hash.endsWith('/'+focus)||body.includes((stage==='RealPhotos'?'跨批实景照片':stage==='Reference'?'多轮照片指代':stage==='Mixed'?'混合意图':stage==='Dissent'?'分歧与拒绝':stage==='Natural'?'自然对话中的成长':stage)+' 已验收')),'browser renders '+hash);
  }
  for(const width of [440,1060]){
   await call('Emulation.setDeviceMetricsOverride',{width,height:1000,deviceScaleFactor:1,mobile:width===440});
   await evaluate('location.hash='+JSON.stringify('#roadmap/growth/'+focus));await sleep(120);
   check(await evaluate('document.documentElement.scrollWidth<='+width),stage+' PRD fits '+width);
   const shot=await call('Page.captureScreenshot',{format:'png'});
   fs.writeFileSync(path.join(root,'build/'+stage+'-prd-'+width+'.png'),Buffer.from(shot.data,'base64'));
  }
  check(errors.length===0,'PRD has no JavaScript errors');
 }finally{clearTimeout(timer);if(socket)socket.close();child.kill();}
}
run().catch(e=>{console.error(e);process.exitCode=1;});
