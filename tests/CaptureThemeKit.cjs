/* Run with Node 22+: node tests/CaptureThemeKit.cjs
   This standalone gallery needs no WhaleChat process, model key, or conversation store. */
const assert = require('node:assert/strict');
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');
const {pathToFileURL} = require('node:url');
const {spawn} = require('node:child_process');
const {once} = require('node:events');
const root = path.resolve(__dirname,'..');
const output = path.join(root,'build','v27-kit');
const delay = ms => new Promise(resolve=>setTimeout(resolve,ms));
const ratio = 1.5;
const width = 1320;

async function until(read,label) {
  const deadline=Date.now()+30000;
  do {
    const value=await read();
    if(value) return value;
    await delay(80);
  } while(Date.now()<deadline);
  throw Error('等待超时 · '+label);
}
function chromium() {
  const candidates=[process.env.CHROMIUM_PATH];
  const folders=[process.env.ProgramFiles,process.env['ProgramFiles(x86)']].filter(Boolean);
  for(const executable of ['Microsoft/Edge/Application/msedge.exe','Google/Chrome/Application/chrome.exe']) {
    candidates.push(...folders.map(base=>path.join(base,executable)));
  }
  const found=candidates.find(item=>item && fs.existsSync(item));
  if(!found) throw Error('未找到浏览器。可用 CHROMIUM_PATH 指向本机 Chromium 程序。');
  return found;
}
async function connect(target) {
  const socket=new WebSocket(target.webSocketDebuggerUrl);
  await new Promise((resolve,reject)=>{socket.onopen=resolve;socket.onerror=reject;});
  const pending=new Map(),errors=[];
  let id=0;
  socket.onmessage=({data})=>{
    const message=JSON.parse(data);
    if(message.method==='Runtime.consoleAPICalled' && ['error','assert'].includes(message.params.type)) errors.push(message.params.args.map(a=>a.value ?? a.description).join(' '));
    if(message.method==='Runtime.exceptionThrown') errors.push(message.params.exceptionDetails.exception?.description || message.params.exceptionDetails.text);
    if(message.method==='Log.entryAdded' && message.params.entry.level==='error') errors.push(message.params.entry.text);
    const entry=pending.get(message.id);
    if(!entry) return;
    pending.delete(message.id);
    clearTimeout(entry.timer);
    if(message.error) entry.reject(Error(message.error.message)); else entry.resolve(message.result);
  };
  function call(method,params={}) {
    return new Promise((resolve,reject)=>{
      const serial=++id;
      const timer=setTimeout(()=>{pending.delete(serial);reject(Error('CDP 超时 · '+method));},method==='Page.captureScreenshot'?90000:45000);
      pending.set(serial,{resolve,reject,timer});
      socket.send(JSON.stringify({id:serial,method,params}));
    });
  }
  async function evaluate(expression) {
    const result=await call('Runtime.evaluate',{expression,returnByValue:true,awaitPromise:true});
    if(result.exceptionDetails) throw Error(result.exceptionDetails.exception?.description || result.exceptionDetails.text);
    return result.result.value;
  }
  return {socket,call,evaluate,errors};
}

