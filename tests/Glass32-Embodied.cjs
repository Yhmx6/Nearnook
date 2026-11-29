const fs=require('fs'),path=require('path'),assert=require('assert/strict');
module.exports=async({phase,click,wait,evaluate,call,evidence,archive})=>{
 const checks=[],contrasts=[];const check=(v,n)=>{assert(v,n);checks.push(n);console.log('PASS '+n);};
 const rows=()=>JSON.parse(fs.readFileSync(path.join(archive,'conversation.json'),'utf8'));
 const shot=async name=>{await new Promise(r=>setTimeout(r,400));const {data}=await call('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(evidence,name+'.png'),Buffer.from(data,'base64'));};
 const audit=async name=>{await new Promise(r=>setTimeout(r,700));await evaluate('document.fonts.ready.then(()=>true)');const result=await require('./GlassTextContrast.cjs').auditText(call,evaluate,c=>c('Page.captureScreenshot',{format:'png'}),true);fs.writeFileSync(path.join(evidence,name+'-contrast.json'),JSON.stringify(result,null,2));contrasts.push({scene:name,...result});if(result.failures.length)await shot(name+'-failure');if(result.runs>0&&!result.failures.length)check(true,name+' AA');else console.error('AA failures',name,JSON.stringify(result.failures));};
 const choose=async(root,label)=>{const e=`[...document.querySelectorAll(${JSON.stringify(root+' button')})].find(b=>b.textContent===${JSON.stringify(label)}&&!b.closest('.wc-loupe-clone'))`;await wait('!!'+e,label);await evaluate(e+'.click()');};
 const realClick=async selector=>{const p=await evaluate(`(()=>{const b=document.querySelector(${JSON.stringify(selector)});b.scrollIntoView({block:'nearest'});const r=b.getBoundingClientRect();return {x:r.x+r.width/2,y:r.y+r.height/2}})()`);for(const type of ['mousePressed','mouseReleased'])await call('Input.dispatchMouseEvent',{type,button:'left',clickCount:1,...p});};
 await wait("document.querySelector('.stage-root.connected') && typeof WhaleEmbodied!=='undefined' && threads.whale.messages.length>0",'声息真实宿主就绪');
 const bots=rows().filter(m=>!m.Mine&&!m.ConsoleEvent);const first=bots[0],second=bots[1];
 if(phase==='v32-native'){
   await wait("speechSynthesis.getVoices().some(v=>v.localService)",'本机语音列表');
   check(await evaluate("WhaleEmbodied.status.driver==='WebSpeechSynthesizer'&&typeof WhaleEmbodied.testAdvance==='undefined'"),'正式 WebSpeech 适配器无测试推进接口');
   const bot=bots.find(m=>m.Text.startsWith('潮音样本'));
   await evaluate(`document.querySelector('[data-read-message="${bot.MessageId}"]').focus()`);await realClick(`[data-read-message="${bot.MessageId}"]`);await wait('WhaleEmbodied.status.offset>0&&!!WhaleEmbodied.status.active','本机语音 boundary 回调');
   const before=await evaluate('WhaleEmbodied.status.offset');await evaluate("draftInput.focus()");await call('Input.insertText',{text:'停'});await wait("!WhaleEmbodied.status.active&&!document.querySelector('.speech-delivery[data-speech-state=interrupted]')?.textContent.includes('保存中')",'原生语音插话停止');
   await new Promise(r=>setTimeout(r,600));const receipt=rows().find(m=>m.MessageId===bot.MessageId);check(receipt.SpeechState==='interrupted'&&receipt.SpokenLength>=before&&receipt.SpokenLength<bot.Text.length,'本机语音引擎中断真实回执');
   const status=await evaluate('WhaleEmbodied.status');check(status.stopMs<50,'本机 cancel 调用 <50ms：'+status.stopMs);await shot('09-native-speech-interrupted');fs.writeFileSync(path.join(evidence,'embodied-native.json'),JSON.stringify({passed:true,checks,receipt,stopMs:status.stopMs},null,2));return;
 }
 if(phase==='v32-restart'){
   check(rows().find(m=>m.MessageId===first.MessageId).SpeechState==='interrupted','重启保留插话回执');
   check(rows().find(m=>m.MessageId===first.MessageId).SpokenLength===7,'重启已读位置为 7');
   check(rows().find(m=>m.MessageId===second.MessageId).SpeechState==='completed','重启保留全文完成');
   check(await evaluate("WhaleCoastalAudio.status.state==='closed'&&WhaleCoastalAudio.status.level==='off'&&!WhaleEmbodied.status.enabled"),'重启不自动出声');
   await wait("document.querySelector('.speech-delivery')?.textContent.includes('已读到')",'回执渲染');await shot('08-delivery-restart');
   fs.writeFileSync(path.join(evidence,'embodied-restart.json'),JSON.stringify({passed:true,checks},null,2));return;
 }
 check(await evaluate("WhaleCoastalAudio.status.state==='closed'&&!WhaleEmbodied.status.enabled"),'启动默认无声音且无音频图');
 check(await evaluate("WhaleEmbodied.status.driver==='DeterministicSpeechSynthesizer'"),'显式隔离确定性语音驱动');
 fs.writeFileSync(path.join(evidence,'speech-voices.json'),JSON.stringify(await evaluate("(window.speechSynthesis?.getVoices()||[]).map(v=>({name:v.name,lang:v.lang,local:v.localService}))"),null,2));
 const start=async id=>{await click(`[data-read-message="${id}"]`);await wait(`WhaleEmbodied.status.active===${JSON.stringify(id)} && document.documentElement.dataset.presence==='speaking'`,'朗读开始');};
 await start(first.MessageId);await evaluate('WhaleEmbodied.testAdvance(7)');await wait("document.querySelector('.speech-delivery').dataset.spokenLength==='7'",'确认已播字界');
 await shot('01-speaking-presence');
 await evaluate("draftInput.focus()");await call('Input.insertText',{text:'我'});
 await wait("!WhaleEmbodied.status.active && document.documentElement.dataset.presence==='listening'",'真实输入立即抢占');
 await wait("!document.querySelector('.speech-delivery').textContent.includes('保存中')",'中断回执落盘');
 const stop=await evaluate('WhaleEmbodied.status');check(stop.stopMs<50,'同步停播执行 <50ms：'+stop.stopMs+'ms');
 const interrupted=rows().find(m=>m.MessageId===first.MessageId);check(interrupted.SpokenLength===7&&interrupted.SpeechState==='interrupted'&&interrupted.SpeechInterrupted,'实机插话持久化 7/N');
 await evaluate('WhaleEmbodied.testAdvance(999)');check(rows().find(m=>m.MessageId===first.MessageId).SpokenLength===7,'取消后迟到语音事件无效');await shot('02-barge-in-listening');
 await evaluate("draftInput.value='';draftInput.dispatchEvent(new Event('input',{bubbles:true}))");await new Promise(r=>setTimeout(r,2300));
 await start(second.MessageId);await evaluate('WhaleEmbodied.testAdvance(999)');await wait("[...document.querySelectorAll('.speech-delivery')].some(e=>e.dataset.speechState==='completed'&&!e.textContent.includes('保存中'))",'完整播完');
 check(rows().find(m=>m.MessageId===second.MessageId).SpokenLength===second.Text.length,'完成回执为 Text.Length');
 // IME, Stop and send-button cancellation each exercise the local synchronous handler.
 for(const [name,trigger]of [['compositionstart',"draftInput.dispatchEvent(new CompositionEvent('compositionstart',{bubbles:true}))"],['停止',`document.querySelector('[data-read-message="${second.MessageId}"]').click()`],['send pointer',"sendBtn.dispatchEvent(new PointerEvent('pointerdown',{bubbles:true}))"]]){
   await new Promise(r=>setTimeout(r,2300));await start(second.MessageId);await evaluate('WhaleEmbodied.testAdvance(3)');await evaluate(trigger);check(await evaluate('!WhaleEmbodied.status.active&&WhaleEmbodied.status.stopMs<50'),name+' 抢占');
 }
 await new Promise(r=>setTimeout(r,2300));await start(second.MessageId);
 await click('#quickCompanionBtn');await choose('#quickCompanionPopover','安静模式');await wait("document.documentElement.dataset.presence==='quiet'&&!WhaleEmbodied.status.active",'安静模式停播');check(true,'安静模式停止朗读');
 await choose('#quickCompanionPopover','安静模式');await wait("document.documentElement.dataset.presence==='idle'",'退出安静');await click('#quickCompanionBtn');
 await start(second.MessageId);await evaluate('WhaleEmbodied.testAdvance(999)');await wait("[...document.querySelectorAll('.speech-delivery')].some(e=>e.dataset.speechState==='completed'&&!e.textContent.includes('保存中'))",'保留重启完成样本');
 await click('#quickCompanionBtn');await click('[data-voice-toggle]');await click('#quickCompanionBtn');
 await evaluate("draftInput.value='你好';draftInput.dispatchEvent(new Event('input',{bubbles:true}))");await click('#sendBtn');
 await wait("WhaleEmbodied.status.state==='speaking'&&!!WhaleEmbodied.status.active",'新回复在忙碌状态解除后自动轻读');check(true,'语音开关驱动真实新回复自动轻读');await evaluate('WhaleEmbodied.testAdvance(999)');
 await click('#quickCompanionBtn');await click('[data-voice-toggle]');await click('#quickCompanionBtn');
 await click('#wallpaperOpen');await realClick('#wallpaperDialog [data-audio-level=soft]');await wait("WhaleCoastalAudio.status.state==='running'",'用户手势启动 AudioContext');check(await evaluate('WhaleCoastalAudio.status.nodes>=24'),'四时程序音频图已连通');
 for(const tone of ['dawn','day','dusk','night']){
   await click(`[data-phase="${tone}"]`);await wait(`WhaleCoastalAudio.status.phase==='${tone}'`,'潮音跟随 '+tone);await new Promise(r=>setTimeout(r,700));
   check(await evaluate("WhaleCoastalAudio.status.state==='running'&&WhaleCoastalAudio.status.crossfadeMs===600&&WhaleCoastalAudio.status.gain>0"),tone+' 600ms gain 淡化');
   await audit('soundscape-'+tone);await shot('03-soundscape-'+tone);
 }
 await click('#wallpaperDialog .close-btn');await click('#quickCompanionBtn');await choose('#quickCompanionPopover','安静模式');await wait("WhaleCoastalAudio.status.state==='suspended'&&WhaleCoastalAudio.status.gain===0",'安静暂停音频图');await shot('04-quiet-presence');
 await choose('#quickCompanionPopover','安静模式');await wait("WhaleCoastalAudio.status.state==='running'",'安静解除恢复已授权音量');await click('#quickCompanionBtn');
 await evaluate("chrome.webview.postMessage({action:'window',value:'minimize'})");await wait("document.documentElement.classList.contains('desktop-minimized')&&WhaleCoastalAudio.status.state==='suspended'",'真实窗口最小化暂停');check(true,'宿主最小化暂停潮音');
 await evaluate("chrome.webview.postMessage({action:'window',value:'maximize'})");await wait("!document.documentElement.classList.contains('desktop-minimized')&&WhaleCoastalAudio.status.state==='running'",'真实窗口恢复');await evaluate("chrome.webview.postMessage({action:'window',value:'maximize'})");
 await click('[data-nav=desk]');await wait("document.documentElement.classList.contains('desk-docked')&&WhaleCoastalAudio.status.state==='suspended'",'控制台自动暂停');check(true,'原生控制台暂停潮音');
 await click('[data-nav=chat]');await wait("WhaleCoastalAudio.status.state==='running'",'回聊天恢复');
 // These two reducer inputs are the same editor/thinking fields delivered by the host.
 await evaluate("WhaleEmbodied.update({busy:true,thought:'正在整理海岸记忆',recalling:false})");check(await evaluate("document.documentElement.dataset.presence==='thinking'"),'思考流状态映射');
 await evaluate("WhaleEmbodied.update({busy:true,thought:'',recalling:true})");check(await evaluate("document.documentElement.dataset.presence==='recalling'"),'回忆状态映射');
 for(const [mood,tone]of [[8,'warm'],[5,'sea'],[2,'mist']]){await evaluate(`WhaleEmbodied.update({mood:${mood}})`);check(await evaluate(`document.documentElement.dataset.presenceMood==='${tone}'`),'情绪环 '+tone);}
 await evaluate("WhaleEmbodied.update({busy:false,thought:'',recalling:false,mood:5})");
 await evaluate("draftInput.dispatchEvent(new CompositionEvent('compositionstart',{bubbles:true}))");
 await call('Emulation.setEmulatedMedia',{features:[{name:'prefers-reduced-motion',value:'reduce'}]});check(await evaluate("getComputedStyle(railAvatarBtn).animationName==='none'"),'系统减少动态停止光环动画');
 await call('Emulation.setEmulatedMedia',{features:[]});await evaluate("document.documentElement.dataset.motion='reduced'");check(await evaluate("getComputedStyle(railAvatarBtn).animationName==='none'"),'应用减少动态停止光环动画');await evaluate("delete document.documentElement.dataset.motion");
 for(const tone of ['day','dawn','dusk','night']){
   await click('#wallpaperOpen');await click(`[data-phase="${tone}"]`);await click('#wallpaperDialog .close-btn');await click('#quickCompanionBtn');await audit('presence-controls-'+tone);await click('#quickCompanionBtn');await audit('delivery-'+tone);
 }
 await click('#wallpaperOpen');await realClick('#wallpaperDialog [data-audio-level=off]');await wait("WhaleCoastalAudio.status.state==='closed'&&WhaleCoastalAudio.status.nodes===0",'关闭释放声音节点');check(true,'关闭潮音释放全部节点');await click('[data-phase=day]');await click('#wallpaperDialog .close-btn');
 await click('[data-nav=books]');await click('[data-books-tab=photos]');await click('.photo-card');
 check(await evaluate("getComputedStyle(document.querySelector('.lightbox-img')).objectFit==='cover'&&getComputedStyle(document.querySelector('#modalSheet .workbench-actions')).backgroundColor==='rgba(0, 0, 0, 0)'"),'照片 cover 且操作栏无底框');
 check(await evaluate("[...modalSheet.querySelectorAll('blockquote')].every(e=>e.textContent!=='晨雾雪岭')"),'照片标题不重复');await shot('05-borderless-photo');await click('[data-close-modal]');
 const hold=await evaluate("(()=>{const b=document.querySelector('#view-books [data-books-tab=diary]').getBoundingClientRect();return {x:b.x+b.width/2,y:b.y+b.height/2}})()");
 await call('Input.dispatchMouseEvent',{type:'mousePressed',button:'left',clickCount:1,...hold});await wait("document.querySelector('#view-books .icon-segments').dataset.magnifying==='true'",'实际按住水滴');
 check(await evaluate("getComputedStyle(document.querySelector('#view-books .glass-marker')).zIndex==='0'&&new DOMMatrix(getComputedStyle(document.querySelector('#view-books .wc-loupe-clone')).transform).a===1.36"),'光学层位于字符后方且向量字形放大 1.36x');
 await shot('06-crisp-loupe-action');await call('Input.dispatchMouseEvent',{type:'mouseReleased',button:'left',clickCount:1,...hold});
 check(contrasts.every(c=>c.runs>0&&!c.failures.length),'全部新增表面对比度 >=4.5:1');
 fs.writeFileSync(path.join(evidence,'embodied-checks.json'),JSON.stringify({passed:true,checks,stopMs:stop.stopMs,contrasts,archive},null,2));
};
