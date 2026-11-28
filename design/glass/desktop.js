/* Host adapter for the installed WhaleChat desktop application. */
(() => {
  if (!document.documentElement.classList.contains("desktop-live")) return;
  const channel = window.chrome.webview;
  const post = (action, value = "") => {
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
    const radius=root.classList.contains("window-maximized")?0:14;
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
    bubbleGlass.invalidate();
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
  function updateEditor() {
    const live = activeThread === whale;
    draftInput.disabled = !live;
    draftInput.readOnly = live && (busy || submitting);
    sendBtn.disabled = !live || (submitting && !busy);
    attachmentButton.disabled = !live || busy || submitting;
    draftInput.placeholder = live ? "和鲸鱼娘说点什么…" : "角色预览 · 会话尚未接入";
    whale.inFlight = busy;
    whale.status = notice || model;
    renderSendState();
    if (live && retry && notice) {
      const button = document.createElement("button");
      button.type = "button"; button.className = "desktop-text-action"; button.textContent = "重新读取";
      button.onclick = () => post("retry"); sendStatusText.append(button);
    }
  }
  const originalSelect = selectThread;
  selectThread = id => { originalSelect(id); updateEditor(); };
  document.title = "WhaleChat · 会话";
  let album = [], diary = [], moments = [], facts = [];
  const el = (tag, style, text = "") => {
    const node = document.createElement(tag); node.className = style; node.textContent = text; return node;
  };
  function sourceButton(parent,id) {
    if(!id) return;
    const button=el("button","msg-source bare-control","定位原话"); button.type="button";
    button.onclick=()=>{closeModal();post("locate",id);};
    parent.append(button);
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
      sheet.append(rows);
      parent.replaceChildren(sheet);
      manage(parent,label,route);
    } else {
      // The outer sheet owns the mounted lens. Refresh only its foreground.
      rows = sheet.querySelector(":scope > .collection-rows");
      rows.replaceChildren();
    }
    rows.className = "collection-rows "+layout;
    return rows;
  }
  renderBooks = () => {
    const photos = state.booksTab === "photos";
    const sheet=collection(booksContent,photos?"photo-grid":"diary-stack","整理手记","books");
    if(photos) for(const p of album) {
      const button = el("button","photo-card"); button.type = "button";
      const image = el("img",""); image.src=p.src; image.alt=p.title;
      const media=el("div","photo-card-media"); media.append(image); button.append(media);
      const body = el("div","photo-card-body");
      body.append(el("div","photo-card-title",p.title),el("div","photo-card-caption entry-prose",p.caption),el("div","photo-card-foot",p.date));
      button.append(body);
      button.onclick=()=>{
        openRawImageModal(p.title,p.src);
        const content=modalSheet.querySelector(".sheet-body");
        content.append(el("div","diary-body entry-prose",p.caption),el("div","photo-card-foot",p.reason));
        sourceButton(content,p.source);
      };
      sheet.append(button);
    } else for(const d of diary) sourceButton(tile(sheet,"diary-card",d.title,d.summary,d.day),d.source);
    if (!sheet.childElementCount) sheet.append(el("div","empty-state",photos ? "还没有入册的照片" : "日记本还是空的"));
  };
  renderGrowth = () => {
    const persona = state.growthTab === "persona";
    const sheet = collection(growthContent,persona?"persona-grid":"timeline-list","查看依据与修订","growth");
    if(persona) facts.forEach((f,i)=>tile(sheet,"persona-card",["她自己","她眼中的你","双方关系"][i],f));
    else for (const moment of moments) {
      // The desktop bridge sends profile revisions as a title and an actor identifier.
      const revision = /^人格设定 · Rev (\d+)$/.exec(moment.title);
      let title = moment.title, detail = moment.body;
      if (revision) {
        title = revision[1] === "0" ? "初始人格设定" : "人格设定 · 第 "+revision[1]+" 版";
        if (detail === "user") detail = "你保存了这次修改。";
        else if (detail === "initial") detail = "使用默认设定。";
        else if (detail === "migration") detail = "沿用原有人格卡的设定。";
      }
      tile(sheet,"timeline-item",title,detail,moment.date === "0001-01-01" ? "" : moment.date);
    }
    if(!sheet.childElementCount)sheet.append(el("div","empty-state","暂无成长记录"));
  };
  const deskSections=el("nav","desk-sections");
  deskSections.setAttribute("aria-label","控制台分区");
  const deskTitle=el("strong","desk-heading","控制台");
  const deskTabs=el("div","seg-group desk-tabs");
  const deskVersion=el("span","desk-version");
  const sectionLabels={memory:"记忆",role:"角色",behavior:"互动",api:"模型"};
  let activeDeskSection="memory",sentWallpaper,openProfileAfterDesk=false;
  for(const [section,label] of Object.entries(sectionLabels)){
    const button=el("button","seg-btn",label);
    button.type="button";button.dataset.section=section;
    button.onclick=()=>{if(section!==activeDeskSection)post("deskSection",section);};
    deskTabs.append(button);
  }
  deskSections.append(deskTitle,deskTabs,deskVersion);appWindow.append(deskSections);
  function syncDeskWallpaper(){
    // The native editor and its navigation strip share a still from the moment of entry.
    // Encoding once here keeps the WebView bridge idle while the editor is open.
    const motionId=document.documentElement.dataset.wallMotion;
    const css=motionId || chatScene.style.getPropertyValue("--wallpaper-image").trim();
    if(css===sentWallpaper)return;
    sentWallpaper=css;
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
        requestAnimationFrame(()=>document.getElementById("railAvatarBtn").click());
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
    cutUnderlay(messageList,native && !choices.hidden && choices);
  }
  const overlayLayout = new ResizeObserver(alignOverlays);
  for (const el of [appBody,messageList,choices,...sheets]) overlayLayout.observe(el);
  const overlayState = new MutationObserver(alignOverlays);
  for (const el of sheets.slice(0,2)) overlayState.observe(el,{attributes:true,attributeFilter:["open"]});
  overlayState.observe(choices,{attributes:true,attributeFilter:["hidden"]});
  overlayState.observe(modalBackdrop,{attributes:true,attributeFilter:["class"]});
  overlayState.observe(document.documentElement,{attributes:true,attributeFilter:["class","data-photo"]});
  for (const el of sheets) el.addEventListener("animationend",alignOverlays);
  const originalNav = switchNav;
  switchNav = nav => {
    if (!["chat","books","desk","growth"].includes(nav)) return;
    if(nav==="desk" && state.activeNav!=="desk" && !busy)post("handoff",whale.draftText);
    originalNav(nav); post("page", nav);
  };
  const originalMessages = renderMessages;
  renderMessages = (scroll, animateArrival) => {
    originalMessages(scroll, animateArrival);
    if (activeThread !== whale || !hasOlder) return;
    const button = document.createElement("button");
    button.type = "button"; button.className = "desktop-text-action desktop-history-more";
    button.textContent = "查看更早的消息";
    button.onclick = () => { earlierHeight = messageList.scrollHeight; post("older"); };
    messageList.prepend(button);
  };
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
        earlierHeight = 0; renderIndex(); firstSnapshot = false; break;
      }
      case "editor": {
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
      case "profile":
        whale.person.facts = data.facts; whale.presence = {mood:data.mood,thought:data.thought};
        if(profileDialog.open && activeThread === whale) renderAvatarPresence();
        break;
      case "locate": locateMessage(data.id); break;
      case "windowState":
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
      case "navigate":
        if (state.activeNav !== data.page) originalNav(data.page);
        break;
      case "bookStart": album=[]; diary=[]; break;
      case "album": album.push(data); break;
      case "diary": diary=data.items; if(state.activeNav==="books")renderBooks(); break;
      case "growth": moments=data.moments; facts=data.facts; if(state.activeNav==="growth")renderGrowth(); break;
      case "viewportInset":
        document.documentElement.style.setProperty("--host-right",data.right+"px");
        document.documentElement.style.setProperty("--host-bottom",data.bottom+"px");
        break;
      case "deskLayout":
        document.documentElement.classList.toggle("desk-side",data.side);
        appWindow.parentElement.style.setProperty("--desk-full-width",data.width+"px");
        appWindow.parentElement.style.setProperty("--desk-full-height",data.height+"px");break;
      case "deskSection": syncDeskHeader(data.section,data.revision);break;
      case "notice": showToast(data.text); break;
    }
  });
  selectThread("whale");
  post("ready");
})();