// Measure the composite beneath the glyphs. Computed background-color alone
// misses the moving scene, the filter, translucent ancestors and gradients.
function textSamples() {
  const samples=[];
  const walker=document.createTreeWalker(document.body,NodeFilter.SHOW_TEXT);
  function add(el,rect,caption,style) {
    if(el.closest('script,style,svg,[hidden],:disabled') || !el.checkVisibility() ||
       rect.width<1 || rect.height<1 || rect.bottom<=0 || rect.top>=innerHeight) return;
    const middle=document.elementFromPoint(rect.left+rect.width/2,rect.top+rect.height/2);
    if(middle && !el.contains(middle) && !middle.contains(el)) return;
    const size=parseFloat(style.fontSize), large=size>=24 || (size>=18.67 && Number(style.fontWeight)>=700);
    samples.push({text:caption.slice(0,36),color:style.color,limit:large?3:4.5,
      x:rect.x,y:rect.y,w:rect.width,h:rect.height});
  }
  let n;
  while(n=walker.nextNode()) {
    if(!n.textContent.trim()) continue;
    const el=n.parentElement;
    if(!el || el.closest('option,script,style,svg')) continue;
    const range=document.createRange();
    range.selectNodeContents(n);
    for(const rect of range.getClientRects()) add(el,rect,n.textContent.trim(),getComputedStyle(el));
  }
  for(const el of document.querySelectorAll('input.wc-field,textarea,select.wc-field')) {
    const rect=el.getBoundingClientRect(),style=getComputedStyle(el);
    const label=el.selectedOptions?.[0]?.textContent || el.value || el.placeholder;
    const pad=parseFloat(style.paddingLeft);
    const w=Math.min(rect.width-2*pad,Math.max(5,label.length*parseFloat(style.fontSize)));
    const textStyle=!el.value && el.placeholder?getComputedStyle(el,'::placeholder'):style;
    add(el,new DOMRect(rect.left+pad,rect.top+5,w,rect.height-10),label,textStyle);
  }
  return samples;
}
async function pixels(base64) {
  const img=new Image();
  img.src='data:image/png;base64,'+base64;
  await img.decode();
  const canvas=new OffscreenCanvas(img.width,img.height),ctx=canvas.getContext('2d');
  ctx.drawImage(img,0,0);
  return ctx.getImageData(0,0,img.width,img.height);
}
async function scoreText(png,samples) {
  const image=await pixels(png), scale=image.width/innerWidth;
  const linear=v=>(v/=255)<=.04045?v/12.92:((v+.055)/1.055)**2.4;
  const lum=(r,g,b)=>.2126*linear(r)+.7152*linear(g)+.0722*linear(b);
  let minimum=Infinity; const failures=[];
  for(const item of samples) {
    const fg=lum(...item.color.match(/[\d.]+/g).slice(0,3).map(Number));
    let worst=Infinity;
    for(let y=item.y+2;y<item.y+item.h-1;y+=2) for(let x=item.x+1;x<item.x+item.w;x+=2) {
      const ix=Math.floor(x*scale),iy=Math.floor(y*scale);
      if(ix<0||iy<0||ix>=image.width||iy>=image.height) continue;
      const i=4*(iy*image.width+ix), bg=lum(image.data[i],image.data[i+1],image.data[i+2]);
      worst=Math.min(worst,(Math.max(bg,fg)+.05)/(Math.min(bg,fg)+.05));
    }
    if(worst<item.limit) failures.push({text:item.text,ink:item.color,ratio:+worst.toFixed(2),x:Math.round(item.x),y:Math.round(item.y)});
    minimum=Math.min(minimum,worst);
  }
  return {runs:samples.length,minimum:+minimum.toFixed(2),failures};
}
// Bound individual compositor readbacks for full-height photographic plates.
async function captureFrame(call,evaluate) {
  const [x,y,width,height]=await evaluate('[scrollX,scrollY,innerWidth,innerHeight]');
  await evaluate('window.wcCapture=new OffscreenCanvas('+Math.round(width*ratio)+','+Math.round(height*ratio)+')');
  try {
    for(let top=0;top<height;top+=400){
      const h=Math.min(400,height-top);
      const {data}=await call('Page.captureScreenshot',{format:'png',fromSurface:true,captureBeyondViewport:false,
        clip:{x,y:y+top,width,height:h,scale:1}});
      await evaluate('(async()=>{const i=new Image();i.src="data:image/png;base64,'+data+'";await i.decode();wcCapture.getContext("2d").drawImage(i,0,'+Math.round(top*ratio)+')})()');
    }
    const length=await evaluate('(async()=>{const blob=await wcCapture.convertToBlob();const r=new FileReader();const done=new Promise(resolve=>r.onload=resolve);r.readAsDataURL(blob);await done;window.wcEncoded=r.result.split(",")[1];return wcEncoded.length})()');
    let data='';
    for(let i=0;i<length;i+=524288)data+=await evaluate('wcEncoded.slice('+i+','+(i+524288)+')');
    return {data};
  } finally {await evaluate('delete window.wcEncoded;delete window.wcCapture');}
}
async function auditText(call,evaluate) {
  const samples=await evaluate('('+textSamples.toString()+')()');
  await evaluate(`(()=>{
    const s=document.createElement('style');s.id='wc-audit';
    s.textContent='*,:is(input,textarea)::placeholder { -webkit-text-fill-color:transparent!important; text-shadow:none!important; caret-color:transparent!important }';
    document.head.append(s);
  })()`);
  try {
    await call('Page.bringToFront');
    const {data}=await captureFrame(call,evaluate);
    const result=await evaluate('(()=>{'+pixels.toString()+';return ('+scoreText.toString()+')('+JSON.stringify(data)+','+JSON.stringify(samples)+')})()');
    if(result.failures.length) console.log('  对比度待调整',JSON.stringify(result.failures.slice(0,12)));
    return result;
  } finally { await evaluate('document.querySelector("#wc-audit").remove()'); }
}
async function checkLens(call,evaluate,videoSource=false) {
  // Straight monochrome lines are an optical target. Zero ONLY displacement
  // scales in the control image: identical frosting, lighting, tint and layout.
  await evaluate(`(()=>{
    const target=document.createElement('div'); target.id='wc-test-target';
    target.style.cssText='position:fixed;z-index:999;left:20px;top:100px;width:220px;height:128px;background:repeating-linear-gradient(90deg,#222 0 5px,#eee 5px 10px)';
    const lens=document.createElement('div'); lens.dataset.wcGlass='lens'; lens.id='wc-test-lens';
    lens.style.cssText='position:absolute;inset:12px 16px;border-radius:26px;backdrop-filter:var(--wc-optics)';
    target.append(lens);document.body.append(target);
  })()`);
  if(videoSource) await evaluate(`(async()=>{
    const sample=document.createElement('video');sample.muted=true;sample.playsInline=true;
    sample.style.cssText='position:absolute;inset:0;width:100%;height:100%;object-fit:fill';
    const ready=new Promise((resolve,reject)=>{sample.onloadeddata=resolve;sample.onerror=reject;});
    sample.src=document.querySelector('#shellScene video').currentSrc;
    document.querySelector('#wc-test-target').prepend(sample);await ready;
  })()`);
  await evaluate('WhaleOptics.ready()');
  const shot=async()=>(await call('Page.captureScreenshot',{format:'png',clip:{x:36,y:112,width:188,height:104,scale:1}})).data;
  try {
    const bent=await shot();
    await evaluate(`(()=>{
      const id=document.querySelector('#wc-test-lens').style.getPropertyValue('--wc-optics').match(/wc-optic-[0-9]+/)[0];
      for(const map of document.getElementById(id).querySelectorAll('feDisplacementMap')) {
        map.dataset.scale=map.getAttribute('scale');map.setAttribute('scale','0');
      }
    })()`);
    const flat=await shot();
    const measure=async(a,b)=>{
      const A=await pixels(a),B=await pixels(b),k=A.width/188;
      let bentCount=0,centreCount=0,rimCount=0,centreDelta=0,fringe=0;
      for(let y=Math.ceil(28*k);y<A.height-28*k;y++) for(let x=2;x<A.width-2;x++) {
        const i=4*(y*A.width+x),d=Math.abs(A.data[i]-B.data[i]);
        if(x<16*k || x>A.width-16*k) {
          rimCount++; if(d>12)bentCount++;
          if(Math.abs(A.data[i]-A.data[i+2])>8)fringe++;
        } else if(x>56*k && x<A.width-56*k && Math.abs((y+.5)/k-52)<1.5) {centreCount++;centreDelta+=d;}
      }
      return {rimChanged:bentCount/rimCount,chromaticRim:fringe/rimCount,centreDelta:centreDelta/centreCount};
    };
    const result=await evaluate('(()=>{'+pixels.toString()+';return ('+measure.toString()+')('+JSON.stringify(bent)+','+JSON.stringify(flat)+')})()');
    assert.ok(result.rimChanged>.12 && result.chromaticRim>.03 && result.centreDelta<2,'光学靶像素 '+JSON.stringify(result));
    return result;
  } finally {
    await evaluate("document.querySelectorAll('feDisplacementMap[data-scale]').forEach(m=>{m.setAttribute('scale',m.dataset.scale);delete m.dataset.scale}); document.querySelector('#wc-test-target').remove()");
  }
}


