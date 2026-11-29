const [port]=process.argv.slice(2);
const pause=ms=>new Promise(r=>setTimeout(r,ms));
const deadline=setTimeout(()=>{console.error('Lifecycle CDP timeout');process.exit(1)},6500);
async function until(fn){for(let i=0;i<100;i++){const v=await fn();if(v)return v;await pause(30)}throw Error('Lifecycle UI readiness timed out')}
(async()=>{
 const target=await until(async()=>{try{return (await(await fetch(`http://127.0.0.1:${port}/json/list`)).json()).find(t=>t.url==='https://ui.whalechat.test/index.html')}catch{return null}});
 const ws=new WebSocket(target.webSocketDebuggerUrl);await new Promise((r,j)=>{ws.onopen=r;ws.onerror=j});let id=0;const jobs=new Map();
 ws.onmessage=({data})=>{const m=JSON.parse(data);if(jobs.has(m.id)){jobs.get(m.id)(m);jobs.delete(m.id)}};
 const ev=async expression=>{const msg=await new Promise(r=>{jobs.set(++id,r);ws.send(JSON.stringify({id,method:'Runtime.evaluate',params:{expression,returnByValue:true}}))});if(msg.error||msg.result.exceptionDetails)throw Error(JSON.stringify(msg));return msg.result.result.value};
 try{
  await until(()=>ev('Boolean(window.WhaleWorkbench?.ready)'));
  await ev("WhaleWorkbench.run({action:'desk',value:'role'})");
  await until(()=>ev("Boolean(document.querySelector('.desk-tabs button[data-section=role].active'))"));
  await ev("WhaleWorkbench.run({action:'gallery',value:''})");
  await until(()=>ev("Boolean(document.querySelector('#effectsGalleryDialog iframe')?.contentWindow.WhaleGallery)"));
  console.log('PASS host-confirmed embedded role and loaded in-window gallery');
 }finally{ws.close()}
})().then(()=>clearTimeout(deadline)).catch(e=>{console.error(e);clearTimeout(deadline);process.exit(1)});
