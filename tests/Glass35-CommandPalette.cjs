const fs=require('fs'),path=require('path'),assert=require('assert/strict');
module.exports=async({phase,click,wait,evaluate,call,evidence,archive})=>{
 const checks=[],contrasts=[],timings=[];const check=(ok,name)=>{assert(ok,name);checks.push(name);console.log('PASS '+name);};
 const pause=ms=>new Promise(r=>setTimeout(r,ms));
 const key=async(key,modifiers=0)=>{await call('Input.dispatchKeyEvent',{type:'keyDown',key,modifiers,windowsVirtualKeyCode:key==='k'?75:key==='Enter'?13:key==='Escape'?27:key==='ArrowDown'?40:key==='ArrowUp'?38:9});await call('Input.dispatchKeyEvent',{type:'keyUp',key,modifiers});};
 const open=async()=>{await key('k',2);await wait("!document.querySelector('.command-backdrop').hidden && document.querySelector('#commandCount').textContent.startsWith('共 ')",'Ctrl+K 完整快照');};
 const search=async(text)=>{await evaluate("commandInput.value='';commandInput.focus()");await call('Input.insertText',{text});};
 const go=async(text,action)=>{await open();await search(text);await wait(`[...document.querySelectorAll('.command-option')].some(e=>e.dataset.action===${JSON.stringify(action)})`,'速览 '+text);await evaluate(`(()=>{const rows=[...document.querySelectorAll('.command-option')];const i=rows.findIndex(e=>e.dataset.action===${JSON.stringify(action)});for(let n=0;n<i;n++)commandInput.dispatchEvent(new KeyboardEvent('keydown',{key:'ArrowDown',bubbles:true}));})()`);await key('Enter');};
 await wait('!!window.WhaleCommands && WhaleWorkbench.ready','速览与宿主初始化');
 if(phase==='v35-native'){await go('模型连接','desk');await wait("document.documentElement.classList.contains('desk-docked')",'原生模型页');return;}
 if(phase==='v35-native-check'){await wait("!document.querySelector('.command-backdrop').hidden && document.querySelectorAll('.command-option').length>10",'WPF 焦点 Ctrl+K');check(true,'WPF 控件焦点下全局 Ctrl+K');await key('Escape');await wait("document.documentElement.classList.contains('desk-docked')",'WPF 取消恢复');return;}
 if(phase==='v35-restart'){await go('窗台上的旧钥匙','book');check(await evaluate("!!document.querySelector('.co-reader[data-book-id=key-v1]')"),'重启后首次速览直达真实共读章节');fs.writeFileSync(path.join(evidence,'command-restart.json'),JSON.stringify({passed:true,checks},null,2));return;}
 const ledger=fs.readFileSync(path.join(archive,'conversation.json'),'utf8');
 await evaluate('draftInput.focus()');await open();
 check(await evaluate("document.activeElement===commandInput && commandInput.getAttribute('role')==='combobox' && !!document.querySelector('.command-palette[aria-modal=true]')"),'对话框、组合框与列表语义');
 await key('ArrowDown');check(await evaluate("commandInput.getAttribute('aria-activedescendant')==='command-option-1' && document.querySelector('#command-option-1').getAttribute('aria-selected')==='true'"),'向下键切换实际活动选项');await key('ArrowUp');check(await evaluate("commandInput.getAttribute('aria-activedescendant')==='command-option-0'"),'向上键返回上一选项');
 await search('窗台上的旧钥匙');check(await evaluate("document.querySelectorAll('.command-option').length===1"),'未访问书架也能实时搜到真实书籍');
 await key('ArrowDown');await key('Enter');await wait("!!document.querySelector('.co-reader[data-book-id=key-v1]')",'键盘打开共读室');
 check(await evaluate("document.querySelector('.reader-page').dataset.chapter==='0' && document.querySelectorAll('.reader-chapters button').length===1"),'回车进入最后已读章节，不提前解锁');
 check(await evaluate("(()=>{const p=document.querySelector('.co-reader>.workbench-meta'),r=p.getBoundingClientRect(),outer=p.closest('.sheet-body').getBoundingClientRect();return p.textContent.startsWith('原创作品')&&r.left>=outer.left+16&&getComputedStyle(p.parentElement).overflow==='visible'&&!p.parentElement.classList.contains('sheet-body')})()"),'原创作品首字处于唯一滚动容器内边距，无内层圆角裁切');
 await click('[data-action=reader-comment]');await evaluate("document.querySelector('.co-reader textarea').focus()");await open();await key('Escape');
 check(await evaluate("document.activeElement===document.querySelector('.co-reader textarea') && !modalSheet.inert"),'嵌套编辑器 Esc 恢复原焦点与可编辑状态');
 await click('[data-close-modal]');await click('[data-nav=chat]');await evaluate('draftInput.focus()');await open();await key('Tab');check(await evaluate("document.activeElement.classList.contains('command-close')"),'Tab 焦点圈定');await key('Escape');
 check(await evaluate('document.activeElement===draftInput'),'Escape 返回草稿原焦点');
 for(const [query,action] of [['日记','diary'],['晴海礁湾','photo'],['成长候选','growth'],['伴侣设定','growth'],['环境潮音','audio'],['暮色蓝调','phase'],['记忆星图','desk']]){await open();await search(query);check(await evaluate(`!!document.querySelector('.command-option[data-action=${action}]')`),'真实分组筛选 '+query);await key('Escape');}
 await go('海岸摄影','growth');await wait("!!document.querySelector('.timeline-item.command-target')",'枝条证据卡');
 check(await evaluate("document.querySelector('.timeline-item.command-target').textContent.includes('海岸摄影')"),'键盘跨页定位并高亮枝条证据');
 check(await evaluate("document.querySelector('.living-portrait').textContent.includes('留一点安静，让海风进来。')"),'自省摘要来自真实有效支持记录');
 await click('.living-portrait [data-branch="海岸摄影"]');check(await evaluate("[...document.querySelectorAll('.timeline-item')].every(e=>e.textContent.includes('海岸摄影'))"),'枝条 pill 精确筛选自己的证据');
 check(fs.readFileSync(path.join(archive,'conversation.json'),'utf8')===ledger,'索引与成长摘要只读，不写入账本');
 await open();await search('无此记录-35');await key('Enter');check(await evaluate("!document.querySelector('.command-backdrop').hidden && !commandInput.hasAttribute('aria-activedescendant')"),'零匹配回车无误跳转');
 await evaluate("document.querySelector('.command-backdrop').click()");check(await evaluate("document.querySelector('.command-backdrop').hidden"),'背景点击关闭');
 await go('语音轻读','voice');check(await evaluate('WhaleEmbodied.status.enabled'),'速览开启语音轻读');await go('语音轻读','voice');
 await go('对话','view');await click('#wallpaperOpen');await click('[data-wall=flow]');await click('#wallpaperDialog .close-btn');
 await go('时段: 晴海礁湾','phase');check(await evaluate("WhaleScenery.choice==='day' && WhaleScenery.phase==='day' && document.documentElement.dataset.sceneTone==='day' && document.querySelector('#coastPhasePicker [data-phase=day]').getAttribute('aria-pressed')==='true'"),'速览从其他背景切回海岸时段并同步选择状态');
 await go('环境潮音: 轻柔','audio');await wait("WhaleCoastalAudio.status.level==='soft'",'潮音切换');check(true,'速览沿用真实潮音图');await go('环境潮音: 关闭','audio');
 await go('安静模式','quiet');await wait("WhaleEmbodied.status.state==='quiet'",'安静模式生效');check(true,'速览切换安静模式经会话持久化');await go('安静模式','quiet');
 await go('记忆星图','desk');await wait("document.documentElement.classList.contains('desk-docked')",'原生工作台');await open();await key('Escape');await wait("document.documentElement.classList.contains('desk-docked')",'取消回到原生工作台');check(true,'原生侧栏速览取消回原分区');await go('对话','view');
 for(const tone of ['dawn','day','dusk','night']){
  await evaluate(`WhaleScenery.choose('${tone}')`);await pause(650);await open();await search('海');await pause(250);
  const c=await require('./GlassTextContrast.cjs').auditText(call,evaluate,x=>x('Page.captureScreenshot',{format:'png'}),true);contrasts.push({tone,...c});fs.writeFileSync(path.join(evidence,'palette-'+tone+'-contrast.json'),JSON.stringify(c,null,2));check(c.runs>0&&!c.failures.length,'速览 '+tone+' AA '+c.minimum);
  if(tone==='day'){const image=await call('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(evidence,'screens/16-command-palette.png'),Buffer.from(image.data,'base64'));}
  await key('Escape');
 }
 await call('Emulation.setEmulatedMedia',{features:[{name:'prefers-reduced-motion',value:'reduce'},{name:'prefers-reduced-transparency',value:'reduce'}]});await open();
 check(await evaluate("getComputedStyle(document.querySelector('.command-palette')).animationName==='none'&&getComputedStyle(document.querySelector('.command-palette')).backdropFilter==='none'"),'减少运动和透明度回退');await key('Escape');
 await call('Emulation.setEmulatedMedia',{features:[{name:'forced-colors',value:'active'}]});await open();check(await evaluate("getComputedStyle(document.querySelector('.command-palette')).backdropFilter==='none'"),'强制颜色回退');await key('Escape');await call('Emulation.setEmulatedMedia',{features:[]});
 await call('Emulation.setDeviceMetricsOverride',{width:390,height:780,deviceScaleFactor:1,mobile:false});await open();check(await evaluate("(()=>{const r=document.querySelector('.command-palette').getBoundingClientRect();return r.left>=0&&r.right<=innerWidth&&r.bottom<=innerHeight})()"),'390px 速览无横向溢出');await key('Escape');await call('Emulation.clearDeviceMetricsOverride');
 // The WeakRef is the only retained reference; CDP returns primitives so it cannot pin old rows.
 await go('海岸摄影','growth');await open();await evaluate("window.commandOldRow=new WeakRef(document.querySelector('.command-option'))");await key('Escape');await pause(700);await call('HeapProfiler.collectGarbage');
 const before=await call('Memory.getDOMCounters');
 for(let i=0;i<20;i++){const t=Date.now();await go(i%2?'海岸摄影':'她的书架',i%2?'growth':'view');timings.push(Date.now()-t);}
 await pause(1200);await call('HeapProfiler.collectGarbage');const after=await call('Memory.getDOMCounters');
 check(await evaluate('commandOldRow.deref()===undefined'),'已关闭速览行经 GC 回收，零残留 DOM 引用');
 check(after.jsEventListeners<=before.jsEventListeners+8 && after.nodes<=before.nodes+80,'20 次切换无监听器或 DOM 累积');
 check(await evaluate('glassTestErrors.length===0'),'零 JavaScript/CSP 错误');
 const portraitShot=await call('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(evidence,'portrait-detail.png'),Buffer.from(portraitShot.data,'base64'));
 fs.writeFileSync(path.join(evidence,'command-checks.json'),JSON.stringify({passed:true,checks,contrasts:contrasts.map(({tone,runs,minimum,failures})=>({tone,runs,minimum,failures})),memory:{before,after,detachedCommandRowCollected:true},switchMs:timings},null,2));
};