async function checkMeniscusMaps() {
  // Inspect the decoded production maps of every visible glass component.
  // Gradients are in CSS pixels of displacement, independent of map density.
  const entries=new Map(), groups={}; let members=0, profiles=0, worstCurvature=0;
  for(const el of document.querySelectorAll('[data-wc-glass]')) {
    if(!el.offsetWidth) continue;
    const id=el.style.getPropertyValue('--wc-optics').match(/wc-optic-[0-9]+/)?.[0];
    if(!id) throw Error('未挂载的玻璃 '+el.className);
    const preset=el.dataset.wcGlass;
    groups[preset]=(groups[preset] || 0)+1; members++;
    if(entries.has(id)) continue;
    const filter=document.getElementById(id),blur=filter.querySelector('feGaussianBlur');
    const maps=[...filter.querySelectorAll('feDisplacementMap')];
    const frost={stage:9.5,card:6.5,lens:1.2,droplet:3,pill:3}[preset];
    if(!blur || +blur.getAttribute('stdDeviation')!==frost || maps.length!==3 ||
       !maps.every(map=>map.getAttribute('in')===blur.getAttribute('result')) ||
       filter.querySelector('feBlend,feComposite:not([operator="arithmetic"])')) throw Error('光路分叉 '+id);
    const w=+filter.getAttribute('width'),h=+filter.getAttribute('height');
    const img=new Image();img.src=filter.querySelector('feImage').getAttribute('href'); await img.decode();
    const canvas=new OffscreenCanvas(img.width,img.height),ctx=canvas.getContext('2d');
    ctx.drawImage(img,0,0);const image=ctx.getImageData(0,0,img.width,img.height);
    entries.set(id,preset);
    const scale=+maps[1].getAttribute('scale');
    for(const face of ['left','right','top','bottom']) {
      const side=face==='left'||face==='right',range=side?w:h;
      if(range<42 || Math.min(w,h)<42) continue;
      const end=Math.min(20,Math.floor(range/2)-1);
      const offsets=[];
      for(let d=10;d<=end;d++) {
        const x=side?(face==='left'?d:w-d):w/2, y=side?h/2:(face==='top'?d:h-d);
        const i=4*(Math.floor(y*img.height/h)*img.width+Math.floor(x*img.width/w));
        offsets.push((image.data[i+(side?0:1)]/255-.5)*scale);
      }
      for(let n=1;n<offsets.length-1;n++) {
        const d2=Math.abs(offsets[n+1]-2*offsets[n]+offsets[n-1]);
        worstCurvature=Math.max(worstCurvature,d2);
        if(d2>1.05) throw Error('位移贴图内框 '+id+' '+face+' '+(n+10)+'px '+d2);
      }
      profiles++;
    }
  }
  return {members,uniqueMaps:entries.size,groups,edgeProfiles:profiles,worstSecondDifference:worstCurvature};
}
async function checkBridgeGradients(call,evaluate) {
  // An oblique white rail gives a measurable centreline under a uniformly
  // blurred surface. Measure both direction AND width across the old join.
  const curves={};
  try {
    for(const [preset,radius] of [['stage',34],['card',44],['lens',999]]) {
      await evaluate(`(()=>{
        document.querySelector('#wc-bridge-test')?.remove();
        const target=document.createElement('div');
        target.id='wc-bridge-test';
        target.style.cssText='position:fixed;left:20px;top:100px;z-index:9999;width:220px;height:152px;background:#202020';
        const c=document.createElement('canvas');c.width=440;c.height=304;c.style.cssText='position:absolute;width:220px;height:152px';
        const ctx=c.getContext('2d');ctx.scale(2,2);ctx.beginPath();ctx.moveTo(0,39);ctx.lineTo(220,116);ctx.strokeStyle='#eee';ctx.lineWidth=6;ctx.stroke();
        const lens=document.createElement('div');lens.dataset.wcGlass=${JSON.stringify(preset)};
        lens.style.cssText='position:absolute;inset:12px 16px;border-radius:${radius}px;backdrop-filter:var(--wc-optics)';
        target.append(c,lens);document.body.append(target);
      })()`);
      await evaluate('WhaleOptics.ready()');
      const {data}=await call('Page.captureScreenshot',{format:'png',clip:{x:36,y:112,width:188,height:128,scale:1}});
      const measure=async png=>{
        const im=await pixels(png),k=im.width/188;
        let worstTurn=0,worstWidthStep=0,maxBend=0;
        for(const right of [false,true]) {
          const track=[];
          for(let d=10;d<=23;d++) {
            const x=Math.floor((right?188-d:d)*k), mid=32.6+.35*(x+.5)/k;
            let sum=0,first=0,second=0;
            for(let y=Math.ceil((mid-28)*k);y<(mid+28)*k;y++) {
              const weight=Math.max(0,im.data[4*(y*im.width+x)+1]-32);
              const offset=(y+.5)/k-mid;
              sum+=weight;first+=weight*offset;second+=weight*offset*offset;
            }
            if(sum<100) throw Error('轨道信号不足');
            const bend=first/sum;
            track.push({bend,width:Math.sqrt(Math.max(0,second/sum-bend*bend))});
            maxBend=Math.max(maxBend,Math.abs(bend));
          }
          for(let i=2;i<track.length-2;i++) {
            worstTurn=Math.max(worstTurn,Math.abs(track[i+2].bend-2*track[i].bend+track[i-2].bend)/4);
            worstWidthStep=Math.max(worstWidthStep,Math.abs(track[i+1].width-track[i].width));
          }
        }
        return {worstTurn,worstWidthStep,maxBend};
      };
      const result=await evaluate('(()=>{'+pixels.toString()+';return ('+measure.toString()+')('+JSON.stringify(data)+')})()');
      assert.ok(result.worstTurn<.5 && result.worstWidthStep<1 && result.maxBend>.45,
        preset+' 轨道中心线/线宽在 15px 附近异常 '+JSON.stringify(result));
      curves[preset]=result;
    }
  } finally {await evaluate("document.querySelector('#wc-bridge-test')?.remove()");}
  return curves;
}


