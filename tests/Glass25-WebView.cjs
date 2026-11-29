const fs = require("node:fs");
const path = require("node:path");
const assert = require("node:assert/strict");
const [port, phase, archive, evidence] = process.argv.slice(2);
const sleep = ms => new Promise(resolve => setTimeout(resolve, ms));
async function until(test, label) {
  for (let i=0; i<140; i++) {
    const result = await test();
    if (result) return result;
    await sleep(100);
  }
  throw Error("未满足 " + label);
}
async function run() {
  const target = await until(async () => {
    try {
      const tabs = await (await fetch("http://127.0.0.1:"+port+"/json/list")).json();
      return tabs.find(t => t.url === "https://ui.whalechat.test/index.html");
    } catch { return null; }
  }, "正式桌面虚拟主机");
  const socket = new WebSocket(target.webSocketDebuggerUrl);
  await new Promise((resolve,reject) => { socket.onopen=resolve; socket.onerror=reject; });
  const pending = new Map();
  socket.onclose=()=>{for(const cb of pending.values())cb({error:{message:'WebView2 CDP connection closed before response'}});pending.clear();};
  let id = 0;
  socket.onmessage = ({data}) => {
    const message=JSON.parse(data), callback=pending.get(message.id);
    if(callback){pending.delete(message.id);callback(message);}
  };
  const call = (method,params={}) => new Promise((resolve,reject) => {
    pending.set(++id,m => m.error ? reject(Error(m.error.message)) : resolve(m.result));
    socket.send(JSON.stringify({id,method,params}));
  });
  const evaluate = async expression => {
    const result=await call("Runtime.evaluate",{expression,awaitPromise:true,returnByValue:true});
    if(result.exceptionDetails) throw Error(result.exceptionDetails.exception?.description || result.exceptionDetails.text);
    return result.result.value;
  };
  const wait = (expression,label) => until(()=>evaluate(expression),label);
  const click = async selector => {
    const node = "Array.from(document.querySelectorAll("+JSON.stringify(selector)+")).find(e=>!e.disabled && e.getClientRects().length)";
    await wait("!!"+node,selector);
    await evaluate(node+".click()");
  };
  try {
    await wait("document.documentElement?.classList.contains('desktop-live') && !!document.querySelector('.window-controls')","第 25 版桌面控件");
    await evaluate("if(!window.glassTestErrors){window.glassTestErrors=[];document.addEventListener('securitypolicyviolation',e=>glassTestErrors.push(e.violatedDirective+' '+e.blockedURI));window.addEventListener('error',e=>glassTestErrors.push(e.message));}");
    const media = "https://media.whalechat.test/";
    if(phase==='v38-preview'||phase==='v37-preview')await require('./Glass38-Preview.cjs')({port,evidence});
    if(phase.startsWith("v38")){
      await require("./Glass38-GeometryAndUnification.cjs")({phase,click,wait,evaluate,call,evidence,archive});
    }else if(phase.startsWith("v37")){
      await require("./Glass37-HandwritingAndAurora.cjs")({phase,click,wait,evaluate,call,evidence,archive});
    }else if(phase.startsWith("v35")){
      await require("./Glass35-CommandPalette.cjs")({phase,click,wait,evaluate,call,evidence,archive});
    }else if(phase.startsWith("v34")){
      await require('./Glass34-Bookshelf.cjs')({phase,click,wait,evaluate,call,evidence,archive});
    }else if(phase.startsWith("v33")){
      await require('./Glass33-Native.cjs')({phase,click,wait,evaluate,call,evidence});
    }else if(phase.startsWith("v32")){
      await require("./Glass32-Embodied.cjs")({phase,click,wait,evaluate,call,evidence,archive});
    }else if(phase.startsWith("v31")){
      await require("./Glass31-Workbench.cjs")({phase,click,wait,evaluate,call,evidence,archive});
    }else if(phase==="v26-stream"){
      await wait("headerModelPill.textContent.includes('local-stream-probe')","隔离思考窗口就绪");
      await evaluate("draftInput.value='路过海堤的时候听见一阵汽笛';draftInput.dispatchEvent(new Event('input',{bubbles:true}))");
      await click("#sendBtn");
      await wait("document.querySelector('.typing-row blockquote')?.textContent.endsWith('灯塔')","流式增量到达真实等待气泡");
      await click(".thinking-stream summary");
      assert.equal(await evaluate("document.querySelector('.thinking-stream blockquote').textContent.length"),600);
      assert.equal(await evaluate("chatHeaderSub.textContent"),"正在深入思考…");
      assert((await evaluate("headerModelPill.textContent")).includes("local-stream-probe"));
      fs.writeFileSync(path.join(archive,"finish"),"ok");
      await wait("!document.querySelector('.typing-row') && messageList.innerText.includes('听见海风了')","回执替换等待气泡");
      assert(!fs.readFileSync(path.join(archive,"conversation.json"),"utf8").includes("潮潮潮潮"));
    }else if(phase==="v30-narrow"){
      await click('[data-nav="chat"]');
      await wait("!document.documentElement.classList.contains('desk-docked') && document.querySelector('.compact-nav-tabs').offsetWidth>0",'实际窄窗聊天');
      await evaluate('WhaleOptics.ready()');await sleep(600);
      await require('./Glass30-Loupe.cjs').holdGroup({evaluate,call,wait,evidence},'.compact-nav-tabs');
      await evaluate('WhaleOptics.ready()');await sleep(350);
      const shot=await call('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(evidence,'chat-narrow-v30.png'),Buffer.from(shot.data,'base64'));
      assert(await evaluate('document.documentElement.scrollWidth<=innerWidth'));
      await click('[data-nav="desk"]');await click('[data-section="role"]');
    }else if(phase==="v28-api"){
      await click('[data-section="api"]');
      await wait("(()=>{const g=document.querySelector('.desk-tabs'),v=g?.querySelector('.wc-loupe-viewport');return g&&!g.dataset.magnifying&&(!v||+getComputedStyle(v).opacity===0)})()",'模型标签水滴静止');
    }else if(phase==="v28-video"||phase==="v28-restart"){await require("./Glass28-Video.cjs")({phase,click,wait,evaluate});
    }else if(phase==="v26"||phase==="v28"||phase==="v29"||phase==="v30"){
      await require("./Glass26-Scenes.cjs")({click,wait,evaluate,call,evidence,archive,seaGlass:phase!=="v26",boreal:phase==="v29"||phase==="v30",loupe:phase==="v30"});
    }else if(phase==="pick"){
      assert(await evaluate("Object.values(threads).filter(t=>t!==threads.whale).every(t=>t.messages.length===0) && Array.from(document.querySelectorAll('.index-card:not([data-thread=whale])')).every(row=>row.querySelector('.index-excerpt').textContent==='预览中 · 尚未接入会话' && !row.querySelector('.index-time').textContent)"));
      assert(await evaluate("['desktop.js','desktop.css','motion-wallpapers.js'].every(f=>performance.getEntriesByType('resource').some(r=>r.name.endsWith('/'+f)))"));
      await click("#addAttachmentBtn"); await click('[data-pick="image"]');
    }else if(phase==="send"){
      await wait("Array.from(attachmentTray.querySelectorAll('img')).some(img=>img.naturalWidth>0 && img.src.startsWith('data:image/'))","真实附件预览");
      await click(".attach-preview"); await wait("document.querySelector('.lightbox-img')?.naturalWidth>0","待发图放大");
      await click("[data-close-modal]");
      await evaluate("draftInput.value='海岸列车的隔离照片';draftInput.dispatchEvent(new Event('input',{bubbles:true}))");
      await click("#sendBtn");
      await wait("Array.from(document.querySelectorAll('.msg-photo-btn img')).some(img=>img.naturalWidth>0 && img.src.startsWith("+JSON.stringify(media)+"))","聊天媒体图片解码");
      const img=await evaluate("document.querySelector('.msg-photo-btn img').src");
      const filename=img.slice(media.length);assert.match(filename,/^[a-f0-9]{64}\.jpg$/);
      const rows=JSON.parse(fs.readFileSync(path.join(archive,"conversation.json"),"utf8"));
      assert(rows.some(m=>m.Text==="海岸列车的隔离照片" && m.PhotoPreviews?.[0]==="media:"+filename));
      await click(".msg-photo-btn"); await wait("document.querySelector('.lightbox-img')?.naturalWidth>0","聊天大图");
      await click("[data-close-modal]");
      await click('[data-nav="desk"]');await click('[data-section="api"]');
    }else if(phase==="chat"){
      await wait("!document.documentElement.classList.contains('desk-docked') && document.querySelector('#sendBtn')?.getClientRects().length","保存后返回聊天");
    }else if(phase==="album"){
      await click('[data-nav="books"]');await click('[data-books-tab="photos"]');
      await wait("document.querySelector('.photo-card-media img')?.naturalWidth>0","真实手记相册");
      const src=await evaluate("document.querySelector('.photo-card-media img').src");
      assert.equal(src,media+fs.readdirSync(path.join(archive,"media")).find(n=>n.endsWith(".jpg")));
      await click(".photo-card");
      await wait("document.querySelector('.lightbox-img')?.naturalWidth>0","相册大图");
      assert.equal(await evaluate("document.querySelector('.lightbox-img').src"),src);
      await click("[data-close-modal]"); await click('[data-nav="chat"]');
      await wait("document.querySelector('.msg-photo-btn img')?.naturalWidth>0","重启后聊天图片");
      for (const theme of ["flow","coast"]) {
        await click("#wallpaperOpen"); await click('[data-wall="'+theme+'"]');
        await wait("document.documentElement.dataset.wallMotion==="+JSON.stringify(theme)+" && !!document.querySelector('.wall-motion-scene')", "动态壁纸 "+theme);
      }
      assert(await evaluate("Promise.all(['Whale Sarasa','Whale WenKai'].map(f=>document.fonts.load('16px '+JSON.stringify(f)))).then(sets=>sets.every(s=>s.length>0 && s[0].status==='loaded'))"));
      await wait("[...document.querySelectorAll('.msg-bubble')].some(e=>getComputedStyle(e).backdropFilter.includes('url(')) || matchMedia('(prefers-reduced-transparency:reduce),(forced-colors:active)').matches","单层气泡折射");
      assert.equal(await evaluate("document.querySelectorAll('.msg-bubble canvas.bubble-refraction').length"),0);
      const shot=await call("Page.captureScreenshot",{format:"png"});
      fs.writeFileSync(path.join(evidence,"glass25-desktop.png"),Buffer.from(shot.data,"base64"));
    }else throw Error("未知阶段");
    assert.deepEqual(await evaluate("window.glassTestErrors"),[]);
    console.log("PASS WebView2 "+phase);
  }catch(error){
    if(phase.startsWith('v31') && socket.readyState===WebSocket.OPEN){const shot=await call('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(evidence,'failure-'+phase+'.png'),Buffer.from(shot.data,'base64'));console.error(await evaluate("({error:document.querySelector('.workbench-error')?.textContent,toast:document.getElementById('toast')?.textContent,form:document.querySelector('.workbench-editor')?.outerHTML})"));}
    if(socket.readyState===WebSocket.OPEN)console.error(await evaluate("({phase:state.activeNav,active:activeThread.id,attachments:activeThread.attachments.length,notice:sendStatusText.textContent,tray:attachmentTray.innerHTML.slice(0,180),errors:window.glassTestErrors})"));
    throw error;
  }finally{socket.close();}
}
run().catch(e=>{console.error(e);process.exitCode=1;});
