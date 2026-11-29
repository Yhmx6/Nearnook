const fs=require('fs'),path=require('path'),assert=require('assert/strict');
module.exports=async({phase,click,wait,evaluate,call,evidence,contrastThreshold=4.8})=>{
 const checks=[],contrasts=[];
 const hand=selector=>evaluate(`(()=>{const e=document.querySelector(${JSON.stringify(selector)});return !!e&&getComputedStyle(e).fontFamily.startsWith('\"Whale Hand\"')})()`);const check=(ok,msg)=>{assert(ok,msg);checks.push(msg);console.log('PASS '+msg)};const pause=ms=>new Promise(r=>setTimeout(r,ms));
 const run=async(action,value)=>{
  await evaluate(`WhaleWorkbench.run({action:${JSON.stringify(action)},value:${JSON.stringify(value)}})`);
  // Navigation requests page data from the host. A fixed 300 ms is not a receipt.
  const ready=action==='view'?{photos:'#view-books .photo-card-caption',diary:'#view-books .diary-body',shelf:'#view-books .shelf-book',growth:'#view-growth .living-portrait'}[value]:null;
  if(ready)await wait(`!!document.querySelector(${JSON.stringify(ready)})`,value+' 真实页面数据返回');
 };
 const shot=async name=>{await pause(450);let r=await call('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(evidence,'screens',name+'.png'),Buffer.from(r.data,'base64'));};
 await wait('WhaleWorkbench.ready','真实宿主');
 if(phase==='v37-ready'){await wait("document.documentElement.dataset.ownedWindows==='0'",'宿主无子窗口');return;}
 if(phase==='v37-preview'){check(await evaluate("document.documentElement.dataset.ownedWindows==='0'"),'真实 EXE 页内预览 OwnedWindows.Count == 0');return;}
 if(phase==='v37-role'){await evaluate("chrome.webview.postMessage({action:'manage',value:'growth'})");await pause(500);return;}
 if(phase==='v37-devices'){await run('desk','devices');await pause(500);return;}
 if(phase==='v37-album'||phase==='v37-diary'){await wait(`document.querySelector('[data-books-tab=${phase==='v37-album'?'photos':'diary'}]').classList.contains('active')`,'原生入口页内返回手记');check(await evaluate("document.documentElement.dataset.ownedWindows==='0'"),phase+' 同窗导航且 OwnedWindows.Count == 0');return;}
 await run('view','chat');await evaluate("WhaleScenery.choose('day')");await pause(650);
 await evaluate('document.fonts.ready');check(await evaluate(`Promise.all([document.fonts.load('19px "Whale Hand"','Dear sea 2026/11/29'),document.fonts.load('19px "Whale Hand"','我想在这一页多停一会儿')]).then(a=>a.every(x=>x.length>0))`),'两个 Unicode 字段字体实际加载');
 check(await evaluate("getComputedStyle(document.querySelector('.chat-header'),'::before').maskImage.match(/linear-gradient/g).length===2 && getComputedStyle(document.querySelector('.chat-header'),'::before').maskComposite.split(',')[0]==='intersect'"),'聊天标题横纵双轴羽化');await shot('01-chat-day');
 await evaluate("WhaleScenery.choose('night')");await shot('02-chat-night');await evaluate("WhaleScenery.choose('day')");
 await click('#railAvatarBtn');await wait("document.querySelector('#avatarProfileDialog').open",'资料弹层');check(await hand('#profileThought'),'伴侣心声手写');await click('#avatarProfileClose');await click('#wallpaperOpen');await shot('03-wallpaper');await click('#wallpaperDialog .close-btn');
 await run('view','photos');await pause(300);check(await hand('.photo-card-caption'),'照片卡题注手写');await shot('04-photo-journal');await click('.photo-card');check(await hand('#modalSheet .diary-body')&&await hand('#modalSheet .photo-note'),'照片弹层题注与选页理由手写');await shot('11-photo-note');await click('[data-close-modal]');
 await run('view','diary');await pause(300);check(await hand('.diary-body')&&await hand('.reading-card .entry-prose'),'日记与共读短笺手写');await click('[data-action=write-diary]');check(await hand('.workbench-editor textarea'),'日记编辑器手写');await shot('05-diary');await run('view','photos');
 await run('view','growth');await pause(300);check(await hand('.portrait-reflection'),'成长自省手写');
 check(await evaluate(`(()=>{const items=[...document.querySelectorAll('#view-growth .timeline-item :is(.entry-prose,.diary-body)')];return items.length>0&&items.every(e=>getComputedStyle(e).fontFamily.startsWith('"Whale Sarasa"'))})()`),'成长规则与审计描述保持 UI 字体');await shot('06-growth');
 await run('view','shelf');await pause(700);
 check(await hand('.shelf-book p'),'书卡短笺使用手写');check(await hand('.discovery-banner p'),'自主找书心愿手写');
 await call('DOM.enable');await call('CSS.enable');let doc=await call('DOM.getDocument');let node=await call('DOM.querySelector',{nodeId:doc.root.nodeId,selector:'.shelf-book[data-book-id="key-v1"] p'});
 if(!node.nodeId)node=await call('DOM.querySelector',{nodeId:doc.root.nodeId,selector:'.shelf-book p'});
 const fonts=await call('CSS.getPlatformFontsForNode',{nodeId:node.nodeId});fs.writeFileSync(path.join(evidence,'glyph-fonts.json'),JSON.stringify(fonts,null,2));
 check(fonts.fonts.some(f=>/Charm/.test(f.familyName))&&fonts.fonts.some(f=>/Jason|清松/.test(f.familyName))&&!fonts.fonts.some(f=>/Klee|クレー/.test(f.familyName)),'实际英数 Charm 与中文清松2，无 Klee 句中切换');
 await evaluate(`(()=>{const p=document.createElement('p');p.id='handwriting-continuity-probe';p.textContent='她还没有读到这里等下一次翻开独立反馈达到跨日跨情境门槛现在挺安静的我想听听你今天遇见了什么';document.querySelector('.shelf-book').append(p)})()`);await evaluate('document.fonts.ready');
 const probe=await call('DOM.querySelector',{nodeId:doc.root.nodeId,selector:'#handwriting-continuity-probe'}),probeFonts=await call('CSS.getPlatformFontsForNode',{nodeId:probe.nodeId});
 check(probeFonts.fonts.length===1&&/Jason|清松/.test(probeFonts.fonts[0].familyName)&&probeFonts.fonts[0].isCustomFont,'指定常见中文整句仅清松2一款字体渲染');fs.writeFileSync(path.join(evidence,'glyph-continuity.json'),JSON.stringify(probeFonts,null,2));await evaluate("document.querySelector('#handwriting-continuity-probe').remove()");
 check(await evaluate("getComputedStyle(document.querySelector('.shelf-progress-fill')).backgroundImage.includes('linear-gradient')"),'多色渐变进度');
 await shot('12-bookshelf-day');
 for(const tone of ['dawn','day','dusk','night']){
  await evaluate(`WhaleScenery.choose('${tone}')`);await pause(750);
  const c=await require('./GlassTextContrast.cjs').auditText(call,evaluate,x=>x('Page.captureScreenshot',{format:'png'}),contrastThreshold);contrasts.push({tone,...c});fs.writeFileSync(path.join(evidence,'hand-'+tone+'-contrast.json'),JSON.stringify(c,null,2));check(c.minimum>=contrastThreshold&&!c.failures.length,'手写书架 '+tone+' 对比 '+c.minimum);
 }
 for(const tone of ['dawn','day','dusk','night'])for(const view of ['chat','photos','diary','growth']){
  await evaluate(`WhaleScenery.choose('${tone}')`);await run('view',view);await pause(750);
  const c=await require('./GlassTextContrast.cjs').auditText(call,evaluate,x=>x('Page.captureScreenshot',{format:'png'}),contrastThreshold);contrasts.push({tone: view+'-'+tone,...c});fs.writeFileSync(path.join(evidence,view+'-'+tone+'-contrast.json'),JSON.stringify(c,null,2));check(c.minimum>=contrastThreshold&&!c.failures.length,view+' '+tone+' 对比 '+c.minimum);
 }
 await evaluate("WhaleScenery.choose('day')");await run('book','key-v1');await pause(500);
 check(await evaluate("getComputedStyle(document.querySelector('.reader-text')).fontFamily.startsWith('\"Whale WenKai\"')"),'原书保持印刷文楷');await click('[data-action=reader-comment]');await evaluate("document.querySelector('.co-reader textarea').value='海风来信 · Dear sea, 2026/11/29.';document.querySelector('.co-reader textarea').dispatchEvent(new Event('input',{bubbles:true}))");check(await evaluate("(()=>{const f=document.querySelector('.co-reader .workbench-editor');return f.querySelector('.workbench-actions').getBoundingClientRect().top>=f.querySelector('textarea').getBoundingClientRect().bottom})()"),'批注保存栏不覆盖手写编辑区');await evaluate("document.querySelector('.co-reader .workbench-editor').scrollIntoView({block:'end',behavior:'instant'})");await shot('13-handwritten-editor');await click('.co-reader [data-action=save-editor]');await wait("document.querySelector('.co-reader .reading-comment')?.textContent.includes('Dear sea') && !document.querySelector('.co-reader textarea')",'中英批注保存为便笺');check(await hand('.co-reader .reading-comment'),'共读中英便笺使用手写');await evaluate("document.querySelector('.co-reader .reading-comment').scrollIntoView({block:'nearest',behavior:'instant'})");await shot('13-coreading-handwriting');await click('[data-close-modal]');
 await run('view','growth');await pause(500);check(await evaluate("getComputedStyle(document.querySelector('.living-portrait'),'::after').animationName==='wcAuroraFlow'"),'心声条流光运行');await shot('14-living-portrait');
 await call('Emulation.setEmulatedMedia',{features:[{name:'prefers-reduced-motion',value:'reduce'}]});check(await evaluate("getComputedStyle(document.querySelector('.living-portrait'),'::after').animationName==='none'"),'系统减少动态禁用流光');await call('Emulation.setEmulatedMedia',{features:[]});
 await evaluate("document.documentElement.dataset.motion='reduced'");check(await evaluate("getComputedStyle(document.querySelector('.living-portrait'),'::after').animationName==='none'"),'应用减少动态禁用流光');await evaluate("delete document.documentElement.dataset.motion");
 await run('view','shelf');const hoverDoc=await call('DOM.getDocument'),hoverCard=await call('DOM.querySelector',{nodeId:hoverDoc.root.nodeId,selector:'.shelf-book'});await call('CSS.forcePseudoState',{nodeId:hoverCard.nodeId,forcedPseudoClasses:['hover']});
 check(await evaluate("getComputedStyle(document.querySelector('.shelf-book')).animationName==='wcPearlSweep'"),'书卡悬停珍珠光掠过');
 await call('Emulation.setEmulatedMedia',{features:[{name:'prefers-reduced-motion',value:'reduce'}]});check(await evaluate("getComputedStyle(document.querySelector('.shelf-book')).animationName==='none'"),'系统减少动态也停止悬停光泽');await call('Emulation.setEmulatedMedia',{features:[]});
 await evaluate("document.documentElement.dataset.motion='reduced'");check(await evaluate("getComputedStyle(document.querySelector('.shelf-book')).animationName==='none'"),'应用减少动态也停止悬停光泽');await evaluate("delete document.documentElement.dataset.motion");
 await call('CSS.forcePseudoState',{nodeId:hoverCard.nodeId,forcedPseudoClasses:[]});await call('Emulation.setEmulatedMedia',{features:[{name:'forced-colors',value:'active'}]});
 check(await evaluate("getComputedStyle(document.querySelector('.shelf-progress-fill')).backgroundImage==='none' && getComputedStyle(document.querySelector('.shelf-progress-fill')).backgroundColor!=='rgba(0, 0, 0, 0)'"),'强制色进度使用可见系统颜色');
 await call('Emulation.setEmulatedMedia',{features:[]});
 await run('view','shelf');await shot('17-handwritten-shelf');await run('view','chat');await shot('18-feathered-shoulder');
 check(await evaluate('glassTestErrors.length===0'),'零 JavaScript 错误');
 await evaluate("chrome.webview.postMessage({action:'manage',value:'books'})");await wait("document.querySelector('[data-books-tab=photos]').classList.contains('active')",'整理手记页内');check(true,'整理手记页内');
 await evaluate("chrome.webview.postMessage({action:'manage',value:'growth'})");await wait("document.documentElement.classList.contains('desk-docked')",'成长页内控制台');
 await wait("document.documentElement.dataset.ownedWindows==='0'",'真实宿主无子窗口');check(true,'真实 EXE 整理手记与成长管理 OwnedWindows.Count == 0');
 fs.writeFileSync(path.join(evidence,'handwriting-checks.json'),JSON.stringify({passed:true,checks,contrasts},null,2));
};
