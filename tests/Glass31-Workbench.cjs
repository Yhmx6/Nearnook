const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict');
module.exports=async function({phase,click,wait,evaluate,call,evidence,archive}){
 const checks=[],contrastIssues=[];const check=(ok,name)=>{assert(ok,name);checks.push(name);console.log('PASS '+name);};
 const rows=()=>JSON.parse(fs.readFileSync(path.join(archive,'conversation.json'),'utf8'));
 const text=async(selector,value)=>evaluate(`(()=>{const e=document.querySelector(${JSON.stringify(selector)});e.value=${JSON.stringify(value)};e.dispatchEvent(new Event('input',{bubbles:true}));})()`);
 const choose=async(parent,label)=>{const expr=`[...document.querySelectorAll(${JSON.stringify(parent+' button')})].find(b=>!b.closest('.wc-loupe-clone') && b.textContent===${JSON.stringify(label)} && b.getClientRects().length && !b.disabled)`;await wait('!!'+expr,label);await evaluate(expr+'.click()');};
 const key=async(key,modifiers=0)=>{await call('Input.dispatchKeyEvent',{type:'keyDown',key,modifiers,windowsVirtualKeyCode:({f:70,Escape:27,Enter:13,Tab:9})[key]});await call('Input.dispatchKeyEvent',{type:'keyUp',key,modifiers});};
 const shot=async name=>{await new Promise(r=>setTimeout(r,450));const image=await call('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(evidence,name+'.png'),Buffer.from(image.data,'base64'));};
 const audit=async name=>{await new Promise(r=>setTimeout(r,650));await evaluate('document.fonts.ready.then(()=>true)');const r=await require('./GlassTextContrast.cjs').auditText(call,evaluate,c=>c('Page.captureScreenshot',{format:'png'}),true);fs.writeFileSync(path.join(evidence,name+'-contrast.json'),JSON.stringify(r,null,2));if(!r.runs||r.failures.length){await shot(name+'-failure');fs.writeFileSync(path.join(evidence,name+'-geometry.json'),JSON.stringify(await evaluate("[...document.querySelectorAll('.msg-bubble,.composer-card,.composer-wrap')].map(e=>({class:e.className,text:e.textContent.slice(0,45),rect:e.getBoundingClientRect().toJSON(),bg:getComputedStyle(e).background,filter:getComputedStyle(e).backdropFilter,before:getComputedStyle(e,'::before').cssText}))"),null,2));contrastIssues.push({name,...r});console.error('FAIL AA '+name,JSON.stringify(r.failures));}else check(true,name+' AA '+r.minimum+':1');};
 await wait("document.querySelector('.stage-root.connected') && threads.whale.messages.length>0","会话就绪");
 if(phase==='v31-save-failure'){
   await click('[data-nav=books]');await choose('#view-books','+ 记一笔日记');await text('#view-books textarea','v31 保存失败后保留草稿');await choose('#view-books','留进今天日记');
   await wait("document.querySelector('.workbench-error')?.textContent.includes('未保存')","锁定存档写入失败");
   check(await evaluate("document.querySelector('#view-books textarea').value==='v31 保存失败后保留草稿'"),'保存失败保留输入');
   check(!rows().some(m=>m.Text==='记进日记：v31 保存失败后保留草稿'),'失败不写半条日记');
   await shot('19-save-failure');fs.writeFileSync(path.join(evidence,'workbench-save-failure.json'),JSON.stringify({passed:true,checks},null,2));return;
 }
 if(phase==='v31-save-retry'){
   await choose('#view-books','留进今天日记');await wait("!document.querySelector('#view-books textarea') && booksContent.textContent.includes('v31 保存失败后保留草稿')","解除锁定重试成功");
   check(rows().filter(m=>m.Text==='记进日记：v31 保存失败后保留草稿').length===1,'保存重试唯一来源');
   fs.writeFileSync(path.join(evidence,'workbench-save-retry.json'),JSON.stringify({passed:true,checks},null,2));return;
 }
 if(phase==='v31-narrow'){
   await click('[data-nav="books"]');await wait("document.getElementById('booksSearchInput')","手记工具栏");
   await choose('#view-books','+ 记一笔日记');await text('#view-books textarea','窄窗输入草稿');
   check(await evaluate("document.querySelector('#booksSearchInput').getBoundingClientRect().right<=innerWidth && [...document.querySelectorAll('#view-books .books-tools>*')].every(e=>e.getBoundingClientRect().right<=innerWidth)"),'窄窗标题操作完整可见');
   await shot('17-workbench-narrow');await choose('#view-books','取消');
   fs.writeFileSync(path.join(evidence,'workbench-narrow.json'),JSON.stringify({passed:true,checks},null,2));return;
 }
 if(phase==='v31-restart'){
   const proof=JSON.parse(fs.readFileSync(path.join(evidence,'workbench-proof.json'),'utf8'));
   await click('[data-nav="books"]');await click('[data-books-tab="diary"]');
   await wait("document.querySelector('#booksContent').textContent.includes('v31 留下海风的声音')","重启日记保留");
   check(await evaluate("document.querySelector('#booksContent').textContent.includes('你的批注 · v31 时间先上路，我慢慢读')"),'阅读批注重启保留');
   check(!await evaluate(`!!document.querySelector('[data-diary-id="${proof.omitted}"]')`),'移除日记重启不复活');
   await click('[data-books-tab="photos"]');check(!await evaluate(`!!document.querySelector('[data-album-id="${proof.photo}"]')`),'撤回照片重启不复活');
   check(await evaluate("document.querySelector('[data-action=toggleJournalPause]').textContent.includes('已暂停')"),'暂停入册重启保留');
   await click('[data-nav="growth"]');await click('[data-growth-tab="timeline"]');await choose('#view-growth .archive-directory','成长候选');
   check(!await evaluate(`!!document.querySelector('[data-proposal-source="${proof.excluded}"]')`),'排除依据重启不复活');
   await choose('#view-growth .archive-directory','跨日成长');check(!await evaluate(`!!document.querySelector('[data-series="${proof.series}"] [data-action="growthAction"]')`),'恢复原状重启无活动操作');
   check(rows().some(m=>m.GrowthCommand==='undo'&&m.GrowthTarget===proof.series),'恢复持久化回执');
   await shot('18-growth-restart');fs.writeFileSync(path.join(evidence,'workbench-restart.json'),JSON.stringify({passed:true,checks},null,2));return;
 }
 // Search uses actual WebView key dispatch and leaves stored messages untouched.
 const originalText=rows().map(m=>[m.MessageId,m.Text]);
 await click('[data-nav="chat"]');await key('f',2);await wait("chatFilterBar.classList.contains('open')","Ctrl+F");
 await text('#chatFilterInput','海');await wait("document.querySelectorAll('.search-hit').length>=2","搜索命中");
 const count=await evaluate("document.querySelectorAll('.msg-row').length");check(count>=2,'实时搜索多条匹配');
 const first=await evaluate("document.querySelector('.search-current').dataset.msgId");await key('Enter');check(await evaluate("document.querySelector('.search-current').dataset.msgId")!==first,'Enter 下一个');
 await key('Enter',8);check(await evaluate("document.querySelector('.search-current').dataset.msgId")===first,'Shift+Enter 上一个');
 await shot('10-chat-live-search');await key('Escape');check(await evaluate("!chatFilterBar.classList.contains('open')&&!document.querySelector('.search-hit,.search-current')"),'Esc 清除检索');
 check(originalText.every(([id,t])=>rows().find(m=>m.MessageId===id)?.Text===t),'搜索不修改消息');
 await click('#chatSearchBtn');await wait("chatFilterBar.classList.contains('open')","顶栏搜索");await click('#chatFilterCloseBtn');
 const geometry=await evaluate("JSON.stringify([...document.querySelectorAll('.msg-bubble')].map(b=>{const r=b.getBoundingClientRect();return [r.x,r.y,r.width,r.height]}))");
 await evaluate("document.querySelector('[data-action=copy-message]').focus({preventScroll:true})");check(await evaluate("JSON.stringify([...document.querySelectorAll('.msg-bubble')].map(b=>{const r=b.getBoundingClientRect();return [r.x,r.y,r.width,r.height]}))")===geometry,'悬浮操作不改变气泡几何');
 await click('[data-action="message-diary"]');await wait("!!document.querySelector('#view-books textarea')","消息留日记确认");await choose('#view-books','取消');
 await click('[data-books-tab="photos"]');await wait("document.querySelectorAll('.photo-card').length===2","相册两页");
 await text('#booksSearchInput','晴海');check(await evaluate("document.querySelectorAll('.photo-card').length")===1,'手记标题筛选');await text('#booksSearchInput','');
 await click('.photo-card');await wait("modalSheet.textContent.includes('题注第')","照片丰富元数据");await shot('11-photo-interactive');
 await choose('#modalSheet','查看当天日记');await wait("state.booksTab==='diary' && booksContent.textContent.includes('的日记')","照片日记跨页");
 check(await evaluate("!!document.querySelector('[data-action=diary-photo]')"),'日记回看照片入口');await click('[data-action="diary-photo"]');await wait("modalBackdrop.classList.contains('open')","日记回看照片");await key('Escape');
 await choose('#view-books','+ 记一笔日记');await text('#view-books textarea','v31 留下海风的声音');await choose('#view-books','留进今天日记');
 await wait("!document.querySelector('#view-books textarea') && booksContent.textContent.includes('v31 留下海风的声音')","日记保存刷新");
 const note=rows().filter(m=>m.Text==='记进日记：v31 留下海风的声音');check(note.length===1&&!!note[0].DiaryDay&&note[0].Scope==='companion','日记来源完整且唯一');
 await choose('#view-books .archive-directory','共读摘录');await click('[data-action="edit-comment"]');await text('.reading-card textarea','v31 时间先上路，我慢慢读');await choose('.reading-card','保存批注');
 await wait("document.querySelector('.reading-comment')?.textContent.includes('v31 时间先上路')","批注即时刷新");
 check(rows().some(m=>m.ReadingComment&&m.Text==='v31 时间先上路，我慢慢读'&&m.Mine&&!m.ConsoleEvent),'批注以真实用户消息持久化');await shot('12-reading-comment');
 await choose('#view-books .archive-directory','日记短笺');
 const omitted=await evaluate("[...document.querySelectorAll('.diary-card')].find(e=>e.textContent.includes('傍晚我们沿着海堤')).dataset.diaryId");
 await click(`[data-diary-id="${omitted}"] [data-action=omitDiaryPassage]`);check(!rows().some(m=>m.DiaryOmit===omitted),'移除第一步不写入');
 await click(`[data-diary-id="${omitted}"] [data-action=omitDiaryPassage]`);await wait(`!document.querySelector('[data-diary-id="${omitted}"]')`,'移除后刷新');check(rows().some(m=>m.DiaryOmit===omitted),'日记移除使用精确 SourceId');
 await click('[data-action=toggleJournalPause]');await wait("document.querySelector('[data-action=toggleJournalPause]').textContent.includes('已暂停')","自动入册暂停");
 await evaluate("const r=document.querySelector('#readingRhythm');r.value='daily';r.dispatchEvent(new Event('change'))");await wait("document.querySelector('#readingRhythm').value==='daily' && !document.querySelector('#readingRhythm').disabled","每日共读");
 check(rows().some(m=>m.ReadingFrequency==='daily'&&m.ConsoleEvent),'共读节奏持久化');
 // Four phases include the new toolbar and diary action surfaces.
 for(const [tone,wall] of [['day','coast-day'],['dawn','mountain-dawn'],['dusk','coast-dusk'],['night','coast-night']]){
   await click('[data-nav=chat]');await click('#wallpaperOpen');await click('[data-phase="'+tone+'"]');await click('#wallpaperDialog .close-btn');await wait('WhaleScenery.phase==='+JSON.stringify(tone),'真实海岸时段');
   await new Promise(r=>setTimeout(r,400));
   const hover=await evaluate("(()=>{const r=[...document.querySelectorAll('.msg-row')].find(r=>{const b=r.getBoundingClientRect();return b.top>120&&b.bottom<innerHeight-140});const b=r.querySelector('.msg-bubble').getBoundingClientRect();return {x:b.x+b.width/2,y:b.y+b.height/2}})()");
   await call('Input.dispatchMouseEvent',{type:'mouseReleased',...hover,button:'left',buttons:0,clickCount:1});
   await call('Input.dispatchMouseEvent',{type:'mouseMoved',...hover,buttons:0});
   await wait("[...document.querySelectorAll('.bubble-tools')].some(e=>getComputedStyle(e).opacity==='1')","工具栏实际展开");await audit('v31-chat-'+tone);
   await click('[data-nav=books]');await click('[data-books-tab=diary]');
   await new Promise(r=>setTimeout(r,500));await audit('v31-'+tone);
   await choose('#view-books','+ 记一笔日记');await text('#view-books textarea','海风吹过书页，慢慢留下今天。');await audit('v31-editor-'+tone);await choose('#view-books','取消');
   await click('[data-books-tab=photos]');await click('.photo-card');await audit('v31-photo-'+tone);await key('Escape');
   await click('[data-nav=growth]');await click('[data-growth-tab=timeline]');await choose('#view-growth .archive-directory','成长候选');await audit('v31-growth-'+tone);
 }
 await click('[data-nav=chat]');await click('#wallpaperOpen');await click('[data-phase=day]');await click('#wallpaperDialog .close-btn');await click('[data-nav=books]');await click('[data-books-tab=diary]');await shot('13-diary-actions');
 await click('[data-books-tab=photos]');const photo=await evaluate("document.querySelector('.photo-card').dataset.albumId");await click('.photo-card');
 await choose('#modalSheet','撤回此页手记');check(await evaluate("modalBackdrop.classList.contains('open')"),'撤回第一步仍显示照片');await choose('#modalSheet','确认撤回');await wait(`!document.querySelector('[data-album-id="${photo}"]')`,'照片撤回刷新');
 await click('[data-nav=growth]');await click('[data-growth-tab=timeline]');await choose('#view-growth .archive-directory','伴侣设定');
 check(await evaluate("[...document.querySelectorAll('.timeline-item')].every(e=>e.dataset.kind==='伴侣设定')"),'伴侣设定分类');
 await choose('#view-growth .archive-directory','跨日成长');await wait("!!document.querySelector('[data-action=approve]:not(:disabled)')","试行行为回执");
 const series=await evaluate("document.querySelector('[data-action=approve]').closest('.timeline-item').dataset.series");
 await click('[data-action=approve]');await wait("!document.querySelector('[data-action=approve]') && !!document.querySelector('[data-stage=adopted][data-live=true]')","确认合适落盘");
 await shot('14-growth-adopted');await choose('#view-growth','恢复原状');check(!rows().some(m=>m.GrowthCommand==='undo'&&m.GrowthTarget===series),'恢复第一步不写入');
 await choose('#view-growth','确认恢复');await wait("!document.querySelector('#view-growth [data-action=growthAction]')","恢复原状完成");
 await choose('#view-growth .archive-directory','成长候选');await wait("document.querySelectorAll('[data-proposal-source]').length>0","成长候选");
 const candidate=await evaluate("[...document.querySelectorAll('[data-proposal-source]')].find(e=>e.textContent.includes('音乐')).dataset.proposalSource");
 await click(`[data-proposal-source="${candidate}"] .msg-source`);await wait("state.activeNav==='chat' && !!document.querySelector('.located')","成长定位原话");
 await click('[data-nav=growth]');await click('[data-growth-tab=timeline]');await choose('#view-growth .archive-directory','成长候选');
 await click(`[data-proposal-source="${candidate}"] [data-action=explain-growth]`);await text(`[data-proposal-source="${candidate}"] textarea`,'只在这次听歌时适用，请不要推广。');await shot('15-growth-explanation');
 await choose(`[data-proposal-source="${candidate}"]`,'保存说明并排除');await wait(`!document.querySelector('[data-proposal-source="${candidate}"]')`,'排除依据完成');
 check(rows().some(m=>m.GrowthCommand==='exclude'&&m.GrowthTarget===candidate&&m.GrowthCorrection==='只在这次听歌时适用，请不要推广。'),'说明及排除回执持久化');
 // Host rejection and same-request retry exercise the actual message boundary.
 await evaluate("window.wbResults=[];chrome.webview.addEventListener('message',e=>{if(e.data.kind==='workbenchResult')wbResults.push(e.data)})");
 async function probe(data){const requestId='probe-'+Math.random();await evaluate(`chrome.webview.postMessage(${JSON.stringify({requestId,...data})})`);await wait(`wbResults.some(r=>r.requestId==='${requestId}')`,'宿主回执');return evaluate(`wbResults.find(r=>r.requestId==='${requestId}')`);}
 check(!(await probe({action:'addDiaryNote',value:' '.repeat(4)})).ok,'空白日记拒绝');
 check(!(await probe({action:'addDiaryNote',value:'字'.repeat(601)})).ok,'超长日记拒绝');
 check(!(await probe({action:'saveReadingComment',pageId:'missing',value:'不会保存'})).ok,'失效阅读页拒绝');
 check(!(await probe({action:'growthAction',command:'undo',target:series,revision:'stale'})).ok,'过期修订拒绝');
 for(const feature of ['prefers-reduced-motion','prefers-reduced-transparency','forced-colors']){
   await call('Emulation.setEmulatedMedia',{features:[{name:feature,value:feature==='forced-colors'?'active':'reduce'}]});
   await click('[data-nav=books]');await choose('#view-books','+ 记一笔日记');await text('#view-books textarea','降级仍可编辑');
   check(await evaluate("document.querySelector('#view-books textarea').value==='降级仍可编辑' && !document.querySelector('#view-books [data-action=save-editor]').disabled"),feature+' 编辑可用');
   if(feature!=='prefers-reduced-motion')check(await evaluate("getComputedStyle(document.querySelector('.workbench-editor')).backdropFilter==='none'"),feature+' 实色回退');
   await choose('#view-books','取消');
 }
 await call('Emulation.setEmulatedMedia',{features:[]});
 const duplicate={action:'addDiaryNote',value:'v31 请求去重检查',requestId:'v31-duplicate'};await evaluate(`chrome.webview.postMessage(${JSON.stringify(duplicate)});chrome.webview.postMessage(${JSON.stringify(duplicate)})`);await wait("wbResults.filter(r=>r.requestId==='v31-duplicate').length===2","重复请求回执");check(rows().filter(m=>m.Text==='记进日记：v31 请求去重检查').length===1,'重复请求只提交一次');
 fs.writeFileSync(path.join(evidence,'workbench-proof.json'),JSON.stringify({omitted,photo,excluded:candidate,series},null,2));
 await shot('16-growth-curated');check(!contrastIssues.length,'所有工作台文字 AA '+JSON.stringify(contrastIssues));fs.writeFileSync(path.join(evidence,'workbench-checks.json'),JSON.stringify({passed:true,checks,archive},null,2));
};