function photoMotion(){
  const name=WhaleLiving.phase;
  const patches={day:[[.74,.76],[.14,.54],[.57,.38]],night:[[.641,.62],[.93,.4],[.38,.472]],
    dusk:[[.30,.68],[.10,.86],[.72,.45]],dawn:[[.52,.827],[.16,.646],[.76,.66]]}[name];
  const c=WhaleLiving.frame(0),gl=c.getContext('webgl2');
  const read=([x,y])=>{
    const bytes=new Uint8Array(16*16*4);
    if(gl)gl.readPixels(Math.floor(c.width*x),c.height-Math.floor(c.height*y)-16,16,16,gl.RGBA,gl.UNSIGNED_BYTE,bytes);
    else bytes.set(c.getContext('2d').getImageData(Math.floor(c.width*x),Math.floor(c.height*y),16,16).data);
    return bytes;
  };
  const first=patches.map(read);WhaleLiving.frame(1.8);
  const deltas=patches.map((p,i)=>read(p).reduce((sum,v,j)=>sum+Math.abs(v-first[i][j]),0));
  return {mode:document.querySelector('#shellScene').dataset.mode,fluid:deltas[0],land:deltas[1],ridge:deltas[2]};
}
async function syntheticMovie(){
  const canvas=document.createElement('canvas');canvas.width=192;canvas.height=108;
  const brush=canvas.getContext('2d');brush.fillStyle='#376b93';brush.fillRect(0,0,192,108);
  for(let x=0;x<192;x+=8){brush.fillStyle='#eee';brush.fillRect(x,0,4,108);brush.fillStyle='#222';brush.fillRect(x+4,0,4,108);}
  const stream=canvas.captureStream(15),rec=new MediaRecorder(stream,{mimeType:'video/webm;codecs=vp8'}),chunks=[];
  rec.ondataavailable=e=>chunks.push(e.data);const stopped=new Promise(resolve=>rec.onstop=resolve);rec.start();
  for(let i=0;i<9;i++){brush.fillStyle=i%2?'#39738c':'#81a8bb';brush.fillRect(i*18,82,35,26);await new Promise(r=>setTimeout(r,75));}
  rec.stop();await stopped;stream.getTracks().forEach(t=>t.stop());
  const blob=new Blob(chunks,{type:'video/webm'}),dt=new DataTransfer();
  dt.items.add(new File([blob],'海面测试.webm',{type:blob.type}));
  document.dispatchEvent(new DragEvent('drop',{dataTransfer:dt,bubbles:true,cancelable:true}));
  const reader=new FileReader();
  return new Promise(resolve=>{reader.onload=()=>resolve(reader.result.split(',')[1]);reader.readAsDataURL(blob);});
}

