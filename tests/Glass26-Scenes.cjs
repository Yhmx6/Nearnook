const fs=require("node:fs");
const path=require("node:path");
const assert=require("node:assert/strict");
module.exports=async function scenes({click,wait,evaluate,call,evidence,archive,seaGlass,boreal,loupe}){
  const names={"01-chat-day":"01-chat-day-living-coast","02-chat-night-coast":"02-chat-night-lighthouse","03-quick-popover-and-roleplay":"03-wallpaper-and-quick-popover","04-books-photos-polaroid":"04-books-photos-seaglass","05-books-diary-reading":"05-books-diary-reading-mist","06-growth-editorial":"06-growth-seaglass"};
  const borealNames=["01-chat-day-boreal","02-chat-night-twilight","03-wallpaper-and-popover","04-books-photos-translucent","05-books-diary-reading-aurora","06-growth-boreal"];
  const loupeNames=['01-chat-day-v30','02-chat-night-v30','03-wallpaper-and-popover-v30','04-books-photos-v30','05-books-diary-v30','06-growth-v30'];
  async function audit(name){
    const {auditText}=require("./GlassTextContrast.cjs");
    const result=await auditText(call,evaluate,()=>call("Page.captureScreenshot",{format:"png"}),true);
    fs.writeFileSync(path.join(evidence,name+"-contrast.json"),JSON.stringify(result,null,2));
  }
  async function checkArchiveFrost(){
    const filters=await evaluate("Array.from(document.querySelectorAll('.view-panel.active :is(.archive-sheet[data-collection],.photo-card,.diary-card,.reading-card,.persona-card,.timeline-item)'),e=>getComputedStyle(e).backdropFilter)");
    assert(filters.length>1 && filters.every(f=>f==="blur(22px) saturate(1.68)"),JSON.stringify(filters));
  }
  const shot=async name=>{
    if(seaGlass){name=loupe?loupeNames[Number(name.slice(0,2))-1]:boreal?borealNames[Number(name.slice(0,2))-1]:names[name];await evaluate("WhaleOptics.ready()");await wait("['webgl2','canvas2d'].includes(WhaleScenery.source)","实景底片完成渲染");}
    await evaluate("window.getSelection().removeAllRanges();document.fonts.ready.then(()=>new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(r))))");
    if(boreal && name.startsWith("0") && Number(name.slice(0,2))<=2)
      await evaluate("messageList.scrollTop=messageList.scrollHeight");
    await new Promise(r=>setTimeout(r,850));
    if(boreal && /^0[456]-/.test(name))await checkArchiveFrost();
    if(boreal && name.startsWith("01-")){
      await wait("!![...document.querySelectorAll('.msg-row .msg-bubble')].find(e=>getComputedStyle(e).backdropFilter.includes('url(')) && getComputedStyle(document.querySelector('.composer-card')).backdropFilter.includes('url(')","输入坞与可见气泡保留折射");
      if(loupe){
        const domes=await evaluate(`(()=>{return [...document.querySelectorAll('.msg-bubble[data-wc-optical=ready]')].map(b=>{const s=getComputedStyle(b),id=s.getPropertyValue('--wc-optics').match(/#[^\")]+/)[0],filter=document.querySelector(id);return {preset:b.dataset.wcGlass,frost:+filter.querySelector('feGaussianBlur').getAttribute('stdDeviation'),filter:s.backdropFilter,after:getComputedStyle(b,'::after').content,canvas:b.querySelectorAll('canvas').length}})})()`);
        assert(domes.length>0&&domes.every(b=>b.preset==='bubble'&&b.frost===14&&b.filter.startsWith('url(')&&b.after==='none'&&!b.canvas),JSON.stringify(domes));
        fs.writeFileSync(path.join(evidence,'bubble-domes.json'),JSON.stringify(domes,null,2));
      }
    }
    const image=await call("Page.captureScreenshot",{format:"png"});
    fs.writeFileSync(path.join(evidence,name+".png"),Buffer.from(image.data,"base64"));
    if(boreal)await audit(name);
    console.log("PASS "+name);
  };
  const selectText=async(parent,label)=>{
    const target="Array.from(document.querySelectorAll("+JSON.stringify(parent+" button")+")).find(b=>b.textContent==="+JSON.stringify(label)+" && !b.disabled && b.getClientRects().length)";
    await wait("!!"+target,label);await evaluate(target+".click()");
  };
  async function phase(name){
    await click("#wallpaperOpen");
    await click('[data-phase="'+name+'"]');
    await click("#wallpaperDialog .close-btn");
    await wait("WhaleScenery.phase==="+JSON.stringify(name),"昼夜生效");
  }
  await wait("document.querySelector('.stage-root.connected') && document.querySelector('.group-last')","真实会话与分组");
  assert.deepEqual(await evaluate("[[4,59],[5,0],[8,59],[9,0],[16,29],[16,30],[19,29],[19,30]].map(([h,m])=>WhaleScenery.localPhase(new Date(2020,0,1,h,m)))"),["night","dawn","dawn","day","day","dusk","dusk","night"]);
  await click("#futurePartnersToggle");await wait("document.querySelectorAll('.index-card').length===9","九位伙伴入口");
  await click("#futurePartnersToggle");await wait("document.querySelectorAll('.index-card').length===1","聚焦主卡");
  await evaluate("indexQuery.value='Claude';indexQuery.dispatchEvent(new Event('input',{bubbles:true}))");
  await click(".index-card");await wait("chatHeaderName.textContent.includes('Claude') && quickCompanionBtn.disabled","搜索可达预览角色");
  await evaluate("indexQuery.value='';indexQuery.dispatchEvent(new Event('input',{bubbles:true}))");
  await click('[data-thread="whale"]');await click("#futurePartnersToggle");
  await click("#indexCollapseBtn");await wait("indexPane.getClientRects().length===0","侧栏收起");await click("#indexCollapseBtn");
  await click("#wallpaperOpen");await click('[data-wall="coast"]');await phase("day");
  const key=async(key,code)=>{
    const event={key,code:key,windowsVirtualKeyCode:code};
    await call("Input.dispatchKeyEvent",{type:"keyDown",...event,...(key==="Enter"?{text:"\r",unmodifiedText:"\r"}:{})});
    await call("Input.dispatchKeyEvent",{type:"keyUp",...event});
  };
  const ring="getComputedStyle(wallpaperOpen).outlineStyle";
  await wait("!wallpaperDialog.open && document.activeElement===wallpaperOpen && "+ring+"==='none'","程序返回焦点后无黑框");
  await call("Emulation.setFocusEmulationEnabled",{enabled:true});
  await evaluate("headerModelPill.focus()");await key("Tab",9);
  await wait("document.activeElement===wallpaperOpen && "+ring+"==='solid'","键盘导航显示焦点");
  await key("Enter",13);await wait("wallpaperDialog.open","键盘打开背景面板");if(boreal)assert(await evaluate("document.activeElement.matches('#wallpaperDialog [data-wall][aria-pressed=true]')"));await key("Escape",27);
  await wait("!wallpaperDialog.open && document.activeElement===wallpaperOpen && "+ring+"==='solid'","键盘关闭后保留光环");
  async function pointerClick(selector){
    const point=await evaluate("(()=>{const b=document.querySelector("+JSON.stringify(selector)+").getBoundingClientRect();return {x:b.x+b.width/2,y:b.y+b.height/2};})()");
    for(const type of ["mousePressed","mouseReleased"])await call("Input.dispatchMouseEvent",{type,...point,button:"left",clickCount:1});
  }
  await pointerClick("#wallpaperOpen");await wait("wallpaperDialog.open","指针打开面板");
  if(boreal)assert(await evaluate("document.activeElement.matches('#wallpaperDialog [data-wall][aria-pressed=true]')"));
  await pointerClick("#wallpaperDialog .close-btn");await wait("!wallpaperDialog.open && "+ring+"==='none'","鼠标关闭后无焦点框");
  await shot("01-chat-day");await phase("night");
  assert.equal(await evaluate("getComputedStyle(document.querySelector('.msg-meta')).backgroundColor"),"rgba(0, 0, 0, 0)");
  if(await evaluate("!!window.WhalePhotoCore")){
    assert.match(await evaluate("getComputedStyle(document.querySelector('.composer-card')).backgroundImage"),/32, 52, 82, 0.5/);
    assert.match(await evaluate("getComputedStyle(threadSelection).backgroundImage"),/linear-gradient/);
    assert.equal(await evaluate("getComputedStyle(document.querySelector('.composer-card'),'::before').content"),"none");
    assert.match(await evaluate("getComputedStyle(indexPane).backgroundImage"),/22, 38, 64, 0.56/);
  }else{
    assert.equal(await evaluate("getComputedStyle(document.querySelector('.composer-card')).backgroundColor"),"rgba(243, 247, 251, 0.82)");
    assert.equal(await evaluate("getComputedStyle(threadSelection).backgroundColor"),"rgba(255, 255, 255, 0.74)");
  }
  await shot("02-chat-night-coast");
  for(const tone of ["dawn","dusk"]){
    await phase(tone);
    if(boreal){
      await evaluate("WhaleOptics.ready()");await new Promise(r=>setTimeout(r,600));
      await audit("chat-"+tone);
    }
  }
  await phase("day");
  await click("#quickCompanionBtn");await selectText("#quickCompanionPopover","安静模式");
  await wait("document.querySelector('#chatHeaderBadge').textContent==='安静陪伴'","安静状态回执");
  assert.equal(await evaluate("getComputedStyle(quickCompanionPopover.querySelector('button[aria-pressed=true]'),'::before').backgroundColor"),"rgb(52, 132, 119)");
  await selectText("#quickCompanionPopover","安静模式");
  await selectText("#quickCompanionPopover","取消约定");await wait("quickCompanionPopover.textContent.includes('暂无回访约定')","约定已取消");
  await selectText("#quickCompanionPopover","进入深海食堂剧场");await wait("!roleplayBanner.hidden && roleplayBanner.innerText.includes('正在扮演')","角色启动");
  await selectText("#quickCompanionPopover","戏外交流");
  await wait("roleplayBanner.querySelector('[aria-pressed=true]')","戏外同步");
  if(seaGlass){
    if(await evaluate("!quickCompanionPopover.hidden"))await click("#quickCompanionBtn");
    await click("#wallpaperOpen");
    await wait("wallpaperDialog.open && !document.querySelector('[data-phase=day]').disabled && wallpaperFile.accept.includes('video/webm')","实景时段和本地媒体入口");
    await shot("03-quick-popover-and-roleplay");
    if(loupe)await require('./Glass30-Loupe.cjs').holdGroup({evaluate,call,wait,evidence},'#coastPhasePicker');
    await click("#wallpaperDialog .close-btn");
  }else{
    await shot("03-quick-popover-and-roleplay");
    await click("#quickCompanionBtn");
  }
  const aside="这一句我们在戏外聊海风。";
  await evaluate("draftInput.value="+JSON.stringify(aside)+";draftInput.dispatchEvent(new Event('input',{bubbles:true}))");
  await click("#sendBtn");await wait("!draftInput.value && roleplayBanner.querySelector('[aria-pressed=false]')","戏外开关仅对一条消息生效");
  const rows=JSON.parse(fs.readFileSync(path.join(archive,"conversation.json"),"utf8"));
  assert(rows.some(row=>row.Mine && row.Text===aside && row.Scope==="out_of_character"));
  await selectText("#roleplayBanner","暂停");
  await wait("roleplayBanner.innerText.includes('已暂停')","暂停");await selectText("#roleplayBanner","继续");
  await wait("roleplayBanner.innerText.includes('正在扮演')","继续");await selectText("#roleplayBanner","退出角色");
  await wait("roleplayBanner.hidden","退出");
  await click('[data-nav="books"]');await click('[data-books-tab="photos"]');
  await wait("document.querySelectorAll('.polaroid-card img').length===2 && [...document.querySelectorAll('.polaroid-card img')].every(i=>i.naturalWidth)","两张真实照片");
  if(boreal){
    // Exercise both the OS media preference and the app-level setting in the real WebView.
    await call("Emulation.setEmulatedMedia",{features:[{name:"prefers-reduced-motion",value:"reduce"}]});
    assert.equal(await evaluate("getComputedStyle(document.querySelector('.view-panel.active')).animationName"),"none");
    await call("Emulation.setEmulatedMedia",{features:[{name:"prefers-reduced-transparency",value:"reduce"}]});
    assert.equal(await evaluate("getComputedStyle(document.querySelector('.archive-sheet')).backdropFilter"),"none");
    await call("Emulation.setEmulatedMedia",{features:[]});
    const old=await evaluate("document.documentElement.dataset.motion || ''");
    await evaluate("document.documentElement.dataset.motion='reduced'");
    assert.equal(await evaluate("getComputedStyle(document.querySelector('.view-panel.active')).animationName"),"none");
    await evaluate(old?"document.documentElement.dataset.motion="+JSON.stringify(old):"delete document.documentElement.dataset.motion");
    const settled=await evaluate(`(async()=>{
      const cards=[...document.querySelectorAll('#view-books .album-entry')];
      const arrivals=cards.flatMap(card=>card.getAnimations()).filter(a=>a.animationName==='wcCardCascade');
      const durations=arrivals.map(a=>a.effect.getComputedTiming().endTime);
      await Promise.all(arrivals.map(a=>a.finished.catch(()=>{})));
      return {durations,styles:cards.map(e=>[getComputedStyle(e).transform,getComputedStyle(e).opacity])};
    })()`);
    assert(settled.durations.every(ms=>ms<=260),JSON.stringify(settled));
    assert(settled.styles.length===2 && settled.styles.every(([transform,opacity])=>transform==="none" && opacity==="1"),JSON.stringify(settled));
  }
  await shot("04-books-photos-polaroid");
  if(loupe)await require('./Glass30-Loupe.cjs')({click,wait,evaluate,call,evidence});
  if(loupe)for(const selector of ['.nav-rail','#booksContent .archive-directory'])await require('./Glass30-Loupe.cjs').holdGroup({evaluate,call,wait,evidence},selector);
  await click('[data-books-tab="diary"]');
  await wait("document.querySelector('.reading-card') && document.querySelector('.diary-card')","日记与共读短笺");
  await shot("05-books-diary-reading");
  await selectText("#booksContent .archive-directory","共读摘录");
  await wait("!document.querySelector('#booksContent .diary-card') && document.querySelector('.reading-card .msg-source')","阅读筛选与来源");
  await click(".reading-card .msg-source");await wait("document.querySelector('#view-chat.active')","摘录返回聊天");
  await wait("!!document.querySelector('.msg-row.located')","来源行已高亮");await wait("!document.querySelector('.toast.show')","定位提示淡出");
  await click('[data-nav="growth"]');await click('[data-growth-tab="timeline"]');
  await wait("document.querySelectorAll('.growth-kind').length>=2","真实成长节点");await shot("06-growth-editorial");
  await click('[data-growth-tab="persona"]');await wait("document.querySelectorAll('.persona-card').length===3","三章画像");
  if(boreal)await checkArchiveFrost();
  await wait("!document.querySelector('.toast.show')","定位反馈淡出");
  await click('[data-nav="chat"]');
  await click("#headerModelPill");
  await wait("document.querySelector('.desk-tabs button.active[aria-pressed=true]')?.dataset.section==='api'","模型快捷入口同步高亮");
  for(const section of ["behavior","api","memory","role"]){
    await click('[data-section="'+section+'"]');
    await wait("document.querySelector('.desk-tabs button.active[aria-pressed=true]')?.dataset.section==="+JSON.stringify(section),"分区高亮 "+section);
    await wait("(()=>{const a=document.querySelector('.desk-tabs .active').getBoundingClientRect(), b=document.querySelector('.desk-tabs>.glass-marker').getBoundingClientRect();return b.width>0 && Math.abs(a.y-b.y)<1 && Math.abs(a.x-b.x)<1})()","分区滑块到达选中按钮");

  }
  if(loupe)await require('./Glass30-Loupe.cjs').holdGroup({evaluate,call,wait,evidence},'.desk-tabs');
};
