const fs=require('fs'),path=require('path'),assert=require('assert/strict');
module.exports=async({phase,click,wait,evaluate,call,evidence,archive})=>{
 if(phase==='v34-sync-open'){await click('[data-nav="desk"]');await evaluate("chrome.webview.postMessage({action:'deskSection',value:'api'})");await new Promise(r=>setTimeout(r,600));return;}
 const checks=[],contrasts=[];const check=(ok,name)=>{assert(ok,name);checks.push(name);console.log('PASS '+name)};
 const shot=async(name)=>{await new Promise(r=>setTimeout(r,450));const s=await call('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(evidence,'screens',name+'.png'),Buffer.from(s.data,'base64'));};
 const choose=async(selector,label)=>evaluate(`[...document.querySelectorAll(${JSON.stringify(selector+' button')})].find(b=>!b.closest('.wc-loupe-clone')&&b.textContent===${JSON.stringify(label)}).click()`);
 const rows=()=>JSON.parse(fs.readFileSync(path.join(archive,'conversation.json'),'utf8'));
 if(phase==='v34'){
  await click('[data-nav="chat"]');await click('#wallpaperOpen');await click('[data-phase="day"]');await click('#wallpaperDialog .close-btn');
  await wait("WhaleScenery.phase==='day' && document.documentElement.dataset.sceneTone==='day'",'日间书架准备');await new Promise(r=>setTimeout(r,1000));
 }
 await click('[data-nav="books"]');await click('[data-books-tab="shelf"]');await wait("document.querySelectorAll('.shelf-book').length>=14",'完整书架');
 check(await evaluate("document.querySelectorAll('#view-books .icon-segments > button').length===3"),'三分段书架入口');
 check(await evaluate("document.querySelector('.discovery-banner').textContent.includes('带着读后问题自主找书')"),'自主找书状态来自真实发现记录');
 check(await evaluate("!!document.querySelector('.shelf-book[data-book-id=fixture-v34]')"),'已下载馆藏与本地书架合并展示');
 if(phase==='v34-restart'){
  await click('.shelf-book[data-book-id="key-v1"]');await wait("modalSheet.textContent.includes('v34 海风替我翻过一页')",'重启批注');
  check(rows().filter(m=>m.ReadingComment&&m.Text==='v34 海风替我翻过一页').length===1,'批注重启唯一持久化');
  fs.writeFileSync(path.join(evidence,'bookshelf-restart.json'),JSON.stringify({passed:true,checks},null,2));return;
 }
 await wait("!document.querySelector('#view-books .icon-segments').dataset.magnifying",'书架水滴落位');
 const group='#view-books .icon-segments';const p=await evaluate(`(()=>{const r=document.querySelector('[data-books-tab=shelf]').getBoundingClientRect();return {x:r.x+r.width/2,y:r.y+r.height/2}})()`);
 await call('Input.dispatchMouseEvent',{type:'mouseMoved',...p,buttons:0});
 await call('Input.dispatchMouseEvent',{type:'mousePressed',...p,button:'left',buttons:1,clickCount:1});
 await wait(`document.querySelector('${group}').dataset.magnifying==='true'`,'三分段真实按压');
 check(await evaluate(`new DOMMatrix(getComputedStyle(document.querySelector('${group} .wc-loupe-clone')).transform).a===1.36`),'新书架分段 1.36x 清晰放大');
 await call('Input.dispatchMouseEvent',{type:'mouseReleased',...p,button:'left',buttons:0,clickCount:1});
 await wait("document.querySelector('[data-books-tab=shelf]').classList.contains('active') && !![...document.querySelectorAll('#view-books .archive-directory > button')].find(b=>b.textContent==='正在共读')",'书架按压释放后目录就绪');
 for(const [name,count] of [['正在共读',1],['已读完',1],['馆藏待读',null],['全部书目',null]]){await choose('#view-books .archive-directory',name);check(await evaluate(`document.querySelectorAll('.shelf-book').length${count===null?'>0':'==='+count}`),name+'状态筛选');}
 await evaluate("WhaleScenery.choose('day')");await wait("document.documentElement.dataset.sceneTone==='day'",'日间书架时段');
 const showcase=await require('./GlassTextContrast.cjs').auditText(call,evaluate,x=>x('Page.captureScreenshot',{format:'png'}),true);
 fs.writeFileSync(path.join(evidence,'shelf-showcase-day-contrast.json'),JSON.stringify(showcase,null,2));check(showcase.runs>0&&!showcase.failures.length,'日间书架截图前文字稳定且达到 AA');
 await shot('12-bookshelf-day');await click('.shelf-book[data-book-id="key-v1"]');
 check(await evaluate("document.querySelectorAll('.reader-chapters button').length===1 && !document.querySelector('.reader-text').textContent.includes('配锁师傅')"),'只展示已解锁章节且无未读正文');
 const before=rows().filter(m=>m.Reading).length;
 await click('[data-action="preview-book"]');check(await evaluate("document.querySelectorAll('.reader-chapters button').length===7 && modalSheet.textContent.includes('原书预览')"),'明确预览才展示未读章节');
 check(rows().filter(m=>m.Reading).length===before,'预览不改变阅读进度');await click('[data-action="read-only-chapters"]');
 await click('[data-action="reader-comment"]');await evaluate("document.querySelector('.co-reader textarea').value='v34 海风替我翻过一页'");await choose('.co-reader','保存批注');
 await wait("document.querySelector('.co-reader .reading-comment')?.textContent.includes('v34 海风替我翻过一页')",'保存批注');
 check(rows().some(m=>m.ReadingComment&&m.Text==='v34 海风替我翻过一页'),'章节批注复用真实 ReadingComment 来源');await shot('13-coreading-comment');await click('[data-close-modal]');
 for(const tone of ['dawn','day','dusk','night']){
  await click('[data-nav="chat"]');await click('#wallpaperOpen');await click(`[data-phase="${tone}"]`);await click('#wallpaperDialog .close-btn');await click('[data-nav="books"]');await click('[data-books-tab="shelf"]');await new Promise(r=>setTimeout(r,800));
  const c=await require('./GlassTextContrast.cjs').auditText(call,evaluate,x=>x('Page.captureScreenshot',{format:'png'}),true);fs.writeFileSync(path.join(evidence,'shelf-'+tone+'-contrast.json'),JSON.stringify(c,null,2));contrasts.push({tone,...c});check(c.runs>0&&!c.failures.length,'书架 '+tone+' AA '+c.minimum);
  if(tone==='night')await shot('14-bookshelf-night');
  await click('.shelf-book[data-book-id="key-v1"]');await new Promise(r=>setTimeout(r,400));
  const r=await require('./GlassTextContrast.cjs').auditText(call,evaluate,x=>x('Page.captureScreenshot',{format:'png'}),true);fs.writeFileSync(path.join(evidence,'reader-'+tone+'-contrast.json'),JSON.stringify(r,null,2));check(r.runs>0&&!r.failures.length,'共读室 '+tone+' AA '+r.minimum);await click('[data-close-modal]');
 }
 await call('Emulation.setEmulatedMedia',{features:[{name:'prefers-reduced-motion',value:'reduce'},{name:'prefers-reduced-transparency',value:'reduce'}]});
 await evaluate("document.documentElement.dataset.motion='reduced'");await wait("matchMedia('(prefers-reduced-transparency:reduce)').matches",'低透明度媒体生效');await new Promise(r=>setTimeout(r,250));check(await evaluate("getComputedStyle(document.querySelector('.shelf-book')).backgroundColor!=='rgba(0, 0, 0, 0)'"),'低透明度书卡保留实色可读底');
 await call('Emulation.setDeviceMetricsOverride',{width:480,height:840,deviceScaleFactor:1,mobile:false});await new Promise(r=>setTimeout(r,300));
 check(await evaluate("[...document.querySelectorAll('#view-books .icon-segments>button,.shelf-book')].every(e=>e.getBoundingClientRect().right<=innerWidth+1)"),'窄窗三分段和书卡无溢出');
 await call('Emulation.clearDeviceMetricsOverride');await call('Emulation.setEmulatedMedia',{features:[]});await evaluate("delete document.documentElement.dataset.motion");
 check(await evaluate('glassTestErrors.length===0'),'无脚本或 CSP 错误');
 fs.writeFileSync(path.join(evidence,'bookshelf-checks.json'),JSON.stringify({passed:true,checks,contrasts},null,2));
};