async function main() {
  const exe=chromium();
  const profile=fs.mkdtempSync(path.join(os.tmpdir(),'whalechat-theme-kit-'));
  fs.mkdirSync(output,{recursive:true});
  const browser=spawn(exe,['--headless=new','--inprivate','--disable-sync','--no-first-run','--no-default-browser-check','--disable-extensions',
    '--disable-background-networking','--disable-renderer-backgrounding','--disable-backgrounding-occluded-windows','--disable-background-timer-throttling','--hide-scrollbars','--remote-debugging-port=0',
    '--user-data-dir='+profile,'about:blank'],{windowsHide:true,stdio:'ignore'});
  const closed=once(browser,'exit');
  let session,site;
  const videoDirectory=path.join(profile,"sample-videos"); fs.mkdirSync(videoDirectory);
  try {
    const portFile=path.join(profile,'DevToolsActivePort');
    const port=await until(()=>fs.existsSync(portFile) && fs.readFileSync(portFile,'utf8').split(/\r?\n/)[0],'浏览器端口');
    const target=await until(async()=>{const tabs=await (await fetch('http://127.0.0.1:'+port+'/json/list')).json();return tabs.find(t=>t.type==='page' && t.url==='about:blank');},'画廊标签');
    const [debugPort,browserPath]=fs.readFileSync(portFile,'utf8').trim().split(/\r?\n/);
    const diagnostics=await connect({webSocketDebuggerUrl:'ws://127.0.0.1:'+debugPort+browserPath});
    let renderer;
    try {
      const {gpu}=await diagnostics.call('SystemInfo.getInfo');
      renderer={compositing:gpu.featureStatus.gpu_compositing,renderer:gpu.auxAttributes.glRenderer,
        device:gpu.devices[0]?.deviceString};
    } finally { diagnostics.socket.close(); }
    session=await connect(target);
    const {call,evaluate,errors}=session;
    const size=(w,h)=>call('Emulation.setDeviceMetricsOverride',{width:w,height:h,deviceScaleFactor:ratio,mobile:false});
    await call('Runtime.enable'); await call('Log.enable'); await call('Page.enable'); await size(width,950);
    const {serve}=await import('../tools/preview-wallpapers.mjs');site=await serve(undefined,videoDirectory);
    const navigate=async()=>{await call('Page.navigate',{url:site.url});await until(()=>evaluate('document.readyState==="complete" && !!window.WhaleLiving'), '实景画廊');await evaluate('WhaleLiving.ready()');};
    await navigate();
    assert.equal(await evaluate("document.querySelector('#shellScene').dataset.mode"),'webgl2');
    const faces=await evaluate(`(async()=>{
      const roles=['400 16px "Whale Sarasa"','600 16px "Whale Sarasa"','16px "Whale WenKai"','16px "Whale Lora"'];
      const loaded=await Promise.all(roles.map(role=>document.fonts.load(role)));
      await document.fonts.ready;
      await document.querySelector('.wc-card--media img').decode();
      return loaded.map(list=>list.length>0 && list.every(face=>face.status==='loaded'));
    })()`);
    assert.deepEqual(faces,[true,true,true,true]);
    const click=selector=>evaluate('document.querySelector('+JSON.stringify(selector)+').click()');
    async function scene(n,name) {
      await click('#phase button:nth-child('+n+')');
      await until(()=>evaluate('document.documentElement.dataset.sceneTone==='+JSON.stringify(name)),'四时切换 '+name);
      await evaluate('WhaleLiving.ready()');
    }
    const layouts={},photographs={};
    for(const [n,name] of [[2,'night'],[3,'dawn'],[4,'dusk'],[1,'day']]) {
      await scene(n,name);
      photographs[name]=await evaluate("("+photoMotion.toString()+")()");
      const p=photographs[name];assert.ok(p.mode==="webgl2" && p.fluid>0 && !p.land && !p.ridge,name+JSON.stringify(p));
      layouts[name]=[];
      for(const w of [360,390,768,width]) {
        await size(w,960);
        assert.ok(await evaluate('document.documentElement.scrollWidth<=innerWidth'),'页面横向溢出 '+w);
        const clipped=await evaluate(`[...document.querySelectorAll('button,.wc-bubble,.wc-prose,.wc-topbar-sub,.wc-pill')]
          .filter(el=>el.offsetWidth && el.scrollWidth>el.clientWidth+1)
          .map(el=>el.textContent.trim() || el.getAttribute('aria-label'))`);
        assert.deepEqual(clipped,[],'组件文字溢出 '+name+' '+w);
        layouts[name].push(w);
      }
    }
    const movie=await evaluate('('+syntheticMovie.toString()+')()');
    const inVideo=()=>evaluate("document.querySelector('#shellScene').dataset.mode==='video'");
    await until(inVideo,'本地拖入 WebM');
    await until(()=>evaluate("document.querySelector('#shellScene video').currentTime>0"),'原生视频播放');
    await evaluate('WhaleOptics.ready()');
    assert.ok(await evaluate("document.querySelector('.specimen-lens').dataset.wcOptical==='ready' && document.querySelector('#shellScene video').videoWidth===192"));
    await evaluate("Object.defineProperty(document,'hidden',{configurable:true,value:true});document.dispatchEvent(new Event('visibilitychange'))");
    assert.ok(await evaluate("document.querySelector('#shellScene video').paused"));
    await evaluate("delete document.hidden;document.dispatchEvent(new Event('visibilitychange'))");
    await call('Emulation.setEmulatedMedia',{features:[{name:'prefers-reduced-motion',value:'reduce'}]});
    await until(()=>evaluate("document.querySelector('#shellScene video').paused"),'减少动效暂停视频');
    const videoLens=await checkLens(call,evaluate,true);
    await evaluate('WhaleLiving.restore()');
    fs.writeFileSync(path.join(videoDirectory,'coast-day.webm'),Buffer.from(movie,'base64'));
    await navigate();await until(inVideo,'同名 WebM 自动接入');
    fs.unlinkSync(path.join(videoDirectory,'coast-day.webm'));
    await call('Emulation.setEmulatedMedia',{features:[]});
    const disableGL=await call('Page.addScriptToEvaluateOnNewDocument',{source:"const original=HTMLCanvasElement.prototype.getContext;HTMLCanvasElement.prototype.getContext=function(type,...args){return type==='webgl2'?null:original.call(this,type,...args)};"});
    await navigate();
    const fallback=await evaluate('('+photoMotion.toString()+')()');
    assert.ok(fallback.mode==='canvas2d' && fallback.fluid>0 && !fallback.land && !fallback.ridge,JSON.stringify(fallback));
    await call('Page.removeScriptToEvaluateOnNewDocument',{identifier:disableGL.identifier});await navigate();
    await evaluate("document.querySelector('[data-quiet]').focus()");
    for(const type of ['keyDown','keyUp']) await call('Input.dispatchKeyEvent',{type,key:' ',code:'Space',windowsVirtualKeyCode:32});
    assert.equal(await evaluate("document.querySelector('[data-toggle=quiet]').getAttribute('aria-pressed')"),'true');
    await click('[data-toggle=quiet]');
    await click('[data-source=photo]');
    assert.ok(await evaluate("document.querySelector('dialog').open"));
    await click('#dialogAction');
    await click('[data-role-nav] button:nth-child(3)');
    assert.ok(await evaluate("document.querySelector('#roleDetail').textContent.includes('字段锁')"));
    await click('[data-role-nav] button:first-child');
    await click('#online'); assert.ok(await evaluate('document.getElementById("model").disabled'));
    await click('#online');
    const dimensions=await evaluate(`Object.fromEntries(['.wc-topbar','.wc-pill','.wc-switch'].map(s=>{
      const r=document.querySelector(s).getBoundingClientRect(); return [s,[r.width,r.height]]
    }))`);
    assert.equal(dimensions['.wc-topbar'][1],56);
    assert.equal(dimensions['.wc-pill'][1],22);
    assert.deepEqual(dimensions['.wc-switch'],[42,24]);
    const expectedRadii={'.sheet':28,'.wc-card':22,'.wc-composer':22,'.wc-bubble':22,
      '.wc-note-body blockquote':14,'.wc-card--media img':16,'.wc-topbar':24,'.wc-field':14,
      '.wc-segmented':999,'.wc-btn':999,'.wc-icon-btn':999,
      '.specimen-stage':34,'.specimen-card':44,'.specimen-lens':999};
    for(const [selector,radius] of Object.entries(expectedRadii)) {
      assert.equal(await evaluate('parseFloat(getComputedStyle(document.querySelector('+JSON.stringify(selector)+')).borderTopLeftRadius)'),radius,selector);
    }
    assert.equal(await evaluate("getComputedStyle(document.querySelector('.wc-segmented'),'::before').borderTopLeftRadius"),'999px');
    const settle=()=>evaluate('WhaleOptics.ready()');
    await settle();
    await evaluate("window.scrollTo(0,0)"); await settle();
    const point=await evaluate("(()=>{const r=document.querySelector('.specimen-lens').getBoundingClientRect();return {x:r.x+r.width/2,y:r.y+r.height/2}})()");
    await call('Input.dispatchMouseEvent',{type:'mouseMoved',...point});
    await until(()=>evaluate("document.querySelector('.specimen-lens').style.getPropertyValue('--wc-glint')!==''"),'镜片追光');
    await call('Input.dispatchMouseEvent',{type:'mouseMoved',x:0,y:0});
    await call('Emulation.setEmulatedMedia',{features:[{name:'prefers-reduced-motion',value:'reduce'}]});
    const lens=await checkLens(call,evaluate);
    const bridge=await checkBridgeGradients(call,evaluate);
    await settle(); const maps=await evaluate("("+checkMeniscusMaps.toString()+")()");
    await call('Emulation.setEmulatedMedia',{features:[{name:'prefers-reduced-transparency',value:'reduce'}]});
    await settle();
    assert.ok(await evaluate("matchMedia('(prefers-reduced-transparency:reduce)').matches && !document.querySelector('[data-wc-optical]') && getComputedStyle(document.querySelector('.wc-stage-sheet'),'::before').backdropFilter==='none'"));
    const freeze=()=>call('Emulation.setEmulatedMedia',{features:[{name:'prefers-reduced-motion',value:'reduce'}]});
    await freeze();
    await evaluate('WhaleLiving.hold(1.8)');
    await settle();
    const audits={};
    const files=[], images=new Map();
    async function capture(name,part,fullPalette=false) {
      console.log('实拍 '+name);
      await evaluate('document.querySelector("details").open='+fullPalette+'; document.activeElement.blur();');
      const height=await evaluate('Math.ceil(document.querySelector(".mast").offsetHeight+document.querySelector('+JSON.stringify(part)+').getBoundingClientRect().height+4)');
      await size(width,height);
      // Synchronize the photo and optics before capturing the same gallery region.
      await evaluate('WhaleLiving.ready()');
      await evaluate('window.scrollTo(0,document.querySelector('+JSON.stringify(part)+').getBoundingClientRect().top+scrollY-document.querySelector(".mast").offsetHeight)');
      await evaluate('new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(resolve)))');
      await delay(250);
      await settle();
      const missing=await evaluate("[...document.querySelectorAll('[data-wc-glass]')].filter(el=>el.offsetWidth && el.dataset.wcOptical!=='ready').map(el=>el.className)");
      assert.deepEqual(missing,[],'可见材质的位移贴图全部就绪');
      console.log('  检查底色 '+name);audits[name]=await auditText(call,evaluate);
      console.log('  拍摄画面 '+name);
      const last=await evaluate('document.querySelector('+JSON.stringify(part)+').lastElementChild.getBoundingClientRect().bottom');
      assert.ok(last<=height+1,'截图底部裁切 '+name);
      const png=Buffer.from((await captureFrame(call,evaluate)).data,'base64');
      const pixels=[png.readUInt32BE(16),png.readUInt32BE(20)];
      assert.equal(pixels[0],width*ratio);
      images.set(name,png);
      files.push({name,pixels});
    }
    await capture('01-kit-tokens-nav-controls-day.png','#upper',true);
    await capture('02-kit-cards-composer-console-day.png','#lower');

    // Re-render the same two cards at native close-up resolution.
    const crop=await evaluate(`(()=>{
      const boxes=['#photoSample','#noteSample'].map(s=>document.querySelector(s).getBoundingClientRect());
      const left=Math.floor(Math.min(...boxes.map(b=>b.left))-8),right=Math.ceil(Math.max(...boxes.map(b=>b.right))+8);
      const top=Math.floor(Math.min(...boxes.map(b=>b.top))-8),bottom=Math.ceil(Math.max(...boxes.map(b=>b.bottom))+8);
      return {x:scrollX+left,y:scrollY+top,width:right-left,height:bottom-top};
    })()`);
    const viewportHeight=await evaluate('innerHeight');
    await call('Emulation.setDeviceMetricsOverride',{width,height:viewportHeight,deviceScaleFactor:1980/crop.width,mobile:false});
    await settle();
    const detailName='04-closeup-note-and-photo.png';
    const detail=Buffer.from((await call('Page.captureScreenshot',{format:'png',fromSurface:true,captureBeyondViewport:false,clip:{...crop,scale:1}})).data,'base64');
    const detailSize=[detail.readUInt32BE(16),detail.readUInt32BE(20)];
    assert.ok(Math.abs(detailSize[0]-1980)<=1 && detailSize[1]>800,'高清双卡特写 '+detailSize);
    images.set(detailName,detail);await size(width,viewportHeight);
    await scene(2,'night');
    await capture('03-kit-night-coast-showcase.png','main');
    files.push({name:detailName,pixels:detailSize,clip:crop,deviceScaleFactor:1980/crop.width});
    for(const [i,tone] of [[1,'day'],[3,'dawn'],[4,'dusk'],[2,'night']]) {
      await scene(i,tone);

      console.log('检查 '+tone);
      const mist=await evaluate(`(()=>{
        const prop=(s,pseudo=null)=>getComputedStyle(document.querySelector(s),pseudo);
        return { inner:document.querySelectorAll('.wc-card--note .wc-paper-inlay,.wc-card--media .wc-paper-inlay').length,
          note:prop('.wc-card--note','::before').backgroundImage.includes('radial-gradient'),
          photo:prop('.wc-card--media','::before').backgroundImage.includes('linear-gradient'),
          quote:prop('blockquote').borderInlineStartWidth==='0px' && prop('blockquote').backgroundImage.includes('linear-gradient'),
          selected:prop('.wc-subnav [aria-current=true]','::before').content==='none' && prop('.wc-subnav [aria-current=true]').backgroundImage.includes('linear-gradient'),
          badges:['.wc-pill--amber','.wc-pill--accent','.wc-btn--primary'].every(s=>prop(s).backgroundImage.includes('linear-gradient'))};
      })()`);
      assert.deepEqual(mist,{inner:0,note:true,photo:true,quote:true,selected:true,badges:true},tone+' 柔雾材质');

      assert.deepEqual(await evaluate("[...document.querySelectorAll('.swatches i')].map(el=>getComputedStyle(el).backgroundColor)"),["rgb(36, 67, 95)","rgb(49, 86, 120)","rgb(59, 102, 140)","rgb(126, 163, 196)","rgb(203, 224, 244)"]);
      assert.ok(await evaluate("document.documentElement.scrollWidth<=innerWidth"),tone+" 横向溢出");
      await evaluate('document.querySelector("details").open=true;window.scrollTo(0,0)');
      await size(width,await evaluate('document.querySelector("main").offsetHeight+document.querySelector(".mast").offsetHeight+6'));
      await settle(); audits[tone]=await auditText(call,evaluate);
      await click('[data-source=note]'); await settle(); audits[tone+'-dialog']=await auditText(call,evaluate);
      await click('#dialogAction');
      if(tone==='day' || tone==='dusk') {
        await size(768,920);
        for(const id of ['navigation','stories','console']) {
          await evaluate('document.getElementById('+JSON.stringify(id)+').scrollIntoView({block:"start"})');
          await settle(); audits[tone+'-768-'+id]=await auditText(call,evaluate);
        }
        await size(width,960);
      }
    }
    const browserVersion=(await call('Browser.getVersion')).product;
    fs.writeFileSync(path.join(output,'optics-audit.json'),JSON.stringify({browserVersion,renderer,lens,bridge,maps,photographs,fallback,video:{videoLens,imported:true,automatic:true,reducedMotion:true,hiddenPause:true},layouts,audits,errors,files},null,2));
    const failed=Object.entries(audits).flatMap(([key,item])=>item.failures.map(f=>({scene:key,...f})));
    assert.equal(failed.length,0,'文字 contrast · '+JSON.stringify(failed.slice(0,8)));
    assert.deepEqual(errors,[]);
    for(const [name,png] of images) fs.writeFileSync(path.join(output,name),png);
    console.log(JSON.stringify({browser:browserVersion,cssWidth:width,deviceScaleFactor:ratio,fonts:faces.length,photographs,fallback,errors,files},null,2));
  } finally {
    if(site) await site.close();
    if(session) {
      try {await session.call('Browser.close');} catch {}
      session.socket.close();
    }
    if(browser.exitCode===null) await Promise.race([closed,delay(1200)]);
    if(browser.exitCode===null) browser.kill();
    await closed;
    assert.equal(path.dirname(path.resolve(profile)),path.resolve(os.tmpdir()));
    assert.ok(path.basename(profile).startsWith('whalechat-theme-kit-'));
    fs.rmSync(profile,{recursive:true,force:true,maxRetries:8,retryDelay:250});
  }
}
main().catch(error=>{console.error(error);process.exitCode=1;});
