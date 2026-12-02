/* Host adapter for the installed WhaleChat desktop application. */
(() => {
  if (!document.documentElement.classList.contains("desktop-live")) return;
  const channel = window.chrome.webview;
  const post = (action, value = "") => {
    if(action==='send' || action==='manage' || action==='window' && value!=='maximize' || action==='page' && value!=='chat')window.WhaleEmbodied?.stop(action==='send'?'send':'interrupted');
    if ((action === "manage") && !busy) {
      channel.postMessage({action:"handoff", value:threads.whale.draftText});
    }
    channel.postMessage({action,value});
  };
  const whale = threads.whale;
  let busy = false, submitting = false, sentDraft = "", lastHostDraft = "";
  let pendingHistory = [], hasOlder = false, earlierHeight = 0;
  let model = "", notice = "", retry = false, firstSnapshot = true;

  Object.values(threads).forEach(thread => {
    thread.messages = [];
    thread.status = thread === whale ? "" : "预览中 · 尚未接入会话";
  });
  whale.person.facts = ["", "", ""];
  whale.presence = {mood: "…", thought: ""};


  const controls = document.createElement("div");
  controls.className = "window-controls";
  controls.setAttribute("role","group");
  controls.setAttribute("aria-label","窗口");
  const maximizePath = "M3 3h10v10H3z";
  const restorePath = "M6 3h7v7M3 6h7v7H3z";
  function windowButton(command,label,path) {
    const button = document.createElement("button");
    button.type = "button"; button.className = "bare-control";
    button.title = label; button.setAttribute("aria-label",label);
    button.innerHTML = '<svg aria-hidden="true" viewBox="0 0 16 16"><path/></svg>';
    button.querySelector("path").setAttribute("d",path);
    button.onclick = () => post("window",command);
    controls.append(button);
    return button;
  }
  windowButton("minimize","最小化","M3 8.5h10");
  const maximizeButton = windowButton("maximize","最大化",maximizePath);
  windowButton("close","关闭窗口","M3.5 3.5l9 9m0-9l-9 9");
  document.getElementById("appWindow").append(controls);
  // The WebView fills the HWND. These transparent hit targets keep the resize band off the canvas.
  const handles = document.createElement("div");
  handles.className = "window-resize-edges";
  handles.setAttribute("aria-hidden","true");
  ["w","e","n","nw","ne","s","sw","se"].forEach((direction,index) => {
    const grip = document.createElement("i");
    grip.dataset.edge=direction;
    grip.onpointerdown = event => {
      if(event.button!==0 || !event.isPrimary)return;
      event.preventDefault(); post("resize",String(index+1));
    };
    handles.append(grip);
  });
  appWindow.append(handles);

  const settingsKey="whalechat.desktop-material.v2";
  function readSetting(key) {
    try { return JSON.parse(localStorage.getItem(key)); } catch { return null; }
  }
  function nearest(values, saved, fallback) {
    if(!Number.isFinite(saved))return fallback;
    return values.reduce((a,b)=>Math.abs(b-saved)<Math.abs(a-saved)?b:a);
  }
  const transparencyStops=[0,30,55,100];
  const frostNames=["关闭","轻","中","浓"];
  const currentMaterial=readSetting(settingsKey);
  const previousMaterial=currentMaterial ?? readSetting("whalechat.desktop-material.v1");
  let transparency=nearest(transparencyStops,previousMaterial?.transparency,55);
  let frost=previousMaterial?.frost;
  if(!Number.isInteger(frost)||frost<0||frost>(currentMaterial?3:2))frost=1;
  else if(!currentMaterial && frost===2)frost=3;

  // Native radios provide a single tab stop and arrow-key navigation for each material property.
  function addStops(container,key,title,values,labels,selected,onChange) {
    const group=document.createElement("fieldset");
    const legend=document.createElement("legend");
    legend.textContent=title;
    const track=document.createElement("div");
    track.className="preset-strip";
    track.style.setProperty("--stop-count",values.length);
    const mark=value=>track.style.setProperty("--stop-index",Math.max(0,values.indexOf(value)));
    mark(selected);
    group.append(legend,track);
    const radios=values.map((value,i)=>{
      const label=document.createElement("label");
      const radio=document.createElement("input");
      radio.type="radio";radio.name=key;radio.value=String(value);
      radio.checked=value===selected;
      radio.setAttribute("aria-label",title+" "+labels[i]);
      const caption=document.createElement("span");
      caption.textContent=labels[i];
      radio.addEventListener("change",()=>{if(radio.checked){mark(value);onChange(value)}});
      label.append(radio,caption);track.append(label);
      return radio;
    });
    container.append(group);
    return value=>{
      mark(value);
      radios.forEach((radio,i)=>{radio.checked=values[i]===value});
    };
  }
  function materialChanged() {
    applyMaterial(true);
    try { localStorage.setItem(settingsKey,JSON.stringify({transparency,frost})); }
    catch {showToast("本次设置已生效，重启后将恢复默认值");}
  }
  const materials=document.getElementById("glassAdjustments");
  addStops(materials,"desktopTransparency","透明度",transparencyStops,transparencyStops.map(v=>v+"%"),transparency,
    value=>{transparency=value;materialChanged()});
  addStops(materials,"desktopFrost","磨砂强度",[0,1,2,3],frostNames,frost,
    value=>{frost=value;materialChanged()});
  const lensPanel=document.getElementById("lensSettings");
  const lensStage=document.getElementById("lensStage");
  lensStage.style.setProperty("--preview-art",artUrl(ASSETS.coffee));
  const lensSample=document.getElementById("lensSample");
  const lensFilm=document.getElementById("lensFilm");
  const lensMap=document.getElementById("lensMap");
  const lensKey="whalechat.chat-optics.v1";
  const lensDefaults={radius:30,...materialDefaults};
  const lensFields=[
    ["radius","圆角",[null,0,16,64],["默认","0 px","16 px","64 px"]],
    ["refraction","折射",[0,10,22,32]],
    ["bezel","边缘宽度",[.05,.3,.6,1]],
    ["curvature","曲率",[1,3,5,8]],
    ["chroma","色散",[0,.2,.45,1]],
    ["specular","高光",[0,.25,.5,1]]
  ];
  const savedLens=readSetting(lensKey);
  const lensControls=new Map();
  let previewGlass=null,previewFrame=0;
  function lensValue(key) {
    return globalOptics[key] ?? lensDefaults[key];
  }
  function selectedLensValue(key) {
    return key==="radius" ? globalOptics.radius ?? null : lensValue(key);
  }
  function paintLens() {
    previewFrame=0;
    if(!lensPanel.open || !lensPanel.closest("dialog").open || !lensStage.clientWidth || reduced.matches) {
      previewGlass?.destroy(); previewGlass=null; return;
    }
    const scale=Math.min(lensStage.clientWidth/440,lensStage.clientHeight/270);
    const width=260*scale,height=160*scale;
    const optics={...lensDefaults,...globalOptics,width,height,radius:lensValue("radius")*scale,
      x:(lensStage.clientWidth-width)/2,y:(lensStage.clientHeight-height)/2,
      refraction:lensValue("refraction")*scale,blur:opticalBlur(draftInput.closest(".composer-card"),frost)*scale};
    if(!previewGlass) previewGlass=liquidUI.createGlass(lensSample,{...optics,clip:true});
    else previewGlass.update(optics);
    Object.assign(lensFilm.style,{left:optics.x+"px",top:optics.y+"px",width:width+"px",height:height+"px",borderRadius:optics.radius+"px"});
    const map=liquidUI.renderLensMap({...optics,x:0,y:0},1).canvas;
    lensMap.replaceChildren(map);
  }
  function queuePreview() {
    if(!previewFrame)previewFrame=requestAnimationFrame(paintLens);
  }
  // Still images can use the full SVG lens. Animated artwork samples just the rim.
  let shellLens=null;
  function syncShellLens() {
    const root=document.documentElement;
    const optics={...materialDefaults,...globalOptics};
    const radius=root.classList.contains("window-maximized")?0:18;
    const blur=opticalBlur(shellScene,frost);
    const accessible=reduced.matches || shellHighContrast.matches;
    if(accessible || root.hasAttribute("data-wall-motion")){
      shellLens?.destroy(); shellLens=null;
      window.whaleWallMotion?.setShellOptics(accessible ? null : {...optics,radius,blur});
      return;
    }
    window.whaleWallMotion?.setShellOptics(null);
    // Keep the bevel at the outside edge even on a maximized display.
    const shortSide=Math.max(1,Math.min(shellScene.clientWidth,shellScene.clientHeight));
    const opts={...optics,fit:true,clip:true,mapScale:.75,
      bezel:Math.min(1,(4+24*optics.bezel)/shortSide),refraction:.35*optics.refraction,
      radius,
      chroma:root.hasAttribute("data-photo")?(globalOptics.chroma ?? materialDefaults.chroma):0,
      blur};
    if(shellLens)shellLens.update(opts);
    else shellLens=liquidUI.createGlass(shellScene,opts);
  }
  const shellHighContrast=matchMedia("(forced-colors:active), (prefers-contrast:more)");
  new ResizeObserver(syncShellLens).observe(shellScene);
  shellHighContrast.addEventListener("change",syncShellLens);
  reduced.addEventListener("change",syncShellLens);
  new MutationObserver(syncShellLens).observe(document.documentElement,{attributes:true,attributeFilter:["data-photo","data-wall-motion"]});
  function applyGlobalOptics() {
    const root=document.documentElement;
    root.toggleAttribute("data-lens-radius",globalOptics.radius!=null);
    if(globalOptics.radius==null) root.style.removeProperty("--material-radius");
    else root.style.setProperty("--material-radius",globalOptics.radius+"px");
    const opts={...materialDefaults,...globalOptics};
    root.style.setProperty("--overlay-frost",opticalBlur(lensPanel.closest("dialog"),frost)+"px");
    // DWM composites external pixels after WebView paints. Draw the local rim and let DWM frost the desktop.
    root.style.setProperty("--material-rim-width",(.4+opts.bezel*(.8+opts.refraction/20))+"px");
    root.style.setProperty("--material-rim-light",String(opts.specular*(.52+opts.curvature/18)));
    root.style.setProperty("--material-rim-color",String(opts.chroma*opts.refraction/100));
    for(const [host,{surface}] of live) {
      const radius=globalOptics.radius ?? (parseFloat(getComputedStyle(host).borderTopRightRadius)||0);
      const optics={...opts,radius,blur:opticalBlur(host,frost)};
      Object.assign(surface.optics,optics);
      surface.radius=radius;
      surface.glass?.update({...optics,chroma:surface.mode==="backdrop"?0:optics.chroma});
      surface.update();
    }
    // Message bubbles now use the continuous native optical preset.
    post("optics",(globalOptics.radius ?? -1)+","+opts.specular);
    syncShellLens();
    requestAnimationFrame(alignOverlays);
    queuePreview();
  }
  function saveLens() {
    try {localStorage.setItem(lensKey,JSON.stringify(globalOptics));}
    catch {showToast("本次光学设置已生效，重启后将恢复默认值");}
  }
  for(const [key,label,values,labels] of lensFields) {
    if(Number.isFinite(savedLens?.[key])) {
      globalOptics[key]=nearest(values.filter(Number.isFinite),savedLens[key],lensDefaults[key]);
    }
    lensControls.set(key,addStops(document.getElementById("lensRanges"),"lens-"+key,label,
      values,labels ?? values.map(String),selectedLensValue(key),value=>{
        if(value===null)delete globalOptics[key];else globalOptics[key]=value;
        applyGlobalOptics();saveLens();
      }));
  }
  lensPanel.hidden=false;
  lensPanel.addEventListener("toggle",queuePreview);
  lensPanel.closest("dialog").addEventListener("close",queuePreview);
  reduced.addEventListener("change",queuePreview);
  new ResizeObserver(queuePreview).observe(lensStage);
  document.getElementById("lensReset").onclick=()=>{
    for(const key of Object.keys(globalOptics))delete globalOptics[key];
    for(const [key,select] of lensControls)select(selectedLensValue(key));
    applyGlobalOptics();saveLens();
  };
  applyGlobalOptics();
  function syncWindowMaterial() {
    post("material",transparency+","+frost);
  }
  function applyMaterial(updateNative) {
    const t=transparency, f=frost;
    const root=document.documentElement;
    if(root.dataset.frost !== String(f)) {
      root.dataset.frost = String(f);
      syncShellLens();
      root.style.setProperty("--overlay-frost",opticalBlur(lensPanel.closest("dialog"),f)+"px");
      for(const [host,entry] of live) {
        entry.surface.optics.blur=opticalBlur(host,f);
        entry.surface.glass?.update({blur:entry.surface.optics.blur});
      }
    }
    root.style.setProperty("--photo-presence",String(1-.55*t/100));
    root.style.setProperty("--desktop-film",String(1-t/100));
    root.style.setProperty("--detail-film",String(.12+.42*(1-t/100)));
    queuePreview();
    if(updateNative)syncWindowMaterial();
  }
  function windowState(maximized) {
    document.documentElement.classList.add("desktop-framed");
    document.documentElement.classList.toggle("window-maximized",maximized);
    syncShellLens();
    maximizeButton.title = maximized ? "还原窗口" : "最大化";
    maximizeButton.setAttribute("aria-label",maximizeButton.title);
    maximizeButton.querySelector("path").setAttribute("d",maximized ? restorePath : maximizePath);
  }
  const byId=id=>document.getElementById(id);
  const quick=byId("quickCompanionPopover"), quickButton=byId("quickCompanionBtn"), banner=byId("roleplayBanner");
  let companion={}, thought="", thoughtStatus="", recalling=false, previousControls="";
  function setQuick(open){
    if(open)toggleChoices(false);
    quick.hidden=!open; quickButton.setAttribute("aria-expanded",String(open));
    alignOverlays();
  }
  quickButton.onclick=()=>setQuick(quick.hidden);
  attachmentButton.addEventListener("click",()=>setQuick(false),true);
  document.addEventListener("pointerdown",e=>{if(!quick.hidden && !quick.contains(e.target) && !quickButton.contains(e.target))setQuick(false);});
  document.addEventListener("keydown",e=>{if(e.key==="Escape" && !quick.hidden){setQuick(false);quickButton.focus();}});
  function shortcut(action,value,expected){
    if(action==='quickQuiet' && !expected){window.WhaleEmbodied?.stop();window.WhaleCoastalAudio?.setQuiet(true);}
    channel.postMessage({action,value,expected:String(expected)});
  }
  function control(parent,label,fn,pressed){
    const btn=document.createElement("button");btn.type="button";btn.className="workbench-action bare-control";btn.textContent=label;
    btn.disabled=busy||submitting;if(pressed!=null)btn.setAttribute("aria-pressed",String(pressed));
    btn.onclick=fn;parent.append(btn);
  }
  function roleControls(parent){
    const active=companion.roleplayStatus==="active";
    control(parent,"戏外交流",()=>shortcut("quickOutsideRole",String(!companion.outsideRole),companion.token),companion.outsideRole);
    control(parent,active?"暂停":"继续",()=>shortcut("quickRoleplay",active?"pause":"resume",companion.token));
    control(parent,"退出角色",()=>shortcut("quickRoleplay","end",companion.token));
  }
  function showCompanionControls(){
    const live=activeThread===whale;
    const inRole=["active","paused"].includes(companion.roleplayStatus);
    const key=JSON.stringify([live,companion,busy,submitting]);
    if(key===previousControls)return;previousControls=key;
    quickButton.disabled=!live;
    if(!live)setQuick(false);
    banner.hidden=!live||!inRole;
    const actions=banner.querySelector(".quick-actions");actions.replaceChildren();
    if(!banner.hidden){
      banner.querySelector("strong").textContent=(companion.roleplayStatus==="active"?"正在扮演 · ":"已暂停扮演 · ")+companion.roleplayName+(companion.roleplayStatus==="paused"?"（当前为伴侣本体）":"");
      roleControls(actions);
    }
    const body=quick.querySelector(".popover-body");body.replaceChildren();
    window.WhaleEmbodied?.quick(body);
    function section(title){
      const row=el("div","quick-section");row.append(el("strong","",title));const group=el("div","quick-actions");row.append(group);body.append(row);return group;
    }
    control(section("相处方式"),"安静模式",()=>shortcut("quickQuiet","toggle",companion.quiet),!!companion.quiet);
    const follow=section(companion.followUp||"暂无回访约定");
    if(companion.hasFollowUp)control(follow,"取消约定",()=>shortcut("quickCancelFollowUp","",companion.followId));
    control(follow,"回访设置 →",()=>{setQuick(false);post("manage","behavior");});
    const stage=section(inRole?companion.roleplayName:"临时角色");
    if(inRole)roleControls(stage);
    else control(stage,"进入深海食堂剧场",()=>shortcut("quickRoleplay","diner",companion.token));
    control(stage,"自定义角色 →",()=>{setQuick(false);post("handoff",whale.draftText);shortcut("quickRoleplay","open",companion.token);});
  }
  const busyLabel=()=>thought?"正在深入思考…":recalling?"正在翻看往事记录…":"正在认真组织回应…";
  function showHeader(){
    const live=activeThread===whale;
    byId("chatHeaderName").textContent=activeThread.person.name;
    byId("chatHeaderBadge").textContent=!live?activeThread.person.badge:companion.roleplayStatus==="active"?"剧场 · "+companion.roleplayName:companion.quiet?"安静陪伴":companion.readingTitle?"共读中":"深层伴侣";
    byId("chatHeaderSub").textContent=!live?"预览中 · 尚未接入会话":busy?busyLabel():companion.followUp||companion.readingTitle||whale.presence.thought||"此刻，在这里陪你。";
    const pill=byId("headerModelPill");pill.textContent=model.startsWith("在线")?model:"本机陪伴";pill.classList.toggle("online",model.startsWith("在线"));pill.disabled=!live||busy;
  }
  byId("headerModelPill").onclick=()=>post("manage","api");
  byId("chatPresenceBar").addEventListener("click",()=>{if(activeThread===whale)post("profile");});
  function showTyping(){
    let row=messageList.querySelector(".typing-row");
    if(!busy||activeThread!==whale){row?.remove();return;}
    const follow=messageList.scrollHeight-messageList.scrollTop-messageList.clientHeight<60;
    if(!row){
      row=el("div","msg-row bot typing-row");const avatar=el("img","msg-avatar");avatar.src=whale.person.avatar;avatar.alt="";
      const body=el("div","typing-body");const waves=el("span","water-drops");waves.setAttribute("aria-hidden","true");waves.append(el("i",""),el("i",""),el("i",""));
      body.append(waves,el("span","typing-label"));const details=el("details","thinking-stream");details.append(el("summary","","查看思考流"),el("blockquote",""));body.append(details);row.append(avatar,body);messageList.append(row);
    }
    row.querySelector(".typing-label").textContent=busyLabel();const detail=row.querySelector("details");
    detail.hidden=!thought;detail.querySelector("summary").title=thoughtStatus;
    const quote=detail.querySelector("blockquote");quote.textContent=thought;quote.scrollTop=quote.scrollHeight;
    if(follow)messageList.scrollTop=messageList.scrollHeight;
  }
  function updateEditor() {
    const live = activeThread === whale;
    draftInput.disabled = !live;
    draftInput.readOnly = live && (busy || submitting);
    sendBtn.disabled = !live || (submitting && !busy);
    attachmentButton.disabled = !live || busy || submitting;
    draftInput.placeholder = live ? "和DeepSeek娘说点什么…" : "角色预览 · 会话尚未接入";
    whale.inFlight = busy;
    whale.status = notice || "";
    showHeader();showCompanionControls();showTyping();
    window.WhaleEmbodied?.update({busy,recalling,thought,quiet:!!companion.quiet,mood:whale.presence.mood,live});
    renderSendState();
    if (live && retry && notice) {
      const button = document.createElement("button");
      button.type = "button"; button.className = "desktop-text-action"; button.textContent = "重新读取";
      button.onclick = () => post("retry"); sendStatusText.append(button);
    }
  }
  const originalSelect = selectThread;
  selectThread = id => { originalSelect(id); updateEditor(); };
  document.querySelector(".index-search-wrap").prepend(document.getElementById("appBrand"));
  let reading=[], bookFilter="全部", photoMonth="", album = [], diary = [], moments = [], facts = [];
  const el = (tag, style, text = "") => {
    const node = document.createElement(tag); node.className = style; node.textContent = text; return node;
  };
  let shelfBooks=[],shelfStatus="",shelfFilter="全部书目";
  const shelfTab=el("button","seg-btn");shelfTab.type="button";shelfTab.dataset.booksTab="shelf";shelfTab.setAttribute("aria-pressed","false");shelfTab.innerHTML='<svg aria-hidden="true" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7"><path d="M4 4h4v16H4zm6 0h4v16h-4zm6 1 4-1 3 15-4 1z"/></svg><span>她的书架</span>';
  document.querySelector('[data-books-tab="diary"]').after(shelfTab);
  shelfTab.onclick=()=>{state.booksTab="shelf";renderBooks();};
  function openReader(book,preview=false){
    openModal('<div class="sheet-head"><h2></h2><button class="bare-control" data-close-modal aria-label="关闭共读室">×</button></div><div class="co-reader"></div>');
    modalSheet.setAttribute('aria-label','共读室 · '+book.title);modalSheet.querySelector('h2').textContent=book.title;
    const body=modalSheet.querySelector('.co-reader');body.dataset.bookId=book.id;
    body.append(el('p','workbench-meta',book.credit||[book.author,book.region,book.genre].join(' · ')));
    const nav=el('nav','reader-chapters');nav.setAttribute('aria-label','阅读章节');body.append(nav);
    const content=el('article','reader-page');body.append(content);
    function chapter(part){
      nav.querySelectorAll('button').forEach(b=>b.setAttribute('aria-pressed',String(b.dataset.chapter===String(part.index))));
      content.replaceChildren(el('h3','',`第 ${part.index+1} 节 · ${part.title}`),el('p','entry-prose reader-text',part.text));content.dataset.chapter=part.index;
      if(!part.unlocked){content.append(el('p','workbench-meta','原书预览 · 她还没有读到这里，预览不会改变共读进度。'));return;}
      if(part.quote)content.append(el('blockquote','reading-quote',part.quote));
      content.append(el('p','entry-prose',part.feeling));
      if(part.comment)content.append(el('p','reading-comment','你的批注 · '+part.comment));
      const actions=el('div','workbench-actions');content.append(actions);
      actionPill(actions,part.comment?'修改批注':'写批注',()=>{if(content.querySelector('form'))return;editorCard(content,'保存批注',part.comment,600,()=>{},async(v,b)=>{await saveWorkbench('saveReadingComment',{pageId:part.pageId,value:v},b);part.comment=v;chapter(part);},()=>chapter(part));},'reader-comment');
    }
    const visible=book.chapters.filter(p=>p.unlocked||preview);
    for(const part of visible){const b=actionPill(nav,`第 ${part.index+1} 节`,()=>chapter(part));b.dataset.chapter=part.index;}
    if(visible.length)chapter(visible[visible.length-1]);else content.append(el('p','entry-prose','她还没有开始这本书。等她读到时，这里会留下她的短笺。'));
    if(!preview && book.read<book.total)actionPill(body,'预览原书全文',()=>openReader(book,true),'preview-book');
    if(preview)actionPill(body,'回到已读章节',()=>openReader(book,false),'read-only-chapters');
  }
  function renderShelf(){
    const rows=collection(booksContent,'bookshelf-grid','整理手记','books');
    directory(rows,'她的书架',['全部书目','正在共读','已读完','馆藏待读'],shelfFilter,v=>{shelfFilter=v;renderBooks();});
    if(shelfStatus){const banner=el('aside','discovery-banner');banner.append(el('strong','','带着读后问题自主找书'),el('p','entry-prose',shelfStatus));rows.append(banner);}
    for(const book of shelfBooks.filter(b=>matchesBook(b)&&(shelfFilter==='全部书目'||shelfFilter==='正在共读'&&b.read>0&&b.read<b.total||shelfFilter==='已读完'&&b.read===b.total||shelfFilter==='馆藏待读'&&b.read===0))){
      const card=el('button','shelf-book');card.type='button';card.dataset.bookId=book.id;card.onclick=()=>openReader(book);
      card.append(el('span','workbench-meta',[book.author,book.region,book.genre].join(' · ')),el('h3','',book.title),el('span','reading-progress',`已读 ${book.read} / ${book.total} 节`));
      const progress=el('div','shelf-progress');progress.setAttribute('role','progressbar');progress.setAttribute('aria-valuemin','0');progress.setAttribute('aria-valuemax',book.total);progress.setAttribute('aria-valuenow',book.read);progress.setAttribute('aria-label',book.title+'阅读进度');const fill=el('span','shelf-progress-fill');fill.style.width=(100*book.read/Math.max(1,book.total))+'%';progress.append(fill);card.append(progress,el('p','entry-prose',book.note));rows.append(card);
    }
    if(!rows.querySelector('.shelf-book'))emptyPage(rows,'这个目录暂时没有书。');
  }
  let journalPaused=false,readingDaily=false,readingMuted=false,profileRevisionId="",learningEnabled=true;
  let pendingBookTarget="";
  let booksQuery="",diaryDay="",growthFilter="全部历程",diaryDraft="",diaryWriting=false;
  let portrait=null,portraitOpen=true,growthBranch="",highlightMoment="",hostReady=false;
  function renderPortrait(sheet){
    if(!portrait)return;
    const strip=el('details','living-portrait');strip.open=portraitOpen;strip.ontoggle=()=>{portraitOpen=strip.open;};
    strip.append(el('summary','','兴趣枝条与自省 · 心情指数 '+portrait.mood+'/10'));
    const content=el('div','portrait-content');strip.append(content);
    if(portrait.thought)content.append(el('p','entry-prose',portrait.thought));
    content.append(el('p','workbench-meta',(portrait.bookTitle?'正在读 · '+portrait.bookTitle:'尚未开始共读')+' · '+portrait.rhythm));
    const branches=el('div','workbench-actions');content.append(branches);
    for(const branch of portrait.branches){const button=actionPill(branches,branch.name+' · '+branch.stage,()=>{growthBranch=branch.name;growthFilter='兴趣枝条';renderGrowth();});button.dataset.branch=branch.name;button.setAttribute('aria-pressed',String(growthBranch===branch.name));}
    if(growthBranch)actionPill(branches,'显示全部枝条',()=>{growthBranch='';renderGrowth();});
    if(portrait.reflection){content.append(el('p','entry-prose portrait-reflection','自省手记 · '+portrait.reflection));const source=sourceButton(content,portrait.reflectionSource);if(source)source.textContent='定位依据';}
    sheet.append(strip);
  }
  const commentDrafts=new Map(),correctionDrafts=new Map(),workbenchRequests=new Map(),editorErrors=new Map();
  function actionPill(parent,label,run,key) {
    const b=el("button","workbench-action bare-control",label);b.type="button";
    if(key)b.dataset.action=key;
    b.onclick=async()=>{if(b.disabled)return;try{await run(b);}catch(error){showToast(error.message);}};
    parent.append(b);return b;
  }
  function saveWorkbench(action,fields={},button) {
    if(busy || workbenchRequests.size)return Promise.reject(Error("请等待当前操作完成。"));
    const requestId=crypto.randomUUID();
    if(button)button.disabled=true;
    return new Promise((resolve,reject)=>{
      workbenchRequests.set(requestId,{resolve,reject,button});
      channel.postMessage({action,requestId,...fields});
    });
  }
  function confirmPill(parent,label,confirm,action,fields,after=()=>{}) {
    let armed=false;
    const b=actionPill(parent,label,async b=>{
      if(!armed){armed=true;b.textContent=confirm;b.dataset.confirming="true";return;}
      await saveWorkbench(action,fields,b);after();
    },action);
    b.addEventListener("blur",()=>{armed=false;b.textContent=label;delete b.dataset.confirming;});
    b.addEventListener("keydown",e=>{if(e.key==="Escape"){armed=false;b.textContent=label;delete b.dataset.confirming;}});
    return b;
  }
  function editorCard(parent,label,value,max,changed,save,close) {
    const form=el("form","workbench-editor"),caption=el("label","",label),input=el("textarea","entry-prose");
    input.value=value;input.maxLength=max;input.rows=3;input.setAttribute("aria-label",label);caption.append(input);
    const actions=el("div","workbench-actions"),counter=el("span","workbench-counter"),error=el("p","workbench-error",editorErrors.get(label)||"");error.setAttribute("role","status");
    const update=()=>{counter.textContent=input.value.length+" / "+max;changed(input.value);};
    input.oninput=update;update();
    const submit=actionPill(actions,label,()=>{},"save-editor");submit.type="submit";submit.onclick=null;
    actionPill(actions,"取消",()=>close(),"cancel-editor");actions.append(counter);form.append(caption,actions,error);parent.append(form);
    form.onsubmit=async e=>{e.preventDefault();error.textContent="";editorErrors.delete(label);try{if(!input.value.trim())throw Error("请先写下想留下的话。");await save(input.value,submit);}catch(e){editorErrors.set(label,e.message);error.textContent=e.message;if(input.isConnected)input.focus();else if(state.activeNav==='books')renderBooks();else renderGrowth();}};
    input.addEventListener("keydown",e=>{if(e.key==="Escape"){e.stopPropagation();close();}});
    return input;
  }
  function diaryComposer(text) {
    if(typeof text==="string")diaryDraft=text.slice(0,600);
    diaryWriting=true;diaryDay="";bookFilter="全部";booksQuery="";booksSearch.value="";state.booksTab="diary";
    switchNav("books");renderBooks();
    requestAnimationFrame(()=>document.querySelector('#view-books .workbench-editor textarea')?.focus());
  }
  const booksTools=el("div","books-tools");
  const booksSearch=el("input","workbench-search");booksSearch.id="booksSearchInput";booksSearch.type="search";booksSearch.placeholder="筛选照片、日记或书名…";booksSearch.setAttribute("aria-label","筛选照片、日记或书名");
  booksSearch.oninput=()=>{booksQuery=booksSearch.value.trim().toLocaleLowerCase();renderBooks();};
  booksTools.append(booksSearch);actionPill(booksTools,"+ 记一笔日记",()=>diaryComposer(),"write-diary");
  const pauseJournal=actionPill(booksTools,"自动入册",b=>saveWorkbench("toggleJournalPause",{value:String(!journalPaused)},b),"toggleJournalPause");
  const rhythm=el("select","workbench-action");rhythm.id="readingRhythm";rhythm.setAttribute("aria-label","共读节奏");
  for(const [value,label] of [["default","共读 · 随缘分享"],["daily","共读 · 每日分享"],["muteToday","今天先不聊书"],["unmute","恢复共读分享"]]){const o=el("option","",label);o.value=value;rhythm.append(o);}
  rhythm.onchange=async()=>{try{await saveWorkbench("readingRhythm",{value:rhythm.value},rhythm);}catch(e){showToast(e.message);syncBooksTools();}};
  booksTools.append(rhythm);document.querySelector("#view-books .subview-header").append(booksTools);
  function syncBooksTools(){pauseJournal.textContent=journalPaused?"自动入册 · 已暂停":"自动入册 · 开启";pauseJournal.setAttribute("aria-pressed",String(!journalPaused));rhythm.value=readingMuted?"muteToday":readingDaily?"daily":"default";}
  function matchesBook(p){return !booksQuery || [p.title,p.author,p.genre,p.note,p.caption,p.summary,p.quote,p.comment,p.day,p.sourceText].join(" ").toLocaleLowerCase().includes(booksQuery);}
  function showAlbum(p){
    openRawImageModal(p.title,p.src);
    const content=modalSheet.querySelector(".sheet-body");
    content.append(el("p","workbench-meta","入册时间 · "+p.savedAt+" · 题注第 "+p.captionVersion+" 版"),el("p","diary-body entry-prose",p.caption),el("p","workbench-meta photo-note",p.reason));
    if(p.sourceText && p.sourceText.trim()!==p.title.trim())content.append(el("blockquote","entry-prose",p.sourceText));
    if(p.agencyNote){const details=el("details","agency-note");details.append(el("summary","","为什么想留这一页"),el("p","entry-prose",p.agencyNote));content.append(details);}
    const actions=el("div","workbench-actions");content.append(actions);sourceButton(actions,p.source);
    if(p.diaryDay)actionPill(actions,"查看当天日记",()=>{closeModal();diaryDay=p.diaryDay;state.booksTab="diary";bookFilter="全部";booksQuery="";booksSearch.value="";switchNav("books");renderBooks();booksContent.closest('.subview-scroll')?.scrollTo(0,0);},"photo-diary");
    confirmPill(actions,"撤回此页手记","确认撤回","withdrawAlbumPhoto",{value:p.source},closeModal);
  }
  function sourceButton(parent,id) {
    if(!id) return;
    const button=el("button","msg-source bare-control","定位原话"); button.type="button";
    button.onclick=()=>{closeModal();post("locate",id);};
    parent.append(button);
    return button;
  }
  function manage(parent, label, route) {
    const button = el("button","desktop-text-action",label); button.type = "button";
    button.onclick = () => post("manage",route); parent.append(button);
  }
  function tile(parent, style, title, detail, meta) {
    const row = el("article",style);
    if(meta)row.append(el("div","photo-card-foot",meta));
    row.append(el("div","photo-card-title",title),el("div",style==="diary-card"?"diary-body entry-prose":"diary-body",detail || ""));
    parent.append(row); return row;
  }
  function collection(parent, layout, label, route) {
    let sheet = parent.firstElementChild;
    let rows;
    if (sheet?.dataset.collection !== route) {
      sheet = el("div","archive-sheet");
      sheet.dataset.collection = route;
      rows = el("div","collection-rows");
      const directory=el("nav","archive-directory");directory.setAttribute("aria-label","手帐目录");sheet.append(directory,rows);
      parent.replaceChildren(sheet);
      manage(sheet,label,route);
    } else {
      // The outer sheet owns the mounted lens. Refresh only its foreground.
      rows = sheet.querySelector(":scope > .collection-rows");
      rows.replaceChildren();
    }
    rows.className = "collection-rows "+layout;
    return rows;
  }
  function directory(rows,title,options,selected,choose){
    const nav=rows.parentElement.querySelector(".archive-directory");
    let heading=nav.querySelector("strong");
    if(!heading){heading=el("strong","");nav.prepend(heading);}
    heading.textContent=title;
    const existing=[...nav.querySelectorAll(":scope > button")];
    if(existing.length===options.length && existing.every((button,i)=>button.textContent===options[i])){
      for(const button of existing){
        button.setAttribute("aria-pressed",String(button.textContent===selected));
        button.onclick=()=>choose(button.textContent);
      }
      return;
    }
    for(const button of existing)button.remove();
    for(const label of options){
      const btn=el("button","bare-control",label);btn.type="button";btn.setAttribute("aria-pressed",String(label===selected));
      btn.onclick=()=>choose(label);nav.append(btn);
    }
  }
  function stagger(rows){
    Array.from(rows.children).forEach((row,i)=>row.style.setProperty("--item-i",String(Math.min(i,8))));
  }
  function emptyPage(rows,message){
    const empty=el("div","empty-state journal-empty");
    const mark=el("span","paper-mark");mark.setAttribute("aria-hidden","true");empty.append(mark,el("p","",message));rows.append(empty);
  }
  renderBooks = () => {
    syncBooksTools();
    const photos = state.booksTab === "photos";
    document.querySelectorAll('[data-books-tab]').forEach(b=>{b.classList.toggle('active',b.dataset.booksTab===state.booksTab);b.setAttribute('aria-selected',String(b.dataset.booksTab===state.booksTab));});
    document.querySelectorAll('[data-books-tab]').forEach(b=>b.setAttribute('aria-pressed',String(b.dataset.booksTab===state.booksTab)));
    if(state.booksTab==='shelf'){renderShelf();return;}
    const sheet=collection(booksContent,photos?"photo-grid":"diary-stack","整理手记","books");
    if(photos){
      const months=[...new Set(album.map(p=>p.date.slice(0,7)))].sort().reverse();
      if(!months.includes(photoMonth))photoMonth="";
      directory(sheet,"入册 · "+album.length+" 张",["全部",...months],photoMonth||"全部",v=>{photoMonth=v==="全部"?"":v;renderBooks();});
    }else directory(sheet,"日记与阅读",["全部","日记短笺","共读摘录"],bookFilter,v=>{bookFilter=v;renderBooks();});
    if(!photos && diaryWriting){
      editorCard(sheet,"留进今天日记",diaryDraft,600,v=>diaryDraft=v,async(v,b)=>{await saveWorkbench("addDiaryNote",{value:v},b);diaryWriting=false;diaryDraft="";},()=>{diaryWriting=false;renderBooks();});
    }
    if(!photos && diaryDay){const filter=el("div","workbench-actions");filter.append(el("span","",diaryDay+" 的日记"));actionPill(filter,"查看全部日期",()=>{diaryDay="";renderBooks();});sheet.append(filter);}
    if(photos) for(const p of album.filter(p=>(!photoMonth||p.date.startsWith(photoMonth))&&matchesBook(p))) {
      const button = el("article","photo-card polaroid-card");
      const image = el("img",""); image.src=p.src; image.alt=p.title;
      const media=el("div","photo-card-media"); media.append(image);
      const preview=el("button","photo-preview bare-control");preview.type="button";preview.setAttribute("aria-label","查看照片："+p.title);preview.append(media);preview.onclick=()=>showAlbum(p);button.append(preview);
      const body = el("div","photo-card-body");
      body.append(el("div","photo-card-title",p.title),el("div","photo-card-caption entry-prose",p.caption),el("div","photo-card-foot",p.date));
      const footer=el("div","album-footer");footer.append(el("small","album-stamp","已入册"));sourceButton(footer,p.source);body.append(footer);button.append(body);
      button.dataset.albumId=p.id;button.onclick=e=>{if(!e.target.closest("button"))showAlbum(p);};
      const card=el("article","album-entry");card.append(button);sheet.append(card);
    } else {
      const entries=[...(bookFilter==="日记短笺"?[]:reading),...(bookFilter==="共读摘录"?[]:diary)].sort((a,b)=>(b.day||"").localeCompare(a.day||""));
      for(const d of entries.filter(d=>(!diaryDay || d.day===diaryDay)&&matchesBook(d))){
        if(!d.chapter){
          const row=tile(sheet,"diary-card",d.title,d.summary,d.day);row.dataset.diaryId=d.diaryId;
          const actions=el("div","workbench-actions");row.append(actions);sourceButton(actions,d.source);
          confirmPill(actions,"移除此段","确认移除","omitDiaryPassage",{value:d.diaryId});
          const photo=album.find(p=>p.id===d.albumId);
          if(photo)actionPill(actions,"看这张照片",()=>{state.booksTab="photos";photoMonth="";booksQuery="";booksSearch.value="";renderBooks();showAlbum(photo);},"diary-photo");
          continue;
        }
        const row=tile(sheet,"reading-card",d.title,d.chapter,d.day);
        row.dataset.pageId=d.pageId;
        row.append(el("blockquote","reading-quote",d.quote),el("small","","她的短笺"),el("p","entry-prose",d.feeling));
        if(d.comment)row.append(el("p","reading-comment","你的批注 · "+d.comment));
        const actions=el("div","workbench-actions");row.append(actions);
        if(d.chatSource)sourceButton(actions,d.chatSource);
        else {const source=el("button","msg-source bare-control","定位原话");source.disabled=true;source.title="这段阅读尚未在聊天中分享";actions.append(source);}
        actionPill(actions,d.comment?"修改批注":"写批注",()=>{commentDrafts.set(d.pageId,d.comment||"");renderBooks();document.querySelector('[data-page-id="'+d.pageId+'"] textarea')?.focus();},"edit-comment");
        if(commentDrafts.has(d.pageId))editorCard(row,"保存批注",commentDrafts.get(d.pageId),600,v=>commentDrafts.set(d.pageId,v),async(v,b)=>{await saveWorkbench("saveReadingComment",{pageId:d.pageId,value:v},b);commentDrafts.delete(d.pageId);},()=>{commentDrafts.delete(d.pageId);renderBooks();});
      }
    }
    stagger(sheet);
    if(!sheet.childElementCount)emptyPage(sheet,booksQuery?"没有符合筛选的手记。试试另一段文字。":photos?"还没有入册的照片。下次聊天时，可以分享一张你喜欢的风景。":"这里会收着她写下的日记和读过的篇章。");
  };
  renderGrowth = () => {
    const persona = state.growthTab === "persona";
    const sheet = collection(growthContent,persona?"persona-grid":"timeline-list","查看依据与修订","growth");
    if(persona)directory(sheet,learningEnabled?"成长学习 · 开启":"成长学习 · 暂停",["人格卡","成长历程"],"人格卡",v=>document.querySelector('[data-growth-tab="'+(v==="人格卡"?"persona":"timeline")+'"]').click());
    else {directory(sheet,"成长手帐",["全部历程","跨日成长","成长候选","兴趣枝条","自主审美","她的设定"],growthFilter,v=>{growthFilter=v;growthBranch='';renderGrowth();});renderPortrait(sheet);}
    if(persona) facts.forEach((f,i)=>tile(sheet,"persona-card",["她自己 · 本体底色","她眼中的你 · 相处印象","双方关系 · 共同脉络"][i],f));
    else for (const moment of moments.filter(m=>(growthFilter==="全部历程"||m.kind===growthFilter)&&(!growthBranch||m.branch===growthBranch))) {
      // The desktop bridge sends profile revisions as a title and an actor identifier.
      const revision = /^人格设定 · Rev (\d+)$/.exec(moment.title);
      let title = moment.title, detail = moment.body;
      if (revision) {
        title = revision[1] === "0" ? "初始人格设定" : "人格设定 · 第 "+revision[1]+" 版";
        if (detail === "user") detail = "你保存了这次修改。";
        else if (detail === "initial") detail = "使用默认设定。";
        else if (detail === "migration") detail = "沿用原有人格卡的设定。";
      }
      const entry=tile(sheet,"timeline-item",title,detail,moment.date === "0001-01-01" ? "" : moment.date);
      entry.dataset.momentId=moment.id;entry.classList.toggle('command-target',highlightMoment===moment.id);entry.tabIndex=-1;
      entry.dataset.kind=moment.kind;if(moment.series){entry.dataset.series=moment.series;entry.dataset.stage=moment.stage;entry.dataset.live=String(moment.live);}
      const edge=el("span","wc-card-edge");edge.setAttribute("aria-hidden","true");
      entry.prepend(edge,el("small","growth-kind",moment.kind));
      if(moment.delta)entry.append(el("p","workbench-meta","基线偏移 · "+moment.delta+" · "+moment.contexts));
      if(moment.current)entry.append(el("p","workbench-meta","当前她的设定"));
      const actions=el("div","workbench-actions");entry.append(actions);sourceButton(actions,moment.source);
      const fields=command=>({command,target:moment.series,revision:profileRevisionId});
      if(moment.live){
        if(moment.stage==="trial"){
          const approve=actionPill(actions,"确认合适",b=>saveWorkbench("growthAction",{...fields("approve"),target:moment.approveTarget},b),"approve");
          approve.disabled=!moment.approveTarget;if(approve.disabled)approve.title="尚无实际表现，发生后即可确认";
        }
        confirmPill(actions,"恢复原状","确认恢复","growthAction",fields("undo"));
      }
      if(moment.proposalSource){
        const id=moment.proposalSource,fields={command:"exclude",target:id,revision:profileRevisionId};entry.dataset.proposalSource=id;
        confirmPill(actions,"排除依据","确认排除","growthAction",fields);
        actionPill(actions,"补充说明",()=>{correctionDrafts.set(id,"");renderGrowth();document.querySelector('[data-proposal-source="'+id+'"] textarea')?.focus();},"explain-growth");
        if(correctionDrafts.has(id)){
          entry.append(el("p","workbench-meta","保存说明后，旧依据将退出学习。"));
          editorCard(entry,"保存说明并排除",correctionDrafts.get(id),400,v=>correctionDrafts.set(id,v),async(v,b)=>{await saveWorkbench("growthAction",{...fields,note:v},b);correctionDrafts.delete(id);},()=>{correctionDrafts.delete(id);renderGrowth();});
        }
      }
    }
    stagger(sheet);
    if(!sheet.childElementCount)sheet.append(el("div","empty-state journal-empty","相处中出现的变化，会按时间留在这里。"));
  };
  const deskSections=el("nav","desk-sections");
  deskSections.setAttribute("aria-label","控制台分区");
  const deskTitle=el("strong","desk-heading","控制台");
  const deskTabs=el("div","desk-tabs");
  const deskVersion=el("span","desk-version");
  const sectionLabels={memory:"记忆",role:"角色",behavior:"互动",api:"模型"};
  let activeDeskSection="memory",sentWallpaper,openProfileAfterDesk=false;
  for(const [section,label] of Object.entries(sectionLabels)){
    const button=el("button","seg-btn",label);
    button.type="button";button.dataset.section=section;button.dataset.deskSection=section;
    button.onclick=()=>{if(section!==activeDeskSection)post("deskSection",section);};
    deskTabs.append(button);
  }
  deskSections.append(deskTitle,deskTabs,deskVersion);appWindow.append(deskSections);
  function syncDeskWallpaper(){
    post("sceneTone",document.documentElement.dataset.sceneTone||"day");
    // The native editor and its navigation strip share a still from the moment of entry.
    // Encoding once here keeps the WebView bridge idle while the editor is open.
    const motionId=document.documentElement.dataset.wallMotion;
    const css=motionId || chatScene.style.getPropertyValue("--wallpaper-image").trim();
    const sceneBox=shellScene.getBoundingClientRect();
    const frameKey=[css,Math.round(sceneBox.width),Math.round(sceneBox.height),document.documentElement.dataset.sceneTone].join('|');
    if(frameKey===sentWallpaper)return;
    sentWallpaper=frameKey;
    const match=/^url\(["']?(data:image\/[\w+.-]+;base64,[\w+/=]+|https:\/\/media\.whalechat\.test\/[a-f0-9]{64}\.jpg)["']?\)$/.exec(css);
    post("deskWallpaper",motionId ? window.whaleWallMotion.snapshot() : match?match[1]:"");
  }
  function syncDeskHeader(section,revision){
    const open=Boolean(section);
    document.documentElement.classList.toggle("desk-docked",open);
    if(!open){
      sentWallpaper=undefined;
      if(openProfileAfterDesk){
        openProfileAfterDesk=false;
        requestAnimationFrame(() => {
          showAvatarProfile(document.getElementById("railAvatarBtn"));
          if (activeThread === whale) post("profile");
        });
      }
      return;
    }
    activeDeskSection=section==="sky"?"memory":section;
    if(state.activeNav!=="desk")originalNav("desk");
    for(const button of deskTabs.querySelectorAll("button")){
      const active=button.dataset.section===activeDeskSection;
      button.classList.toggle("active",active);button.setAttribute("aria-pressed",String(active));
    }
    deskVersion.textContent="人格卡 · 第 "+revision+" 版";
    syncDeskWallpaper();
  }
  renderDesk=()=>{};
  // The OS composites the real desktop after WebView paints. Leave a window through the
  // application's content so overlay text never competes with another line of chat.
  const appBody = appWindow.querySelector(".app-body");
  const sheets = [document.getElementById("wallpaperDialog"), profileDialog, modalSheet];
  function cutUnderlay(layer, overlay) {
    if (!overlay) { layer.style.removeProperty("--overlay-cut"); return; }
    const a = layer.getBoundingClientRect(), b = overlay.getBoundingClientRect();
    if (!a.width || !b.width) { layer.style.removeProperty("--overlay-cut"); return; }
    const x = b.left-a.left, y = b.top-a.top, X=x+b.width, Y=y+b.height;
    const r = Math.min(parseFloat(getComputedStyle(overlay).borderRadius)||0,b.width/2,b.height/2);
    const path = 'M0 0H'+a.width+'V'+a.height+'H0Z M'+(x+r)+' '+y+
      'H'+(X-r)+'Q'+X+' '+y+' '+X+' '+(y+r)+'V'+(Y-r)+'Q'+X+' '+Y+' '+(X-r)+' '+Y+
      'H'+(x+r)+'Q'+x+' '+Y+' '+x+' '+(Y-r)+'V'+(y+r)+'Q'+x+' '+y+' '+(x+r)+' '+y+'Z';
    layer.style.setProperty("--overlay-cut",'path(evenodd,"'+path+'")');
  }
  function alignOverlays() {
    const native = document.documentElement.matches(".desktop-alpha:not([data-photo])");
    const sheet = native && (sheets.find(el=>el.open) || (modalBackdrop.classList.contains("open") && modalSheet));
    cutUnderlay(appBody,sheet);
    cutUnderlay(messageList,native && (!quick.hidden?quick:!choices.hidden && choices));
  }
  const overlayLayout = new ResizeObserver(alignOverlays);
  for (const el of [appBody,messageList,choices,quick,...sheets]) overlayLayout.observe(el);
  const overlayState = new MutationObserver(alignOverlays);
  for (const el of sheets.slice(0,2)) overlayState.observe(el,{attributes:true,attributeFilter:["open"]});
  overlayState.observe(quick,{attributes:true,attributeFilter:["hidden"]});
  overlayState.observe(choices,{attributes:true,attributeFilter:["hidden"]});
  overlayState.observe(modalBackdrop,{attributes:true,attributeFilter:["class"]});
  overlayState.observe(document.documentElement,{attributes:true,attributeFilter:["class","data-photo"]});
  for (const el of sheets) el.addEventListener("animationend",alignOverlays);
  const originalNav = switchNav;
  switchNav = nav => {
    if (!["chat","books","desk","growth"].includes(nav)) return;
    if(nav==="desk" && state.activeNav!=="desk" && !busy)post("handoff",whale.draftText);
    setQuick(false); originalNav(nav); post("page", nav);
  };
  const originalMessages = renderMessages;
  let searchIndex=0,searchRows=[];
  const searchToggle=document.getElementById("chatFilterToggleBtn");
  const searchIcon=el("span","");searchIcon.id="chatSearchBtn";searchIcon.style.display="inline-flex";searchIcon.append(searchToggle.querySelector("svg"));searchToggle.append(searchIcon);
  chatFilterCount.setAttribute("role","status");
  const searchPrev=actionPill(chatFilterBar,"↑",()=>moveSearch(-1));searchPrev.id="chatSearchPrev";searchPrev.setAttribute("aria-label","上一个匹配");
  const searchNext=actionPill(chatFilterBar,"↓",()=>moveSearch(1));searchNext.id="chatSearchNext";searchNext.setAttribute("aria-label","下一个匹配");
  function moveSearch(direction){
    if(!searchRows.length)return;
    searchIndex=(searchIndex+direction+searchRows.length)%searchRows.length;
    searchRows.forEach((r,i)=>r.classList.toggle("search-current",i===searchIndex));
    chatFilterCount.textContent="第 "+(searchIndex+1)+" / "+searchRows.length+" 条";
    searchRows[searchIndex].scrollIntoView({block:"center",behavior:noMotion()?"instant":"smooth"});
  }
  function searchOpen(open){
    activeThread.chatFilterOpen=open;activeThread.chatFilterQuery="";chatFilterInput.value="";searchIndex=0;
    syncFilterVisibility();renderMessages(false,false);if(open)chatFilterInput.focus();else searchToggle.focus();
  }
  searchToggle.addEventListener("click",e=>{e.stopImmediatePropagation();searchOpen(!activeThread.chatFilterOpen);},true);
  document.getElementById("chatFilterCloseBtn").addEventListener("click",e=>{e.stopImmediatePropagation();searchOpen(false);},true);
  chatFilterInput.addEventListener("input",e=>{e.stopImmediatePropagation();activeThread.chatFilterQuery=chatFilterInput.value;searchIndex=0;renderMessages(false,false);moveSearch(0);},true);
  window.addEventListener("keydown",e=>{
    if(state.activeNav!=="chat" || modalBackdrop.classList.contains("open"))return;
    if((e.ctrlKey||e.metaKey)&&e.key.toLowerCase()==="f"){e.preventDefault();e.stopImmediatePropagation();if(!activeThread.chatFilterOpen)searchOpen(true);else chatFilterInput.focus();}
    else if(activeThread.chatFilterOpen && (e.key==="Escape" || e.key==="Enter" && e.target===chatFilterInput && !e.isComposing)){
      e.preventDefault();e.stopImmediatePropagation();e.key==="Escape"?searchOpen(false):moveSearch(e.shiftKey?-1:1);
    }
  },true);
  function messageTools(){
    const query=activeThread.chatFilterOpen?activeThread.chatFilterQuery.trim().toLocaleLowerCase():"";
    searchRows=query?[...messageList.querySelectorAll('.msg-row')]:[];searchIndex=Math.min(searchIndex,Math.max(0,searchRows.length-1));
    chatFilterCount.textContent=query?"第 "+(searchRows.length?searchIndex+1:0)+" / "+searchRows.length+" 条":"";
    searchPrev.disabled=searchNext.disabled=!searchRows.length;
    if(activeThread!==whale)return;
    const byId=new Map(whale.messages.map(m=>[m.id,m]));
    for(const row of messageList.querySelectorAll('.msg-row')){
      const m=byId.get(row.dataset.msgId);if(!m)continue;
      if(query){
        const body=row.querySelector('.bubble-text'),text=m.text;let offset=0,pos;body.replaceChildren();
        while((pos=text.toLocaleLowerCase().indexOf(query,offset))>=0){body.append(document.createTextNode(text.slice(offset,pos)),el("mark","search-hit",text.slice(pos,pos+query.length)));offset=pos+query.length;}
        body.append(document.createTextNode(text.slice(offset)));body.style.whiteSpace="pre-wrap";row.classList.toggle('search-current',row===searchRows[searchIndex]);
      }
      const actions=el("div","bubble-tools");actions.setAttribute("role","group");actions.setAttribute("aria-label","消息操作");
      actionPill(actions,"复制",async()=>{
        try{await navigator.clipboard.writeText(m.text);}catch{
          const field=el("textarea","");field.value=m.text;field.style.cssText="position:fixed;opacity:0;pointer-events:none";document.body.append(field);field.select();const ok=document.execCommand('copy');field.remove();if(!ok)throw Error("复制未完成，请选中文字复制。");
        }showToast("已复制消息");
      },"copy-message");
      actionPill(actions,"留进日记",()=>diaryComposer(m.text),"message-diary");row.querySelector('.msg-content-col').append(actions);
    }
  }
  renderMessages = (scroll, animateArrival) => {
    originalMessages(scroll, animateArrival);
    messageTools();
    window.WhaleEmbodied?.decorate(activeThread===whale?whale.messages:[]);
    showTyping();
    if (activeThread !== whale || !hasOlder) return;
    const button = document.createElement("button");
    button.type = "button"; button.className = "desktop-text-action desktop-history-more";
    button.textContent = "查看更早的消息";
    button.onclick = () => { earlierHeight = messageList.scrollHeight; post("older"); };
    messageList.prepend(button);
  };
  // Preserve the existing photo sheet while adding modal keyboard semantics.
  const previousOpenModal=openModal,previousCloseModal=closeModal;let modalReturn,modalInert=[];
  openModal=html=>{
    if(!modalBackdrop.classList.contains('open'))modalReturn=document.activeElement;
    previousOpenModal(html);modalSheet.setAttribute('role','dialog');modalSheet.setAttribute('aria-modal','true');modalSheet.setAttribute('aria-label','照片手记');
    for(let child=modalBackdrop;child && child!==document.body;child=child.parentElement){for(const sibling of child.parentElement.children){if(sibling!==child && !sibling.inert){sibling.inert=true;modalInert.push(sibling);}}}
    modalSheet.querySelector('[data-close-modal]')?.focus();
  };
  closeModal=()=>{previousCloseModal();for(const node of modalInert)node.inert=false;modalInert=[];if(modalReturn?.isConnected)modalReturn.focus();modalReturn=null;};
  modalBackdrop.addEventListener('keydown',e=>{
    if(e.key==='Escape'){e.stopPropagation();closeModal();}
    if(e.key!=='Tab')return;
    const items=[...modalSheet.querySelectorAll('button:not(:disabled),input,textarea,select,summary,[tabindex="0"]')].filter(e=>e.getClientRects().length);
    const first=items[0],last=items.at(-1);if(e.shiftKey&&document.activeElement===first){e.preventDefault();last?.focus();}else if(!e.shiftKey&&document.activeElement===last){e.preventDefault();first?.focus();}
  });
  let activityTimer;
  draftInput.addEventListener("input", () => {
    clearTimeout(activityTimer);
    activityTimer = setTimeout(() => post("touch"), 400);
  });
  function submit() {
    if (activeThread !== whale) return;
    if (busy) { post("cancel"); return; }
    if (submitting || (!draftInput.value.trim() && !whale.attachments.length)) return;
    submitting = true; sentDraft = draftInput.value; updateEditor(); post("send", sentDraft);
    window.WhaleEffects?.gravityBubble(draftInput.closest('.composer-wrap'),{pull:1,viscosity:.8,speed:2,amplitude:1.2,mode:'A',text:sentDraft.trim()||'分享了一张照片'});
  }
  sendBtn.addEventListener("click", event => { event.stopImmediatePropagation(); submit(); }, true);
  draftInput.addEventListener("keydown", event => {
    if (event.key !== "Enter" || event.shiftKey || event.isComposing || event.keyCode === 229) return;
    event.stopImmediatePropagation(); event.preventDefault();
    if (!event.repeat && !busy) submit();
  }, true);
  for (const option of choices.querySelectorAll("[data-pick]")) {
    if (option.dataset.pick === "image") continue;
    option.disabled = true; option.title = "当前会话引擎仅接收照片";
  }
  choices.addEventListener("click", event => {
    const option = event.target.closest("[data-pick]");
    if (!option) return;
    event.stopImmediatePropagation(); toggleChoices(false);
    if (option.dataset.pick === "image" && activeThread === whale) post("photo");
  }, true);
  attachmentTray.addEventListener("click", event => {
    const button = event.target.closest("[data-remove-attach]");
    if (button) { event.stopImmediatePropagation(); post("removePhoto", button.dataset.removeAttach); }
  }, true);
  document.getElementById("railAvatarBtn").addEventListener("click",event=>{
    if(!document.documentElement.classList.contains("desk-docked"))return;
    event.stopImmediatePropagation();
    openProfileAfterDesk=true;
    switchNav("chat");
  },true);
  for (const id of ["compactProfileBtn","railAvatarBtn"]) {
    document.getElementById(id).addEventListener("click", () => { if(activeThread === whale) post("profile"); });
  }
  channel.addEventListener("message", ({data}) => {
    switch(data.kind) {
      case "historyStart": pendingHistory = []; hasOlder = data.older; break;
      case "historyBatch":
        for (const m of data.messages) {
          const role = ({roleplay:"剧情",out_of_character:"戏外",unknown:"未归属，不学习"})[m.scope];
          if (role) m.time += " · " + role;
          else if (m.proactive) m.time += " · 回访";
          pendingHistory.push(m);
        }
        break;
      case "historyEnd": {
        const follow = firstSnapshot || messageList.scrollHeight - messageList.clientHeight - messageList.scrollTop < 64;
        whale.messages = pendingHistory;
        if (activeThread === whale) {
          renderMessages(follow && !earlierHeight, !firstSnapshot);
          if (earlierHeight) messageList.scrollTop += messageList.scrollHeight - earlierHeight;
        }
        earlierHeight = 0; renderIndex(); window.WhaleEmbodied?.history(whale.messages,firstSnapshot);firstSnapshot = false; break;
      }
      case "editor": {
        document.documentElement.dataset.ownedWindows=String(data.ownedWindows);
        hostReady=true;
        companion=data.companion||{};recalling=data.recalling;
        if(!data.busy){thought="";thoughtStatus="";}
        busy = data.busy; model = data.model; notice = data.notice; retry = data.retry;
        const hasSubmitted = submitting || sentDraft !== "";
        if (hasSubmitted || data.draft !== lastHostDraft) {
          whale.draftText = data.draft;
          if (activeThread === whale) draftInput.value = data.draft;
        }
        lastHostDraft = data.draft;
        submitting = false; if (!busy) sentDraft = "";
        whale.attachments = data.photos.map((src,i) => ({id:String(i),src,kind:"image",title:"照片 "+(i+1)}));
        if(activeThread === whale) renderAttachments();
        updateEditor(); document.querySelector(".stage-root").classList.add("connected"); break;
      }
      case "thinking": thought=data.text;thoughtStatus=data.status;showHeader();showTyping();window.WhaleEmbodied?.update({thought,busy,recalling});break;
      case "profile":
        whale.person.facts = data.facts; whale.presence = {mood:data.mood,thought:data.thought};
        window.WhaleEmbodied?.update({mood:data.mood});
        showHeader();if(profileDialog.open && activeThread === whale) renderAvatarPresence();
        break;
      case "locate": locateMessage(data.id); break;
      case "windowState":
        document.documentElement.classList.toggle("desktop-minimized",data.minimized===true);
        document.documentElement.classList.toggle("desktop-alpha",data.desktopBackdrop === true);
        document.getElementById("glassAdjustments").hidden=!data.desktopBackdrop;
        if(data.desktopBackdrop) {
          unmount(appWindow);
          // Replace screen-space backdrop filters created before the native handshake.
          // Only the artwork is sampled by these lenses; text and icons stay in the foreground.
          for(const [host,entry] of Array.from(live)) {
            if(entry.surface.mode==="backdrop") { unmount(host); mount(host); }
          }
        } else mount(appWindow);
        applyMaterial(data.desktopBackdrop);
        document.querySelector('[data-wall="default"] span:last-child').textContent=data.desktopBackdrop ? "透出桌面" : "默认";
        windowState(data.maximized); break;
      case "bookDestination":
        state.booksTab=data.tab||'photos';pendingBookTarget=data.id||'';booksQuery='';booksSearch.value='';diaryDay=state.booksTab==='diary'?pendingBookTarget:'';photoMonth='';bookFilter='全部';
        originalNav('books');renderBooks();booksSearch.focus();break;
      case "navigate":
        if (state.activeNav !== data.page) originalNav(data.page);
        break;
      case "openCommands": window.WhaleCommands?.open();break;
      case "commandIndexReady": window.dispatchEvent(new Event('whale-command-index'));break;
      case "workbenchResult": {
        const pending=workbenchRequests.get(data.requestId);
        if(pending){workbenchRequests.delete(data.requestId);if(pending.button)pending.button.disabled=false;data.ok?pending.resolve(data):pending.reject(Error(data.text));}
        showToast(data.text);break;
      }
      case "bookshelf": shelfBooks=data.books;shelfStatus=data.status;if(state.activeNav==='books'&&state.booksTab==='shelf')renderBooks();break;
      case "bookStart": album=[]; diary=[];journalPaused=data.journalPaused;readingDaily=data.readingDaily;readingMuted=data.readingMuted;syncBooksTools();break;
      case "album": album.push(data); break;
      case "diary": diary=data.items;reading=data.reading||[]; if(state.activeNav==="books"){renderBooks();if(pendingBookTarget&&state.booksTab==='photos'){const p=album.find(p=>p.id===pendingBookTarget);if(p)showAlbum(p);}pendingBookTarget='';} break;
      case "growth": portrait=data.portrait;moments=data.moments; facts=data.facts;profileRevisionId=data.profileRevisionId;learningEnabled=data.learningEnabled;if(state.activeNav==="growth")renderGrowth(); break;
      case "viewportInset":
        document.documentElement.style.setProperty("--host-right",data.right+"px");
        document.documentElement.style.setProperty("--host-bottom",data.bottom+"px");
        break;
      case "deskLayout":
        document.documentElement.classList.toggle("desk-side",data.side);
        appWindow.parentElement.style.setProperty("--desk-full-width",data.width+"px");
        appWindow.parentElement.style.setProperty("--desk-full-height",data.height+"px");
        // Reframe the shared still after the host's new geometry reaches the canvas.
        requestAnimationFrame(()=>requestAnimationFrame(()=>{
          if(document.documentElement.classList.contains('desk-docked'))syncDeskWallpaper();
        }));break;
      case "deskSection": syncDeskHeader(data.section,data.revision);break;
      case "notice": showToast(data.text); break;
      case "speechReceipt": window.WhaleEmbodied?.receipt(data);break;
    }
  });
  // Keep only ledger identifiers in the palette; resolve them against the current snapshot on execution.
  window.WhaleWorkbench={
    get ready(){return hostReady;},
    request:()=>post('commandIndex'),open:()=>post('commandOpen'),close:cancel=>post('commandClose',cancel?'cancel':'execute'),
    commands(){
      const entries=[];const add=(category,label,action,value,detail='')=>entries.push({category,label,action,value,detail});
      for(const [label,value] of [['对话','chat'],['潮汐手记 · 照片','photos'],['潮汐手记 · 日记与阅读','diary'],['潮汐手记 · 她的书架','shelf'],['成长历程','growth']])add('页面与工作台',label,'view',value);
      for(const [label,value] of [['角色配置','role'],['模型连接','api'],['记忆星图','sky'],['本机检索与设备','devices']])add('页面与工作台','控制台 · '+label,'desk',value);
      add('页面与工作台','打开灵动动效展板','gallery','');
      for(const b of shelfBooks)add('书架与共读',b.title,'book',b.id,[b.author,b.region,b.genre,`已读 ${b.read} / ${b.total} 节`].join(' · '));
      for(const d of diary)add('手记与照片',d.day+' · '+d.title,'diary',d.diaryId,'日记 · '+d.summary);
      for(const p of album)add('手记与照片',p.title||'照片手记','photo',p.id,'照片 · '+(p.caption||p.sourceText||''));
      for(const m of moments)add('成长与偏好',m.title,'growth',m.id,m.kind+' · '+m.date+' · '+m.body);
      for(const [value,label] of [['auto','自动'],['dawn','晨雾雪岭'],['day','晴海礁湾'],['dusk','暮色蓝调'],['night','星潮灯塔']])add('海岸四时与声息','时段: '+label,'phase',value);
      for(const [value,label] of [['off','关闭'],['soft','轻柔'],['immersive','沉浸']])add('海岸四时与声息','环境潮音: '+label,'audio',value);
      add('海岸四时与声息','语音轻读: '+(window.WhaleEmbodied.status.enabled?'关闭':'开启'),'voice','');
      add('海岸四时与声息','安静模式: '+(companion.quiet?'关闭':'开启'),'quiet','');return entries;
    },
    run(command){
      closeModal();const {action,value}=command;
      const books=tab=>{booksQuery='';booksSearch.value='';diaryDay='';photoMonth='';bookFilter='全部';shelfFilter='全部书目';state.booksTab=tab;switchNav('books');renderBooks();};
      if(action==='view'){if(['photos','diary','shelf'].includes(value))books(value);else {if(value==='growth'){state.growthTab='timeline';growthFilter='全部历程';growthBranch='';}switchNav(value);} }
      else if(action==='gallery')window.WhaleEffects.openGallery();
      else if(action==='desk'){switchNav('desk');post('deskSection',value);}
      else if(action==='book'){const b=shelfBooks.find(b=>b.id===value);if(b){books('shelf');openReader(b);}}
      else if(action==='photo'){const p=album.find(p=>p.id===value);if(p){books('photos');showAlbum(p);}}
      else if(action==='diary'){const d=diary.find(d=>d.diaryId===value);if(d){books('diary');diaryDay=d.day;renderBooks();}}
      else if(action==='growth'){const m=moments.find(m=>m.id===value);if(m){state.growthTab='timeline';growthFilter=m.kind;growthBranch='';highlightMoment=m.id;switchNav('growth');renderGrowth();requestAnimationFrame(()=>{const target=[...growthContent.querySelectorAll('[data-moment-id]')].find(e=>e.dataset.momentId===value);target?.scrollIntoView({block:'center',behavior:noMotion()?'instant':'smooth'});target?.focus({preventScroll:true});});}}
      else if(action==='phase'){
        const coast=document.querySelector('[data-wall="coast"]');if(coast.getAttribute('aria-pressed')!=='true')coast.click();
        document.querySelector('#coastPhasePicker [data-phase="'+value+'"]').click();
      }
      else if(action==='audio')window.WhaleCoastalAudio.choose(value);
      else if(action==='voice')window.WhaleEmbodied.setEnabled(!window.WhaleEmbodied.status.enabled);
      else if(action==='quiet'){switchNav('chat');shortcut('quickQuiet','toggle',companion.quiet);}
    }
  };
  window.WhaleEmbodied?.init({post:data=>channel.postMessage(data),toast:showToast});
  selectThread("whale");
  post("ready");
})();
